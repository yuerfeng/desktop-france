using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DesktopFrance.Models;
using Newtonsoft.Json;

namespace DesktopFrance.Services
{
    /// <summary>
    /// 用户设置服务，负责保存和加载用户设置
    /// </summary>
    public class UserSettingsService
    {
        private readonly string _settingsFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DesktopFrance",
            "settings.json");

        private readonly Dictionary<string, bool> _pinnedApps = new Dictionary<string, bool>();

        /// <summary>
        /// 保存设置
        /// </summary>
        public void SaveSettings()
        {
            try
            {
                LoggingService.Log("开始保存用户设置");
                var settingsDir = Path.GetDirectoryName(_settingsFilePath)!;
                if (!Directory.Exists(settingsDir))
                {
                    Directory.CreateDirectory(settingsDir);
                }

                var settings = new
                {
                    PinnedApps = _pinnedApps
                };

                var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                File.WriteAllText(_settingsFilePath, json, Encoding.UTF8);
                LoggingService.Log($"用户设置已保存到 {_settingsFilePath}");
            }
            catch (Exception ex)
            {
                LoggingService.LogError("保存用户设置时出错", ex);
            }
        }

        /// <summary>
        /// 加载设置
        /// </summary>
        public void LoadSettings()
        {
            try
            {
                LoggingService.Log("开始加载用户设置");
                if (File.Exists(_settingsFilePath))
                {
                    var json = File.ReadAllText(_settingsFilePath, Encoding.UTF8);
                    var settings = JsonConvert.DeserializeObject<dynamic>(json);

                    _pinnedApps.Clear();
                    if (settings?.PinnedApps != null)
                    {
                        foreach (var app in settings.PinnedApps)
                        {
                            _pinnedApps[app.Name.ToString()] = (bool)app.Value;
                        }
                    }
                    
                    LoggingService.Log($"成功加载 {_pinnedApps.Count} 个固定应用设置");
                }
                else
                {
                    LoggingService.Log("设置文件不存在，使用默认设置");
                }
            }
            catch (Exception ex)
            {
                LoggingService.LogError("加载用户设置时出错", ex);
            }
        }

        /// <summary>
        /// 设置应用是否固定
        /// </summary>
        /// <param name="appId">应用ID</param>
        /// <param name="isPinned">是否固定</param>
        public void SetAppPinned(string appId, bool isPinned)
        {
            _pinnedApps[appId] = isPinned;
        }

        /// <summary>
        /// 检查应用是否固定
        /// </summary>
        /// <param name="appId">应用ID</param>
        /// <returns>是否固定</returns>
        public bool IsAppPinned(string appId)
        {
            return _pinnedApps.ContainsKey(appId) && _pinnedApps[appId];
        }
    }
}