using System.Text.Json;
using DrawPre;

internal static class StorageChecks
{
    public static void Run()
    {
        var checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        var root=Path.Combine(Path.GetTempPath(),"DrawPre-storage-checks",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        var now=DateTime.UtcNow;
        string Make(string name,int days,bool owned=true)
        {
            var p=Path.Combine(root,name);Directory.CreateDirectory(p);File.WriteAllText(Path.Combine(p,"recording.json"),owned?"{\"producer\":\"DrawPre\"}":"{}");
            File.WriteAllText(Path.Combine(p,"events.jsonl"),"");File.WriteAllText(Path.Combine(p,"session.json"),"{\"pluginVersion\":\"test\",\"schemaVersion\":5}");
            Age(p,days);return p;
        }
        void Age(string p,int days)
        {
            foreach(var f in Directory.EnumerateFiles(p,"*",SearchOption.AllDirectories))File.SetLastWriteTimeUtc(f,now.AddDays(-days));
            foreach(var d in Directory.EnumerateDirectories(p,"*",SearchOption.AllDirectories).Reverse())Directory.SetLastWriteTimeUtc(d,now.AddDays(-days));
            Directory.SetLastWriteTimeUtc(p,now.AddDays(-days));
        }
        var old=Make("old",8);var fresh=Make("fresh",6);var unknown=Make("unknown",8,false);var protectedDir=Make("busy",8);
        using(var lease=RecordingRetention.Protect(Path.Combine(protectedDir,"KdyDrafts")))
        {
            Check(RecordingRetention.Cleanup(root,now)==1&&!Directory.Exists(old),"Only expired owned output may be removed.");
            Check(Directory.Exists(fresh)&&Directory.Exists(unknown)&&Directory.Exists(protectedDir),"Recent, unknown and leased nested output must survive cleanup.");
        }
        Check(RecordingRetention.Cleanup(root,now)==1&&!Directory.Exists(protectedDir),"Expired output becomes eligible only after its operation releases the lease.");
        var renewed=Make("regenerated",8);Directory.CreateDirectory(Path.Combine(renewed,"KdyDrafts"));File.WriteAllText(Path.Combine(renewed,"KdyDrafts","副本.cs"),"new");
        Check(RecordingRetention.Cleanup(root,now)==0&&Directory.Exists(renewed),"A freshly regenerated script must renew the record's seven-day lifetime.");
        var partial=Make("partial",8);File.Delete(Path.Combine(partial,"session.json"));Age(partial,8);
        Check(RecordingRetention.Cleanup(root,now)==1&&!Directory.Exists(partial),"Expired owned crash/partial output must also be cleaned after seven days.");
        var boundary=Make("boundary",7);Check(RecordingRetention.Cleanup(root,now)==0&&Directory.Exists(boundary),"Exactly seven days is retained; only older data expires.");
        var cfg=new Configuration();var recorder=new Recorder(new EmptyObjects(),()=>1,new TestCatalog(),new CaptureIngress(),cfg);
        var stamp=new ClockStamp(DateTimeOffset.UtcNow,0,null,false,false,1,0,0,0,"");
        recorder.Start(root,"ARR",stamp,0);var first=recorder.LastDirectory;recorder.Stop("test",stamp,0,[]);
        recorder.Start(root,"",stamp,0);var second=recorder.LastDirectory;recorder.Stop("test",stamp,0,[]);
        Check(first!=second&&Path.GetFileName(first).StartsWith("测试副本_"),"Default record names must use the duty name without GUID suffixes and remain distinct.");
        foreach(var save in recorder.Saves)save.Task.GetAwaiter().GetResult();
        var action=new ActionInfo{Id=900001,CastType=2,ActionType=1,Shape=Geometry.Interpret(2,5,0)};
        var session=new DraftSession("测试副本",[1],[new(){Action=action,Casts=1,Anchors=["Source"],CastSeconds=[3],Territories=[1]}],[],[],[],false,[]);
        var a=KdyDraftGenerator.Export(session,new(),root);var b=KdyDraftGenerator.Export(session,new(),root);
        Check(Path.GetFileName(a.ScriptPath)=="测试副本.cs"&&Path.GetFileName(b.ScriptPath)=="测试副本（2）.cs","Default script filenames must use duty names and never overwrite same-name scripts.");
        Check(File.ReadAllText(a.ScriptPath).Contains("name: "+JsonSerializer.Serialize("测试副本")),"The displayed script name must default to the duty name too.");
        Check(ExportNames.Safe("CON")=="_CON"&&!ExportNames.Safe("副本/测试:*").Contains('/'),"Windows reserved names and illegal filename characters must be sanitized.");
        Console.WriteLine($"{checks} synthetic retention/default-name checks passed; no user recordings were deleted.");
    }
}
