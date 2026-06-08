using DesktopFrance.Models;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.ComTypes;

namespace DesktopFrance.Services
{
    /// <summary>
    /// 应用程序服务，负责扫描和管理应用程序
    /// </summary>
public class ApplicationService
    {
        // 定义需要过滤的系统工具列表
        private static readonly HashSet<string> SystemTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "control",           // 控制面板
            "taskmgr",           // 任务管理器
            "msconfig",          // 系统配置
            "regedit",           // 注册表编辑器
            "msinfo32",          // 系统信息
            "eventvwr",          // 事件查看器
            "services",          // 服务管理
            "compmgmt",          // 计算机管理
            "perfmon",           // 性能监视器
            "resmon",            // 资源监视器
            "cmd",               // 命令提示符
            "powershell",        // PowerShell
            "winver",            // Windows版本信息
            "dxdiag",            // DirectX诊断工具
            "cleanmgr",          // 磁盘清理
            "defrag",            // 磁盘碎片整理
            "osk",               // 屏幕键盘
            "narrator",          // 讲述人
            "magnify",           // 放大镜
            "snip",              // 截图工具
            "charmap",           // 字符映射表
            "calc",              // 计算器（旧版）
            "notepad",           // 记事本
            "wmplayer",          // Windows Media Player
            "iexplore",          // Internet Explorer
            "wsreset"            // Windows Store重置
        };

        // 定义需要过滤的浏览器列表
        private static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "iexplore",          // Internet Explorer
            "chrome",            // Google Chrome
            "firefox",           // Mozilla Firefox
            "msedge",            // Microsoft Edge
            "opera",             // Opera
            "brave",             // Brave
            "vivaldi",           // Vivaldi
            "tor",               // Tor Browser
            "safari"             // Safari
        };

        // 定义需要过滤的示例/演示应用关键词
        private static readonly string[] SampleAppKeywords = new[]
        {
            "Sample",            // 示例应用
            "Demo",              // 演示应用
            "Example",           // 示例
            "Preview",           // 预览版
            "Beta",              // Beta版
            "Alpha",             // Alpha版
        };

        // 定义需要过滤的第三方附属工具关键词（匹配快捷方式名称或目标文件名）
        // 仅包含明确属于附属工具的关键词，避免误杀主应用程序
        private static readonly string[] UtilityKeywords = new[]
        {
            "日志",              // 日志查看器（如火绒日志）
            "Log Viewer",        // 日志查看器
            "LogViewer",
            "Updater",           // 更新程序（如 Adobe Updater）
            "更新",              // 更新程序
            "Update",            // 更新程序
            "修复",              // 修复工具
            "Repair",            // 修复工具
            "诊断",              // 诊断工具
            "Diagnostic",        // 诊断工具
        };

        /// <summary>
        /// 获取所有已安装的应用程序列表
        /// </summary>
        /// <returns>应用程序列表</returns>
        public List<ApplicationInfo> GetAllApplications()
        {
            LoggingService.Log("开始扫描应用程序...");
            var applications = new List<ApplicationInfo>();

            // 扫描开始菜单目录
            var startMenuPaths = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs")
            };

            LoggingService.Log($"开始菜单路径1: {startMenuPaths[0]}");
            LoggingService.Log($"开始菜单路径2: {startMenuPaths[1]}");
            
            foreach (var startMenuPath in startMenuPaths)
            {
                if (Directory.Exists(startMenuPath))
                {
                    LoggingService.Log($"扫描目录: {startMenuPath}");
                    var apps = GetApplicationsFromDirectory(startMenuPath);
                    LoggingService.Log($"从 {startMenuPath} 找到 {apps.Count} 个应用程序");
                    applications.AddRange(apps);
                }
                else
                {
                    LoggingService.Log($"目录不存在: {startMenuPath}");
                }
            }

            // 过滤掉系统工具
            var filteredApplications = applications.Where(app => !IsSystemTool(app)).ToList();
            
            // 去重处理
            var result = filteredApplications.GroupBy(app => app.Path)
                              .Select(group => group.First())
                              .ToList();
            
            LoggingService.Log($"扫描完成，原始找到 {applications.Count} 个应用程序");
            LoggingService.Log($"过滤后剩余 {filteredApplications.Count} 个应用程序");
            LoggingService.Log($"去重后共有 {result.Count} 个应用程序");
            
            // 注释掉过多的日志记录，只记录总数
            // 记录前20个应用程序的信息用于调试
            // for (int i = 0; i < Math.Min(20, result.Count); i++)
            // {
            //     LoggingService.Log($"应用 {i + 1}: Name={result[i].Name}, DisplayName={result[i].DisplayName}, Path={result[i].Path}, IconPath={result[i].IconPath}");
            // }
            
            return result;
        }
        
        /// <summary>
        /// 强制重新扫描所有应用程序（忽略缓存）
        /// </summary>
        /// <returns>应用程序列表</returns>
        public List<ApplicationInfo> RescanAllApplications()
        {
            // 直接调用GetAllApplications，因为现在没有缓存机制
            return GetAllApplications();
        }
        
        /// <summary>
        /// 判断是否为系统工具
        /// </summary>
        /// <param name="app">应用程序信息</param>
        /// <returns>如果是系统工具返回true，否则返回false</returns>
        private bool IsSystemTool(ApplicationInfo app)
        {
            try
            {
                // 获取可执行文件名（不含扩展名）
                var fileName = Path.GetFileNameWithoutExtension(app.Path);
                var appName = app.Name ?? "";
                
                // 检查是否在系统工具列表中
                if (SystemTools.Contains(fileName))
                {
                    LoggingService.Log($"识别为系统工具并过滤: {fileName} ({app.Path})");
                    return true;
                }
                
                // 检查文件名或名称是否包含卸载相关关键词
                if (fileName.Contains("卸载") || 
                    fileName.Contains("Uninstall", StringComparison.OrdinalIgnoreCase) ||
                    appName.Contains("卸载") ||
                    appName.Contains("Uninstall", StringComparison.OrdinalIgnoreCase) ||
                    fileName.Contains("unins", StringComparison.OrdinalIgnoreCase) ||
                    appName.Contains("unins", StringComparison.OrdinalIgnoreCase))
                {
                    LoggingService.Log($"识别为卸载程序并过滤: {fileName} ({app.Path})");
                    return true;
                }
                
                // 检查是否为手册、文档、帮助类
                var docKeywords = new[] { "手册", "帮助", "文档", "Help", "Manual", "Readme", "License", "Documentation", "Guide", "说明" };
                if (docKeywords.Any(kw => fileName.Contains(kw, StringComparison.OrdinalIgnoreCase) || 
                                          appName.Contains(kw, StringComparison.OrdinalIgnoreCase)))
                {
                    LoggingService.Log($"识别为文档/手册并过滤: {fileName} ({app.Path})");
                    return true;
                }
                
                // 检查是否为浏览器
                if (Browsers.Contains(fileName))
                {
                    LoggingService.Log($"识别为浏览器并过滤: {fileName} ({app.Path})");
                    return true;
                }
                
                // 检查是否在系统目录中
                var systemDirectories = new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    Environment.GetFolderPath(Environment.SpecialFolder.SystemX86),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64")
                };
                
                var appDirectory = Path.GetDirectoryName(app.Path);
                if (appDirectory != null && systemDirectories.Any(sysDir => 
                    appDirectory.Equals(sysDir, StringComparison.OrdinalIgnoreCase) || 
                    appDirectory.StartsWith(sysDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                {
                    LoggingService.Log($"位于系统目录并过滤: {fileName} ({app.Path})");
                    return true;
                }
                
                // 检查是否为Windows应用商店的系统应用
                if (app.Path.Contains("\\WindowsApps\\") && 
                    (app.Path.Contains("Microsoft.Windows.") || 
                     app.Path.Contains("Microsoft.Xbox.") ||
                     app.Path.Contains("Microsoft.MicrosoftEdge")))
                {
                    LoggingService.Log($"识别为Windows Store系统应用并过滤: {fileName} ({app.Path})");
                    return true;
                }
                
                // 检查是否为 Accessibility 工具
                if (app.Path.Contains("\\Accessibility\\", StringComparison.OrdinalIgnoreCase))
                {
                    LoggingService.Log($"识别为辅助功能工具并过滤: {fileName} ({app.Path})");
                    return true;
                }
                
                // 检查是否为系统工具快捷方式（System Tools目录）
                if (app.Path.Contains("\\System Tools\\", StringComparison.OrdinalIgnoreCase))
                {
                    LoggingService.Log($"识别为系统工具目录并过滤: {fileName} ({app.Path})");
                    return true;
                }
                
                // 检查是否为示例/演示应用
                if (SampleAppKeywords.Any(kw => fileName.Contains(kw, StringComparison.OrdinalIgnoreCase) || 
                                              appName.Contains(kw, StringComparison.OrdinalIgnoreCase)))
                {
                    LoggingService.Log($"识别为示例/演示应用并过滤: {fileName} ({app.Path})");
                    return true;
                }
                
                // 检查是否为第三方附属工具（日志、更新、修复、诊断等）
                if (UtilityKeywords.Any(kw => fileName.Contains(kw, StringComparison.OrdinalIgnoreCase) || 
                                             appName.Contains(kw, StringComparison.OrdinalIgnoreCase)))
                {
                    LoggingService.Log($"识别为附属工具并过滤: {fileName} ({app.Path})");
                    return true;
                }
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"判断系统工具时出错: {app.Path}", ex);
            }
            
            return false;
        }

        /// <summary>
        /// 从指定目录获取应用程序列表
        /// </summary>
        /// <param name="directoryPath">目录路径</param>
        /// <returns>应用程序列表</returns>
        private List<ApplicationInfo> GetApplicationsFromDirectory(string directoryPath)
        {
            LoggingService.Log($"开始扫描目录: {directoryPath}");
            var applications = new List<ApplicationInfo>();

            try
            {
                // 获取所有.lnk和.exe文件
                string[] shortcuts = new string[0];
                string[] executables = new string[0];
                
                if (Directory.Exists(directoryPath))
                {
                    // 排除Administrative Tools目录
                    var adminToolsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), 
                        "Microsoft", "Windows", "Start Menu", "Programs", "Administrative Tools");
                    
                    shortcuts = Directory.GetFiles(directoryPath, "*.lnk", SearchOption.AllDirectories)
                        .Where(file => !file.Contains(adminToolsPath, StringComparison.OrdinalIgnoreCase))
                        .ToArray();
                    executables = Directory.GetFiles(directoryPath, "*.exe", SearchOption.AllDirectories)
                        .Where(file => !file.Contains(adminToolsPath, StringComparison.OrdinalIgnoreCase))
                        .ToArray();
                }
                
                LoggingService.Log($"找到 {shortcuts.Length} 个快捷方式和 {executables.Length} 个可执行文件");

                foreach (var shortcut in shortcuts)
                {
                    var appInfo = GetApplicationInfoFromShortcut(shortcut);
                    if (appInfo != null)
                    {
                        applications.Add(appInfo);
                        // 减少日志数量，只记录总数
                        // LoggingService.Log($"添加应用程序 (快捷方式): {appInfo.Name} - {appInfo.Path}");
                    }
                }

                foreach (var executable in executables)
                {
                    // 避免重复添加已经在快捷方式中找到的应用程序
                    var exeName = Path.GetFileNameWithoutExtension(executable);
                    if (!applications.Any(a => Path.GetFileNameWithoutExtension(a.Path).Equals(exeName, StringComparison.OrdinalIgnoreCase)))
                    {
                        var appInfo = new ApplicationInfo
                        {
                            Name = exeName,
                            DisplayName = exeName,
                            Path = executable,
                            IconPath = executable
                        };
                        applications.Add(appInfo);
                        // 减少日志数量，只记录总数
                        // LoggingService.Log($"添加应用程序 (可执行文件): {appInfo.Name} - {appInfo.Path}");
                    }
                    // else
                    // {
                    //     LoggingService.Log($"跳过已存在的应用程序 (可执行文件): {exeName}");
                    // }
                }
            }
            catch (Exception ex)
            {
                // 记录异常但不中断执行
                LoggingService.LogError($"扫描目录 {directoryPath} 时出错", ex);
            }

            LoggingService.Log($"目录 {directoryPath} 扫描完成，共找到 {applications.Count} 个应用程序");
            return applications;
        }

        /// <summary>
        /// 从快捷方式获取应用程序信息
        /// </summary>
        /// <param name="shortcutPath">快捷方式路径</param>
        /// <returns>应用程序信息</returns>
        private ApplicationInfo? GetApplicationInfoFromShortcut(string shortcutPath)
        {
            try
            {
                LoggingService.Log($"解析快捷方式: {shortcutPath}");
                var targetPath = ParseLnkFile(shortcutPath);

                // 目标路径必须指向 .exe，否则丢弃
                if (string.IsNullOrEmpty(targetPath) ||
                    !targetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    LoggingService.Log($"快捷方式目标不是exe，丢弃: {shortcutPath} -> {targetPath ?? "空"}");
                    return null;
                }

                var appInfo = new ApplicationInfo
                {
                    Name = Path.GetFileNameWithoutExtension(shortcutPath),
                    DisplayName = Path.GetFileNameWithoutExtension(shortcutPath),
                    Path = targetPath,
                    IconPath = targetPath
                };

                LoggingService.Log($"成功解析快捷方式: {appInfo.Name} - {appInfo.Path}");
                return appInfo;
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"读取快捷方式 {shortcutPath} 时出错", ex);
                return null;
            }
        }

        // ============ COM 接口定义：IShellLink ============
        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, IntPtr pfd, uint fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
            void Resolve(IntPtr hwnd, uint fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        [ComImport]
        [ClassInterface(ClassInterfaceType.None)]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        private const uint SLGP_UNCPRIORITY = 0x2;

        /// <summary>
        /// 使用 COM IShellLink 接口解析 LNK 文件，获取目标路径
        /// </summary>
        private string? ParseLnkFile(string lnkFilePath)
        {
            try
            {
                LoggingService.Log($"尝试解析LNK文件: {lnkFilePath}");

                var shellLink = new ShellLink();
                try
                {
                    var persistFile = (IPersistFile)shellLink;
                    persistFile.Load(lnkFilePath, 0); // STGM_READ = 0

                    var link = (IShellLinkW)shellLink;
                    var sb = new StringBuilder(260);
                    link.GetPath(sb, sb.Capacity, IntPtr.Zero, SLGP_UNCPRIORITY);

                    var targetPath = sb.ToString();
                    if (!string.IsNullOrEmpty(targetPath))
                    {
                        LoggingService.Log($"LNK目标路径: {targetPath}");
                        return targetPath;
                    }
                }
                finally
                {
                    if (shellLink is IDisposable disposable)
                        disposable.Dispose();
                }

                LoggingService.Log($"LNK文件中未找到目标路径");
                return null;
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"解析LNK文件 {lnkFilePath} 时出错", ex);
                return null;
            }
        }

        /// <summary>
        /// 根据名称查找可执行文件
        /// </summary>
        /// <param name="appName">应用程序名称</param>
        /// <returns>可执行文件路径</returns>
        private string? FindExecutableByName(string appName)
        {
            LoggingService.Log($"根据名称查找可执行文件: {appName}");
            // 常见的安装路径
            var programDirs = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                @"C:\Program Files",
                @"C:\Program Files (x86)"
            };

            foreach (var dir in programDirs)
            {
                if (!Directory.Exists(dir)) 
                {
                    LoggingService.Log($"程序目录不存在: {dir}");
                    continue;
                }

                try
                {
                    // 避免访问受保护的目录如WindowsApps
                    var searchDirs = Directory.GetDirectories(dir)
                        .Where(d => !new DirectoryInfo(d).Name.Equals("WindowsApps", StringComparison.OrdinalIgnoreCase))
                        .ToArray();
                    
                    foreach (var searchDir in searchDirs)
                    {
                        try
                        {
                            var exeFiles = Directory.GetFiles(searchDir, $"{appName}.exe", SearchOption.TopDirectoryOnly);
                            if (exeFiles.Length > 0)
                            {
                                LoggingService.Log($"找到可执行文件: {exeFiles[0]}");
                                return exeFiles[0];
                            }
                        }
                        catch (UnauthorizedAccessException)
                        {
                            // 忽略无权限访问的目录
                            LoggingService.Log($"无权限访问目录: {searchDir}");
                        }
                        catch (Exception ex)
                        {
                            // 忽略其他访问异常
                            LoggingService.LogError($"访问目录 {searchDir} 时出错", ex);
                        }
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    // 忽略无权限访问的目录
                    LoggingService.Log($"无权限访问根目录: {dir}");
                }
                catch (Exception ex)
                {
                    // 忽略其他访问异常
                    LoggingService.LogError($"访问根目录 {dir} 时出错", ex);
                }
            }

            LoggingService.Log($"未找到名为 {appName} 的可执行文件");
            return null;
        }
    }
}