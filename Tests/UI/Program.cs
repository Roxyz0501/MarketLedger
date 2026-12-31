using System.Reflection;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using MarketLedger;

unsafe class Program
{
    static T Stub<T>() where T:class=>DispatchProxy.Create<T,Dummy>();
    static int checks;
    static void Check(bool value,string label) { checks++; if(!value) throw new Exception(label); }
    // Keep both ImGui's text logging and copy buttons off the operating system clipboard.
    static readonly List<string> clipboard=new();
    [UnmanagedCallersOnly(CallConvs=[typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void CaptureClipboard(void* userData,byte* text)=>clipboard.Add(Marshal.PtrToStringUTF8((nint)text)??"");
    static void Main(string[] args)
    {
        string output=Path.GetFullPath(args[0]); Directory.CreateDirectory(output); Dummy.Directory=Path.Combine(output,"data");
        ImGui.CreateContext(); var io=ImGui.GetIO(); io.DisplaySize=new(1440,900); io.DeltaTime=1f/60;
        io.ConfigInputTrickleEventQueue=false; io.IniFilename=null;
        io.SetClipboardTextFn=(delegate* unmanaged[Cdecl]<void*,byte*,void>)&CaptureClipboard;
        io.GetClipboardTextFn=null;
        if(args.Contains("--review"))
        {
            ReviewLifecycle();
            ImGui.DestroyContext(); foreach(var pin in Dummy.Pins) pin.Free();
            return;
        }
        using(var plugin=new Plugin(Stub<IDalamudPluginInterface>(),Stub<ICommandManager>(),Stub<IFramework>(),Stub<IClientState>(),Stub<IPlayerState>(),Stub<IMarketBoard>(),Stub<IDataManager>(),Stub<IPluginLog>(),Stub<IGameInventory>(),Stub<IGameInteropProvider>()))
        {
            var type=typeof(Plugin);
            object? Invoke(string method,params object?[] values)=>type.GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(plugin,values);
            void Set(string name,object? value)=>type.GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(plugin,value);
            object? Get(string name)=>type.GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(plugin);
            Dummy.Config=(Configuration)Get("config")!;
            var store=(LedgerStore)Get("store")!;
            var actor=new Character("1001","Sample Adventurer","Chocobo","Chocobo");
            for(int i=0;i<24;i++) store.Insert(new(i.ToString(),DateTimeOffset.Now.AddDays(-i).ToUnixTimeSeconds(),actor,(uint)(100+i),i%2==0?"試験用クリスタル":"サンプル素材",i%3==0,(uint)(i+1),(uint)(100+i*97),(uint)(5+i*4),(100+i).ToString(),"2001",i%4==0?"":"Sample Retainer",1));
            store.Insert(new("npc-sample",DateTimeOffset.Now.ToUnixTimeSeconds(),actor,500,"サンプル素材",false,3,120,0,"npc:sample","","Sample Shop",0,ExpenseSource.NpcShop));
            store.Insert(new("unknown-sample",DateTimeOffset.Now.ToUnixTimeSeconds(),actor,0,"",false,0,0,0,"outflow:sample","","",0,ExpenseSource.Unclassified,333,false));
            var result=store.Query(new(),0,false);
            Set("filter",new Filter()); Set("from",""); Set("result",result); Set("dirty",false); Set("requestedRevision",store.Revision);
            Invoke("UpdateFonts",string.Concat(result.Rows.Select(x=>x.ItemName+x.Character.Name+x.Character.World+x.RetainerName)));
            io.Fonts.Build();
            foreach(var font in Dummy.Fonts.TakeLast(4)) foreach(var ch in Loc.FontText.Distinct().Where(c=>!char.IsControl(c)))
                Check(font.FindGlyphNoFallback(ch)!=null,$"Glyph U+{(int)ch:X4}");
            var textures=new Dictionary<ulong,(nint,int,int)>();
            for(int i=0;i<io.Fonts.Textures.Size;i++)
            {
                byte* pixels; int w=0,h=0,bpp=0; io.Fonts.GetTexDataAsRGBA32(i,&pixels,&w,&h,&bpp);
                io.Fonts.SetTexID(i,new ImTextureID((ulong)i+1)); textures[(ulong)i+1]=((nint)pixels,w,h);
            }
            void Frame() { ImGui.NewFrame(); Invoke("Draw"); ImGui.Render(); }
            void Click(float x,float y) { io.AddMousePosEvent(x,y); Frame(); io.AddMouseButtonEvent(0,true); Frame(); io.AddMouseButtonEvent(0,false); Frame(); Frame(); }
            string[] commands=["/gilledger","/marketledger"];
            Check(Dummy.Commands.Keys.ToHashSet().SetEquals(commands),"Both public commands registered");
            foreach(string command in commands)
            {
                Set("open",false);
                Dummy.Commands[command].Handler(command,"");
                Check((bool)Get("open")!,command+" opens Gil Ledger");
            }
            Frame(); Frame();
            long reads=store.ReadStatements,writes=store.PurchaseWrites; int saves=Dummy.Saves;
            if(args.Contains("--perf"))
            {
                var data=result with {
                    Rows=Enumerable.Range(0,100).Select(i=>result.Rows[i%result.Rows.Count]).ToArray(),
                    Buckets=Enumerable.Range(0,366).Select(i=>new Bucket(new DateTime(2024,1,1).AddDays(i).ToString("yyyy-MM-dd"),i*100,i*5)).ToArray()
                };
                Set("result",data);
                foreach(var name in new[]{"DrawHistory","DrawChart"})
                {
                    var draw=type.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance)!.CreateDelegate<Action>(plugin);
                    void RenderFrame()
                    {
                        ImGui.NewFrame(); ImGui.SetNextWindowSize(new(1200,500)); ImGui.Begin(name);
                        using(var font=Dummy.FontsHandle()) draw();
                        ImGui.End(); ImGui.Render();
                    }
                    for(int i=0;i<60;i++) RenderFrame();
                    double[] times=new double[9];
                    long start=GC.GetAllocatedBytesForCurrentThread();
                    for(int j=0;j<times.Length;j++)
                    {
                        long tick=System.Diagnostics.Stopwatch.GetTimestamp();
                        for(int i=0;i<100;i++) RenderFrame();
                        times[j]=System.Diagnostics.Stopwatch.GetElapsedTime(tick).TotalMilliseconds/100;
                    }
                    long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
                    Console.WriteLine($"{name}: {times.Order().ElementAt(4):F4} ms/frame, {allocated/900} B/frame, vertices={ImGui.GetDrawData().TotalVtxCount}");
                    Renderer.Render(ImGui.GetDrawData(),textures,Path.Combine(output,name+".bmp"));
                }
                Check(store.ReadStatements==reads && store.PurchaseWrites==writes,"No rendering IO");
                ImGui.DestroyContext();
                foreach(var pin in Dummy.Pins) pin.Free();
                return;
            }
            var context=ImGui.GetCurrentContext();
            ImGuiTabBar MainBar()=>context.TabBars.Buf[0];
            void SelectTab(int index)
            {
                Frame(); // ImGui lays out translated tab names using the preceding frame's widths.
                var bar=MainBar(); var tab=bar.Tabs[index];
                Click(bar.BarRect.Min.X+tab.Offset+tab.Width/2,(bar.BarRect.Min.Y+bar.BarRect.Max.Y)/2);
                Check(MainBar().VisibleTabId==tab.ID,$"Selected tab {index} got {MainBar().VisibleTabId} now bar at {MainBar().BarRect.Min}");
            }
            var commandTab=Get("commandsTab")!;
            var commandFontText=commandTab.GetType().GetMethod("GetFontText")!.CreateDelegate<Func<string,string>>(commandTab);
            string[] titles=["コマンド","Commands","Befehle","Commandes","명령어","命令","指令"];
            string[] tabs=["History","Charts","HistoryFiles","Settings","PluginCommandReference","LanguageSettings","Support"];
            Check(MainBar().Tabs.Size==tabs.Length,"Seven tabs and no hidden dependency tab");
            for(int language=0;language<Loc.Codes.Length;language++)
            {
                string code=Loc.Codes[language];
                if(code!=Dummy.Config.Language)
                {
                    SelectTab(5);
                    var bar=MainBar();
                    Click(bar.BarRect.Min.X+30,bar.BarRect.Max.Y+12);
                    Check(context.OpenPopupStack.Size==1 && context.OpenPopupStack[0].Window!=null,"Language selector opened");
                    var popup=context.OpenPopupStack[0].Window;
                    float line=Dummy.Fonts[^4].FontSize+ImGui.GetStyle().ItemSpacing.Y;
                    Click(popup->WorkRect.Min.X+30,popup->WorkRect.Min.Y+language*line+line/2);
                }
                Check(Dummy.Config.Language==code && Dummy.Commands[commands[0]].HelpMessage==Loc.Get(code,"CommandHelp"),"Language and help "+code);
                SelectTab(4);
                var active=MainBar();
                for(int n=0;n<tabs.Length;n++)
                {
                    string name=Marshal.PtrToStringUTF8((nint)(active.TabsNames.Buf.Data+active.Tabs[n].NameOffset))!;
                    string label=n==4?titles[language]:Loc.Get(code,tabs[n]);
                    Check(name==label+"###"+tabs[n],$"Tab {n} {code} got {name}");
                }
                var font=Dummy.Fonts[Dummy.Fonts.Count-4+(code switch {"zh-Hant"=>1,"zh-Hans"=>2,"ko"=>3,_=>0})];
                foreach(char ch in commandFontText(code).Distinct().Where(c=>!char.IsControl(c)))
                    Check(font.FindGlyphNoFallback(ch)!=null,$"Commands {code} glyph U+{(int)ch:X4}");
                clipboard.Clear();
                ImGui.NewFrame(); ImGui.LogToClipboard(); Invoke("Draw"); ImGui.LogFinish(); ImGui.Render();
                string log=clipboard.Single();
                foreach(string text in new[]{commands[0],commands[1],Loc.Get(code,"CommandHelp"),Loc.Get(code,"LegacyCommandHelp")})
                    Check(log.Contains(text),$"Rendered {code}: {text}");
                Renderer.Render(ImGui.GetDrawData(),textures,Path.Combine(output,code+"-commands.bmp"));
                var table=context.Tables.Buf.AsSpan().ToArray().Single(t=>t.LastFrameActive==context.FrameCount);
                Check(table.ColumnsCount==3 && table.CurrentRow==2,"Command, description, copy. Two rows, no subcommands.");
                clipboard.Clear();
                float x=table.Columns.Data[2].WorkMinX+8;
                Click(x,table.OuterRect.Min.Y+table.InstanceDataFirst.LastFirstRowHeight+8);
                Click(x,table.RowPosY1+8);
                Check(clipboard.SequenceEqual(commands),"Copy both full commands "+code);
                Check(MainBar().VisibleTabId==active.Tabs[4].ID && Dummy.Config.Language==code,"Copy leaves current view unchanged");
            }
            SelectTab(0);
            io.AddMousePosEvent(-1,-1);
            foreach(string code in Loc.Codes)
            {
                Dummy.Config.Language=code; Frame(); Frame();
                Check(ImGui.GetDrawData().TotalVtxCount>0,"Draw "+code);
                Renderer.Render(ImGui.GetDrawData(),textures,Path.Combine(output,code+"-history.bmp"));
            }
            Check(store.ReadStatements==reads && store.PurchaseWrites==writes,"Rendering makes zero DB reads/writes");
            Check(Dummy.Saves==saves,"Drawing does not save config");
            Check(((Array)type.GetField("Dependencies",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!).Length==0,"No external plugin dependency definitions");
            Check(Dummy.InstalledReads==0,"Hidden information tab does not enumerate installed plugins");
            Dummy.Config.Language="ja";
            Set("source",1); Invoke("Apply");
            Check(((Filter)Get("filter")!).Source==1,"NPC source filter applied");
            var npcResult=store.Query((Filter)Get("filter")!,0,false);
            Check(npcResult.Rows.Count==1 && npcResult.Rows[0].Source==ExpenseSource.NpcShop,"NPC filter contains only shop purchase");
            Set("result",npcResult); Set("dirty",false); Frame(); Frame();
            Renderer.Render(ImGui.GetDrawData(),textures,Path.Combine(output,"ja-npc.bmp"));
            Set("source",-2); Invoke("Apply");
            var allResult=store.Query((Filter)Get("filter")!,0,false);
            Check(allResult.Totals.UnknownTaxTotal==333,"Unknown tax retained in all-outflows view");
            Set("result",allResult); Set("dirty",false); Frame(); Frame();
            Renderer.Render(ImGui.GetDrawData(),textures,Path.Combine(output,"ja-all.bmp"));
            Click(155,124); Frame();
            Renderer.Render(ImGui.GetDrawData(),textures,Path.Combine(output,"ja-charts.bmp"));
            // Exercise chart rendering directly in a native window independently of tab hit coordinates.
            ImGui.NewFrame(); ImGui.SetNextWindowSize(new(1100,760)); ImGui.Begin("Chart QA");
            using(var pushed=Dummy.FontsHandle()) Invoke("DrawChart");
            ImGui.End(); ImGui.Render();
            Renderer.Render(ImGui.GetDrawData(),textures,Path.Combine(output,"chart-qa.bmp"));
            Check(ImGui.GetDrawData().TotalVtxCount>100,"Graph draws");
            void DrawTestTable(string method)
            {
                ImGui.NewFrame(); ImGui.SetNextWindowSize(new(1100,500)); ImGui.Begin("Table QA");
                using(var pushed=Dummy.FontsHandle()) Invoke(method);
                ImGui.End(); ImGui.Render();
            }
            Check(((long[])Get("plottedValues")!).SequenceEqual(allResult.Buckets.Select(b=>b.Total)),"Daily graph preserves gross values");
            Set("metric",2); Set("cumulative",true); DrawTestTable("DrawChart");
            Check(((long[])Get("plottedValues")!)[^1]==allResult.Totals.Tax,"Switching metric and cumulative mode invalidates plot");
            Set("result",npcResult); DrawTestTable("DrawChart");
            Check(((long[])Get("plottedValues")!).SequenceEqual(new long[]{0}),"Switching source invalidates chart data");
            Set("result",npcResult with {Rows=[npcResult.Rows[0] with {ItemName="First\nSecond"}]});
            DrawTestTable("DrawHistory");
            Check(!(bool)Get("uniformRows")!,"Multi-line item names keep variable row heights");
            Set("result",allResult); DrawTestTable("DrawHistory");
            Check((bool)Get("uniformRows")!,"Normal history returns to clipped rendering");
            Set("metric",0); Set("cumulative",false);
            Set("search","試験用"); Invoke("Apply");
            Check(((Filter)Get("filter")!).Search=="試験用","Filter applied");
            Set("from","2026-02-30"); Invoke("Apply"); Check((bool)Get("dateError")!,"Invalid calendar date rejected");
            Check(((Filter)Get("filter")!).Search=="試験用","Invalid filter retains previous query");
            Check(Dummy.Saves==saves,"Search and invalid filters have zero config writes");
            ((ArchivePump)Get("archivePump")!).Dispose(); // Isolate metadata UI from ongoing archive invalidations.
            while(store.ArchivePending()>0) { }
            void StorageFrame()
            {
                ImGui.NewFrame(); ImGui.SetNextWindowSize(new(1320,740)); ImGui.Begin("History files QA");
                using(var font=Dummy.FontsHandle())
                { ImGui.BeginTabBar("StorageTabs"); Invoke("DrawHistoryFiles"); ImGui.EndTabBar(); }
                ImGui.End(); ImGui.Render();
            }
            StorageFrame(); StorageFrame();
            ((Task?)Get("fileTask"))?.GetAwaiter().GetResult(); StorageFrame();
            var measured=(FileMeasurement)Get("fileMeasurement")!;
            Check(measured.Count>26 && measured.Bytes>0,"Canonical history tab includes database and daily records");
            for(int i=0;i<20;i++) StorageFrame();
            Check(Get("fileTask")==null && ReferenceEquals(measured,Get("fileMeasurement")),"Unchanged active tab reuses metadata snapshot");
            Renderer.Render(ImGui.GetDrawData(),textures,Path.Combine(output,"ja-history-files.bmp"));
            Dummy.Config.Language="fr"; Invoke("Save");
            Check(Dummy.Saves==saves,"Configuration change never calls host SavePluginConfig");
            Set("actor",actor); Set("actorId",1UL); Set("actorWorld",1U);
            Invoke("QueuePurchase",new Purchase("logout",DateTimeOffset.Now.ToUnixTimeSeconds(),actor,42,"Sample",false,1,100,0,"logout-listing","","",0));
            Invoke("RefreshActor"); ((Task)Get("logoutFlush")!).GetAwaiter().GetResult();
            Check(store.Query(new(Source:-2),0,false).Rows.Any(x=>x.Id=="logout"),"Logout barrier drains confirmed transactions");
            Check(System.Text.Json.JsonSerializer.Deserialize<SettingsState>(File.ReadAllText(Path.Combine(Dummy.Directory,"settings.json")))!.Language=="fr","Logout flush persists final settings");
            Dummy.Config.Language="ko"; Invoke("Save");
            Invoke("QueuePurchase",new Purchase("exit",DateTimeOffset.Now.ToUnixTimeSeconds(),actor,42,"Sample",false,1,100,0,"exit-listing","","",0));
        }
        Check(!Dummy.Commands.ContainsKey("/marketledger"),"Dispose removes command");
        Check(!Dummy.Commands.ContainsKey("/gilledger"),"Dispose removes renamed command");
        Check(Dummy.Subscriptions==0,"Dispose unsubscribes all events");
        Check(System.Text.Json.JsonSerializer.Deserialize<SettingsState>(File.ReadAllText(Path.Combine(Dummy.Directory,"settings.json")))!.Language=="ko","Dispose flush persists final UI language");
        using(var persisted=new LedgerStore(Path.Combine(Dummy.Directory,"market-ledger.db")))
            Check(persisted.Query(new(Source:-2),0,false).Rows.Any(x=>x.Id=="exit"),"Dispose drains queued confirmed transaction");
        ImGui.DestroyContext(); foreach(var pin in Dummy.Pins) pin.Free();
        Console.WriteLine($"PASS: {checks} native ImGui/glyph/lifecycle/access checks. Screenshots: {output}");
    }

    static void ReviewLifecycle()
    {
        int failures=0;
        void Verify(bool value,string label) { Console.WriteLine($"{(value?"PASS":"FAIL")}: {label}"); if(!value) failures++; }
        var prior=System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.GetCultureInfo("th-TH");
        using var plugin=new Plugin(Stub<IDalamudPluginInterface>(),Stub<ICommandManager>(),Stub<IFramework>(),Stub<IClientState>(),Stub<IPlayerState>(),Stub<IMarketBoard>(),Stub<IDataManager>(),Stub<IPluginLog>(),Stub<IGameInventory>(),Stub<IGameInteropProvider>());
        object? Get(string name)=>typeof(Plugin).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(plugin);
        void Set(string name,object? value)=>typeof(Plugin).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(plugin,value);
        object? Invoke(string name,params object?[] args)=>typeof(Plugin).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(plugin,args);
        Verify((string)Get("from")! == DateTime.Today.AddDays(-29).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),"Initial date filter uses Gregorian years regardless of Windows culture");
        System.Globalization.CultureInfo.CurrentCulture=prior;
        var spending=(SpendingTracker)Get("spending")!;
        spending.Observe(new("review","Synthetic","Alpha","Alpha"),DateTimeOffset.UtcNow,400,[]);
        Set("pauseRecordingRequested",true);
        Invoke("OnUpdate",new object?[]{null});
        ((Task)Invoke("FlushWrites")!).GetAwaiter().GetResult();
        Verify(((LedgerStore)Get("store")!).Query(new(Source:2),0,false).Totals.Total==400,"Automatic recording pause preserves already observed wallet decreases");
        // Keep a purchase ahead of the flush barrier blocked until the UI context is installed.
        var ledger=(LedgerStore)Get("store")!;
        var dbGate=typeof(LedgerStore).GetField("gate",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(ledger)!;
        var uiContext=new QueuedContext(); var previousContext=SynchronizationContext.Current;
        Task barrier;
        Monitor.Enter(dbGate);
        try
        {
            Invoke("QueuePurchase",new Purchase("context",DateTimeOffset.UtcNow.ToUnixTimeSeconds(),new("review","Synthetic","Alpha","Alpha"),42,"Sample",false,1,100,0,"context-listing","","",0));
            SynchronizationContext.SetSynchronizationContext(uiContext);
            barrier=(Task)Invoke("FlushWrites")!;
        }
        finally { SynchronizationContext.SetSynchronizationContext(previousContext); Monitor.Exit(dbGate); }
        // Detect a posted continuation directly. A slow durable write can take over 500 ms.
        bool independent=Task.WaitAny([barrier,uiContext.Posted.Task],TimeSpan.FromSeconds(30))==0;
        uiContext.Drain();
        Verify(barrier.Wait(5000) && independent,"Logout flush completes without a UI-context continuation");
        var export=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Set("queryTask",Task.FromException<QueryResult>(new IOException("Injected failed query")));
        Set("exportTask",export.Task);
        using var entered=new ManualResetEventSlim();
        using var registration=((CancellationTokenSource)Get("shutdown")!).Token.Register(entered.Set);
        var dispose=Task.Run(plugin.Dispose);
        bool started=entered.Wait(5000);
        bool returnedEarly=dispose.Wait(500);
        export.SetResult("synthetic-export.csv");
        dispose.GetAwaiter().GetResult();
        Verify(started && !returnedEarly,"Dispose waits for CSV completion even when query task failed");
        Verify(Dummy.Subscriptions==0 && Dummy.Commands.Count==0,"Review disposal removes events and commands");
        if(failures>0) throw new Exception($"{failures} lifecycle review regressions");
        Console.WriteLine("PASS: 5 lifecycle review checks.");
    }

    sealed class QueuedContext:SynchronizationContext
    {
        readonly System.Collections.Concurrent.ConcurrentQueue<(SendOrPostCallback Callback,object? State)> queue=new();
        public readonly TaskCompletionSource Posted=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override void Post(SendOrPostCallback callback,object? state)
        {
            queue.Enqueue((callback,state));
            Posted.TrySetResult();
        }
        public void Drain() { while(queue.TryDequeue(out var item)) item.Callback(item.State); }
    }
}
public unsafe class Dummy:DispatchProxy
{
    public static Configuration Config=new(){Language="ja"};
    public static string Directory="";
    public static int Saves,Subscriptions,InstalledReads;
    public static readonly Dictionary<string,CommandInfo> Commands=new();
    public static readonly List<ImFontPtr> Fonts=new();
    public static readonly List<GCHandle> Pins=new();
    public ImFontPtr Font;
    public static IDisposable FontsHandle() { ImGui.PushFont(Fonts[^4]); return new PopFont(); }
    protected override object? Invoke(MethodInfo? method,object?[]? args)
    {
        if(method==null) return null;
        if(method.Name.StartsWith("add_")) { Subscriptions++; return null; }
        if(method.Name.StartsWith("remove_")) { Subscriptions--; return null; }
        switch(method.Name)
        {
            case "get_InstalledPlugins": InstalledReads++; throw new Exception("Unexpected dependency enumeration");
            case "GetPluginConfig": return Config;
            case "GetPluginConfigDirectory": return Directory;
            case "get_UiLanguage": return "en";
            case "SavePluginConfig": Saves++; return null;
            case "AddHandler": return Commands.TryAdd((string)args![0]!, (CommandInfo)args[1]!);
            case "RemoveHandler": return Commands.Remove((string)args![0]!);
            case "get_UiBuilder": case "get_FontAtlas": return DispatchProxy.Create(method.ReturnType,typeof(Dummy));
            case "get_BuildStep": return FontAtlasBuildStep.PreBuild;
            case "NewDelegateFontHandle":
                var toolkit=DispatchProxy.Create<IFontAtlasBuildToolkitPreBuild,Dummy>();
                ((FontAtlasBuildStepDelegate)args![0]!)(toolkit);
                var handle=DispatchProxy.Create<IFontHandle,Dummy>(); ((Dummy)(object)handle).Font=Fonts.Last(); return handle;
            case "AddDalamudAssetFont":
                var safe=(SafeFontConfig)args![1]!; var pin=GCHandle.Alloc(safe.GlyphRanges,GCHandleType.Pinned); Pins.Add(pin);
                var native=ImGui.ImFontConfig(); native.FontDataOwnedByAtlas=true; native.OversampleH=2; native.OversampleV=1; native.RasterizerMultiply=1; native.GlyphMaxAdvanceX=float.MaxValue; native.FontNo=safe.FontNo;
                string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"XIVLauncher/dalamudAssets/dev/UIRes/NotoSansCJK-Regular.ttc");
                var font=ImGui.GetIO().Fonts.AddFontFromFileTTF(path,safe.SizePx,native,(ushort*)pin.AddrOfPinnedObject()); native.Destroy(); Fonts.Add(font); return font;
            case "Push": ImGui.PushFont(Font); return new PopFont();
        }
        return method.ReturnType==typeof(void)?null:method.ReturnType.IsValueType?Activator.CreateInstance(method.ReturnType):null;
    }
    private sealed class PopFont:IDisposable { public void Dispose()=>ImGui.PopFont(); }
}
