using System.Reflection;
using System.Text.Json;
using Dalamud.Interface.WebView;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using DrawPre;

// Only a service fake; it never creates a browser, GPU resource or game window.
public class UiServiceProxy : DispatchProxy
{
    internal Func<MethodInfo,object?[]?,object?> Handler=null!;
    protected override object? Invoke(MethodInfo? method,object?[]? args)=>Handler(method!,args);
    internal static T Create<T>(Func<MethodInfo,object?[]?,object?> handler) where T:class
    {
        var value=Create<T,UiServiceProxy>();((UiServiceProxy)(object)value).Handler=handler;return value;
    }
}

internal static class WarmUiChecks
{
    public static void Run()
    {
        var checks=0;
        void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
        var root=Path.Combine(Path.GetTempPath(),"DrawPre-warm-ui",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root,"UIRoot"));File.WriteAllText(Path.Combine(root,"UIRoot","index.html"),"<!doctype html>");
        var commands=new Dictionary<string,Func<JsonElement,Task<object?>>>();
        var bridge=UiServiceProxy.Create<IWebViewBridge>((method,args)=>{
            if(method.Name=="RegisterCommand")commands[(string)args![0]!]=(Func<JsonElement,Task<object?>>)args[1]!;
            if(method.Name=="UnregisterCommand")commands.Remove((string)args![0]!);
            return null;
        });
        var isOpen=false;var isHidden=false;var navigations=0;var focused=0;var disposed=0;var flashes=0;Action? closed=null;
        var window=UiServiceProxy.Create<IWebWindow>((method,args)=>{
            switch(method.Name){
                case "get_Bridge":return bridge;
                case "get_IsOpen":return isOpen;
                case "get_IsHidden":return isHidden;
                case "set_IsHidden":isHidden=(bool)args![0]!;return null;
                case "set_IsOpen":
                    var previous=isOpen;isOpen=(bool)args![0]!;
                    if(isOpen&&!isHidden)flashes++;
                    if(previous&&!isOpen)closed?.Invoke();return null;
                case "add_Closed":closed+=(Action)args![0]!;return null;
                case "remove_Closed":closed-=(Action)args![0]!;return null;
                case "Navigate":navigations++;return null;
                case "BringToFront":focused++;return null;
                case "Dispose":disposed++;return null;
                default:return null;
            }
        });
        var provider=UiServiceProxy.Create<IWebViewProvider>((method,args)=>method.Name=="GetCapabilities"
            ? new WebViewBackendCapabilities(true,true,true):window);
        var deferClose=false;Action? deferredClose=null;
        var framework=UiServiceProxy.Create<IFramework>((method,args)=>{
            if(args![0] is Action action){if(deferClose)deferredClose=action;else action();return Task.CompletedTask;}
            return Task.FromResult(((Func<object?>)args[0]!)());
        });
        var pi=UiServiceProxy.Create<IDalamudPluginInterface>((method,args)=>new FileInfo(Path.Combine(root,"DrawPre.dll")));
        var log=UiServiceProxy.Create<IPluginLog>((method,args)=>null);
        using var host=new WebWindowHost(pi,provider,framework,log,null!);
        Check(isOpen&&isHidden&&navigations==1&&flashes==0,"Plugin construction must prepare a hidden open page without flashing it.");
        host.Open();Check(isOpen&&!isHidden&&focused==1&&navigations==1,"First open must reuse the prepared page.");
        using var payload=JsonDocument.Parse("{}");
        commands["drawpre.close"](payload.RootElement).GetAwaiter().GetResult();
        Check(isOpen&&isHidden,"The page close button must retain warm standby, not close the CEF surface.");
        host.Open();Check(isOpen&&!isHidden&&navigations==1,"Reopening must not navigate or recreate the page.");
        window.IsOpen=false;
        Check(isOpen&&isHidden,"Host/Escape close must also return to hidden warm standby.");
        host.Open();deferClose=true;window.IsOpen=false;host.Open();deferredClose!();deferClose=false;
        Check(isOpen&&!isHidden,"A queued close notification must not hide a window that has already reopened.");
        commands["drawpre.uiReady"](payload.RootElement).GetAwaiter().GetResult();
        Check(navigations==1,"Readiness notification must not navigate again.");
        host.Dispose();Check(disposed==1&&commands.Count==0&&closed==null,"Unload must unregister callbacks and release the retained page exactly once.");
        host.Open();Check(disposed==1&&focused==4,"Open after disposal must not touch the released window.");
        Console.WriteLine($"{checks} hidden WebUI lifecycle checks passed without starting CEF or a game.");
    }
}

namespace DrawPre
{
    internal interface IPluginUi : IDisposable {void Open();void Draw();}
}
