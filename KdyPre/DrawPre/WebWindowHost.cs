using System.Numerics;
using System.Text.Json;
using Dalamud.Interface.WebView;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace DrawPre;

internal sealed class WebWindowHost : IPluginUi
{
    private readonly IWebWindow window;
    private readonly IFramework framework;
    private readonly WebUiController controller;
    private bool disposed;
    private static readonly JsonSerializerOptions CommandJson=new(JsonFormat.Compact){PropertyNameCaseInsensitive=true};
    private static readonly string[] Commands=["snapshot","detail","skillDetail","start","stop","mark","folder","draftFolder","draft","settings","recordings"];

    public WebWindowHost(IDalamudPluginInterface pi,IWebViewProvider provider,IFramework framework,WebUiController controller)
    {
        this.framework=framework; this.controller=controller;
        if(!provider.GetCapabilities().IsCEFRuntimeInstalled) throw new InvalidOperationException("卫月的内置网页运行环境尚未就绪。");
        var root=Path.Combine(pi.AssemblyLocation.DirectoryName??AppContext.BaseDirectory,"UIRoot");
        if(!File.Exists(Path.Combine(root,"index.html"))) throw new FileNotFoundException("安装包缺少 UIRoot/index.html，请安装完整插件包。");
        window=provider.CreateWindow(new WebWindowOptions("DrawPre###DrawPreWebUI",new Vector2(1180,790),
            new WindowSizeConstraints {MinimumSize=new(760,560),MaximumSize=new(2400,1800)},"drawpre.dalamud",root)
        {
            // The page uses opaque uimoe surfaces; only outer corners are transparent.
            ShowTitleBar=false,ShowBorder=false,TransparentBackground=true,AllowBackgroundBlur=false,
            FollowGlobalTheme=false,RememberLayout=true,AllowResize=true,
        });
        try
        {
            foreach(var command in Commands)
            {
                var name=command;
                window.Bridge.RegisterCommand("drawpre."+name,(Func<JsonElement,Task<object?>>)(payload=>Dispatch(name,payload)));
            }
            window.Bridge.RegisterCommand("drawpre.close",(Func<JsonElement,Task<object?>>)(_=>OnUi(()=>{window.IsOpen=false;return null;})));
            window.IsAudioMuted=true;
            window.Navigate("https://drawpre.dalamud/index.html");
            window.IsOpen=true;
        }
        catch {window.Dispose();throw;}
    }

    private async Task<object?> Dispatch(string command,JsonElement payload)
    {
        try
        {
            var request=payload.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? new UiCommand()
                : payload.Deserialize<UiCommand>(CommandJson)??new();
            return await OnUi(()=>new {ok=true,data=WebUiController.Serialize(controller.Invoke(command,request))});
        }
        catch(Exception ex) {return new {ok=false,error=ex.GetBaseException().Message};}
    }

    private Task<object?> OnUi(Func<object?> action) => framework.RunOnFrameworkThread(()=>disposed
        ? throw new ObjectDisposedException(nameof(WebWindowHost)) : action());
    public void Open() {if(disposed)return;window.IsOpen=true;window.BringToFront();}
    public void Draw() { }
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        foreach(var command in Commands) window.Bridge.UnregisterCommand("drawpre."+command);
        window.Bridge.UnregisterCommand("drawpre.close");window.Dispose();
    }
}
