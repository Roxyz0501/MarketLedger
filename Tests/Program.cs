using MarketLedger;
using System.Diagnostics;
using System.Text;

if(args.Length>0 && args[0]=="--perf") { QueryBench.Run(Path.GetFullPath(args[1])); return; }

if(args.Length>0 && args[0]=="--persistence") { PersistenceTests.Run(Path.GetFullPath(args[1])); return; }
if(args.Length>0 && args[0]=="--review") { ReviewTests.Run(Path.GetFullPath(args[1])); return; }

if(args.Length>0 && args[0]=="--probe")
{
    using var probe=new Sqlite(":memory:");
    foreach(string sql in new[]{"SELECT sqlite_version()","SELECT strftime('%Y-%m-%d',1792264569,'unixepoch')","SELECT strftime('%Y-%m-%d',1792264569,'unixepoch','localtime')","SELECT datetime(1792264569,'unixepoch')","SELECT datetime('now')"})
    {using var s=probe.Prepare(sql); s.Step(); Console.WriteLine(sql+" => "+s.Text(0));}
    return;
}

int checks=0;
void Check(bool condition,string message) { checks++; if(!condition) throw new Exception(message); }
var folder=Path.GetFullPath(args.Length>0?args[0]:"test-results/"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
var now=DateTimeOffset.UtcNow;
var a=new Character("18446744073709551614","Alice Test","Alpha","Beta");
var b=new Character("2","Bob Test","Beta","Beta");
var tracker=new PurchaseTracker();
PurchaseRequest Request(ulong id=100,uint item=42,uint quantity=3,uint price=100,uint tax=15,bool hq=false,Character? who=null)
    =>new(id,555,item,hq,quantity,price,tax,1,who??a,"試験用アイテム",now);
tracker.Request(Request());
Check(tracker.Confirm(42,3,a,now) is {Tax:15,Subtotal:300,Total:315,RetainerName:""},"Record confirmed purchase with unknown seller");
Check(tracker.Confirm(42,3,a,now)==null,"Ignore duplicate confirmation");
tracker.Offer([new(101,555,42,true,3,100,"Seller Name",now)],now);
tracker.Request(Request(101,hq:true));
Check(tracker.Confirm(1_000_042,3,a,now) is {Hq:true,RetainerName:"Seller Name"},"HQ ID normalization and matching seller");
tracker.Request(Request(102));
Check(tracker.Confirm(42,3,b,now)==null,"Character switch does not misattribute");
tracker.Request(Request(103));
Check(tracker.Confirm(42,3,a with {World="Gamma"},now)==null,"World switch does not misattribute");
tracker.Request(Request(104));
Check(tracker.Confirm(42,3,a,now.AddSeconds(31))==null,"Expired request ignored");
tracker.Request(Request(105)); tracker.Request(Request(106));
Check(tracker.Confirm(42,3,a,now)==null,"Ambiguous matching requests not guessed");
tracker.Request(Request(107));
Check(tracker.Confirm(0,0,a,now)==null,"Failure response is not a purchase");
Check(tracker.Confirm(42,3,a,now)==null,"Failure clears pending");
tracker.Request(Request(108)); tracker.Clear();
Check(tracker.Confirm(42,3,a,now)==null,"Logout clears request");
tracker.Request(Request(109)); tracker.Request(Request(109));
Check(tracker.Confirm(42,3,a,now)!=null,"Repeated request is coalesced");
tracker.Offer([new(110,999,42,false,3,100,"Wrong Seller",now)],now);
tracker.Request(Request(110));
Check(tracker.Confirm(42,3,a,now)!.RetainerName=="","Retainer mismatch cannot supply name");
tracker.Offer([new(111,555,42,false,3,100,"Old Seller",now.AddMinutes(-11))],now);
tracker.Request(Request(111));
Check(tracker.Confirm(42,3,a,now)!.RetainerName=="","Expired seller cannot supply name");
for(uint i=0;i<1200;i++) tracker.Offer([new(i+5000,555,42,false,3,100,"Seller",now)],now);
Check(tracker.ListingCount<=1000,"Listing cache bounded");

string dbfile=Path.Combine(folder,"ledger.db");
NpcRequest N(string id="npc1",uint quantity=2,uint price=150)=>new(id,now,a,42,"Potion",false,quantity,price,"Potion vendor");
var spending=new SpendingTracker();
spending.Request(N());
Check(spending.Drain(now).Count==0,"NPC click alone is not a purchase");
spending.Observe(a,now.AddSeconds(1),300,[]);
Check(spending.Drain(now.AddSeconds(1)).Count==0,"Gil decrease alone is not an NPC receipt");
spending.Observe(a,now.AddSeconds(2),0,[new(42,false,2)]);
var npc=spending.Drain(now.AddSeconds(2)).Single();
Check(npc.Source==ExpenseSource.NpcShop && npc.Total==300 && npc.Tax==0 && npc.RetainerName=="Potion vendor","NPC request + gil + item receipt");
Check(spending.Drain(now.AddMinutes(1)).Count==0,"NPC debit not duplicated as unclassified");
spending.Request(N("itemsfirst"));
spending.Observe(a,now.AddSeconds(1),0,[new(42,false,2)]);
spending.Observe(a,now.AddSeconds(2),300,[]);
Check(spending.Drain(now.AddSeconds(2)).Single().Source==ExpenseSource.NpcShop,"Item receipt may precede gil");
spending.Request(N("failed"));
Check(spending.Drain(now.AddSeconds(31)).Count==0,"Failed NPC request expires without record");
spending.Clear(); spending.Request(N("failed-old",1,100)); spending.Request(N("success-new",1,200));
spending.Observe(a,now.AddSeconds(1),200,[new(42,false,1)]);
Check(spending.Drain(now.AddSeconds(1)).Count==0,"Ambiguous failed/successful NPC requests do not guess price");
Check(spending.Drain(now.AddSeconds(32)).Single().Source==ExpenseSource.Unclassified,"Ambiguous debit retained as unclassified");
spending.Clear(); spending.Request(N("combined1")); spending.Request(N("combined2"));
spending.Observe(a,now.AddSeconds(1),600,[new(42,false,4)]);
Check(spending.Drain(now.AddSeconds(1)).Count==2,"Coalesced two NPC purchases");
var known=new Purchase("known",now.ToUnixTimeSeconds(),a,42,"Market potion",false,2,150,15,"999","777","Retainer",1);
spending.Clear(); spending.Known(known,now); spending.Observe(a,now.AddSeconds(1),315,[]);
Check(spending.Drain(now.AddSeconds(32)).Count==0,"Market confirmation before inventory does not double count");
spending.Clear(); spending.Observe(a,now,315,[]); spending.Known(known,now.AddSeconds(1));
Check(spending.Drain(now.AddSeconds(32)).Count==0,"Market confirmation after inventory does not double count");
spending.Clear(); spending.Observe(a,now,400,[]); spending.Known(known,now.AddSeconds(1));
var extra=spending.Drain(now.AddSeconds(32)).Single();
Check(extra.Source==ExpenseSource.Unclassified && extra.Total==85 && !extra.TaxKnown,"Residual fee retained with unknown tax");
spending.Clear(); spending.Request(N("npc-overlap")); spending.MarketRequested(known.ListingId,a,now);
spending.Observe(a,now.AddSeconds(1),315,[new(42,false,2)]);
Check(spending.Drain(now.AddSeconds(1)).Count==0,"Outstanding market request prevents mislabelled NPC receipt");
spending.Known(known,now.AddSeconds(2));
Check(spending.Drain(now.AddSeconds(32)).Count==0,"Delayed market confirmation cannot become duplicate NPC purchase");
spending.Clear(); spending.Request(N("npc-flush")); spending.MarketRequested(known.ListingId,a,now);
spending.Observe(a,now.AddSeconds(1),315,[new(42,false,2)]);
Check(spending.Drain(now.AddSeconds(2),true).Single().Source==ExpenseSource.Unclassified,"Logout does not guess NPC while market confirmation is pending");
spending.Clear(); spending.Known(known,now); spending.Observe(b,now,315,[]);
Check(spending.Drain(now.AddSeconds(32)).Single().Character.Id==b.Id,"Credits never cross characters");
spending.Clear(); spending.Observe(a,now,100,[],100);
Check(spending.Drain(now).Single().Source==ExpenseSource.Transfer,"Exact observed deposit separate from spending");
spending.Clear(); spending.Observe(a,now,100,[],75);
Check(spending.Drain(now.AddSeconds(31)).Single().Source==ExpenseSource.Unclassified,"Mismatched deposit not guessed");
spending.Clear(); spending.Request(N()); spending.Observe(a,now,300,[new(99,false,2)]);
Check(spending.Drain(now.AddSeconds(31)).Single().Source==ExpenseSource.Unclassified,"Wrong item does not confirm NPC purchase");
spending.Clear(); spending.Request(N()); spending.Observe(a,now,300,[new(42,true,2)]);
Check(spending.Drain(now.AddSeconds(31)).Single().Source==ExpenseSource.Unclassified,"Wrong quality does not confirm NPC purchase");
spending.Clear(); spending.Observe(a,now,42,[]);
Check(spending.Drain(now,true).Single().Total==42 && !spending.HasPending,"Unload flush preserves pending decrease");
spending.Clear(); spending.Request(N()); spending.Clear();
spending.Observe(b,now,300,[new(42,false,2)]);
Check(spending.Drain(now.AddSeconds(31)).Single().Source==ExpenseSource.Unclassified,"Character reset clears NPC request and gains");

string legacy=Path.Combine(folder,"legacy.db");
using(var oldDb=new Sqlite(legacy))
{
    oldDb.Execute("CREATE TABLE purchases (id TEXT PRIMARY KEY,time INTEGER NOT NULL,cid TEXT NOT NULL,character TEXT NOT NULL,home TEXT NOT NULL,world TEXT NOT NULL,item INTEGER NOT NULL,name TEXT NOT NULL,hq INTEGER NOT NULL,quantity INTEGER NOT NULL,unit INTEGER NOT NULL,tax INTEGER NOT NULL,listing TEXT NOT NULL,retainer TEXT NOT NULL,seller TEXT NOT NULL,city INTEGER NOT NULL,subtotal INTEGER NOT NULL,total INTEGER NOT NULL,UNIQUE(world,listing))");
    oldDb.Execute("INSERT INTO purchases VALUES ('legacy',1234567890,'1','Old Character','Alpha','Beta',42,'Legacy item',0,3,100,15,'123','456','Old seller',1,300,315)");
    oldDb.Execute("PRAGMA user_version=1");
}
using(var migrated=new LedgerStore(legacy))
{
    var p=migrated.Query(new(),0,false).Rows.Single();
    Check(p.Source==ExpenseSource.Market && p.Total==315 && p.TaxKnown && p.RetainerName=="Old seller","v1 migration preserves history and classifies market");
    Check(Directory.GetFiles(folder,"legacy.db.v1-backup-*").Length==1,"Legacy database backup before migration");
    Check(migrated.Insert(npc),"NPC row insertion");
    Check(migrated.Insert(extra),"Unknown outflow row insertion");
    spending.Clear(); spending.Observe(a,now,500,[],500); var transfer=spending.Drain(now).Single();
    Check(migrated.Insert(transfer),"Transfer row insertion");
    Check(migrated.Query(new(),0,false).Totals.Total==615,"Default total excludes unknown and transfer");
    Check(migrated.Query(new(Source:0),0,false).Totals.Total==315,"Market-only filter");
    Check(migrated.Query(new(Source:1),0,false).Totals.Total==300,"NPC-only filter");
    Check(migrated.Query(new(Source:2),0,false).Totals==new Totals(1,0,0,0,85),"Unknown tax not represented as zero known tax");
    Check(migrated.Query(new(Source:3),0,false).Totals.Total==500,"Transfer filter");
    var all=migrated.Query(new(Source:-2),0,false);
    Check(all.Totals.Total==1200 && all.Buckets.Sum(x=>x.Total)==1200,"All-record graph and totals include gross unknown amount");
    var mixedMonths=migrated.Query(new(Source:-2),0,true);
    Check(mixedMonths.Totals==all.Totals && mixedMonths.Buckets.Sum(x=>x.UnknownTaxTotal)==585 &&
        mixedMonths.Buckets.Sum(x=>x.Total)==1200,"Folded months preserve unknown tax and transfer totals");
    Check(migrated.Query(new(Source:-2,Quality:2),0,false).Totals.Count==2,"NQ filter excludes non-item outflows");
    string expenseCsv=Path.Combine(folder,"outflows.csv"); migrated.Export(new(Source:2),expenseCsv);
    string outflowText=File.ReadAllText(expenseCsv);
    Check(outflowText.Contains("source,tax_known,seller_name") && outflowText.Contains("\"Unclassified\",\"false\""),"CSV source and tax-known fields");
    Check(outflowText.Contains("\"\",\"\",\"85\""),"CSV unknown subtotal and tax are blank");
}
using(var again=new LedgerStore(legacy)) Check(Directory.GetFiles(folder,"legacy.db.v1-backup-*").Length==1,"Schema2 reopen does not redo migration/backup");
using(var store=new LedgerStore(dbfile))
{
    Purchase P(int i,Character? who=null)=>new(i.ToString(),now.AddDays(-(i%400)).ToUnixTimeSeconds(),who??a,42,"試験用アイテム",i%2==0,3,100,15,(10000+i).ToString(),"555",i==0?"=HYPERLINK(\"bad\")":"Seller, \"Name\"",1);
    Check(store.Insert(P(0)),"First insert");
    Check(!store.Insert(P(0)),"Idempotent insert");
    Check(!store.Insert(P(0) with {Id="duplicate"}),"Listing ID deduplicates");
    var sw=Stopwatch.StartNew();
    for(int i=1;i<1000;i++) store.Insert(P(i,i%2==0?a:b));
    sw.Stop();
    var q=store.Query(new(),0,false);
    Check(q.Totals==new Totals(1000,3000,300000,15000),"Exact integer aggregate");
    Check(q.Rows.Count==100,"Bounded page");
    Check(q.Buckets.Count==366,$"Bounded graph: {q.Buckets.Count}; first={q.Buckets.FirstOrDefault()}");
    Check(q.Characters.Count==2,"Character index");
    long reads=store.ReadStatements,writes=store.PurchaseWrites,rows=store.RowsReturned;
    for(int i=0;i<100;i++) Check(ReferenceEquals(q,store.Query(new(),0,false)),"Unchanged query reuses snapshot");
    Check(store.ReadStatements==reads && store.PurchaseWrites==writes && store.RowsReturned==rows,"Unchanged views have zero database reads/writes/returned rows");
    var second=store.Query(new(),1,false);
    Check(store.ReadStatements==reads+1,"Page movement performs only one bounded row query");
    Check(!q.Rows.Select(x=>x.Id).Intersect(second.Rows.Select(x=>x.Id)).Any(),"Stable paging has no duplicates");
    long switchReads=store.ReadStatements;
    var months=store.Query(new(),0,true);
    Check(months.Buckets.Sum(x=>x.Total)==q.Totals.Total && months.Buckets.Sum(x=>x.Tax)==15000,
        "Monthly grouping includes days older than the 366 displayed buckets");
    Check(store.ReadStatements==switchReads+1 && months.Rows.SequenceEqual(q.Rows),"Long-range grouping only fetches buckets");
    var shortFilter=new Filter(From:now.AddDays(-29).ToUnixTimeSeconds());
    var boundary=store.Query(new(From:now.AddDays(-365).ToUnixTimeSeconds()),0,false);
    Check(boundary.Buckets.Count==366 && boundary.Buckets.Sum(x=>x.Total)==boundary.Totals.Total &&
        boundary.Totals.Count==932,"Exactly 366 local days retain every group and transaction");
    var days=store.Query(shortFilter,0,false);
    switchReads=store.ReadStatements;
    var folded=store.Query(shortFilter,0,true);
    Check(store.ReadStatements==switchReads && folded.Rows.SequenceEqual(days.Rows),"Complete daily view changes granularity without SQL");
    Check(folded.Buckets.SequenceEqual(days.Rows.GroupBy(x=>DateTimeOffset.FromUnixTimeSeconds(x.Time).ToLocalTime().ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture))
        .OrderBy(g=>g.Key).Select(g=>new Bucket(g.Key,g.Sum(x=>x.Subtotal),g.Sum(x=>(long)x.Tax)))),"Monthly dates and amounts match individual purchases");
    var oldest=store.Query(shortFilter with {Sort=3},0,true);
    Check(store.ReadStatements==switchReads+1 && oldest.Rows[0].Time<folded.Rows[0].Time &&
        oldest.Totals==folded.Totals && oldest.Buckets.SequenceEqual(folded.Buckets),"Sort changes order with one query and preserves aggregates");
    var empty=store.Query(new(Search:"missing"),0,false);
    Check(empty.Totals==new Totals(0,0,0,0) && empty.Buckets.Count==0 && empty.Rows.Count==0,"Empty group produces zero totals");
    Check(store.Query(new(CharacterId:a.Id),0,false).Totals.Count==500,"Character filter");
    Check(store.Query(new(Quality:1),0,false).Totals.Count==500,"HQ filter");
    Check(store.Query(new(Quality:2),0,false).Totals.Count==500,"NQ filter");
    Check(store.Query(new(Search:"42"),0,false).Totals.Count==1000,"Exact item ID search");
    Check(store.Query(new(Search:"555"),0,false).Totals.Count==1000,"Exact retainer ID search");
    Check(store.Query(new(Search:"試験"),0,false).Totals.Count==1000,"Japanese item substring");
    Check(store.Query(new(Search:"Seller"),0,false).Totals.Count==999,"Retainer substring");
    Check(store.Query(new(Search:"%"),0,false).Totals.Count==0,"Wildcard search treated literally");
    Check(store.Query(new(Search:"' OR 1=1 --"),0,false).Totals.Count==0,"SQL injection treated literally");
    Check(store.Query(new(World:"beta"),0,false).Totals.Count==1000,"World filter");
    Check(store.Query(new(Min:316),0,false).Totals.Count==0,"Minimum total filter");
    Check(store.Query(new(Max:314),0,false).Totals.Count==0,"Maximum total filter");
    Check(store.Query(new(From:now.ToUnixTimeSeconds(),Until:now.AddSeconds(1).ToUnixTimeSeconds()),0,false).Totals.Count==3,"Inclusive start and exclusive end");
    Check(store.Query(new(From:now.AddSeconds(1).ToUnixTimeSeconds()),0,false).Totals.Count==0,"Date exclusion");
    Check(store.Query(new(),0,true).Buckets.Count<=15,"Monthly grouping");
    Check(store.Query(new(Sort:3),0,false).Rows.First().Time<=q.Rows.First().Time,"Oldest sort");
    store.Refresh();
    long before=store.ReadStatements;
    Parallel.For(0,20,_=>store.Query(new(Search:"Name"),0,true));
    long concurrentReads=store.ReadStatements-before;
    Check(concurrentReads==3,"Concurrent identical cold queries only read groups, characters and page once");
    var old=store.Query(new(),0,false);
    store.Insert(P(1001) with {Quantity=1,UnitPrice=2_000_000_000,Tax=0});
    var updated=store.Query(new(),0,false);
    Check(updated.Revision>old.Revision && updated.Totals.Total==315000+2_000_000_000L,"Writes invalidate caches and preserve 64-bit sums");
    Check(store.Query(new(Sort:1),0,false).Rows[0].UnitPrice==2_000_000_000,"Highest first sort");
    string csv=Path.Combine(folder,"export.csv");
    Check(store.Export(new(CharacterId:a.Id),csv)==501,"CSV includes all filtered pages");
    byte[] bytes=File.ReadAllBytes(csv);
    Check(bytes.Take(3).SequenceEqual(new byte[]{239,187,191}),"UTF8 BOM");
    string text=Encoding.UTF8.GetString(bytes);
    Check(text.Contains("\"'=HYPERLINK(\"\"bad\"\")\""),"CSV formulas neutralized");
    Check(text.Contains("\"Seller, \"\"Name\"\"\""),"CSV quotes/commas escaped");
    Check(text.Contains("subtotal,tax,total"),"CSV has tax-exclusive/tax/inclusive fields");
    Check(text.Contains(a.Id),"Unsigned character IDs preserved as text");
    var cancel=new CancellationToken(true);
    bool cancelled=false;
    try { store.Export(new(),Path.Combine(folder,"cancel.csv"),cancel); } catch(OperationCanceledException) { cancelled=true; }
    Check(cancelled && !File.Exists(Path.Combine(folder,"cancel.csv.partial")),"Cancelled export cleaned up");
    Console.WriteLine($"999 additional durable purchases: {sw.ElapsedMilliseconds}ms. Cold read: {reads} SELECTs; unchanged reads: 0; page: 1 SELECT / <=100 rows; concurrent same-filter: {concurrentReads} SELECTs total. No business writes during browsing. Network bytes: 0 by design.");
}
using(var reopened=new LedgerStore(dbfile)) Check(reopened.Query(new(),0,false).Totals.Count==1001,"Restart persistence");
Check(LedgerStore.CsvCell("\t=1").StartsWith("\"'"),"CSV leading tab protected");
Check(LedgerStore.CsvCell("  +1").StartsWith("\"'"),"CSV leading spaces protected");
Check(LedgerStore.CsvCell("line1\nline2")=="\"line1\nline2\"","CSV newlines quoted");
Loc.Validate();
foreach(var code in Loc.Codes)
    foreach(var pair in Loc.Text) Check(Loc.Get(code,pair.Key)==pair.Value[Array.IndexOf(Loc.Codes,code)],"Translation "+code+" "+pair.Key);
Check(Loc.Resolve("ko","ja","en")=="ko","Saved selection wins");
Check(Loc.Resolve(null,"ja","en")=="ja","Game language wins");
Check(Loc.Resolve(null,null,"de-DE")=="de","Dalamud fallback");
Check(Loc.Resolve("Auto","zh","bad")=="en","Ambiguous Chinese and Auto fall back");
Check(Loc.Normalize("ZH_tw")=="zh-Hant","Traditional normalization");
Check(Loc.Normalize("zh-SG")=="zh-Hans","Simplified normalization");
Check(Loc.Normalize("en-GB")=="en","Region normalization");
Check(Loc.Get("bad","History")==Loc.Get("en","History"),"English fallback");
string future=Path.Combine(folder,"future.db");
using(var db=new Sqlite(future)) db.Execute("PRAGMA user_version=99");
bool rejected=false; try { using var bad=new LedgerStore(future); } catch(InvalidDataException) { rejected=true; }
Check(rejected,"Future schema rejected without migration");
Console.WriteLine($"PASS: {checks} checks. Artifacts: {folder}");
