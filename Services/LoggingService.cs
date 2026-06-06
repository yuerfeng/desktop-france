using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopFrance.Services
{
    /// <summary>
    /// 日志服务，用于将日志写入文件
    /// </summary>
    public static class LoggingService
    {
        // 添加日志启用开关，默认关闭日志
        private static bool _isLoggingEnabled = false;
        
        private static readonly string LogFilePath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            $"log_{DateTime.Now:yyyyMMdd}.txt");

        static LoggingService()
        {
            // 日志目录即 exe 所在目录，无需额外创建
        }
        
        /// <summary>
        /// 设置是否启用日志记录
        /// </summary>
        /// <param name="enabled">是否启用日志</param>
        public static void SetLoggingEnabled(bool enabled)
        {
            _isLoggingEnabled = enabled;
        }

        /// <summary>
        /// 写入日志信息
        /// </summary>
        /// <param name="message">日志消息</param>
        public static void Log(string message)
        {
            // 如果日志未启用，则直接返回
            if (!_isLoggingEnabled)
                return;
                
            try
            {
                var logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}";
                File.AppendAllText(LogFilePath, logEntry + Environment.NewLine);
            }
            catch
            {
                // 忽略日志写入错误，避免影响主程序 
            }
        }

        /// <summary>
        /// 写入错误日志
        /// </summary>
        /// <param name="message">错误消息</param>
        /// <param name="exception">异常对象</param>
        public static void LogError(string message, Exception? exception = null)
        {
            // 如果日志未启用，则直接返回
            if (!_isLoggingEnabled)
                return;
                
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [ERROR] {message}");
                
                if (exception != null)
                {
                    sb.AppendLine($"  Type: {exception.GetType().FullName}");
                    sb.AppendLine($"  Message: {exception.Message}");
                    sb.AppendLine($"  HResult: 0x{exception.HResult:X8}");
                    sb.AppendLine($"  Source: {exception.Source}");
                    sb.AppendLine($"  StackTrace:\n{exception.StackTrace}");
                    
                    // WinRT 异常 Data 字典中常有额外信息
                    if (exception.Data.Count > 0)
                    {
                        sb.AppendLine("  Data:");
                        foreach (System.Collections.DictionaryEntry entry in exception.Data)
                        {
                            sb.AppendLine($"    {entry.Key} = {entry.Value}");
                        }
                    }
                    
                    // 遍历 InnerException 链
                    var inner = exception.InnerException;
                    int depth = 1;
                    while (inner != null)
                    {
                        sb.AppendLine($"  InnerException #{depth}:");
                        sb.AppendLine($"    Type: {inner.GetType().FullName}");
                        sb.AppendLine($"    Message: {inner.Message}");
                        sb.AppendLine($"    HResult: 0x{inner.HResult:X8}");
                        sb.AppendLine($"    StackTrace:\n{inner.StackTrace}");
                        if (inner.Data.Count > 0)
                        {
                            sb.AppendLine("    Data:");
                            foreach (System.Collections.DictionaryEntry entry in inner.Data)
                            {
                                sb.AppendLine($"      {entry.Key} = {entry.Value}");
                            }
                        }
                        inner = inner.InnerException;
                        depth++;
                    }
                }
                
                File.AppendAllText(LogFilePath, sb.ToString() + Environment.NewLine);
            }
            catch
            {
                // 忽略日志写入错误，避免影响主程序
            }
        }
        
        /// <summary>
        /// 记录运行环境诊断信息
        /// </summary>
        public static void LogEnvironmentInfo()
        {
            if (!_isLoggingEnabled) return;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("=== Environment Info ===");
                sb.AppendLine($"  BaseDirectory: {AppDomain.CurrentDomain.BaseDirectory}");
                sb.AppendLine($"  RuntimeVersion: {RuntimeInformation.FrameworkDescription}");
                sb.AppendLine($"  OS: {RuntimeInformation.OSDescription}");
                sb.AppendLine($"  ProcessArch: {RuntimeInformation.ProcessArchitecture}");
                sb.AppendLine($"  IsSelfContained: {System.IO.File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "coreclr.dll"))}");
                sb.AppendLine($"  WorkingDirectory: {Environment.CurrentDirectory}");
                
                // 检查关键文件
                var basePath = AppDomain.CurrentDomain.BaseDirectory;
                var keyFiles = new[] { "App.xbf", "MainWindow.xbf", "DesktopFrance.WinUI3.dll",
                    "Microsoft.WindowsAppRuntime.Bootstrap.dll", "coreclr.dll" };
                sb.AppendLine("  Key files:");
                foreach (var f in keyFiles)
                {
                    var fullPath = Path.Combine(basePath, f);
                    sb.AppendLine($"    {f}: {(File.Exists(fullPath) ? "EXISTS" : "MISSING")}");
                }
                
                Log(sb.ToString());
            }
            catch { }
        }
    }
}