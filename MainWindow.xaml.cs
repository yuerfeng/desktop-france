using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI;
using Windows.Graphics;
using System.Runtime.InteropServices;
using System.Diagnostics;
using DesktopFrance.Models;
using DesktopFrance.Services;
using DesktopFrance.ViewModels;

namespace DesktopFrance.WinUI3;

public sealed partial class MainWindow : Window
{
    private MainViewModel ViewModel { get; }
    private H.NotifyIcon.TaskbarIcon? _taskbarIcon;
    private bool _isExiting = false;
    private ApplicationService _applicationService;
    private UserSettingsService _userSettingsService;
    private bool _isHotkeyRegistered = false;
    private const int WM_CLOSE = 0x0010;
    private const int WM_HOTKEY = 0x0312;
    private const int HOTKEY_ID = 9000;
    private const int MOD_CONTROL = 0x0002;
    private const int MOD_SHIFT = 0x0004;
    private const int VK_S = 0x53;

    // 拖拽状态
    private bool _isDragging = false;
    private ApplicationInfo? _draggedApp;
    private Button? _draggedButton;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr hWnd, IntPtr pfnSubclass, uint uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, IntPtr pfnSubclass, uint uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    private delegate IntPtr SUBCLASSPROC(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, uint uIdSubclass, IntPtr dwRefData);
    private SUBCLASSPROC? _subclassProc;
    private IntPtr _hwnd;

    public MainWindow()
    {
        try
        {
            // 诊断: 检查 XBF 文件是否存在
            var baseDir = AppContext.BaseDirectory;
            var appXbf = System.IO.Path.Combine(baseDir, "App.xbf");
            var mainXbf = System.IO.Path.Combine(baseDir, "MainWindow.xbf");
            LoggingService.Log($"MainWindow: App.xbf exists={System.IO.File.Exists(appXbf)}, MainWindow.xbf exists={System.IO.File.Exists(mainXbf)}");
            LoggingService.Log($"MainWindow: BaseDir={baseDir}");
            
            LoggingService.Log("MainWindow: InitializeComponent 开始");
            this.InitializeComponent();
            LoggingService.Log("MainWindow: InitializeComponent 完成");

            // 最大化模式（保留任务栏）
            _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var appWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(_hwnd));
            this.ExtendsContentIntoTitleBar = true;
            var presenter = OverlappedPresenter.Create();
            appWindow.SetPresenter(presenter);
            presenter.Maximize();
            LoggingService.Log("MainWindow: 窗口已最大化");

            // 设置窗口图标
            var icoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (System.IO.File.Exists(icoPath))
            {
                appWindow.SetIcon(icoPath);
            }

            // 设置背景图片（通过文件路径加载，避免 ms-appx 依赖）
            var bgPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "bg.jpg");
            if (System.IO.File.Exists(bgPath))
            {
                var bitmap = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(bgPath));
                var brush = new Microsoft.UI.Xaml.Media.ImageBrush
                {
                    ImageSource = bitmap,
                    Stretch = Microsoft.UI.Xaml.Media.Stretch.UniformToFill,
                    AlignmentX = Microsoft.UI.Xaml.Media.AlignmentX.Center,
                    AlignmentY = Microsoft.UI.Xaml.Media.AlignmentY.Center
                };
                RootGrid.Background = brush;
            }

            // 窗口关闭事件
            appWindow.Closing += AppWindow_Closing;

            ViewModel = new MainViewModel();
            RootGrid.DataContext = ViewModel;
            ViewModel.PropertyChanged += ViewModel_PropertyChanged;
            LoggingService.Log("MainWindow: ViewModel 设置完成");

            _applicationService = new ApplicationService();
            _userSettingsService = new UserSettingsService();
            _userSettingsService.LoadSettings();
            LoggingService.Log("MainWindow: 服务初始化完成");

            RootGrid.PointerPressed += RootGrid_PointerPressed;

            LoadApplications();
            LoggingService.Log("MainWindow: LoadApplications 完成");
            
            InitializeSystemTray();
            LoggingService.Log("MainWindow: InitializeSystemTray 完成");
            
            RegisterHotkey();
            SubscribeHotkey();
            LoggingService.Log("MainWindow: 构造函数完成");
        }
        catch (Exception ex)
        {
            LoggingService.LogError("MainWindow 构造函数异常", ex);
            throw;
        }
    }

    private void LoadApplications()
    {
        try
        {
            var apps = _applicationService.GetAllApplications();
            var filteredApps = apps.Where(app => !ViewModel.IsApplicationExcluded(app)).ToList();
            
            // 设置 IsPinned 属性
            foreach (var app in filteredApps)
            {
                app.IsPinned = _userSettingsService.IsAppPinned(app.Path);
            }
            
            // 赋值新的 ObservableCollection 以触发 Applications 属性 setter，
            // 从而调用 UpdateDisplayedApplications
            ViewModel.Applications = new ObservableCollection<ApplicationInfo>(filteredApps);
        }
        catch (Exception ex)
        {
            LoggingService.LogError("加载应用程序时出错", ex);
        }
    }

    private void InitializeSystemTray()
    {
        try
        {
            _taskbarIcon = TaskbarIcon;

            var icoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "app.ico");
            if (!System.IO.File.Exists(icoPath))
            {
                LoggingService.Log($"图标文件不存在: {icoPath}");
                return;
            }

            _taskbarIcon.Icon = new System.Drawing.Icon(icoPath);

            // 左键点击切换窗口可见性
            _taskbarIcon.LeftClickCommand = new ViewModels.RelayCommand(_ => ToggleWindowVisibility());

            // 右键点击弹出原生菜单（基于光标位置，即托盘图标处）
            _taskbarIcon.RightClickCommand = new ViewModels.RelayCommand(_ => ShowTrayContextMenu());
        }
        catch (Exception ex)
        {
            LoggingService.LogError("初始化系统托盘时出错", ex);
        }
    }

    /// <summary>
    /// 使用 Win32 原生弹出菜单，在鼠标光标位置（即托盘图标处）显示
    /// </summary>
    private void ShowTrayContextMenu()
    {
        if (!GetCursorPos(out POINT pt)) return;

        var hMenu = CreatePopupMenu();
        if (hMenu == IntPtr.Zero) return;

        try
        {
            AppendMenu(hMenu, MF_STRING, IDM_SHOW_HIDE, "显示 / 隐藏");
            AppendMenu(hMenu, MF_SEPARATOR, 0, null!);
            AppendMenu(hMenu, MF_STRING, IDM_EXIT, "退出");

            // 必须调用 SetForegroundWindow，否则菜单不会在点击外部时自动消失
            SetForegroundWindow(_hwnd);

            // 在光标位置弹出，右对齐 + 底部对齐 + 返回选中项 ID
            var cmd = TrackPopupMenu(hMenu, TPM_RIGHTALIGN | TPM_BOTTOMALIGN | TPM_RETURNCMD,
                pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);

            if (cmd == IDM_SHOW_HIDE)
                ToggleWindowVisibility();
            else if (cmd == IDM_EXIT)
                ExitApplication();
        }
        finally
        {
            DestroyMenu(hMenu);
        }
    }

    private void ToggleWindowVisibility()
    {
        if (_hwnd == IntPtr.Zero) return;
        ShowWindow(_hwnd, IsWindowVisible(_hwnd) ? SW_HIDE : SW_SHOW);
    }

    private void SubscribeHotkey()
    {
        _subclassProc = new SUBCLASSPROC(WndSubclassProc);
        SetWindowSubclass(_hwnd, Marshal.GetFunctionPointerForDelegate(_subclassProc), 1, IntPtr.Zero);
    }

    private IntPtr WndSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, uint uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            ToggleWindowVisibility();
            return IntPtr.Zero;
        }
        // 拦截窗口关闭消息，改为隐藏窗口
        if (uMsg == WM_CLOSE && !_isExiting)
        {
            ShowWindow(hWnd, SW_HIDE);
            return IntPtr.Zero;
        }
        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private void RegisterHotkey()
    {
        try
        {
            _isHotkeyRegistered = RegisterHotKey(_hwnd, HOTKEY_ID, MOD_CONTROL | MOD_SHIFT, VK_S);
        }
        catch (Exception ex)
        {
            LoggingService.LogError("注册热键失败", ex);
        }
    }

    private void UnregisterHotkey()
    {
        try
        {
            if (_isHotkeyRegistered)
                UnregisterHotKey(_hwnd, HOTKEY_ID);
        }
        catch { }
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        UnregisterHotkey();
        _taskbarIcon?.Dispose();
        _taskbarIcon = null;
    }

    /// <summary>
    /// 退出应用程序（仅通过托盘右键菜单调用）
    /// </summary>
    private void ExitApplication()
    {
        _isExiting = true;
        UnregisterHotkey();
        _taskbarIcon?.Dispose();
        _taskbarIcon = null;
        // 真正关闭窗口
        var appWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(_hwnd));
        appWindow.Destroy();
        Application.Current.Exit();
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsLoading))
        {
            LoadingOverlay.Visibility = ViewModel.IsLoading ? Visibility.Visible : Visibility.Collapsed;
        }
        else if (e.PropertyName == nameof(MainViewModel.LoadingText))
        {
            LoadingOverlay.Text = ViewModel.LoadingText;
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        LoadApplications();
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ViewModel.Applications.Clear();
            _userSettingsService = new UserSettingsService();
            LoadApplications();
        }
        catch (Exception ex)
        {
            LoggingService.LogError("重置应用程序列表时出错", ex);
        }
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.IsEditMode = true;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ViewModel.SearchText = SearchBox.Text;
    }

    private async void AppButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not ApplicationInfo app) return;
        try
        {
            if (!string.IsNullOrEmpty(app.Path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = app.Path,
                    UseShellExecute = true
                });
                // 启动应用后最小化主窗口（保留任务栏图标）
                ShowWindow(_hwnd, SW_MINIMIZE);
            }
        }
        catch (Exception ex)
        {
            LoggingService.LogError($"启动应用程序失败: {app.Name}", ex);
            var dialog = new ContentDialog
            {
                Title = "错误",
                Content = $"无法启动应用程序: {app.Name}\n{ex.Message}",
                CloseButtonText = "确定",
                XamlRoot = this.Content.XamlRoot
            };
            await dialog.ShowAsync();
        }
    }

    private async void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not ApplicationInfo app) return;
        var dialog = new ContentDialog
        {
            Title = "确认删除",
            Content = $"确定要将应用程序 \"{app.DisplayName}\" 从列表中删除吗？",
            PrimaryButtonText = "确定",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.Content.XamlRoot
        };
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
            ViewModel.ExcludeApplication(app);
    }

    private void AppItem_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Button button)
            button.Opacity = 0.8;
    }

    private void AppItem_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Button button)
            button.Opacity = 1.0;
    }

    private void AppItem_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!ViewModel.IsEditMode || sender is not Button button) return;
        if (button.DataContext is not ApplicationInfo app) return;
        _isDragging = true;
        _draggedApp = app;
        _draggedButton = button;
        button.Opacity = 0.5;
        button.CapturePointer(e.Pointer);
    }

    private void AppItem_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging) return;
        var position = e.GetCurrentPoint(this.Content as UIElement).Position;
        if (_draggedButton != null)
        {
            var transform = _draggedButton.RenderTransform as Microsoft.UI.Xaml.Media.TranslateTransform
                ?? new Microsoft.UI.Xaml.Media.TranslateTransform();
            transform.X = position.X - _draggedButton.ActualWidth / 2;
            transform.Y = position.Y - _draggedButton.ActualHeight / 2;
            _draggedButton.RenderTransform = transform;
        }
    }

    private void AppItem_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        if (_draggedButton != null)
        {
            _draggedButton.Opacity = 1.0;
            _draggedButton.RenderTransform = null;
            _draggedButton.ReleasePointerCapture(e.Pointer);
        }
        _draggedApp = null;
        _draggedButton = null;
    }

    private void AppItem_DragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Move;
    }

    private void AppItem_Drop(object sender, DragEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is ApplicationInfo targetApp && _draggedApp != null)
        {
            ViewModel.SwapApplications(_draggedApp, targetApp);
        }
    }

    private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // 点击空白处最小化，保留任务栏图标，点击图标可还原
        if (e.Handled) return;
        ShowWindow(_hwnd, SW_MINIMIZE);
    }

    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;
    private const int SW_MINIMIZE = 6;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, uint uIDNewItem, string lpNewItem);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    private const uint MF_STRING = 0x0000;
    private const uint MF_SEPARATOR = 0x0800;
    private const uint TPM_RIGHTALIGN = 0x0008;
    private const uint TPM_BOTTOMALIGN = 0x0020;
    private const uint TPM_RETURNCMD = 0x0100;
    private const int WM_USER = 0x0400;
    private const int IDM_SHOW_HIDE = 1;
    private const int IDM_EXIT = 2;

    private RectInt32 GetWorkAreaRect(AppWindow appWindow)
    {
        var displayArea = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary);
        return displayArea.WorkArea;
    }
}
