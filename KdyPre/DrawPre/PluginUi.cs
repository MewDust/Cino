using System.Runtime.CompilerServices;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace DrawPre;

internal interface IPluginUi : IDisposable
{
    void Open();
    void Draw();
}

internal static class PluginUiFactory
{
    public static IPluginUi Create(IDalamudPluginInterface pi,WebUiController controller,MainWindow fallback,IPluginLog log)
    {
        if(typeof(IDalamudPluginInterface).Assembly.GetType("Dalamud.Plugin.Services.IWebViewProvider")!=null)
        {
            try { return CreateWeb(pi,controller) ?? throw new InvalidOperationException("卫月未能创建 WebView 服务。"); }
            catch(Exception ex)
            {
                log.Warning(ex,"DrawPre WebUI unavailable; opening the built-in recovery UI");
                fallback.ShowRecovery(ex.GetBaseException().Message);
            }
        }
        else fallback.ShowRecovery("当前卫月未提供内置 WebView 接口。");
        return fallback;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IPluginUi? CreateWeb(IDalamudPluginInterface pi,WebUiController controller) => pi.Create<WebWindowHost>(controller);
}
