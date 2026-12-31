using System.Collections.Concurrent;
using System.Threading.Channels;
using Dalamud;
using Dalamud.Game.Command;
using Dalamud.Game.Network.Structures;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace MarketLedger;

public sealed partial class Plugin : IDalamudPlugin
{
    private const string MainCommand="/gilledger";
    private const string LegacyCommand="/marketledger";
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly CommandInfo commandInfo;
    private readonly IFramework framework;
    private readonly IClientState client;
    private readonly IPlayerState player;
    private readonly IMarketBoard market;
    private readonly IGameInventory inventory;
    private readonly NpcShopObserver npcShop;
    private readonly SpendingTracker spending=new();
    private readonly IDataManager data;
    private readonly IPluginLog log;
    private readonly Configuration config;
    private readonly LedgerStore store;
    private readonly PurchaseTracker tracker = new();
    private readonly Channel<WriteRequest> writes = Channel.CreateBounded<WriteRequest>(new BoundedChannelOptions(256) { SingleReader=true, FullMode=BoundedChannelFullMode.Wait });
    private readonly ConcurrentQueue<Purchase> failed = new();
    private readonly Task writer;
    private readonly CancellationTokenSource shutdown = new();
    private readonly string directory;
    private string[] recoveryFiles=[];
    private Task? recoveryTask;
    private volatile Character? actor;
    private volatile bool open;
    private bool disposed;
    private IFontHandle[] fonts = [];
    private string fontCharacters = "";
    private readonly char[] uiGlyphs;
    private readonly HashSet<char> glyphs = new();
    private readonly ConcurrentDictionary<uint,string> itemNames = new();

    public Plugin(IDalamudPluginInterface pi,ICommandManager commands,IFramework framework,IClientState client,
        IPlayerState player,IMarketBoard market,IDataManager data,IPluginLog log,IGameInventory inventory,IGameInteropProvider interop)
    {
        this.pi=pi; this.commands=commands; this.framework=framework; this.client=client;
        this.player=player; this.market=market; this.data=data; this.log=log;
        this.inventory=inventory;
        directory=pi.GetPluginConfigDirectory();
        settings=new DeferredSettings(Path.Combine(directory,"settings.json"),()=>
        {
            var old=pi.GetPluginConfig() as Configuration ?? new();
            return new(old.Version,old.Language,old.Recording);
        },SettingsTime);
        config=new() { Version=settings.Loaded.Version,Language=settings.Loaded.Language,Recording=settings.Loaded.Recording };
        string? game;
        try { game=client.ClientLanguage.ToString() switch {"Japanese"=>"ja","English"=>"en","German"=>"de","French"=>"fr",_=>null}; }
        catch { game=null; }
        string resolved=Loc.Resolve(config.Language,game,pi.UiLanguage);
        if(config.Language!=resolved) { config.Language=resolved; Save(); }
        Loc.Validate();
        store=new LedgerStore(Path.Combine(directory,"market-ledger.db"));
        archivePump=new ArchivePump(()=>store.ArchivePending());
        recoveryFiles=Directory.EnumerateFiles(directory,"recovery-*.json").Take(100).ToArray();
        writer=Task.Run(WriteLoop);
        RefreshActor();
        filter = new Filter(CharacterId:actor?.Id ?? "",From:new DateTimeOffset(DateTime.Today.AddDays(-29)).ToUnixTimeSeconds());
        selectedCharacter=filter.CharacterId;
        from=DateTime.Today.AddDays(-29).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        uiGlyphs=Loc.FontText.Concat(Loc.Codes.SelectMany(commandsTab.GetFontText))
            .Concat(Enumerable.Range(32,224).Select(x=>(char)x)).Distinct().ToArray();
        UpdateFonts("");
        commandInfo=new CommandInfo((_,_)=>Open()) {HelpMessage=T("CommandHelp")};
        commands.AddHandler(LegacyCommand,commandInfo);
        commands.AddHandler(MainCommand,commandInfo);
        npcShop=new NpcShopObserver(interop,spending.Request,()=>config.Recording && !pauseRecordingRequested && !disposed?actor:null,log);
        inventory.InventoryChangedRaw+=OnInventory;
        framework.Update+=OnUpdate;
        market.OfferingsReceived+=OnOfferings;
        market.PurchaseRequested+=OnRequested;
        market.ItemPurchased+=OnPurchased;
        pi.UiBuilder.Draw+=Draw;
        pi.UiBuilder.OpenMainUi+=Open;
        pi.UiBuilder.OpenConfigUi+=Open;
    }
    private void Open() { open=true; filesActive=false; }
    private string T(string key)=>Loc.Get(config.Language,key);
    private void RefreshActor()
    {
        ulong id=client.IsLoggedIn && player.IsLoaded?player.ContentId:0;
        uint worldId=id!=0?player.CurrentWorld.RowId:0;
        if(actorId==id && actorWorld==worldId) return;
        Character? next=null;
        if(id!=0)
            next=new(player.ContentId.ToString(),player.CharacterName,player.HomeWorld.Value.Name.ToString(),player.CurrentWorld.Value.Name.ToString());
        if(actor?.Id!=next?.Id || actor?.World!=next?.World)
        {
            tracker.Clear(); DrainSpending(DateTimeOffset.UtcNow,true); spending.Clear();
            if(actor!=null) { settings.Flush(); logoutFlush=FlushWrites(); }
            inventoryReadyAt=DateTimeOffset.UtcNow.AddSeconds(2);
        }
        actorId=id; actorWorld=worldId;
        if(actor!=next) actor=next;
    }
    private void OnUpdate(IFramework _)
    {
        if(disposed) return;
        if(pauseRecordingRequested) { config.Recording=false; Save(); DrainSpending(DateTimeOffset.UtcNow,true); tracker.Clear(); spending.Clear(); pauseRecordingRequested=false; }
        RefreshActor();
        var now=DateTimeOffset.UtcNow;
        settings.Tick(SettingsTime);
        ReportPersistenceError();
        if(spending.HasPending && now>=nextDrain) { nextDrain=now.AddMilliseconds(250); DrainSpending(now); }
    }
    private void OnOfferings(IMarketBoardCurrentOfferings offers)
    {
        if(!config.Recording || pauseRecordingRequested || actor==null || disposed) return;
        var now=DateTimeOffset.UtcNow;
        tracker.Offer(offers.ItemListings.Select(x=>new Listing(x.ListingId,x.RetainerId,NormalizeItem(x.ItemId),x.IsHq,
            x.ItemQuantity,x.PricePerUnit,x.RetainerName,now)),now);
    }
    private static uint NormalizeItem(uint id)=>id>=1_000_000?id-1_000_000:id;
    private void OnRequested(IMarketBoardPurchaseHandler request)
    {
        var who=actor;
        if(!config.Recording || pauseRecordingRequested || who==null || disposed) return;
        uint item=NormalizeItem(request.CatalogId);
        string name;
        try
        {
            if(itemNames.Count>=2048) itemNames.Clear();
            name=itemNames.GetOrAdd(item,id=>data.GetExcelSheet<Item>().GetRowOrDefault(id)?.Name.ToString() ?? id.ToString());
        }
        catch { name=item.ToString(); }
        spending.MarketRequested(request.ListingId.ToString(),who,DateTimeOffset.UtcNow);
        tracker.Request(new(request.ListingId,request.RetainerId,item,request.IsHq,request.ItemQuantity,
            request.PricePerUnit,request.TotalTax,request.RetainerCityId,who,name,DateTimeOffset.UtcNow));
    }
    private void OnPurchased(IMarketBoardPurchase purchase)
    {
        if(!config.Recording || pauseRecordingRequested || disposed) return;
        var result=tracker.Confirm(purchase.CatalogId,purchase.ItemQuantity,actor,DateTimeOffset.UtcNow);
        if(result==null) return;
        spending.Known(result,DateTimeOffset.UtcNow);
        QueuePurchase(result);
    }
    private async Task WriteLoop()
    {
        await foreach(var request in writes.Reader.ReadAllAsync())
        {
            if(request.Barrier!=null) { request.Barrier.TrySetResult(); continue; }
            var purchase=request.Purchase!;
            if(Volatile.Read(ref writeFailures)>=3) { RecordFailure(purchase); continue; }
            try { store.Insert(purchase); Interlocked.Exchange(ref writeFailures,0); archivePump.Signal(); }
            catch(Exception e)
            {
                RecordFailure(purchase);
                if(Interlocked.Increment(ref writeFailures)==3) log.Error(e,"Gil Ledger writes paused after three failures; use Retry.");
            }
        }
    }
    private void RecordFailure(Purchase purchase)
    {
        failed.Enqueue(purchase); open=true;
        if(failed.Count>=256) pauseRecordingRequested=true;
    }
    private void Recover()
    {
        if(recoveryTask!=null) return;
        recoveryTask=Task.Run(()=>
        {
            foreach(var path in recoveryFiles)
            {
                if(new FileInfo(path).Length>4*1024*1024) throw new InvalidDataException("Recovery file exceeds limit.");
                var purchases=System.Text.Json.JsonSerializer.Deserialize<Purchase[]>(File.ReadAllText(path)) ?? throw new InvalidDataException("Empty recovery data");
                if(purchases.Length>1024) throw new InvalidDataException("Recovery record count exceeds limit.");
                foreach(var purchase in purchases) { shutdown.Token.ThrowIfCancellationRequested(); store.Insert(purchase); }
                archivePump.Signal();
                File.Move(path,path+".recovered",false);
            }
        });
    }
    private void RetryWrites()
    {
        Interlocked.Exchange(ref writeFailures,0);
        int count=failed.Count;
        for(int i=0;i<count && failed.TryDequeue(out var p);i++)
            if(!writes.Writer.TryWrite(new(p))) { failed.Enqueue(p); break; }
    }
    private void UpdateFonts(string text)
    {
        if(glyphs.Count==0) glyphs.UnionWith(uiGlyphs);
        glyphs.UnionWith(text);
        // Bound the font cache; keep current visible text and all UI strings when it fills.
        if(glyphs.Count>8192) { glyphs.Clear(); glyphs.UnionWith(uiGlyphs); glyphs.UnionWith(text); }
        string current=new(glyphs.Order().ToArray());
        if(current==fontCharacters) return;
        fontCharacters=current;
        var ranges=current.ToGlyphRange();
        var previous=fonts;
        fonts=Enumerable.Range(0,4).Select(face=>pi.UiBuilder.FontAtlas.NewDelegateFontHandle(step=>step.OnPreBuild(tk=>
            tk.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular,new SafeFontConfig {SizePx=17,FontNo=face,GlyphRanges=ranges})))).ToArray();
        foreach(var font in previous) font.Dispose();
    }
    public void Dispose()
    {
        if(disposed) return;
        disposed=true;
        npcShop.Dispose(); inventory.InventoryChangedRaw-=OnInventory;
        market.OfferingsReceived-=OnOfferings; market.PurchaseRequested-=OnRequested; market.ItemPurchased-=OnPurchased;
        framework.Update-=OnUpdate;
        commands.RemoveHandler(LegacyCommand);
        commands.RemoveHandler(MainCommand);
        pi.UiBuilder.Draw-=Draw; pi.UiBuilder.OpenMainUi-=Open; pi.UiBuilder.OpenConfigUi-=Open;
        shutdown.Cancel();
        DrainSpending(DateTimeOffset.UtcNow,true);
        writes.Writer.TryComplete();
        writer.GetAwaiter().GetResult();
        try { logoutFlush?.GetAwaiter().GetResult(); } catch { }
        try { queryTask?.GetAwaiter().GetResult(); } catch { }
        try { exportTask?.GetAwaiter().GetResult(); } catch { }
        try { recoveryTask?.GetAwaiter().GetResult(); } catch { }
        archivePump.Dispose();
        try { fileTask?.GetAwaiter().GetResult(); } catch { }
        if(pauseRecordingRequested) { config.Recording=false; Save(); pauseRecordingRequested=false; }
        settings.Dispose();
        if(settings.Dirty) log.Error("Gil Ledger settings remain unsaved at shutdown: {Error}",settings.Error??"Unknown storage failure");
        // Preserve failed records for explicit recovery; never silently discard a failed database write.
        if(!failed.IsEmpty)
        {
            try { File.WriteAllText(Path.Combine(directory,$"recovery-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json"),System.Text.Json.JsonSerializer.Serialize(failed.ToArray())); }
            catch(Exception e) { log.Error(e,"Market Ledger could not save emergency recovery data."); }
        }
        foreach(var font in fonts) font.Dispose();
        store.Dispose(); shutdown.Dispose();
    }
}
