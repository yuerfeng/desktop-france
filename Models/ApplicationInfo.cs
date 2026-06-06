using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Media;
using System.IO;
using System.Drawing;
using DesktopFrance.Services;
using System.Runtime.InteropServices;
using System.Collections.Concurrent;
using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using System.Runtime.InteropServices.WindowsRuntime;

namespace DesktopFrance.Models
{
    /// <summary>
    /// 图标原始像素数据（后台线程提取，UI 线程创建 ImageSource）
    /// </summary>
    public class IconRawData
    {
        public byte[] Pixels { get; set; } = Array.Empty<byte>();
        public int Width { get; set; }
        public int Height { get; set; }
    }

    /// <summary>
    /// 应用程序信息模型，包含应用程序的基本信息
    /// </summary>
    public class ApplicationInfo : INotifyPropertyChanged, IEquatable<ApplicationInfo>
    {
        // 添加用于获取文件图标的API声明
        private const uint SHGFI_ICON = 0x100;
        private const uint SHGFI_LARGEICON = 0x0;
        private const uint SHGFI_SMALLICON = 0x1;
        private const uint SHGFI_USEFILEATTRIBUTES = 0x10;
        
        // 静态图标缓存：路径 -> 像素数据（线程安全）
        private static readonly ConcurrentDictionary<string, IconRawData> RawIconCache = new ConcurrentDictionary<string, IconRawData>();
        // UI 层 ImageSource 缓存
        private static readonly ConcurrentDictionary<string, ImageSource> ImageSourceCache = new ConcurrentDictionary<string, ImageSource>();
        
        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbSizeFileInfo, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public IntPtr iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        // GDI API 声明
        [DllImport("user32.dll")]
        private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

        [StructLayout(LayoutKind.Sequential)]
        private struct ICONINFO
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [DllImport("gdi32.dll")]
        private static extern int GetObject(IntPtr hgdiobj, int cbBuffer, ref BITMAP lpvObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP
        {
            public int bmType;
            public int bmWidth;
            public int bmHeight;
            public int bmWidthBytes;
            public ushort bmPlanes;
            public ushort bmBitsPixel;
            public IntPtr bmBits;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("user32.dll")]
        private static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon, int cxWidth, int cyHeight, int istepIfAniCur, IntPtr hbrFlickerFreeDraw, int diFlags);

        private const int DI_NORMAL = 0x0003;

        [DllImport("gdi32.dll")]
        private static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines, byte[] lpvBits, ref BITMAPINFOHEADER lpbmi, uint uUsage);

        private const uint BI_RGB = 0;
        private const uint DIB_RGB_COLORS = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        private string _name = "";
        private string _displayName = "";
        private string _path = "";
        private ImageSource? _icon;
        private string _iconPath = "";
        private bool _isPinned;

        /// <summary>
        /// 应用程序名称
        /// </summary>
        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// 应用程序显示名称（中文）
        /// </summary>
        public string DisplayName
        {
            get => _displayName;
            set
            {
                _displayName = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// 应用程序路径
        /// </summary>
        public string Path
        {
            get => _path;
            set
            {
                _path = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// 应用程序图标
        /// </summary>
        public ImageSource? Icon
        {
            get 
            {
                if (_icon == null && !string.IsNullOrEmpty(_iconPath))
                {
                    if (!ImageSourceCache.TryGetValue(_iconPath, out _icon))
                    {
                        _icon = LoadIconFromFile(_iconPath);
                        if (_icon != null)
                            ImageSourceCache.TryAdd(_iconPath, _icon);
                    }
                }
                return _icon;
            }
            set
            {
                _icon = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// 同步加载图标（在当前线程）
        /// </summary>
        public void LoadIconSync()
        {
            if (_icon != null || string.IsNullOrEmpty(_iconPath))
                return;
            
            // 检查缓存
            if (ImageSourceCache.TryGetValue(_iconPath, out var cached))
            {
                _icon = cached;
                OnPropertyChanged(nameof(Icon));
                return;
            }
            
            // 提取图标
            var rawData = ExtractIconFromFile(_iconPath);
            if (rawData != null)
            {
                var imageSource = CreateImageSourceFromRawData(rawData).GetAwaiter().GetResult();
                if (imageSource != null)
                {
                    _icon = imageSource;
                    ImageSourceCache.TryAdd(_iconPath, imageSource);
                    OnPropertyChanged(nameof(Icon));
                }
            }
        }

        /// <summary>
        /// 应用程序图标路径
        /// </summary>
        public string IconPath
        {
            get => _iconPath;
            set
            {
                _iconPath = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// 是否固定到首页
        /// </summary>
        public bool IsPinned
        {
            get => _isPinned;
            set
            {
                _isPinned = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        
        /// <summary>
        /// 判断两个ApplicationInfo对象是否相等
        /// </summary>
        public bool Equals(ApplicationInfo? other)
        {
            if (other == null) return false;
            return string.Equals(_path, other._path, StringComparison.OrdinalIgnoreCase);
        }
        
        public override bool Equals(object? obj)
        {
            return Equals(obj as ApplicationInfo);
        }
        
        public override int GetHashCode()
        {
            return _path?.GetHashCode() ?? 0;
        }
        
        /// <summary>
        /// 将 System.Drawing.Icon 转换为像素数据（可在后台线程调用）
        /// </summary>
        private static IconRawData? ExtractIconRawData(System.Drawing.Icon icon)
        {
            try
            {
                using (var bitmap = icon.ToBitmap())
                {
                    var rect = new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height);
                    var bitmapData = bitmap.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly,
                        System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    try
                    {
                        int byteCount = bitmapData.Stride * bitmap.Height;
                        byte[] pixels = new byte[byteCount];
                        Marshal.Copy(bitmapData.Scan0, pixels, 0, byteCount);
                        return new IconRawData { Pixels = pixels, Width = bitmap.Width, Height = bitmap.Height };
                    }
                    finally
                    {
                        bitmap.UnlockBits(bitmapData);
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.LogError("提取图标像素数据时出错", ex);
                return null;
            }
        }

        /// <summary>
        /// 将像素数据转换为 WinUI 3 ImageSource（必须在 UI 线程调用）
        /// </summary>
        public static async Task<ImageSource?> CreateImageSourceFromRawData(IconRawData rawData)
        {
            try
            {
                LoggingService.Log($"创建WriteableBitmap: {rawData.Width}x{rawData.Height}, {rawData.Pixels?.Length ?? 0} bytes");
                
                // 使用 WriteableBitmap 替代 SoftwareBitmapSource，更稳定
                var bitmap = new WriteableBitmap(rawData.Width, rawData.Height);
                
                // 获取像素缓冲区
                using (var stream = bitmap.PixelBuffer.AsStream())
                {
                    await stream.WriteAsync(rawData.Pixels!, 0, rawData.Pixels!.Length);
                }
                
                // 请求更新
                bitmap.Invalidate();
                
                LoggingService.Log("WriteableBitmap创建成功");
                return bitmap;
            }
            catch (Exception ex)
            {
                LoggingService.LogError("从像素数据创建ImageSource时出错", ex);
                return null;
            }
        }
        
        /// <summary>
        /// 在后台线程提取图标像素数据（使用 STA 线程，因为 SHGetFileInfo 需要）
        /// </summary>
        public Task<IconRawData?> ExtractIconDataAsync()
        {
            if (!string.IsNullOrEmpty(_iconPath) && RawIconCache.TryGetValue(_iconPath, out var cached))
                return Task.FromResult<IconRawData?>(cached);

            // SHGetFileInfo 需要 STA 线程
            var tcs = new TaskCompletionSource<IconRawData?>();
            var thread = new Thread(() =>
            {
                try
                {
                    IconRawData? result = null;
                    if (!string.IsNullOrEmpty(_iconPath))
                    {
                        if (!RawIconCache.TryGetValue(_iconPath, out result))
                        {
                            result = ExtractIconFromFile(_iconPath);
                            if (result != null)
                                RawIconCache.TryAdd(_iconPath, result);
                        }
                    }
                    tcs.SetResult(result);
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            return tcs.Task;
        }
        
        /// <summary>
        /// 从文件提取图标像素数据（使用 WinRT API，避免 System.Drawing/GDI+）
        /// </summary>
        private static IconRawData? ExtractIconFromFile(string filePath)
        {
            try
            {
                LoggingService.Log($"ExtractIconFromFile: 开始处理 {filePath}");
                if (!File.Exists(filePath))
                {
                    LoggingService.Log($"ExtractIconFromFile: 文件不存在 {filePath}");
                    return null;
                }

                // 使用 SHGetFileInfo 获取图标句柄（在 STA 线程上）
                var shinfo = new SHFILEINFO();
                uint flags = SHGFI_ICON | SHGFI_LARGEICON;
                
                LoggingService.Log($"ExtractIconFromFile: 调用 SHGetFileInfo");
                var result = SHGetFileInfo(filePath, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);
                
                if (result == IntPtr.Zero || shinfo.hIcon == IntPtr.Zero)
                {
                    LoggingService.Log($"ExtractIconFromFile: SHGetFileInfo 失败");
                    return null;
                }

                LoggingService.Log($"ExtractIconFromFile: SHGetFileInfo 成功，hIcon={shinfo.hIcon}");
                
                try
                {
                    // 直接使用 GDI API 提取像素，避免 System.Drawing.Icon
                    return ExtractPixelsFromHIcon(shinfo.hIcon);
                }
                finally
                {
                    DestroyIcon(shinfo.hIcon);
                    LoggingService.Log($"ExtractIconFromFile: 销毁句柄完成");
                }
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"提取图标失败: {filePath}", ex);
            }
            return null;
        }

        /// <summary>
        /// 从 HICON 句柄直接提取像素数据（纯 GDI，避免 System.Drawing.Icon 包装）
        /// </summary>
        private static IconRawData? ExtractPixelsFromHIcon(IntPtr hIcon)
        {
            // 获取图标信息
            var iconInfo = new ICONINFO();
            if (!GetIconInfo(hIcon, out iconInfo))
            {
                LoggingService.Log("GetIconInfo 失败");
                return null;
            }

            try
            {
                // 获取位图信息
                var bitmap = new BITMAP();
                GetObject(iconInfo.hbmColor, Marshal.SizeOf<BITMAP>(), ref bitmap);

                int width = bitmap.bmWidth;
                int height = bitmap.bmHeight;
                
                LoggingService.Log($"ExtractPixelsFromHIcon: {width}x{height}");

                // 创建兼容的 DC 和 DIB
                IntPtr hdcScreen = GetDC(IntPtr.Zero);
                IntPtr hdcMem = CreateCompatibleDC(hdcScreen);
                IntPtr hBitmap = CreateCompatibleBitmap(hdcScreen, width, height);
                IntPtr hOldBitmap = SelectObject(hdcMem, hBitmap);

                try
                {
                    // 绘制图标到位图
                    DrawIconEx(hdcMem, 0, 0, hIcon, width, height, 0, IntPtr.Zero, DI_NORMAL);

                    // 获取像素数据
                    var bi = new BITMAPINFOHEADER();
                    bi.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
                    bi.biWidth = width;
                    bi.biHeight = -height; // 自上而下
                    bi.biPlanes = 1;
                    bi.biBitCount = 32;
                    bi.biCompression = BI_RGB;

                    byte[] pixels = new byte[width * height * 4];
                    GetDIBits(hdcMem, hBitmap, 0, (uint)height, pixels, ref bi, DIB_RGB_COLORS);

                    // 转换 BGRA 到 BGRA（已经是正确格式）
                    return new IconRawData { Pixels = pixels, Width = width, Height = height };
                }
                finally
                {
                    SelectObject(hdcMem, hOldBitmap);
                    DeleteObject(hBitmap);
                    DeleteDC(hdcMem);
                    ReleaseDC(IntPtr.Zero, hdcScreen);
                }
            }
            finally
            {
                DeleteObject(iconInfo.hbmColor);
                DeleteObject(iconInfo.hbmMask);
            }
        }

        /// <summary>
        /// 同步获取 Icon（保留兼容）
        /// </summary>
        private ImageSource? LoadIconFromFile(string filePath)
        {
            try
            {
                if (ImageSourceCache.TryGetValue(filePath, out ImageSource? cached))
                    return cached;

                var rawData = ExtractIconFromFile(filePath);
                if (rawData != null)
                {
                    var source = CreateImageSourceFromRawData(rawData).GetAwaiter().GetResult();
                    if (source != null)
                        ImageSourceCache.TryAdd(filePath, source);
                    return source;
                }
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"加载图标失败: {filePath}", ex);
            }
            return null;
        }
        
        /// <summary>
        /// 从快捷方式获取目标路径（静态版本，可在后台线程调用）
        /// </summary>
        private static string? GetTargetPathFromShortcutStatic(string shortcutPath)
        {
            try
            {
                var content = File.ReadAllText(shortcutPath, System.Text.Encoding.Unicode);
                var regex = new System.Text.RegularExpressions.Regex(@"[A-Z]:\\.*?\.exe", 
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var matches = regex.Matches(content);
                if (matches.Count > 0)
                    return matches[0].Value;
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"解析快捷方式失败: {shortcutPath}", ex);
            }
            return null;
        }
        
        /// <summary>
        /// 从快捷方式获取目标路径（实例方法，保留兼容）
        /// </summary>
        private string? GetTargetPathFromShortcut(string shortcutPath)
        {
            try
            {
                var content = File.ReadAllText(shortcutPath, System.Text.Encoding.Unicode);
                var regex = new System.Text.RegularExpressions.Regex(@"[A-Z]:\\.*?\.exe", 
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var matches = regex.Matches(content);
                
                if (matches.Count > 0)
                {
                    return matches[0].Value;
                }
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"解析快捷方式失败: {shortcutPath}", ex);
            }
            
            return null;
        }
    }
}
