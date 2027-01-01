using DrawPre;

internal static class UiChecks
{
    public static void Run()
    {
        var checks=0;
        void Check(bool ok,string why) {checks++;if(!ok)throw new Exception(why);}
        bool Reject(Action action) {try{action();return false;}catch(InvalidDataException){return true;}}
        var root=Path.Combine(Path.GetTempPath(),"DrawPre-ui-checks",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root,"saved"));File.WriteAllText(Path.Combine(root,"saved","session.json"),"{}");
        var config=new Configuration();var ingress=new CaptureIngress();var recorder=new Recorder(new EmptyObjects(),()=>1,new TestCatalog(),ingress,config);
        string? started=null,marked=null;var stops=0;var saves=0;var clears=0;var folders=0;var draftFolders=0;DraftOptions? generated=null;string? input=null;
        var ui=new WebUiController(recorder,()=>new(){["StartCasting"]="已启用"},()=>0,config,()=>"就绪",()=>null,
            label=>started=label,()=>stops++,note=>marked=note,()=>folders++,()=>saves++,
            (draft,source)=>{generated=draft;input=source;},()=>"待生成",()=>draftFolders++,()=>root,()=>{
                if(recorder.IsRecording)recorder.Stop("合成清空前保留",new(DateTimeOffset.UnixEpoch,0,0,true,false,1,0,1,1,"合成清空"),0,[]);
                recorder.ClearCurrent();clears++;
            });
        var state=WebUiController.Serialize(ui.Invoke("snapshot",new()));
        Check(state.GetProperty("counts").GetProperty("events").GetInt32()==0,"Empty recorder snapshot must serialize without exposing live objects.");
        Check(state.TryGetProperty("settings",out var setting)&&!setting.GetProperty("recordPositions").Equals(default),"UI settings must use the camelCase wire contract.");
        ui.Invoke("start",new(){Text="合成UI记录"});ui.Invoke("mark",new(){Text="分波"});ui.Invoke("stop",new());
        Check(started=="合成UI记录"&&marked=="分波"&&stops==1,"Start/mark/stop must reach the existing recorder actions.");
        ui.Invoke("folder",new());ui.Invoke("draftFolder",new());Check(folders==1&&draftFolders==1,"Both folder actions must remain reachable.");
        ui.Invoke("settings",new(){Settings=new(true,false,true,500,"C:/DrawPre-synthetic-output")});
        Check(config.AutoStartReplay&&!config.RecordPositions&&config.RecordStatuses&&config.PositionIntervalMs==500&&saves==1,"Settings changes must persist through the plugin callback.");
        Check(Reject(()=>ui.Invoke("settings",new(){Settings=new(false,true,false,1,"")}))&&saves==1&&config.AutoStartReplay,
            "Invalid sampling intervals must fail before mutating settings.");
        var options=new DraftOptions {SkillFilter="900001",SequentialRanges=false,RaidwideRadiusThreshold=35,IncludeMechanicStubs=false};
        ui.Invoke("draft",new(){Source="C:/DrawPre-synthetic-recording",Draft=options});
        Check(generated is {SkillFilter:"900001",SequentialRanges:false,RaidwideRadiusThreshold:35,IncludeMechanicStubs:false}&&input=="C:/DrawPre-synthetic-recording", "The draft UI must preserve all generation options.");
        Check(Reject(()=>ui.Invoke("draft",new(){Draft=options with {RaidwideRadiusThreshold=float.NaN}})),"Invalid geometry limits must not reach draft generation.");
        Check(Reject(()=>ui.Invoke("navigate",new(){Text="https://example.invalid"})),"The bridge must reject unregistered arbitrary commands.");
        Check(Reject(()=>ui.Invoke("detail",new(){Sequence=999})),"Expired detail requests must report a clear error.");
        Check(Reject(()=>ui.Invoke("start",new(){Text=new string('x',161)})),"Input limits must be enforced in C# too.");
        var recordings=WebUiController.Serialize(ui.Invoke("recordings",new()));
        Check(recordings.GetArrayLength()==1&&recordings[0].GetProperty("saved").GetBoolean(),"Saved recordings must be selectable without exporting their contents.");
        var interfaces=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="interfaces"}));
        Check(interfaces.GetProperty("data")[0].GetProperty("name").GetString()=="StartCasting","Interface status must be available in the new UI.");
        var stamp=new ClockStamp(DateTimeOffset.UnixEpoch,0,0,true,false,1,0,1,1,"合成UI记录");
        recorder.Start(Path.Combine(root,"fixture"),"合成UI记录",stamp,0);
        var firstSessionRevision=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="events"})).GetProperty("dataRevision").GetString()!;
        var longNote=new string('测',800);
        for(var i=0;i<610;i++)recorder.Mark(stamp,longNote);
        var initialTimeline=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="events"}));
        var timeline=initialTimeline.GetProperty("data");
        Check(timeline.GetArrayLength()==600 && timeline[0].GetProperty("sequence").GetInt64()==recorder.EventCount,
            "The timeline must retain the most recent 600 rows in newest-first order.");
        Check(timeline[0].GetProperty("note").GetString()!.Length==257 && !timeline[0].TryGetProperty("parameters",out _),
            "Periodic timeline snapshots must use compact summaries.");
        var full=WebUiController.Serialize(ui.Invoke("detail",new(){Sequence=recorder.EventCount}));
        Check(full.GetProperty("note").GetString()==longNote,"On-demand details must retain the complete original event.");
        var revision=initialTimeline.GetProperty("dataRevision").GetString()!;
        var unchanged=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="events",DataRevision=revision}));
        Check(unchanged.GetProperty("dataUnchanged").GetBoolean()&&unchanged.GetProperty("data").ValueKind==System.Text.Json.JsonValueKind.Null,
            "Unchanged evidence must not be copied or serialized again for conditional UI polls.");
        recorder.Mark(stamp,"新线索");
        var changed=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="events",DataRevision=revision}));
        Check(!changed.GetProperty("dataUnchanged").GetBoolean()&&changed.GetProperty("data")[0].GetProperty("note").GetString()=="新线索",
            "Conditional polling must deliver the newest evidence when the recording changes.");
        recorder.Stop("合成UI检查完成",stamp,0,[]);
        recorder.Start(Path.Combine(root,"fixture"),"新合成记录",stamp,0);
        var nextSession=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="events",DataRevision=firstSessionRevision}));
        Check(!nextSession.GetProperty("dataUnchanged").GetBoolean()&&nextSession.GetProperty("data").GetArrayLength()>0,
            "A session change must invalidate the UI revision even when event counts reset.");
        ingress.Add(new(){SessionId=ingress.SessionId,Stamp=stamp,Type="StartCasting",Source=0x40000001,ActionType=1,ActionId=900001,CastSeconds=3});
        recorder.Drain();
        var skillState=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills"}));
        var skill=skillState.GetProperty("data")[0];
        Check(skill.GetProperty("casts").GetInt32()==1&&!skill.TryGetProperty("sourceIds",out _)&&!skill.GetProperty("action").TryGetProperty("omenPath",out _),
            "Periodic skill rows must omit growing source ID sets and raw-only metadata.");
        var skillRevision=skillState.GetProperty("dataRevision").GetString()!;
        recorder.Mark(stamp,"无关事件");
        var unchangedSkills=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",DataRevision=skillRevision}));
        Check(unchangedSkills.GetProperty("dataUnchanged").GetBoolean(),"Entity/marker updates must not invalidate unchanged skill rows.");
        var skillDetail=WebUiController.Serialize(ui.Invoke("skillDetail",new(){ActionType=1,ActionId=900001}));
        Check(skillDetail.GetProperty("sourceIds").GetArrayLength()==1&&skillDetail.GetProperty("action").TryGetProperty("omenPath",out _),
            "Opening a skill detail must retain all original metadata and source references.");
        ingress.Add(new(){SessionId=ingress.SessionId,Stamp=stamp,Type="ActionEffect",Source=0x40000001,ActionType=1,ActionId=900001,Targets=[]});
        recorder.Drain();
        var changedSkills=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",DataRevision=skillRevision}));
        Check(!changedSkills.GetProperty("dataUnchanged").GetBoolean()&&changedSkills.GetProperty("data")[0].GetProperty("effectPackets").GetInt32()==1,
            "Skill effects must invalidate the skill revision and update table counts.");
        Check(Reject(()=>ui.Invoke("skillDetail",new(){ActionType=1,ActionId=999999})),"Stale skill detail requests must fail clearly.");
        ingress.Add(new(){SessionId=ingress.SessionId,Stamp=stamp,Type="StartCasting",Source=0x40000001,ActionType=1,ActionId=900002,CastSeconds=3});
        recorder.Drain();
        var baseline=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",AcceptDelta=true}));
        Check(!baseline.GetProperty("dataDelta").GetBoolean()&&baseline.GetProperty("data").GetArrayLength()==2,
            "The first delta-capable snapshot must contain the complete table.");
        var baseRevision=baseline.GetProperty("dataRevision").GetString()!;
        ingress.Add(new(){SessionId=ingress.SessionId,Stamp=stamp,Type="ActionEffect",Source=0x40000001,ActionType=1,ActionId=900001,Targets=[]});
        recorder.Drain();
        var delta=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",AcceptDelta=true,DataRevision=baseRevision}));
        Check(delta.GetProperty("dataDelta").GetBoolean()&&delta.GetProperty("deltaBaseRevision").GetString()==baseRevision&&
            delta.GetProperty("data").GetArrayLength()==1&&delta.GetProperty("data")[0].GetProperty("action").GetProperty("id").GetUInt32()==900001,
            "A single changed skill must transfer only that skill with an explicit base revision.");
        var recovered=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",AcceptDelta=true,DataRevision=baseRevision}));
        Check(!recovered.GetProperty("dataDelta").GetBoolean()&&recovered.GetProperty("data").GetArrayLength()==2,
            "A client missing the last response must recover through a full snapshot.");
        ingress.Add(new(){SessionId=ingress.SessionId,Stamp=stamp,Type="StartCasting",Source=0x40000001,ActionType=1,ActionId=900003,CastSeconds=3});
        recorder.Drain();
        var inserted=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",AcceptDelta=true,DataRevision=recovered.GetProperty("dataRevision").GetString()!}));
        Check(inserted.GetProperty("dataDelta").GetBoolean()&&inserted.GetProperty("data").GetArrayLength()==1&&
            inserted.GetProperty("data")[0].GetProperty("action").GetProperty("id").GetUInt32()==900003,
            "Newly encountered skills must be included in deltas.");
        ingress.Add(new(){SessionId=ingress.SessionId,Stamp=stamp,Type="ActionEffect",Source=0x40000001,ActionType=1,ActionId=900003,Targets=[]});
        recorder.Drain();
        var legacy=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",DataRevision=inserted.GetProperty("dataRevision").GetString()!}));
        Check(!legacy.GetProperty("dataDelta").GetBoolean()&&legacy.GetProperty("data").GetArrayLength()==3,
            "Clients that do not opt into deltas must always receive full changed tables.");
        recorder.Stop("切换增量场次",stamp,0,[]);
        recorder.Start(Path.Combine(root,"fixture"),"增量新场次",stamp,0);
        var newSession=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",AcceptDelta=true,DataRevision=legacy.GetProperty("dataRevision").GetString()!}));
        Check(!newSession.GetProperty("dataDelta").GetBoolean()&&newSession.GetProperty("data").GetArrayLength()==0,
            "A session switch must clear the previous table rather than sending a delta.");
        ingress.Add(new(){SessionId=ingress.SessionId,Stamp=stamp,Type="StartCasting",Source=0x40000001,ActionType=1,ActionId=900001,CastSeconds=3});
        recorder.Drain();
        var beforeClear=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",AcceptDelta=true}));
        var oldGeneration=ingress.SessionId;var oldDirectory=recorder.LastDirectory;
        var refused=false;try{recorder.ClearCurrent();}catch(InvalidOperationException){refused=true;}
        Check(refused&&recorder.IsRecording&&recorder.Skills.Count==1,"A recording must not be detached from its writer by clearing it directly.");
        ui.Invoke("clear",new());
        Check(clears==1&&!recorder.IsRecording&&ingress.SessionId==0&&recorder.EventCount==0&&recorder.LastDirectory.Length==0,
            "Clear must stop admission, stop the current session, and reset current counters and directory.");
        var empty=recorder.CreateDraftSnapshot();
        Check(recorder.Skills.Count==0&&!recorder.Recent.Any()&&recorder.EntityCount==0&&recorder.HelperSnapshot(true).Length==0&&
            empty.Skills.Length==0&&empty.EObjs.Length==0&&empty.Statuses.Length==0&&empty.Environments.Length==0,
            "Clearing must remove both display rows and the complete draft evidence caches.");
        var cleared=WebUiController.Serialize(ui.Invoke("snapshot",new(){Page="skills",AcceptDelta=true,DataRevision=beforeClear.GetProperty("dataRevision").GetString()!}));
        Check(!cleared.GetProperty("canClear").GetBoolean()&&!cleared.GetProperty("dataDelta").GetBoolean()&&cleared.GetProperty("data").GetArrayLength()==0,
            "Clear must invalidate incremental rows and disable the empty-session clear button.");
        foreach(var save in recorder.Saves)save.Task.GetAwaiter().GetResult();
        Check(File.Exists(Path.Combine(oldDirectory,"session.json"))&&File.ReadAllText(Path.Combine(oldDirectory,"events.jsonl")).Contains("900001"),
            "Clearing must preserve the previously recorded events and finalize their original files.");
        recorder.Start(Path.Combine(root,"fixture"),"清空后新场次",stamp,0);
        ingress.Add(new(){SessionId=oldGeneration,Stamp=stamp,Type="StartCasting",Source=0x40000001,ActionType=1,ActionId=900002,CastSeconds=3});
        recorder.Drain();
        Check(ingress.SessionId>oldGeneration&&recorder.Skills.Count==0,"Late callbacks from the cleared generation must not enter a restarted recording.");
        ui.Invoke("clear",new());ui.Invoke("clear",new());
        Check(!recorder.IsRecording&&recorder.EventCount==0&&recorder.CreateDraftSnapshot().Skills.Length==0,
            "Repeated clearing must remain harmless after the recording is already empty.");
        foreach(var save in recorder.Saves)save.Task.GetAwaiter().GetResult();
        Console.WriteLine($"{checks} WebUI controller checks passed with synthetic data; no game or recording loaded.");
    }
}
