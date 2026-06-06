using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DesktopFrance.Models;

namespace DesktopFrance.Services
{
    /// <summary>
    /// 排除列表服务，用于管理用户手动排除的应用程序
    /// </summary>
    public class ExcludeListService
    {
        private readonly string _excludeListPath;
        private HashSet<string> _excludedApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public ExcludeListService()
        {
            var appDirectory = AppDomain.CurrentDomain.BaseDirectory;
            _excludeListPath = Path.Combine(appDirectory, "exclude.list");
            LoadExcludeList();
        }

        /// <summary>
        /// 加载排除列表
        /// </summary>
        private void LoadExcludeList()
        {
            _excludedApps.Clear();
            
            if (File.Exists(_excludeListPath))
            {
                try
                {
                    var lines = File.ReadAllLines(_excludeListPath);
                    LoggingService.Log($"从 {_excludeListPath} 加载排除列表，共 {lines.Length} 行");
                    foreach (var line in lines)
                    {
                        var trimmedLine = line.Trim();
                        if (!string.IsNullOrEmpty(trimmedLine))
                        {
                            _excludedApps.Add(trimmedLine);
                            LoggingService.Log($"添加到排除列表: {trimmedLine}");
                        }
                    }
                    LoggingService.Log($"成功加载 {_excludedApps.Count} 个被排除的应用程序");
                }
                catch (Exception ex)
                {
                    LoggingService.LogError("加载排除列表时出错", ex);
                }
            }
            else
            {
                LoggingService.Log($"排除列表文件不存在: {_excludeListPath}");
            }
        }

        /// <summary>
        /// 保存排除列表
        /// </summary>
        public void SaveExcludeList()
        {
            try
            {
                File.WriteAllLines(_excludeListPath, _excludedApps);
                LoggingService.Log($"成功保存 {_excludedApps.Count} 个被排除的应用程序到文件");
            }
            catch (Exception ex)
            {
                LoggingService.LogError("保存排除列表时出错", ex);
            }
        }

        /// <summary>
        /// 检查应用程序是否在排除列表中
        /// </summary>
        /// <param name="app">应用程序信息</param>
        /// <returns>如果在排除列表中返回true，否则返回false</returns>
        public bool IsExcluded(ApplicationInfo app)
        {
            bool isExcluded = _excludedApps.Contains(GetAppIdentifier(app));
            LoggingService.Log($"检查应用 {app.Name} ({app.Path}) 是否被排除: {isExcluded}");
            return isExcluded;
        }

        /// <summary>
        /// 将应用程序添加到排除列表
        /// </summary>
        /// <param name="app">应用程序信息</param>
        public void AddToExcludeList(ApplicationInfo app)
        {
            LoggingService.Log($"AddToExcludeList方法被调用，添加应用: {app.Name} ({app.Path})");
            _excludedApps.Add(GetAppIdentifier(app));
            LoggingService.Log($"应用已添加到排除列表，当前排除列表大小: {_excludedApps.Count}");
        }

        /// <summary>
        /// 从排除列表中移除应用程序
        /// </summary>
        /// <param name="app">应用程序信息</param>
        public void RemoveFromExcludeList(ApplicationInfo app)
        {
            bool removed = _excludedApps.Remove(GetAppIdentifier(app));
            LoggingService.Log($"从排除列表中移除应用 {app.Name} ({app.Path}): {removed}");
        }

        /// <summary>
        /// 获取应用程序的唯一标识符
        /// </summary>
        /// <param name="app">应用程序信息</param>
        /// <returns>应用程序标识符</returns>
        private string GetAppIdentifier(ApplicationInfo app)
        {
            // 使用应用程序路径作为唯一标识符
            return app.Path;
        }

        /// <summary>
        /// 获取排除列表中的所有标识符
        /// </summary>
        /// <returns>排除列表</returns>
        public IEnumerable<string> GetExcludedIdentifiers()
        {
            LoggingService.Log($"获取排除列表，共 {_excludedApps.Count} 个项目");
            return _excludedApps.ToArray();
        }
        
        /// <summary>
        /// 清空排除列表
        /// </summary>
        public void ClearExcludeList()
        {
            _excludedApps.Clear();
            SaveExcludeList();
            LoggingService.Log("排除列表已清空");
        }
        
        /// <summary>
        /// 重置排除列表
        /// </summary>
        public void ResetExcludeList()
        {
            _excludedApps.Clear();
            SaveExcludeList();
            LoggingService.Log("排除列表已重置");
        }
    }
}