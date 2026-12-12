using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using MarketLedger;

internal static class QueryBench
{
    public static void Run(string directory)
    {
        Directory.CreateDirectory(directory);
        string file=Path.Combine(directory,"benchmark.db");
        if(File.Exists(file)) throw new IOException("Use a new test directory");
        using var store=new LedgerStore(file);
        var end=new DateTimeOffset(new DateTime(2026,12,12)).ToUnixTimeSeconds();
        using(var db=new Sqlite(file))
        {
            db.Execute("""
                WITH RECURSIVE n(i) AS (VALUES(0) UNION ALL SELECT i+1 FROM n WHERE i<59999)
                INSERT INTO purchases(id,time,cid,character,home,world,item,name,hq,quantity,unit,tax,listing,retainer,seller,city,subtotal,total,source,tax_known)
                SELECT i,? - 1 - i*864, i%7,'Character '||(i%7),'Alpha','Beta',42,'Potion',i%2,3,100,15,'listing'||i,'555','Seller',1,300,315,i%2,1 FROM n
                """,end);
            db.Execute("INSERT INTO characters SELECT DISTINCT cid,character,home FROM purchases");
        }
        var recent=new Filter(From:end-30*86400,Until:end);
        var all=new Filter();
        void Measure(string name,Action setup,Func<QueryResult> action)
        {
            long reads=0,rows=0,bytes=0;
            var times=new List<double>();
            QueryResult? result=null;
            for(int i=-2;i<9;i++)
            {
                setup();
                long r=store.ReadStatements,n=store.RowsReturned,b=GC.GetAllocatedBytesForCurrentThread();
                long start=Stopwatch.GetTimestamp();
                result=action();
                double ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if(i<0) continue;
                bytes+=GC.GetAllocatedBytesForCurrentThread()-b;
                times.Add(ms); reads+=store.ReadStatements-r; rows+=store.RowsReturned-n;
            }
            var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(result! with {Revision=0})))[..16];
            Console.WriteLine($"{name}: {times.Order().ElementAt(4):F4} ms, {bytes/9} B, reads={reads/9}, rows={rows/9}, digest={hash}");
        }
        void LoadRecent() { store.Refresh(); store.Query(recent,0,false); }
        Measure("30d",store.Refresh,()=>store.Query(recent,0,false));
        Measure("all",store.Refresh,()=>store.Query(all,0,false));
        Measure("unchanged",LoadRecent,()=>store.Query(recent,0,false));
        Measure("page",LoadRecent,()=>store.Query(recent,1,false));
        Measure("sort",LoadRecent,()=>store.Query(recent with {Sort=1},0,false));
        Measure("month",LoadRecent,()=>store.Query(recent,0,true));
        Measure("all-month",()=>{store.Refresh(); store.Query(all,0,false);},()=>store.Query(all,0,true));
        store.Refresh();
        long before=store.ReadStatements,rows=store.RowsReturned;
        Parallel.For(0,20,_=>store.Query(recent,0,false));
        Console.WriteLine($"Concurrent x20 reads={store.ReadStatements-before}, rows={store.RowsReturned-rows}, purchase writes={store.PurchaseWrites}");
        var item=new Purchase("late",end-10,new("1","Character 1","Alpha","Beta"),42,"Potion",false,1,100,5,"late","555","Seller",1);
        if(!store.Insert(item) || store.Insert(item)) throw new Exception("Duplicate handling");
        before=store.ReadStatements; rows=store.RowsReturned;
        var updated=store.Query(recent,0,false);
        if(updated.Totals.Total!=3000*315+105 || updated.Rows.All(p=>p.Id!="late")) throw new Exception("Stale view");
        Console.WriteLine($"After insert reads={store.ReadStatements-before}, rows={store.RowsReturned-rows}, purchase writes={store.PurchaseWrites}");
    }
}
