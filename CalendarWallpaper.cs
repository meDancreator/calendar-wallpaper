using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Forms = System.Windows.Forms;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace CalendarWallpaper
{
    public class MonthTheme
    {
        public string BackgroundHex { get; set; }
        public string ForegroundHex { get; set; }
        public string LineHex { get; set; }
        public string MutedHex { get; set; }
    }

    [DataContract]
    public class TodoItem : INotifyPropertyChanged
    {
        private string _text;
        private bool _done;

        [DataMember]
        public string Id { get; set; }

        [DataMember]
        public string Text
        {
            get { return _text; }
            set
            {
                if (_text != value)
                {
                    _text = value;
                    OnPropertyChanged("Text");
                }
            }
        }

        [DataMember]
        public bool Done
        {
            get { return _done; }
            set
            {
                if (_done != value)
                {
                    _done = value;
                    OnPropertyChanged("Done");
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(name));
        }
    }

    [DataContract]
    public class AppConfig
    {
        [DataMember]
        public bool BigNumberIsDay { get; set; }

        [DataMember]
        public List<TodoItem> Todos { get; set; }
    }

    public class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        public static void Main(string[] args)
        {
            SetProcessDPIAware();
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try { File.WriteAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log"), e.ExceptionObject.ToString()); } catch { }
            };

            if (args.Length > 0 && args[0] == "--render-only")
            {
                DateTime dt = DateTime.Now;
                if (args.Length > 1) DateTime.TryParse(args[1], out dt);
                var dummyApp = new System.Windows.Application();
                var ctrl = new WallpaperController(dummyApp);
                ctrl.RenderOnly(dt);
                return;
            }

            // Ensure single instance
            bool createdNew;
            using (var mutex = new System.Threading.Mutex(true, "CalendarWallpaperSingleInstanceMutex", out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                var app = new System.Windows.Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += (s, e) =>
                {
                    try { File.WriteAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log"), e.Exception.ToString()); } catch { }
                    e.Handled = false;
                };
                try
                {
                    var controller = new WallpaperController(app);
                    controller.Start();
                    app.Run();
                }
                catch (Exception ex)
                {
                    try { File.WriteAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log"), ex.ToString()); } catch { }
                }
            }
        }
    }

    public class WallpaperController
    {
        private readonly System.Windows.Application _app;
        private readonly string _dataDir;
        private readonly string _configPath;
        private readonly string _wallpaperPath;
        private readonly DispatcherTimer _dayCheckTimer;
        private Forms.NotifyIcon _trayIcon;
        private WallpaperBackgroundWindow _bgWindow;
        private TodoOverlayWindow _overlay;
        private AppConfig _config;
        private DateTime _lastSyncedDate;

        private static readonly Dictionary<int, MonthTheme> Themes = new Dictionary<int, MonthTheme>
        {
            { 1,  new MonthTheme { BackgroundHex = "#8CAEC2", ForegroundHex = "#FFFFFF", LineHex = "#33FFFFFF", MutedHex = "#CCFFFFFF" } }, // January (steel blue)
            { 2,  new MonthTheme { BackgroundHex = "#0D2538", ForegroundHex = "#FFFFFF", LineHex = "#26FFFFFF", MutedHex = "#B3FFFFFF" } }, // February (deep navy)
            { 3,  new MonthTheme { BackgroundHex = "#C8D5C5", ForegroundHex = "#111111", LineHex = "#1F000000", MutedHex = "#99111111" } }, // March (sage)
            { 4,  new MonthTheme { BackgroundHex = "#ECE7DF", ForegroundHex = "#111111", LineHex = "#1F000000", MutedHex = "#99111111" } }, // April (warm stone)
            { 5,  new MonthTheme { BackgroundHex = "#2F4A3E", ForegroundHex = "#F5F3EE", LineHex = "#28FFFFFF", MutedHex = "#B3F5F3EE" } }, // May (forest)
            { 6,  new MonthTheme { BackgroundHex = "#E5B94E", ForegroundHex = "#111111", LineHex = "#1F000000", MutedHex = "#99111111" } }, // June (ochre)
            { 7,  new MonthTheme { BackgroundHex = "#D6CFC7", ForegroundHex = "#111111", LineHex = "#1F000000", MutedHex = "#99111111" } }, // July (sand)
            { 8,  new MonthTheme { BackgroundHex = "#E25835", ForegroundHex = "#111111", LineHex = "#1F000000", MutedHex = "#99111111" } }, // August (terracotta)
            { 9,  new MonthTheme { BackgroundHex = "#3B3942", ForegroundHex = "#F2EFE9", LineHex = "#26FFFFFF", MutedHex = "#B3F2EFE9" } }, // September (charcoal)
            { 10, new MonthTheme { BackgroundHex = "#B85D3B", ForegroundHex = "#FFF9F5", LineHex = "#28FFFFFF", MutedHex = "#CCFFF9F5" } }, // October (burnt sienna)
            { 11, new MonthTheme { BackgroundHex = "#5A1F2B", ForegroundHex = "#F7F2EF", LineHex = "#26FFFFFF", MutedHex = "#B3F7F2EF" } }, // November (burgundy)
            { 12, new MonthTheme { BackgroundHex = "#D6E2F0", ForegroundHex = "#111111", LineHex = "#1E000000", MutedHex = "#99111111" } }, // December (ice blue)
        };

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);
        private const int SPI_SETDESKWALLPAPER = 0x0014;
        private const int SPIF_UPDATEINIFILE = 0x01;
        private const int SPIF_SENDCHANGE = 0x02;

        public WallpaperController(System.Windows.Application app)
        {
            _app = app;
            _dataDir = AppDomain.CurrentDomain.BaseDirectory;
            _configPath = System.IO.Path.Combine(_dataDir, "todos.json");
            _wallpaperPath = System.IO.Path.Combine(_dataDir, "wallpaper_current.png");

            _dayCheckTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(30)
            };
            _dayCheckTimer.Tick += (s, e) => CheckDateSync();
        }

        public void RenderOnly(DateTime dt)
        {
            LoadConfig();
            var theme = GetTheme(dt.Month);
            RenderWallpaperPng(dt, theme);
        }

        public void Start()
        {
            LoadConfig();
            _bgWindow = new WallpaperBackgroundWindow();
            _overlay = new TodoOverlayWindow(_config, SaveConfig);
            SyncForDate(DateTime.Now, force: true);
            _bgWindow.Show();
            _overlay.BgHwnd = new WindowInteropHelper(_bgWindow).Handle;
            _overlay.Show();
            SetupTrayIcon();
            _dayCheckTimer.Start();

            SystemEvents.PowerModeChanged += (s, e) =>
            {
                if (e.Mode == PowerModes.Resume)
                {
                    _app.Dispatcher.BeginInvoke(new Action(() => CheckDateSync()));
                }
            };
            SystemEvents.DisplaySettingsChanged += (s, e) =>
            {
                _app.Dispatcher.BeginInvoke(new Action(() => SyncForDate(DateTime.Now, force: true)));
            };
        }

        private void CheckDateSync()
        {
            var today = DateTime.Today;
            if (today != _lastSyncedDate)
            {
                SyncForDate(DateTime.Now, force: true);
            }
        }

        public static MonthTheme GetTheme(int month)
        {
            MonthTheme t;
            return Themes.TryGetValue(month, out t) ? t : Themes[12];
        }

        private void SyncForDate(DateTime now, bool force)
        {
            if (!force && now.Date == _lastSyncedDate) return;
            _lastSyncedDate = now.Date;

            var theme = GetTheme(now.Month);
            RenderWallpaperPng(now, theme);
            SetDesktopWallpaper(_wallpaperPath);
            _bgWindow.UpdateImage(_wallpaperPath);
            _overlay.ApplyThemeAndPosition(theme);
        }

        private void SetDesktopWallpaper(string imagePath)
        {
            // Ensure Windows WallpaperStyle is "Fill" (10) / TileWallpaper=0
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                {
                    if (key != null)
                    {
                        key.SetValue("WallpaperStyle", "10");
                        key.SetValue("TileWallpaper", "0");
                    }
                }
            }
            catch { }

            SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, imagePath, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }

        private void RenderWallpaperPng(DateTime now, MonthTheme theme)
        {
            int pixelW = Forms.Screen.PrimaryScreen.Bounds.Width;
            int pixelH = Forms.Screen.PrimaryScreen.Bounds.Height;
            if (pixelW <= 0) pixelW = 1920;
            if (pixelH <= 0) pixelH = 1080;

            var bgBrush = new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BackgroundHex));
            var fgBrush = new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.ForegroundHex));
            var lineBrush = new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.LineHex));
            var mutedBrush = new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.MutedHex));
            bgBrush.Freeze(); fgBrush.Freeze(); lineBrush.Freeze(); mutedBrush.Freeze();

            var font = new FontFamily("Helvetica Neue, Helvetica, Arial, Segoe UI");

            int daysInMonth = DateTime.DaysInMonth(now.Year, now.Month);
            var firstDay = new DateTime(now.Year, now.Month, 1);
            var lastDay = new DateTime(now.Year, now.Month, daysInMonth);
            int weekends = CountWeekends(now.Year, now.Month);

            string monthName = now.ToString("MMMM", CultureInfo.InvariantCulture);
            string bigNum = _config.BigNumberIsDay
                ? now.Day.ToString("00", CultureInfo.InvariantCulture)
                : now.Month.ToString("00", CultureInfo.InvariantCulture);

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                // Background
                dc.DrawRectangle(bgBrush, null, new Rect(0, 0, pixelW, pixelH));

                double padX = pixelW * 0.032;
                double rightEdge = pixelW - padX;
                double lineThickness = Math.Max(1.0, pixelH / 1080.0);
                var linePen = new System.Windows.Media.Pen(lineBrush, lineThickness);
                linePen.Freeze();

                // Hairline grid rules matching editorial layout
                double[] ruleYs = new[]
                {
                    pixelH * 0.045,
                    pixelH * 0.262,
                    pixelH * 0.276,
                    pixelH * 0.490,
                    pixelH * 0.506,
                    pixelH * 0.702,
                    pixelH * 0.720,
                    pixelH * 0.945
                };
                foreach (double ry in ruleYs)
                {
                    dc.DrawLine(linePen, new Point(padX, ry), new Point(rightEdge, ry));
                }

                // Top metadata bar
                double metaFontSize = pixelH * 0.0155;
                double metaY = pixelH * 0.055;
                double metaLineGap = metaFontSize * 1.35;

                // Top-Left: Days / Weekends + Today's synced date
                DrawText(dc, string.Format("{0} Days  ·  {1} Weekends", daysInMonth, weekends),
                    font, metaFontSize, fgBrush, padX, metaY, TextAlignment.Left);
                DrawText(dc, now.ToString("dddd, MMM dd", CultureInfo.InvariantCulture),
                    font, metaFontSize, mutedBrush, padX, metaY + metaLineGap, TextAlignment.Left);

                // Top-Center: Begins / Ends (aligned with Column 2 of To-Do)
                double centerX = pixelW * 0.34;
                DrawText(dc, "Begins " + firstDay.ToString("dddd", CultureInfo.InvariantCulture),
                    font, metaFontSize, fgBrush, centerX, metaY, TextAlignment.Left);
                DrawText(dc, "Ends " + lastDay.ToString("dddd", CultureInfo.InvariantCulture),
                    font, metaFontSize, mutedBrush, centerX, metaY + metaLineGap, TextAlignment.Left);

                // Top-Right: Issue MM / YYYY
                DrawText(dc, "Issue " + now.Month.ToString("00", CultureInfo.InvariantCulture),
                    font, metaFontSize, fgBrush, rightEdge, metaY, TextAlignment.Right);
                DrawText(dc, now.Year.ToString(CultureInfo.InvariantCulture),
                    font, metaFontSize, mutedBrush, rightEdge, metaY + metaLineGap, TextAlignment.Right);

                // Giant Month Name
                double monthFontSize = pixelH * 0.195;
                double monthY = pixelH * 0.292;
                DrawText(dc, monthName, font, monthFontSize, fgBrush, padX - (pixelW * 0.005), monthY, TextAlignment.Left);

                // Giant 2-Digit Number (Bottom-Right)
                double numFontSize = pixelH * 0.415;
                double numY = pixelH * 0.530;
                DrawText(dc, bigNum, font, numFontSize, fgBrush, rightEdge + (pixelW * 0.006), numY, TextAlignment.Right);
            }

            var bmp = new RenderTargetBitmap(pixelW, pixelH, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = new FileStream(_wallpaperPath, FileMode.Create, FileAccess.Write, FileShare.Read))
            {
                encoder.Save(fs);
            }
        }

        private static void DrawText(DrawingContext dc, string text, FontFamily font, double size, Brush brush,
            double x, double y, TextAlignment align)
        {
            var tf = new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            var ft = new FormattedText(
                text,
                CultureInfo.InvariantCulture,
                System.Windows.FlowDirection.LeftToRight,
                tf,
                size,
                brush,
                1.0);
            double drawX = align == TextAlignment.Right ? x - ft.Width : x;
            dc.DrawText(ft, new Point(drawX, y));
        }

        private static int CountWeekends(int year, int month)
        {
            int days = DateTime.DaysInMonth(year, month);
            int saturdays = 0;
            for (int d = 1; d <= days; d++)
            {
                var dt = new DateTime(year, month, d);
                if (dt.DayOfWeek == DayOfWeek.Saturday) saturdays++;
            }
            return saturdays;
        }

        private void LoadConfig()
        {
            if (File.Exists(_configPath))
            {
                try
                {
                    using (var fs = File.OpenRead(_configPath))
                    {
                        var ser = new DataContractJsonSerializer(typeof(AppConfig));
                        _config = (AppConfig)ser.ReadObject(fs);
                    }
                }
                catch { }
            }

            if (_config == null)
            {
                _config = new AppConfig
                {
                    BigNumberIsDay = true,
                    Todos = new List<TodoItem>
                    {
                        new TodoItem { Id = Guid.NewGuid().ToString("N"), Text = "Tap here to edit or add tasks", Done = false },
                        new TodoItem { Id = Guid.NewGuid().ToString("N"), Text = "Syncs automatically every day", Done = false }
                    }
                };
                SaveConfig();
            }

            if (_config.Todos == null)
                _config.Todos = new List<TodoItem>();
        }

        private void SaveConfig()
        {
            try
            {
                using (var fs = new FileStream(_configPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    var ser = new DataContractJsonSerializer(typeof(AppConfig));
                    ser.WriteObject(fs, _config);
                }
            }
            catch { }
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon
            {
                Text = "Calendar Wallpaper & To-Do",
                Visible = true,
                Icon = SystemIcons.Application
            };

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Sync Wallpaper Now", null, (s, e) => SyncForDate(DateTime.Now, force: true));
            menu.Items.Add("Toggle Big Number (Month / Day)", null, (s, e) =>
            {
                _config.BigNumberIsDay = !_config.BigNumberIsDay;
                SaveConfig();
                SyncForDate(DateTime.Now, force: true);
            });
            menu.Items.Add(new Forms.ToolStripSeparator());
            var startupItem = new Forms.ToolStripMenuItem("Start with Windows")
            {
                Checked = IsStartupEnabled()
            };
            startupItem.Click += (s, e) =>
            {
                SetStartup(!startupItem.Checked);
                startupItem.Checked = IsStartupEnabled();
            };
            menu.Items.Add(startupItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) =>
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _overlay.Close();
                _bgWindow.Close();
                _app.Shutdown();
            });

            _trayIcon.ContextMenuStrip = menu;
        }

        private static string StartupRegistryValueName { get { return "CalendarWallpaperTodo"; } }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    return key != null && key.GetValue(StartupRegistryValueName) != null;
                }
            }
            catch { return false; }
        }

        private static void SetStartup(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        key.SetValue(StartupRegistryValueName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        key.DeleteValue(StartupRegistryValueName, false);
                    }
                }
            }
            catch { }
        }
    }

    public class WallpaperBackgroundWindow : Window
    {
        private readonly System.Windows.Controls.Image _img;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetTopWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TRANSPARENT = 0x00000020L;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private const long WS_EX_NOACTIVATE = 0x08000000L;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const uint GW_HWNDNEXT = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        public WallpaperBackgroundWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = false;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = false;
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;

            _img = new System.Windows.Controls.Image
            {
                Stretch = Stretch.Fill
            };
            Content = _img;

            StateChanged += (s, e) =>
            {
                if (WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                }
            };
            SourceInitialized += OnSourceInitialized;
        }

        public void UpdateImage(string path)
        {
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;

            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bi.UriSource = new Uri(path, UriKind.Absolute);
            bi.EndInit();
            bi.Freeze();
            _img.Source = bi;
        }

        private IntPtr GetInsertAfterDesktopAnchor(IntPtr selfHwnd)
        {
            IntPtr lastApp = IntPtr.Zero;
            IntPtr cur = GetTopWindow(IntPtr.Zero);
            var sb = new StringBuilder(64);
            while (cur != IntPtr.Zero)
            {
                if (cur != selfHwnd && IsWindowVisible(cur))
                {
                    sb.Clear();
                    GetClassName(cur, sb, sb.Capacity);
                    string cls = sb.ToString();
                    if (cls != "Progman" && cls != "WorkerW" && cls != "Shell_TrayWnd" && cls != "Shell_SecondaryTrayWnd" && cls != "Windows.UI.Core.CoreWindow")
                    {
                        lastApp = cur;
                    }
                }
                cur = GetWindow(cur, GW_HWNDNEXT);
            }
            return lastApp;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            long exStyle = GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr64(hwnd, GWL_EXSTYLE, new IntPtr(exStyle | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE));

            IntPtr anchor = GetInsertAfterDesktopAnchor(hwnd);
            SetWindowPos(hwnd, anchor, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

            var source = HwndSource.FromHwnd(hwnd);
            if (source != null)
            {
                source.AddHook(WndProc);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_WINDOWPOSCHANGING)
            {
                var wp = (WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(WINDOWPOS));
                wp.hwndInsertAfter = GetInsertAfterDesktopAnchor(hwnd);
                Marshal.StructureToPtr(wp, lParam, false);
            }
            return IntPtr.Zero;
        }
    }

    public class TodoOverlayWindow : Window
    {
        private readonly AppConfig _config;
        private readonly Action _saveCallback;
        private readonly ObservableCollection<TodoItem> _items;
        private readonly Grid _gridContainer;
        private readonly Grid _addGrid;
        private readonly System.Windows.Controls.TextBox _newTaskBox;
        private readonly TextBlock _plusGlyph;
        private Brush _fgBrush = System.Windows.Media.Brushes.Black;
        private Brush _mutedBrush = System.Windows.Media.Brushes.Gray;
        public IntPtr BgHwnd { get; set; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetTopWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        private static readonly IntPtr HWND_TOP = IntPtr.Zero;
        private const uint GW_HWNDNEXT = 2;
        private const int GWL_EXSTYLE = -20;
        private const int GWLP_HWNDPARENT = -8;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const int WM_WINDOWPOSCHANGING = 0x0046;

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        public TodoOverlayWindow(AppConfig config, Action saveCallback)
        {
            _config = config;
            _saveCallback = saveCallback;
            _items = new ObservableCollection<TodoItem>(_config.Todos);

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = false;
            StateChanged += (s, e) =>
            {
                if (WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                }
            };

            _gridContainer = new Grid();
            _gridContainer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _gridContainer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < 5; r++)
            {
                _gridContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            }

            _plusGlyph = new TextBlock
            {
                Text = "+",
                FontFamily = new FontFamily("Helvetica Neue, Helvetica, Arial, Segoe UI"),
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center
            };

            _newTaskBox = new System.Windows.Controls.TextBox
            {
                Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Helvetica Neue, Helvetica, Arial, Segoe UI"),
                FontSize = 13.5,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0, 1, 0, 1),
                Text = "Add task..."
            };
            _newTaskBox.GotFocus += (s, e) =>
            {
                if (_newTaskBox.Text == "Add task...")
                {
                    _newTaskBox.Text = "";
                    _newTaskBox.Foreground = _fgBrush;
                }
            };
            _newTaskBox.LostFocus += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_newTaskBox.Text))
                {
                    _newTaskBox.Text = "Add task...";
                    _newTaskBox.Foreground = _mutedBrush;
                }
            };
            _newTaskBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    string val = _newTaskBox.Text.Trim();
                    if (!string.IsNullOrEmpty(val) && val != "Add task...")
                    {
                        AddTodo(val);
                        _newTaskBox.Text = "";
                    }
                    e.Handled = true;
                }
            };

            _addGrid = new Grid
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0)
            };
            _addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            _addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(_plusGlyph, 0);
            _addGrid.Children.Add(_plusGlyph);
            Grid.SetColumn(_newTaskBox, 1);
            _addGrid.Children.Add(_newTaskBox);

            Content = _gridContainer;

            SourceInitialized += OnSourceInitialized;
            RebuildList();
        }

        private IntPtr GetInsertAfterDesktopAnchor(IntPtr selfHwnd)
        {
            IntPtr lastApp = IntPtr.Zero;
            IntPtr cur = GetTopWindow(IntPtr.Zero);
            var sb = new StringBuilder(64);
            while (cur != IntPtr.Zero)
            {
                if (cur != selfHwnd && cur != BgHwnd && IsWindowVisible(cur))
                {
                    sb.Clear();
                    GetClassName(cur, sb, sb.Capacity);
                    string cls = sb.ToString();
                    if (cls != "Progman" && cls != "WorkerW" && cls != "Shell_TrayWnd" && cls != "Shell_SecondaryTrayWnd" && cls != "Windows.UI.Core.CoreWindow")
                    {
                        lastApp = cur;
                    }
                }
                cur = GetWindow(cur, GW_HWNDNEXT);
            }
            return lastApp != IntPtr.Zero ? lastApp : HWND_TOP;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var hwnd = new WindowInteropHelper(this).Handle;

            // Hide from Alt-Tab and Taskbar
            long exStyle = GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr64(hwnd, GWL_EXSTYLE, new IntPtr(exStyle | WS_EX_TOOLWINDOW));

            // Place above desktop wallpaper, below all normal app windows
            IntPtr anchor = GetInsertAfterDesktopAnchor(hwnd);
            SetWindowPos(hwnd, anchor, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

            var source = HwndSource.FromHwnd(hwnd);
            if (source != null)
            {
                source.AddHook(WndProc);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_WINDOWPOSCHANGING)
            {
                var wp = (WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(WINDOWPOS));
                wp.hwndInsertAfter = GetInsertAfterDesktopAnchor(hwnd);
                Marshal.StructureToPtr(wp, lParam, false);
            }
            return IntPtr.Zero;
        }

        public void ApplyThemeAndPosition(MonthTheme theme)
        {
            _fgBrush = new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.ForegroundHex));
            _mutedBrush = new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.MutedHex));
            _fgBrush.Freeze(); _mutedBrush.Freeze();

            _plusGlyph.Foreground = _mutedBrush;
            if (_newTaskBox.Text == "Add task...")
                _newTaskBox.Foreground = _mutedBrush;
            else
                _newTaskBox.Foreground = _fgBrush;
            _newTaskBox.CaretBrush = _fgBrush;

            // Position in the bottom-left 2-column band (from 0.032W to 0.648W, between 0.728H and 0.935H)
            double screenW = SystemParameters.PrimaryScreenWidth;
            double screenH = SystemParameters.PrimaryScreenHeight;
            double workBottom = SystemParameters.WorkArea.Bottom;
            Left = screenW * 0.032;
            Top = screenH * 0.728;
            Width = screenW * 0.616;
            double desiredBottom = Math.Min(screenH * 0.940, workBottom - 4);
            Height = Math.Max(120, desiredBottom - Top);

            RebuildList();
        }

        private void AddTodo(string text)
        {
            var item = new TodoItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Text = text,
                Done = false
            };
            _items.Add(item);
            SyncAndSave();
            RebuildList();
        }

        private void RemoveTodo(TodoItem item)
        {
            _items.Remove(item);
            SyncAndSave();
            RebuildList();
        }

        private void SyncAndSave()
        {
            _config.Todos.Clear();
            foreach (var it in _items) _config.Todos.Add(it);
            _saveCallback();
        }

        private void RebuildList()
        {
            _gridContainer.Children.Clear();
            int maxItems = Math.Min(_items.Count, 10);
            for (int i = 0; i < maxItems; i++)
            {
                var item = _items[i];
                int col = i / 5;
                int rowIdx = i % 5;

                var row = new Grid
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 16, 0)
                };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });

                var checkBtn = new TextBlock
                {
                    Text = item.Done ? "☑" : "☐",
                    FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI"),
                    FontSize = 14,
                    Foreground = item.Done ? _mutedBrush : _fgBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                var captured = item;
                checkBtn.MouseLeftButtonDown += (s, e) =>
                {
                    captured.Done = !captured.Done;
                    SyncAndSave();
                    RebuildList();
                };
                Grid.SetColumn(checkBtn, 0);
                row.Children.Add(checkBtn);

                var tb = new System.Windows.Controls.TextBox
                {
                    Text = item.Text,
                    Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
                    BorderThickness = new Thickness(0),
                    FontFamily = new FontFamily("Helvetica Neue, Helvetica, Arial, Segoe UI"),
                    FontSize = 14,
                    Foreground = item.Done ? _mutedBrush : _fgBrush,
                    CaretBrush = _fgBrush,
                    TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(0)
                };
                tb.TextChanged += (s, e) =>
                {
                    captured.Text = tb.Text;
                    SyncAndSave();
                };
                tb.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Enter)
                    {
                        _newTaskBox.Focus();
                        e.Handled = true;
                    }
                    else if (e.Key == Key.Back && string.IsNullOrEmpty(tb.Text))
                    {
                        RemoveTodo(captured);
                        e.Handled = true;
                    }
                };
                Grid.SetColumn(tb, 1);
                row.Children.Add(tb);

                var delBtn = new TextBlock
                {
                    Text = "×",
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 14,
                    Foreground = _mutedBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Opacity = 0.0
                };
                row.MouseEnter += (s, e) => delBtn.Opacity = 0.85;
                row.MouseLeave += (s, e) => delBtn.Opacity = 0.0;
                delBtn.MouseLeftButtonDown += (s, e) => RemoveTodo(captured);
                Grid.SetColumn(delBtn, 2);
                row.Children.Add(delBtn);

                Grid.SetColumn(row, col);
                Grid.SetRow(row, rowIdx);
                _gridContainer.Children.Add(row);
            }

            if (_items.Count < 10)
            {
                int addIdx = _items.Count;
                int addCol = addIdx / 5;
                int addRow = addIdx % 5;

                Grid.SetColumn(_addGrid, addCol);
                Grid.SetRow(_addGrid, addRow);
                _gridContainer.Children.Add(_addGrid);
            }
        }
    }
}
