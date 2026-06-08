using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Dispatching;
using DesktopFrance.Utils;
using DesktopFrance.Services;

namespace DesktopFrance.WinUI3;

public partial class App : Application
{
    private static MainWindow? _mainWindow;
    public static MainWindow? MainWindow => _mainWindow;

    public App()
    {
        // 提前启用日志，以捕获 App.InitializeComponent 可能的异常
        LoggingService.SetLoggingEnabled(true);
        
        try
        {
            LoggingService.Log("App 构造函数: InitializeComponent 开始");
            this.InitializeComponent();
            LoggingService.Log("App 构造函数: InitializeComponent 完成");
        }
        catch (Exception ex)
        {
            LoggingService.LogError("App.InitializeComponent 异常", ex);
            throw;
        }
        
        // 全局异常捕获
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            LoggingService.LogError("AppDomain.UnhandledException", e.ExceptionObject as Exception);
        };
        TaskScheduler.UnobservedTaskException += (s, e) =>
        {
            LoggingService.LogError("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };
    }

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        base.OnLaunched(args);

        LoggingService.SetLoggingEnabled(true);
        LoggingService.Log("App.OnLaunched 开始");
        LoggingService.LogEnvironmentInfo();

        // XAML 资源解析失败诊断
        this.DebugSettings.BindingFailed += (s, e) =>
        {
            LoggingService.Log($"[XAML BindingFailed] {e.Message}");
        };
        this.DebugSettings.XamlResourceReferenceFailed += (s, e) =>
        {
            LoggingService.Log($"[XAML ResourceRefFailed] {e.Message}");
        };

        try
        {
            // 提前初始化 DispatcherHelper，确保 MainWindow 构造函数中可以使用
            DispatcherHelper.Initialize(DispatcherQueue.GetForCurrentThread());
            LoggingService.Log("DispatcherHelper 初始化完成");

            _mainWindow = new MainWindow();
            LoggingService.Log("MainWindow 创建完成");
            
            _mainWindow.Activate();
            LoggingService.Log("MainWindow 已激活");
        }
        catch (Exception ex)
        {
            LoggingService.LogError("OnLaunched 异常", ex);
            throw;
        }
    }

    public static void ExitApplication()
    {
        // 由 MainWindow.ExitApplication() 处理实际退出逻辑
        // 此方法保留以备其他地方调用
        Current.Exit();
    }
}
