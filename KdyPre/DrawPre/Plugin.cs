using System.Diagnostics;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace DrawPre;

public sealed class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly Configuration config;
    private readonly CaptureIngress ingress = new();
    private readonly NativeCapture native;
    private readonly Recorder recorder;
    private readonly IPluginUi window;
    private readonly ActionCatalog catalog;
    private Task? cleanupTask;
    private readonly CancellationTokenSource cleanupCancel=new();
    private long nextCleanup;
    private ClockStamp? lastStamp;
    private bool replayLatch;
    private bool disposed;
    private int updateFailures;
    private long? replayMissingSince;
    private string status = "就绪；播放目标机制前开始记录";
    private readonly HashSet<Task> reportedSaves = [];
    private Task<DraftExportResult>? draftTask;
    private bool draftTaskReported;
    private string draftStatus = "可用当前记录或已保存的 events.jsonl 生成草稿";
    private string lastDraftDirectory = "";

    public Plugin(IDalamudPluginInterface pluginInterface, ICommandManager commandManager,
        IFramework framework, IPluginLog log, IDataManager data, IObjectTable objects,
        IClientState client, IGameInteropProvider interop)
    {
        pi = pluginInterface; commands = commandManager; this.framework = framework; this.log = log;
        config = pi.GetPluginConfig() as Configuration ?? new();
        config.PositionIntervalMs = Math.Clamp(config.PositionIntervalMs, 100, 5000);
        catalog = new ActionCatalog(data);
        recorder = new(objects, () => client.TerritoryType, catalog, ingress, config);
        native = new(interop, ingress, log);
        var fallback = new MainWindow(recorder, native, config, () => status, () => lastStamp, Start, Stop, Mark, OpenFolder, SaveConfig,
            GenerateDraft, () => draftStatus, OpenDraftFolder, ClearCurrent);
        var controller=new WebUiController(recorder,()=>native.Capabilities,()=>native.Failures,config,()=>status,()=>lastStamp,Start,Stop,Mark,OpenFolder,SaveConfig,
            GenerateDraft,()=>draftStatus,OpenDraftFolder,()=>ExportRoot,ClearCurrent);
        window=PluginUiFactory.Create(pi,controller,fallback,log);
        try
        {
            commands.AddHandler("/drawpre", new CommandInfo(OnCommand)
            { HelpMessage = "DrawPre：start [标题] 开始；stop 保存；clear 清空本场；mark [备注] 标记；draft [中文名/ID] 生成KDY草稿；folder 打开目录" });
            pi.UiBuilder.Draw += window.Draw;
            pi.UiBuilder.OpenMainUi += window.Open;
            pi.UiBuilder.OpenConfigUi += window.Open;
            framework.Update += Update;
        }
        catch { window.Dispose(); native.Dispose(); throw; }
    }

    private string ExportRoot => string.IsNullOrWhiteSpace(config.ExportDirectory)
        ? Path.Combine(pi.GetPluginConfigDirectory(), "Recordings") : Path.GetFullPath(config.ExportDirectory.Trim());

    private void Start(string label)
    {
        if (recorder.IsRecording) { status = "已经在记录"; return; }
        if (!native.CoreAvailable) { status = "读条/技能效果/ActorControl 接口未全部启用，查看“接口”页"; return; }
        try
        {
            var stamp = ReplayClock.Read(true);
            recorder.Start(ExportRoot, string.IsNullOrWhiteSpace(label) ? "ARR" : label.Trim(), stamp, native.Failures);
            updateFailures = 0;
            status = $"记录中：{recorder.LastDirectory}";
        }
        catch (Exception ex)
        {
            if (recorder.IsRecording) Finish("启动采样失败", ReplayClock.Read());
            status = "开始失败：" + ex.Message; log.Error(ex, "DrawPre start failed");
        }
    }

    private void Stop()
    {
        if (!recorder.IsRecording) return;
        Finish("手动停止", ReplayClock.Read());
        status = "已停止，正在保存";
    }

    private void ClearCurrent()
    {
        var stamp=lastStamp??ReplayClock.Read();
        if(recorder.IsRecording)Finish("清空当前记录前保留",stamp);
        recorder.ClearCurrent();
        replayLatch=stamp.InReplay;replayMissingSince=null;updateFailures=0;
        // A draft already running owns an independent snapshot and may finish on disk.
        // Its completion must not restore the cleared session's output into this UI.
        draftTaskReported=true;lastDraftDirectory="";
        draftStatus="当前记录已清空，可重新记录或选择历史文件生成草稿";
        status="当前记录已清空；已写入文件保留，可重新开始记录";
    }

    private void Mark(string note) => recorder.Mark(ReplayClock.Read(), string.IsNullOrWhiteSpace(note) ? "手动标记" : note);
    private void SaveConfig() => pi.SavePluginConfig(config);
    private void Finish(string reason, ClockStamp stamp) => recorder.Stop(reason, stamp, native.Failures, native.Capabilities);
    private void OpenFolder()
    {
        try
        {
            var path = recorder.LastDirectory.Length > 0 ? recorder.LastDirectory : ExportRoot;
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { status = "打开目录失败：" + ex.Message; }
    }

    private void GenerateDraft(DraftOptions options, string sourcePath)
    {
        if (draftTask is { IsCompleted: false }) { draftStatus = "正在生成，请稍候"; return; }
        try
        {
            var input = sourcePath.Trim().Trim('"');
            var snapshot = input.Length == 0 ? recorder.CreateDraftSnapshot() : null;
            var output = input.Length == 0 ? recorder.LastDirectory :
                Directory.Exists(input) ? Path.GetFullPath(input) : Path.GetDirectoryName(Path.GetFullPath(input))!;
            if (snapshot != null && snapshot.Skills.Length == 0 && snapshot.EObjs.Length == 0 && snapshot.Statuses.Length == 0
                && snapshot.Environments.Length == 0 && snapshot.MarkerIds.Length == 0 && snapshot.TetherIds.Length == 0)
                throw new InvalidOperationException("当前没有已记录的技能、EObj或机制信号。可填写已有记录目录后生成。");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("请先记录数据，或选择已有记录目录。");
            draftTaskReported = false;
            draftStatus = "正在生成 KDY 草稿";
            var lease=RecordingRetention.Protect(output);
            draftTask = Task.Run(() => {
                using(lease)
                {
                    var session=snapshot??KdyDraftImport.Load(input);
                    if(ExportNames.IsDefault(session.Label))session=session with {Label=catalog.DutyName(0,session.Territories.Length==1?session.Territories[0]:0)};
                    return KdyDraftGenerator.Export(session,options,output);
                }
            });
        }
        catch (Exception ex) { draftStatus = "无法生成：" + ex.Message; }
    }

    private void OpenDraftFolder()
    {
        if (lastDraftDirectory.Length == 0) { draftStatus = "尚未生成脚本"; return; }
        try { Process.Start(new ProcessStartInfo(lastDraftDirectory) { UseShellExecute = true }); }
        catch (Exception ex) { draftStatus = "打开生成目录失败：" + ex.Message; }
    }

    private void OnCommand(string _, string args)
    {
        var split = args.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        switch (split.FirstOrDefault()?.ToLowerInvariant())
        {
            case "start": Start(split.Length > 1 ? split[1] : "ARR"); break;
            case "stop": Stop(); break;
            case "clear": ClearCurrent(); break;
            case "mark": Mark(split.Length > 1 ? split[1] : "手动标记"); break;
            case "folder": OpenFolder(); break;
            case "draft": GenerateDraft(new() { SkillFilter = split.Length > 1 ? split[1] : "" }, ""); window.Open(); break;
            default: window.Open(); break;
        }
    }

    private void Update(IFramework _)
    {
        if (disposed) return;
        if(Environment.TickCount64>=nextCleanup&&cleanupTask is not {IsCompleted:false})
        {
            nextCleanup=Environment.TickCount64+3600000;
            try
            {
                var root=ExportRoot;
                cleanupTask=Task.Run(()=>{try{var count=RecordingRetention.Cleanup(root,DateTime.UtcNow,cleanupCancel.Token);if(count>0)log.Information($"DrawPre 已清理 {count} 个超过7天的记录目录");}catch(OperationCanceledException){}catch(Exception ex){log.Warning(ex,"DrawPre retention cleanup failed");}});
            }
            catch(Exception ex){log.Warning(ex,"DrawPre retention root unavailable");}
        }
        try
        {
            var stamp = ReplayClock.Read(true);
            lastStamp = stamp;
            if (config.AutoStartReplay && stamp.InReplay && !replayLatch && !recorder.IsRecording)
                Start(stamp.ReplayTitle.Length == 0 ? "ARR" : stamp.ReplayTitle);
            replayLatch = stamp.InReplay;
            recorder.Update(stamp);
            if (stamp.InReplay) replayMissingSince = null;
            else replayMissingSince ??= stamp.MonotonicMs;
            if (recorder.IsRecording && recorder.SawReplay && !stamp.InReplay &&
                stamp.MonotonicMs - replayMissingSince >= 2000)
            {
                Finish("回放结束", stamp);
                status = "回放结束，正在保存";
            }
            if (recorder.DiskError is { } error)
            {
                Finish("写入失败", stamp);
                status = "写入失败：" + error;
            }
            foreach (var save in recorder.Saves)
            {
                if (!save.Task.IsCompleted || !reportedSaves.Add(save.Task)) continue;
                if (save.Task.IsFaulted)
                {
                    status = "保存失败：" + save.Task.Exception?.GetBaseException().Message;
                    log.Error(save.Task.Exception!, "DrawPre save failed");
                }
                else if (!recorder.IsRecording&&save.Directory==recorder.LastDirectory) status = "已保存：" + save.Directory;
            }
            if (draftTask is { IsCompleted: true } && !draftTaskReported)
            {
                draftTaskReported = true;
                if (draftTask.IsFaulted)
                {
                    draftStatus = "生成失败：" + draftTask.Exception?.GetBaseException().Message;
                    log.Error(draftTask.Exception!, "DrawPre KDY draft generation failed");
                }
                else
                {
                    var result = draftTask.Result;
                    lastDraftDirectory = Path.GetDirectoryName(result.ScriptPath)!;
                    draftStatus = $"已生成 {result.SkillCount} 个技能入口，其中 {result.DrawingCount} 个有基础绘制候选：{result.ScriptPath}";
                }
            }
        }
        catch (Exception ex)
        {
            status = "采样异常，记录已停止：" + ex.Message;
            if (++updateFailures <= 3) log.Error(ex, "DrawPre framework observation failed");
            recorder.ReportFailure();
            if (recorder.IsRecording) Finish("框架采样异常", ReplayClock.Read());
        }
    }

    public void Dispose()
    {
        disposed = true;
        cleanupCancel.Cancel();
        framework.Update -= Update;
        pi.UiBuilder.Draw -= window.Draw;
        pi.UiBuilder.OpenMainUi -= window.Open;
        pi.UiBuilder.OpenConfigUi -= window.Open;
        commands.RemoveHandler("/drawpre");
        window.Dispose();
        // Disable callbacks before draining the final recording and saving it.
        native.Dispose();
        if (recorder.IsRecording) Finish("插件卸载", lastStamp ?? ReplayClock.Read());
        try { Task.WhenAll(recorder.Saves.Select(s => s.Task).Concat(draftTask == null ? [] : new Task[] { draftTask }).Concat(cleanupTask==null?[]:new[]{cleanupTask})).GetAwaiter().GetResult(); }
        catch (Exception ex) { log.Error(ex, "DrawPre final save failed"); }
        cleanupCancel.Dispose();
    }
}
