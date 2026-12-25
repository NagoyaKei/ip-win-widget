using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("IP Widget")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace IpWidget
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool isFirstInstance;
            using (new Mutex(true, "IpWidget.SingleInstance", out isFirstInstance))
            {
                if (isFirstInstance)
                {
                    var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    application.Startup += (sender, args) => new TaskbarWidget().Start();
                    application.Run();
                }
            }
        }
    }

    internal sealed class IpInfo
    {
        public string Ip { get; set; }
        public string Country { get; set; }
        public string CountryCode { get; set; }
        public string City { get; set; }
        public string Type { get; set; }
        public Flag Flag { get; set; }
        public Connection Connection { get; set; }
    }

    internal sealed class Flag
    {
        public string Image { get; set; }
        public string Emoji { get; set; }
        public string EmojiUnicode { get; set; }
    }
    
    internal sealed class Connection
    {
        public string Organization { get; set; }
        public string Provider { get; set; }
    }

    internal static class IpInfoClient
    {
        private const string Url = "https://ipwho.is/?lang=ru&fields=success,message,ip,country,city,country_code,flag,connection,type";
        private const int TimeoutMs = 10000;

        public static IpInfo Load()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            try
            {
                return Request(true);
            }
            catch (WebException e)
            {
                if (e.Response != null)
                {
                    throw;
                }
                return Request(false);
            }
        }

        private static IpInfo Request(bool ipv4Only)
        {
            var request = (HttpWebRequest)WebRequest.Create(Url);
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            // A reused connection would keep reporting the old address after a VPN switch.
            request.KeepAlive = false;
            request.ServicePoint.BindIPEndPointDelegate = ipv4Only ? RejectIpv6 : (BindIPEndPoint)null;

            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
            {
                return Parse(reader.ReadToEnd());
            }
        }

        private static IPEndPoint RejectIpv6(ServicePoint servicePoint, IPEndPoint remote, int retryCount)
        {
            if (remote.AddressFamily == AddressFamily.InterNetworkV6)
            {
                // Throwing makes ServicePoint move on to the next resolved address.
                throw new InvalidOperationException("IPv4 is preferred");
            }
            return null;
        }

        private static IpInfo Parse(string json)
        {
            var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            if (data == null || !true.Equals(GetValue(data, "success")))
            {
                throw new InvalidDataException("Unexpected response: " + json);
            }
            return new IpInfo
            {
                Ip = GetText(data, "ip"),
                Country = GetText(data, "country"),
                CountryCode = GetValue(data, "country_code") as string,
                City = GetText(data, "city"),
                Flag = ParseFlag(GetValue(data, "flag") as Dictionary<string, object>),
                Connection = ParseConnection(GetValue(data, "connection") as Dictionary<string, object>)
            };
        }

        private static Flag ParseFlag(Dictionary<string, object> data)
        {
            if (data == null)
            {
                return null;
            }
            return new Flag
            {
                Image = GetValue(data, "img") as string,
                Emoji = GetValue(data, "emoji") as string,
                EmojiUnicode = GetValue(data, "emoji_unicode") as string
            };
        }

        private static Connection ParseConnection(Dictionary<string, object> data)
        {
            if (data == null)
            {
                return null;
            }
            return new Connection { Organization = GetValue(data, "org") as string, Provider = GetValue(data, "isp") as string };
        }

        private static object GetValue(Dictionary<string, object> data, string key)
        {
            object value;
            return data.TryGetValue(key, out value) ? value : null;
        }

        private static string GetText(Dictionary<string, object> data, string key)
        {
            var text = GetValue(data, key) as string;
            return string.IsNullOrEmpty(text) ? "не определено" : text;
        }
    }

    internal sealed class RemoteImage
    {
        private const int TimeoutMs = 10000;

        private readonly string urlFormat;
        private string loadedKey;
        private ImageSource source;

        public RemoteImage(string urlFormat)
        {
            this.urlFormat = urlFormat;
        }

        public bool IsLoaded(string key)
        {
            return key == loadedKey;
        }

        public ImageSource Get(string key)
        {
            return IsLoaded(key) ? source : null;
        }

        public async Task Load(string key)
        {
            source = null;
            loadedKey = null;
            if (string.IsNullOrEmpty(key))
            {
                return;
            }
            var url = string.Format(urlFormat, Uri.EscapeDataString(key.ToLowerInvariant()));
            source = await Task.Run(() => TryDownload(url));
            if (source != null)
            {
                loadedKey = key;
            }
        }

        private static ImageSource TryDownload(string url)
        {
            try
            {
                return Download(url);
            }
            catch (WebException)
            {
            }
            catch (IOException)
            {
            }
            catch (NotSupportedException)
            {
            }
            return null;
        }

        private static ImageSource Download(string url)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            // A reused connection would be dead after a VPN switch.
            request.KeepAlive = false;
            using (var response = request.GetResponse())
            using (var content = new MemoryStream())
            {
                response.GetResponseStream().CopyTo(content);
                content.Position = 0;
                return BitmapFrame.Create(content, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
        }
    }

    internal static class SpeedMeter
    {
        private const string Url = "https://speed.cloudflare.com/__down?bytes=10000000";
        private const int ConnectionCount = 6;
        private const int TimeoutMs = 10000;
        private const int BufferSize = 65536;
        // TCP needs time to reach the full speed of the channel, so the beginning is not counted.
        private static readonly TimeSpan WarmUp = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(1.5);

        public static double MeasureMbps()
        {
            var requests = Enumerable.Range(0, ConnectionCount).Select(i => CreateRequest()).ToList();
            try
            {
                var responses = Task.WhenAll(requests.Select(request => RunBlocking(() => request.GetResponse()))).GetAwaiter().GetResult();
                return MeasureMbps(responses);
            }
            finally
            {
                // Closing a response that is not read to the end could wait for the rest of it.
                requests.ForEach(request => request.Abort());
            }
        }

        private static HttpWebRequest CreateRequest()
        {
            var request = (HttpWebRequest)WebRequest.Create(Url);
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            request.KeepAlive = false;
            request.ServicePoint.ConnectionLimit = ConnectionCount;
            return request;
        }

        private static double MeasureMbps(WebResponse[] responses)
        {
            long total = 0;
            var stopwatch = Stopwatch.StartNew();
            var downloads = responses.Select(response => RunBlocking(() => Read(response, count => Interlocked.Add(ref total, count)))).ToArray();
            var startTime = TimeSpan.Zero;
            long startTotal = 0;
            // The measurement ends with the first finished download, because the rest would not fill the channel.
            if (Task.WaitAny(downloads, WarmUp) < 0)
            {
                startTime = stopwatch.Elapsed;
                startTotal = Interlocked.Read(ref total);
                Task.WaitAny(downloads, MaxDuration);
            }
            var seconds = (stopwatch.Elapsed - startTime).TotalSeconds;
            var bytes = Interlocked.Read(ref total) - startTotal;
            var failed = downloads.FirstOrDefault(download => download.IsFaulted);
            if (failed != null)
            {
                failed.GetAwaiter().GetResult();
            }
            return bytes * 8 / 1e6 / seconds;
        }

        private static bool Read(WebResponse response, Action<int> onRead)
        {
            var stream = response.GetResponseStream();
            var buffer = new byte[BufferSize];
            int count;
            while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                onRead(count);
            }
            return true;
        }

        private static Task<T> RunBlocking<T>(Func<T> function)
        {
            return Task.Factory.StartNew(function, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
    }

    internal static class Settings
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "IpWidget";

        private static string RunCommand
        {
            get { return "\"" + Assembly.GetExecutingAssembly().Location + "\""; }
        }

        public static bool IsAutostartEnabled()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                return RunCommand.Equals(key.GetValue(RunValueName) as string, StringComparison.OrdinalIgnoreCase);
            }
        }

        public static void SetAutostart(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled)
                {
                    key.SetValue(RunValueName, RunCommand);
                }
                else
                {
                    key.DeleteValue(RunValueName, false);
                }
            }
        }
    }

    internal sealed class WidgetOptions
    {
        private const string Key = @"HKEY_CURRENT_USER\Software\IpWidget";

        public bool ShowIp { get; set; }
        public bool ShowSpeed { get; set; }
        public bool ShowCountry { get; set; }
        public bool ShowCity { get; set; }
        public bool ShowFlag { get; set; }
        public bool ShowProvider { get; set; }

        public static WidgetOptions Load()
        {
            return new WidgetOptions
            {
                ShowIp = LoadValue("ShowIp"),
                ShowSpeed = LoadValue("ShowSpeed"),
                ShowCountry = LoadValue("ShowCountry"),
                ShowCity = LoadValue("ShowCity"),
                ShowFlag = LoadValue("ShowFlag"),
                ShowProvider = LoadValue("ShowProvider")
            };
        }

        public void Save()
        {
            SaveValue("ShowIp", ShowIp);
            SaveValue("ShowSpeed", ShowSpeed);
            SaveValue("ShowCountry", ShowCountry);
            SaveValue("ShowCity", ShowCity);
            SaveValue("ShowFlag", ShowFlag);
            SaveValue("ShowProvider", ShowProvider);
        }

        private static bool LoadValue(string name)
        {
            return !0.Equals(Registry.GetValue(Key, name, 1));
        }

        private static void SaveValue(string name, bool value)
        {
            Registry.SetValue(Key, name, value ? 1 : 0);
        }
    }

    internal sealed class OptionsWindow : Window
    {
        private readonly WidgetOptions options = WidgetOptions.Load();
        private readonly Action onChanged;
        private readonly StackPanel panel = new StackPanel { Margin = new Thickness(16) };

        public OptionsWindow(Action onChanged)
        {
            this.onChanged = onChanged;
            Title = "Настройки IP Widget";
            Width = 300;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Content = panel;
            AddOption("Показывать IP", options.ShowIp, value => options.ShowIp = value);
            AddOption("Показывать скорость", options.ShowSpeed, value => options.ShowSpeed = value);
            AddOption("Показывать страну", options.ShowCountry, value => options.ShowCountry = value);
            AddOption("Показывать город", options.ShowCity, value => options.ShowCity = value);
            AddOption("Показывать флаг", options.ShowFlag, value => options.ShowFlag = value);
            AddOption("Показывать провайдера", options.ShowProvider, value => options.ShowProvider = value);
        }

        private void AddOption(string text, bool isChecked, Action<bool> setValue)
        {
            var checkBox = new CheckBox { Content = text, IsChecked = isChecked, Margin = new Thickness(0, 0, 0, 8) };
            checkBox.Checked += (sender, args) => Apply(() => setValue(true));
            checkBox.Unchecked += (sender, args) => Apply(() => setValue(false));
            panel.Children.Add(checkBox);
        }

        private void Apply(Action change)
        {
            change();
            options.Save();
            onChanged();
        }
    }

    internal sealed class TaskbarHost
    {
        private const int WmMouseActivate = 0x0021;
        private const int WmRightButtonUp = 0x0205;
        private const int MaNoActivate = 3;
        private const int WsChild = 0x40000000;
        private const int WsVisible = 0x10000000;
        private const int WsClipSiblings = 0x04000000;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpShowWindow = 0x0040;
        private const uint SwpHideWindow = 0x0080;
        private const uint SwpAsync = 0x4000;

        private readonly FrameworkElement content;
        private readonly Action onRightClick;
        private HwndSource source;
        private IntPtr taskbar;
        private IntPtr buttons;
        private IntPtr tray;

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public int Width
            {
                get { return Right - Left; }
            }

            public int Height
            {
                get { return Bottom - Top; }
            }
        }

        public TaskbarHost(FrameworkElement content, Action onRightClick)
        {
            this.content = content;
            this.onRightClick = onRightClick;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        public void Update()
        {
            if ((source == null || source.IsDisposed) && !TryAttach())
            {
                return;
            }
            Rect taskbarRect, buttonsRect, trayRect;
            if (!GetWindowRect(taskbar, out taskbarRect) || !GetWindowRect(buttons, out buttonsRect) || !GetWindowRect(tray, out trayRect))
            {
                return;
            }
            if (taskbarRect.Height > taskbarRect.Width)
            {
                SetWindowPos(source.Handle, IntPtr.Zero, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoZOrder | SwpNoActivate | SwpHideWindow);
                return;
            }
            // Measuring with an unlimited height makes WPF arrange the content by its own height, at the top.
            content.MinHeight = taskbarRect.Height / source.CompositionTarget.TransformToDevice.M22;
            var width = MeasureWidth();
            var left = trayRect.Left - width;
            ResizeButtons(taskbarRect, buttonsRect, left);
            PlaceWidget(left - taskbarRect.Left, width, taskbarRect.Height);
        }

        public void Detach()
        {
            if (source == null || source.IsDisposed)
            {
                return;
            }
            source.Dispose();
            Rect taskbarRect, buttonsRect, trayRect;
            if (GetWindowRect(taskbar, out taskbarRect) && GetWindowRect(buttons, out buttonsRect) && GetWindowRect(tray, out trayRect)
                && taskbarRect.Width > taskbarRect.Height)
            {
                ResizeButtons(taskbarRect, buttonsRect, trayRect.Left);
            }
        }

        private bool TryAttach()
        {
            taskbar = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
            if (taskbar == IntPtr.Zero)
            {
                return false;
            }
            buttons = FindWindowEx(taskbar, IntPtr.Zero, "ReBarWindow32", null);
            tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            if (buttons == IntPtr.Zero || tray == IntPtr.Zero)
            {
                return false;
            }
            source = new HwndSource(new HwndSourceParameters("IP Widget")
            {
                ParentWindow = taskbar,
                WindowStyle = WsChild | WsVisible | WsClipSiblings,
                UsesPerPixelTransparency = true,
                Width = 1,
                Height = 1
            });
            source.AddHook(HandleMessage);
            source.RootVisual = content;
            return true;
        }

        private IntPtr HandleMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == WmMouseActivate)
            {
                // An activated taskbar takes the focus back from the menu and closes it.
                handled = true;
                return new IntPtr(MaNoActivate);
            }
            if (message == WmRightButtonUp)
            {
                // Otherwise the click is passed to the taskbar, which opens its own menu.
                handled = true;
                onRightClick();
            }
            return IntPtr.Zero;
        }

        private int MeasureWidth()
        {
            content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return (int)Math.Ceiling(content.DesiredSize.Width * source.CompositionTarget.TransformToDevice.M11);
        }

        private void ResizeButtons(Rect taskbarRect, Rect buttonsRect, int right)
        {
            if (buttonsRect.Right != right)
            {
                var x = buttonsRect.Left - taskbarRect.Left;
                var y = buttonsRect.Top - taskbarRect.Top;
                SetWindowPos(buttons, IntPtr.Zero, x, y, right - buttonsRect.Left, buttonsRect.Height, SwpNoZOrder | SwpNoActivate | SwpAsync);
            }
        }

        private void PlaceWidget(int x, int width, int height)
        {
            SetWindowPos(source.Handle, IntPtr.Zero, x, 0, width, height, SwpNoActivate | SwpShowWindow);
        }
    }

    // The thread of a window inside the taskbar shares its input queue with Explorer, which takes the activation back
    // and closes the menu right after it opens. A separate thread is not affected.
    internal sealed class WidgetMenu
    {
        private readonly Func<IpInfo> getInfo;
        private readonly Action refresh;
        private readonly Action applyOptions;
        private readonly Action exit;
        private readonly ManualResetEventSlim isReady = new ManualResetEventSlim();
        private Dispatcher dispatcher;
        private ContextMenu menu;
        private OptionsWindow optionsWindow;

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        public WidgetMenu(Func<IpInfo> getInfo, Action refresh, Action applyOptions, Action exit)
        {
            this.getInfo = getInfo;
            this.refresh = refresh;
            this.applyOptions = applyOptions;
            this.exit = exit;
            var thread = new Thread(Run) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        public void Open()
        {
            isReady.Wait();
            dispatcher.BeginInvoke(new Action(() => menu.IsOpen = true));
        }

        private void Run()
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            menu = CreateMenu();
            isReady.Set();
            Dispatcher.Run();
        }

        private ContextMenu CreateMenu()
        {
            var copyItem = CreateMenuItem("Копировать IP", CopyIp);
            var autostartItem = new MenuItem { Header = "Запускать вместе с Windows", IsCheckable = true };
            autostartItem.Click += (sender, args) => Settings.SetAutostart(autostartItem.IsChecked);

            var contextMenu = new ContextMenu { Placement = PlacementMode.MousePoint };
            contextMenu.Items.Add(CreateMenuItem("Обновить", refresh));
            contextMenu.Items.Add(copyItem);
            contextMenu.Items.Add(autostartItem);
            contextMenu.Items.Add(CreateMenuItem("Настройки...", OpenOptions));
            contextMenu.Items.Add(new Separator());
            contextMenu.Items.Add(CreateMenuItem("Выход", exit));
            contextMenu.Opened += (sender, args) =>
            {
                copyItem.IsEnabled = getInfo() != null;
                autostartItem.IsChecked = Settings.IsAutostartEnabled();
                // Without the foreground and the focus the menu would not close on a click outside of it or on Esc.
                SetForegroundWindow(((HwndSource)PresentationSource.FromVisual(contextMenu)).Handle);
                contextMenu.Focus();
            };
            return contextMenu;
        }

        private void CopyIp()
        {
            var info = getInfo();
            if (info != null)
            {
                Clipboard.SetDataObject(info.Ip);
            }
        }

        private void OpenOptions()
        {
            if (optionsWindow == null)
            {
                optionsWindow = new OptionsWindow(applyOptions);
                optionsWindow.Closed += (sender, args) => optionsWindow = null;
                optionsWindow.Show();
            }
            optionsWindow.Activate();
        }

        private static MenuItem CreateMenuItem(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (sender, args) => action();
            return item;
        }
    }

    internal sealed class TaskbarWidget
    {
        private const double FlagHeight = 9;
        private const int MaxProviderLength = 20;
        private const string ThemeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private static readonly TimeSpan LayoutInterval = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan NetworkSettleDelay = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan DefaultSpeedPause = TimeSpan.FromHours(1);
        private const int TooManyRequests = 429;

        private readonly TextBlock ipText = new TextBlock { FontSize = 12 };
        private readonly TextBlock placeText = new TextBlock { FontSize = 11 };
        private readonly DispatcherTimer layoutTimer = new DispatcherTimer { Interval = LayoutInterval };
        private readonly DispatcherTimer refreshTimer = new DispatcherTimer();
        private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        // The flag from ipwho.is is an SVG, which WPF cannot show.
        private readonly RemoteImage flag = new RemoteImage("https://flagcdn.com/w40/{0}.png");
        private readonly TaskbarHost host;
        private volatile IpInfo currentInfo;
        private WidgetOptions options = WidgetOptions.Load();
        private string status;
        private string measuredIp;
        private string speed;
        private string pausedIp;
        private DateTime speedPauseEnd;
        private bool isLoading;
        private bool isReloadRequested;

        public TaskbarWidget()
        {
            var menu = new WidgetMenu(
                () => currentInfo,
                () => dispatcher.BeginInvoke(new Action(Refresh)),
                () => dispatcher.BeginInvoke(new Action(ApplyOptions)),
                () => dispatcher.BeginInvoke(new Action(Exit)));
            host = new TaskbarHost(CreateContent(), menu.Open);
            layoutTimer.Tick += (sender, args) => UpdateLayout();
            refreshTimer.Tick += (sender, args) => Refresh();
        }

        public void Start()
        {
            NetworkChange.NetworkAddressChanged += OnNetworkChanged;
            ShowStatus("Загрузка...");
            layoutTimer.Start();
            Refresh();
        }

        private void Exit()
        {
            NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
            layoutTimer.Stop();
            refreshTimer.Stop();
            host.Detach();
            Application.Current.Shutdown();
        }

        private void ApplyOptions()
        {
            options = WidgetOptions.Load();
            Render();
            if ((options.ShowSpeed && measuredIp == null && !IsSpeedPaused(currentInfo)) || (currentInfo != null && IsFlagMissing(currentInfo)))
            {
                ScheduleRefresh(TimeSpan.Zero);
            }
        }

        private FrameworkElement CreateContent()
        {
            var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(ipText);
            panel.Children.Add(placeText);
            return new Border
            {
                // Fully transparent pixels of a layered window do not receive mouse clicks.
                Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
                Padding = new Thickness(6, 0, 6, 0),
                Child = panel
            };
        }

        private void UpdateLayout()
        {
            var isLightTheme = 1.Equals(Registry.GetValue(ThemeKey, "SystemUsesLightTheme", 0));
            ipText.Foreground = placeText.Foreground = isLightTheme ? Brushes.Black : Brushes.White;
            host.Update();
        }

        private void OnNetworkChanged(object sender, EventArgs args)
        {
            dispatcher.BeginInvoke(new Action(() => ScheduleRefresh(NetworkSettleDelay)));
        }

        private void ScheduleRefresh(TimeSpan delay)
        {
            if (isLoading)
            {
                isReloadRequested = true;
                return;
            }
            refreshTimer.Stop();
            refreshTimer.Interval = delay;
            refreshTimer.Start();
        }

        private async void Refresh()
        {
            if (isLoading)
            {
                return;
            }
            refreshTimer.Stop();
            isLoading = true;
            isReloadRequested = false;
            var isLoaded = await LoadAndShow();
            isLoading = false;
            ScheduleRefresh(isReloadRequested ? NetworkSettleDelay : isLoaded ? RefreshInterval : RetryInterval);
        }

        private async Task<bool> LoadAndShow()
        {
            try
            {
                var info = await Task.Run(() => IpInfoClient.Load());
                if (info.Ip != measuredIp)
                {
                    measuredIp = null;
                    speed = IsSpeedPaused(info) ? "-" : "...";
                }
                ShowInfo(info);
                if (IsFlagMissing(info))
                {
                    await flag.Load(info.CountryCode);
                    ShowInfo(info);
                }
                if (measuredIp == null && options.ShowSpeed && !IsSpeedPaused(info))
                {
                    await MeasureSpeed(info.Ip);
                    ShowInfo(info);
                }
                return true;
            }
            catch (WebException)
            {
                ShowStatus("Нет соединения");
            }
            catch (IOException)
            {
                ShowStatus("Нет соединения");
            }
            catch (InvalidDataException)
            {
                ShowStatus("Ошибка сервиса");
            }
            catch (ArgumentException)
            {
                ShowStatus("Ошибка сервиса");
            }
            catch (InvalidOperationException)
            {
                ShowStatus("Ошибка сервиса");
            }
            return false;
        }

        private bool IsFlagMissing(IpInfo info)
        {
            return options.ShowFlag && !flag.IsLoaded(info.CountryCode);
        }

        // The limit applies to an IP, so the pause ends when the IP changes.
        private bool IsSpeedPaused(IpInfo info)
        {
            return info != null && info.Ip == pausedIp && DateTime.UtcNow < speedPauseEnd;
        }

        private void PauseSpeedIfLimited(string ip, HttpWebResponse response)
        {
            if (response == null || (int)response.StatusCode != TooManyRequests)
            {
                return;
            }
            int seconds;
            var isParsed = int.TryParse(response.Headers[HttpResponseHeader.RetryAfter], out seconds);
            pausedIp = ip;
            speedPauseEnd = DateTime.UtcNow + (isParsed ? TimeSpan.FromSeconds(seconds) : DefaultSpeedPause);
        }

        private async Task MeasureSpeed(string ip)
        {
            try
            {
                var mbps = await Task.Run(() => SpeedMeter.MeasureMbps());
                speed = mbps.ToString(mbps < 10 ? "0.0" : "0");
                measuredIp = ip;
            }
            catch (WebException e)
            {
                speed = "-";
                PauseSpeedIfLimited(ip, e.Response as HttpWebResponse);
            }
            catch (IOException)
            {
                speed = "-";
            }
        }

        private void ShowInfo(IpInfo info)
        {
            currentInfo = info;
            Render();
        }

        private void ShowStatus(string newStatus)
        {
            currentInfo = null;
            status = newStatus;
            Render();
        }

        private void Render()
        {
            var info = currentInfo;
            var ipLine = info == null ? status : JoinVisible(" ", options.ShowIp ? info.Ip : "", options.ShowSpeed ? "↓" + speed : "");
            var placeLine = info == null
                ? ""
                : JoinVisible(", ", options.ShowCountry ? info.Country : "", options.ShowCity ? info.City : "", options.ShowProvider ? GetProvider(info) : "");
            var visibleFlag = info != null && options.ShowFlag ? flag.Get(info.CountryCode) : null;
            if (ipLine.Length == 0 && placeLine.Length == 0 && visibleFlag == null)
            {
                // An empty widget could not be clicked to open the menu and bring the lines back.
                ipLine = "IP";
            }
            SetLine(ipText, ipLine, null);
            SetLine(placeText, placeLine, visibleFlag);
            UpdateLayout();
        }

        private static string GetProvider(IpInfo info)
        {
            var provider = info.Connection == null ? "" : info.Connection.Provider ?? "";
            return provider.Length > MaxProviderLength ? provider.Substring(0, MaxProviderLength - 1).TrimEnd() + "…" : provider;
        }

        private static string JoinVisible(string separator, params string[] parts)
        {
            return string.Join(separator, parts.Where(part => part.Length > 0));
        }

        private static void SetLine(TextBlock block, string text, ImageSource icon)
        {
            block.Visibility = text.Length > 0 || icon != null ? Visibility.Visible : Visibility.Collapsed;
            block.Inlines.Clear();
            if (icon != null)
            {
                var image = new Image { Source = icon, Height = FlagHeight, Margin = new Thickness(0, 0, 4, 0) };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                block.Inlines.Add(new InlineUIContainer(image) { BaselineAlignment = BaselineAlignment.Center });
            }
            block.Inlines.Add(new Run(text));
        }
    }
}
