using System;
using System.IO;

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
                var logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [ERROR] {message}";
                if (exception != null)
                {
                    logEntry += $"{Environment.NewLine}Exception: {exception}";
                }
                File.AppendAllText(LogFilePath, logEntry + Environment.NewLine);
            }
            catch
            {
                // 忽略日志写入错误，避免影响主程序
            }
        }
    }
}