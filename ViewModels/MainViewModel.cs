using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using DesktopFrance.Models;
using DesktopFrance.Services;
using DesktopFrance.Utils;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace DesktopFrance.ViewModels
{
    /// <summary>
    /// 主窗口视图模型
    /// </summary>
    public class MainViewModel : INotifyPropertyChanged
    {
        private ObservableCollection<ApplicationInfo> _applications = new();
        private ObservableCollection<ApplicationInfo> _displayedApplications = new();
        private string _searchText = "";
        private int _currentPage = 0;
        private const int AppsPerPage = 70;
        private bool _isEditMode;
        private bool _isLoading;
        private int _loadingProgress;
        private int _loadingTotal;
        private string _loadingText = "";
        private ExcludeListService _excludeListService;
        
        // 排序持久化相关
        private readonly string _appOrderFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DesktopFrance",
            "app_order.json");

        /// <summary>
        /// 所有应用程序列表
        /// </summary>
        public ObservableCollection<ApplicationInfo> Applications
        {
            get => _applications;
            set
            {
                _applications = value;
                LoggingService.Log($"Applications 属性被设置，包含 {(_applications?.Count ?? 0)} 个项目");
                ApplySavedOrder(); // 应用保存的排序
                OnPropertyChanged();
                OnPropertyChanged(nameof(TotalPages));
                OnPropertyChanged(nameof(PageDisplayText));
                UpdateDisplayedApplications();
            }
        }

        /// <summary>
        /// 当前显示的应用程序列表（分页）
        /// </summary>
        public ObservableCollection<ApplicationInfo> DisplayedApplications
        {
            get => _displayedApplications;
            set
            {
                _displayedApplications = value;
                LoggingService.Log($"DisplayedApplications 属性被设置，包含 {(_displayedApplications?.Count ?? 0)} 个项目");
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// 搜索文本
        /// </summary>
        public string SearchText
        {
            get => _searchText;
            set
            {
                _searchText = value;
                LoggingService.Log($"设置搜索文本为: {value}");
                OnPropertyChanged();
                // 搜索时重置到第一页
                CurrentPage = 0;
                UpdateDisplayedApplications();
            }
        }

        /// <summary>
        /// 当前页码
        /// </summary>
        public int CurrentPage
        {
            get => _currentPage;
            set
            {
                _currentPage = value;
                LoggingService.Log($"设置当前页码为: {value}");
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayPageNumber));
                OnPropertyChanged(nameof(PageDisplayText));
                UpdateDisplayedApplications();
            }
        }
        
        /// <summary>
        /// 当前页码显示（从1开始）
        /// </summary>
        public int DisplayPageNumber => CurrentPage + 1;
        
        /// <summary>
        /// 总页数
        /// </summary>
        public int TotalPages
        {
            get
            {
                if (Applications == null) return 0;
                return (Applications.Count - 1) / AppsPerPage + 1;
            }
        }
        
        /// <summary>
        /// 分页信息显示文本（第X页/共Y页）
        /// </summary>
        public string PageDisplayText => $"第 {DisplayPageNumber} 页 / 共 {TotalPages} 页";
        
        /// <summary>
        /// 是否处于编辑模式
        /// </summary>
        public bool IsEditMode
        {
            get => _isEditMode;
            set
            {
                _isEditMode = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// 是否正在加载
        /// </summary>
        public bool IsLoading
        {
            get => _isLoading;
            set
            {
                _isLoading = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// 加载进度（0~LoadingTotal）
        /// </summary>
        public int LoadingProgress
        {
            get => _loadingProgress;
            set
            {
                _loadingProgress = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LoadingPercent));
            }
        }

        /// <summary>
        /// 加载总数
        /// </summary>
        public int LoadingTotal
        {
            get => _loadingTotal;
            set
            {
                _loadingTotal = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LoadingPercent));
            }
        }

        /// <summary>
        /// 加载百分比（0~100）
        /// </summary>
        public double LoadingPercent => LoadingTotal > 0 ? (double)LoadingProgress / LoadingTotal * 100 : 0;

        /// <summary>
        /// 加载状态文本
        /// </summary>
        public string LoadingText
        {
            get => _loadingText;
            set
            {
                _loadingText = value;
                OnPropertyChanged();
            }
        }

        public ICommand NextPageCommand { get; }
        public ICommand PreviousPageCommand { get; }
        public ICommand EditModeCommand { get; }
        public ICommand SaveChangesCommand { get; }
        public ICommand CancelChangesCommand { get; }

        public MainViewModel()
        {
            Applications = new ObservableCollection<ApplicationInfo>();
            DisplayedApplications = new ObservableCollection<ApplicationInfo>();
            
            // 初始化排除列表服务
            _excludeListService = new ExcludeListService();
            
            // 初始化命令
            NextPageCommand = new RelayCommand(_ => NextPage());
            PreviousPageCommand = new RelayCommand(_ => PreviousPage());
            EditModeCommand = new RelayCommand(_ => ToggleEditMode());
            SaveChangesCommand = new RelayCommand(_ => SaveChanges());
            CancelChangesCommand = new RelayCommand(_ => CancelChanges());
            
            LoggingService.Log("MainViewModel 初始化完成");
        }
        
        /// <summary>
        /// 应用保存的排序
        /// </summary>
        private void ApplySavedOrder()
        {
            try
            {
                if (File.Exists(_appOrderFilePath) && Applications != null)
                {
                    var json = File.ReadAllText(_appOrderFilePath);
                    var orderedPaths = JsonConvert.DeserializeObject<List<string>>(json);
                    
                    if (orderedPaths != null && orderedPaths.Count > 0)
                    {
                        // 根据保存的顺序重新排列应用程序
                        var orderedApps = orderedPaths
                            .Select(path => Applications.FirstOrDefault(app => app.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
                            .Where(app => app != null)
                            .ToList();
                        
                        // 添加未在保存顺序中的应用程序
                        var remainingApps = Applications.Except(orderedApps).ToList();
                        orderedApps.AddRange(remainingApps);
                        
                        // 更新应用程序列表顺序
                        for (int i = 0; i < orderedApps.Count; i++)
                        {
                            if (i < Applications.Count && orderedApps[i] != null)
                            {
                                Applications.Move(Applications.IndexOf(orderedApps[i]!), i);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.LogError("应用保存的排序时出错", ex);
            }
        }
        
        /// <summary>
        /// 保存当前排序
        /// </summary>
        private void SaveCurrentOrder()
        {
            try
            {
                if (Applications != null)
                {
                    var appPaths = Applications.Select(app => app.Path).ToList();
                    var json = JsonConvert.SerializeObject(appPaths, Formatting.Indented);
                    
                    var directory = Path.GetDirectoryName(_appOrderFilePath)!;
                    if (!Directory.Exists(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }
                    
                    File.WriteAllText(_appOrderFilePath, json);
                }
            }
            catch (Exception ex)
            {
                LoggingService.LogError("保存应用程序排序时出错", ex);
            }
        }
        
        /// <summary>
        /// 交换两个应用程序的位置
        /// </summary>
        /// <param name="app1">第一个应用程序</param>
        /// <param name="app2">第二个应用程序</param>
        public void SwapApplications(ApplicationInfo app1, ApplicationInfo app2)
        {
            if (Applications == null) return;
            
            var index1 = Applications.IndexOf(app1);
            var index2 = Applications.IndexOf(app2);
            
            if (index1 >= 0 && index2 >= 0)
            {
                Applications.Move(index1, index2);
                Applications.Move(index2 > index1 ? index2 - 1 : index2 + 1, index1);
                
                // 保存新的排序
                SaveCurrentOrder();
                
                // 更新显示
                UpdateDisplayedApplications();
            }
        }
        
        /// <summary>
        /// 更新显示的应用程序列表（根据搜索条件和分页）
        /// </summary>
        private async void UpdateDisplayedApplications()
        {
            try
            {
                await UpdateDisplayedApplicationsAsync();
            }
            catch (Exception ex)
            {
                LoggingService.LogError("UpdateDisplayedApplications顶层异常", ex);
            }
        }

        private async Task UpdateDisplayedApplicationsAsync()
        {
            LoggingService.Log("UpdateDisplayedApplications方法被调用");
            if (Applications == null || DisplayedApplications == null)
            {
                LoggingService.Log("Applications 或 DisplayedApplications 为 null，跳过更新");
                return;
            }

            LoggingService.Log($"开始更新显示的应用程序列表，Applications 包含 {Applications.Count} 个项目");
            var filteredApps = Applications.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                filteredApps = FuzzySearch.SearchAndSort(SearchText, Applications,
                    app => app.Name + " " + app.DisplayName);
                LoggingService.Log($"应用模糊搜索过滤后剩余 {filteredApps.Count()} 个项目");
            }

            var pagedApps = filteredApps.Skip(CurrentPage * AppsPerPage).Take(AppsPerPage).ToList();
            LoggingService.Log($"应用分页处理后剩余 {pagedApps.Count} 个项目");

            // 显示加载提示
            IsLoading = true;
            LoadingText = "正在加载图标...";
            
            // 获取 UI 线程的 DispatcherQueue
            var dispatcherQueue = DispatcherHelper.DispatcherQueue!;

            // 在后台线程加载图标
            await Task.Run(() =>
            {
                int loadedCount = 0;
                foreach (var app in pagedApps)
                {
                    try
                    {
                        app.LoadIconSync();
                        loadedCount++;
                        
                        // 通过 DispatcherQueue 更新 UI 进度
                        var currentCount = loadedCount;
                        var totalCount = pagedApps.Count;
                        dispatcherQueue.TryEnqueue(() =>
                        {
                            LoadingText = $"正在加载图标 ({currentCount}/{totalCount})";
                        });
                    }
                    catch (Exception ex)
                    {
                        LoggingService.LogError($"加载图标失败: {app.Name}", ex);
                    }
                }
            });

            // 加载完成后，在 UI 线程更新显示
            dispatcherQueue.TryEnqueue(() =>
            {
                // 清空并重新添加应用
                DisplayedApplications.Clear();
                foreach (var app in pagedApps)
                {
                    DisplayedApplications.Add(app);
                }
                
                // 隐藏加载提示
                IsLoading = false;
                LoadingText = "";
                
                OnPropertyChanged(nameof(TotalPages));
                OnPropertyChanged(nameof(PageDisplayText));
                
                LoggingService.Log($"图标加载完成，共处理 {pagedApps.Count} 个应用");
            });
        }

        /// <summary>
        /// 下一页
        /// </summary>
        private void NextPage()
        {
            if (Applications != null)
            {
                var maxPage = (Applications.Count - 1) / AppsPerPage;
                LoggingService.Log($"下一页: 当前页 {CurrentPage}, 最大页 {maxPage}");
                if (CurrentPage < maxPage)
                {
                    CurrentPage++;
                }
            }
        }

        /// <summary>
        /// 上一页
        /// </summary>
        private void PreviousPage()
        {
            LoggingService.Log($"上一页: 当前页 {CurrentPage}");
            if (CurrentPage > 0)
            {
                CurrentPage--;
            }
        }
        
        /// <summary>
        /// 切换编辑模式
        /// </summary>
        private void ToggleEditMode()
        {
            IsEditMode = !IsEditMode;
        }
        
        /// <summary>
        /// 保存更改
        /// </summary>
        private void SaveChanges()
        {
            // 保存排除列表
            _excludeListService.SaveExcludeList();
            
            // 保存当前排序
            SaveCurrentOrder();
            
            // 退出编辑模式
            IsEditMode = false;
        }
        
        /// <summary>
        /// 取消更改
        /// </summary>
        private void CancelChanges()
        {
            // 重新加载排除列表
            _excludeListService = new ExcludeListService();
            
            // 退出编辑模式
            IsEditMode = false;
        }
        
        /// <summary>
        /// 将应用程序添加到排除列表
        /// </summary>
        /// <param name="app">要排除的应用程序</param>
        public void ExcludeApplication(ApplicationInfo app)
        {
            LoggingService.Log($"ExcludeApplication方法被调用，应用: {app.Name} ({app.Path})");
            _excludeListService.AddToExcludeList(app);
            LoggingService.Log($"已添加到排除列表");
            // 从主应用程序列表中移除
            bool removed = Applications.Remove(app);
            LoggingService.Log($"从Applications移除结果: {removed}, 剩余应用数: {Applications.Count}");
            UpdateDisplayedApplications();
            LoggingService.Log($"UpdateDisplayedApplications调用完成");
        }
        
        /// <summary>
        /// 检查应用程序是否已被排除
        /// </summary>
        /// <param name="app">要检查的应用程序</param>
        /// <returns>如果已被排除返回true，否则返回false</returns>
        public bool IsApplicationExcluded(ApplicationInfo app)
        {
            return _excludeListService.IsExcluded(app);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        
        /// <summary>
        /// 保存应用程序的排序
        /// </summary>
        private void SaveOrder()
        {
            var appOrder = Applications.Select(app => app.Path).ToList();
            var json = JsonConvert.SerializeObject(appOrder);
            File.WriteAllText(_appOrderFilePath, json);
            LoggingService.Log($"保存应用程序排序: {json}");
        }
    }

    /// <summary>
    /// 简单的命令实现（WinUI 3 兼容版本，无 CommandManager）
    /// </summary>
    public class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Func<object, bool>? _canExecute;

        public RelayCommand(Action<object> execute, Func<object, bool>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged;

        public void RaiseCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }

        public bool CanExecute(object? parameter)
        {
            return _canExecute == null || _canExecute(parameter!);
        }

        public void Execute(object? parameter)
        {
            _execute(parameter!);
        }
    }
}