using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("IP Widget")]
[assembly: AssemblyVersion("2.2.0.0")]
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

    internal sealed class Texts
    {
        private static readonly Texts English = new Texts
        {
            LanguageCode = "en",
            LanguageName = "English",
            NotDetected = "Unknown",
            Loading = "Loading...",
            NoConnection = "No connection",
            ServiceError = "Service error",
            Refresh = "Refresh",
            CopyIp = "Copy IP",
            CopyIpv6 = "Copy IPv6",
            NoIpv6 = "No IPv6 connection",
            Autostart = "Start with Windows",
            Options = "Settings...",
            Exit = "Exit",
            CopyFailed = "Could not copy the IP: the clipboard is used by another program.",
            OptionsTitle = "IP Widget settings",
            ShowIp = "Show IP",
            ShowFlag = "Show flag",
            ShowCountry = "Show country",
            UseCountryCode = "Country code instead of name",
            ShowCity = "Show city",
            ShowProvider = "Show provider",
            ShowSpeed = "Show download speed, Mbps",
            ShowIpv6Speed = "Show IPv6 speed in the tooltip",
            SpeedTraffic = "Each speed uses up to {0} MB of traffic at startup and each time its IP changes",
            Language = "Language"
        };

        private static readonly Texts Russian = new Texts
        {
            LanguageCode = "ru",
            LanguageName = "Русский",
            NotDetected = "не определено",
            Loading = "Загрузка...",
            NoConnection = "Нет соединения",
            ServiceError = "Ошибка сервиса",
            Refresh = "Обновить",
            CopyIp = "Копировать IP",
            CopyIpv6 = "Копировать IPv6",
            NoIpv6 = "Нет подключения по IPv6",
            Autostart = "Запускать вместе с Windows",
            Options = "Настройки...",
            Exit = "Выход",
            CopyFailed = "Не удалось скопировать IP: буфер обмена занят другой программой.",
            OptionsTitle = "Настройки IP Widget",
            ShowIp = "Показывать IP",
            ShowFlag = "Показывать флаг",
            ShowCountry = "Показывать страну",
            UseCountryCode = "Код страны вместо названия",
            ShowCity = "Показывать город",
            ShowProvider = "Показывать провайдера",
            ShowSpeed = "Показывать скорость, Мбит/с",
            ShowIpv6Speed = "Скорость IPv6 в подсказке",
            SpeedTraffic = "Каждая скорость расходует до {0} МБ трафика при запуске и при каждой смене своего IP",
            Language = "Язык"
        };

        public static readonly Texts[] All = { English, Russian };

        public string LanguageCode { get; private set; }
        public string LanguageName { get; private set; }
        public string NotDetected { get; private set; }
        public string Loading { get; private set; }
        public string NoConnection { get; private set; }
        public string ServiceError { get; private set; }
        public string Refresh { get; private set; }
        public string CopyIp { get; private set; }
        public string Autostart { get; private set; }
        public string Options { get; private set; }
        public string Exit { get; private set; }
        public string CopyFailed { get; private set; }
        public string OptionsTitle { get; private set; }
        public string ShowIp { get; private set; }
        public string NoIpv6 { get; private set; }
        public string CopyIpv6 { get; private set; }
        public string ShowFlag { get; private set; }
        public string ShowCountry { get; private set; }
        public string UseCountryCode { get; private set; }
        public string ShowCity { get; private set; }
        public string ShowProvider { get; private set; }
        public string ShowSpeed { get; private set; }
        public string ShowIpv6Speed { get; private set; }
        public string SpeedTraffic { get; private set; }
        public string Language { get; private set; }

        public static Texts For(string languageCode)
        {
            return All.FirstOrDefault(texts => texts.LanguageCode == languageCode) ?? English;
        }
    }

    internal sealed class IpInfo
    {
        public string Ip { get; set; }
        // Null until it is loaded, empty when there is no IPv6 connection.
        public string Ipv6 { get; set; }
        public string Country { get; set; }
        public string CountryCode { get; set; }
        public string City { get; set; }
        public string Provider { get; set; }
    }

    internal static class IpInfoClient
    {
        private const string UrlFormat = "https://ipwho.is/?lang={0}&fields=success,message,ip,country,country_code,city,connection";
        private const int TimeoutMs = 10000;
        private const int Ipv4Attempts = 2;
        private static readonly TimeSpan Ipv4RetryDelay = TimeSpan.FromSeconds(2);

        public static IpInfo Load(Texts texts)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            for (var attempt = 0; attempt < Ipv4Attempts; attempt++)
            {
                try
                {
                    return Request(texts, RejectIpv6);
                }
                catch (WebException e)
                {
                    if (e.Response != null)
                    {
                        throw;
                    }
                }
                // A short IPv4 failure must not replace the address with an IPv6 one.
                Thread.Sleep(Ipv4RetryDelay);
            }
            return Request(texts, null);
        }

        // Many networks have no IPv6, and its failure must not hide the main address that is already shown.
        public static string LoadIpv6(Texts texts)
        {
            try
            {
                return Request(texts, RejectIpv4).Ip;
            }
            catch (WebException)
            {
                return "";
            }
            catch (IOException)
            {
                return "";
            }
            catch (InvalidDataException)
            {
                return "";
            }
            catch (ArgumentException)
            {
                return "";
            }
            catch (InvalidOperationException)
            {
                return "";
            }
        }

        private static IpInfo Request(Texts texts, BindIPEndPoint addressFilter)
        {
            var request = (HttpWebRequest)WebRequest.Create(string.Format(UrlFormat, texts.LanguageCode));
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            // A reused connection would keep reporting the old address after a VPN switch.
            request.KeepAlive = false;
            request.ServicePoint.BindIPEndPointDelegate = addressFilter;

            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
            {
                return Parse(reader.ReadToEnd(), texts);
            }
        }

        public static IPEndPoint RejectIpv6(ServicePoint servicePoint, IPEndPoint remote, int retryCount)
        {
            return Reject(AddressFamily.InterNetworkV6, remote);
        }

        public static IPEndPoint RejectIpv4(ServicePoint servicePoint, IPEndPoint remote, int retryCount)
        {
            return Reject(AddressFamily.InterNetwork, remote);
        }

        public static bool IsIpv6(string ip)
        {
            return ip.Contains(":");
        }

        private static IPEndPoint Reject(AddressFamily family, IPEndPoint remote)
        {
            if (remote.AddressFamily == family)
            {
                // Throwing makes ServicePoint move on to the next resolved address.
                throw new InvalidOperationException("The address family is not suitable: " + family);
            }
            return null;
        }

        private static IpInfo Parse(string json, Texts texts)
        {
            var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            if (data == null || !true.Equals(GetValue(data, "success")))
            {
                throw new InvalidDataException("Unexpected response: " + json);
            }
            return new IpInfo
            {
                Ip = GetText(data, "ip", texts.NotDetected),
                Country = GetText(data, "country", texts.NotDetected),
                CountryCode = GetValue(data, "country_code") as string,
                City = GetText(data, "city", texts.NotDetected),
                Provider = GetNestedText(data, "connection", "isp")
            };
        }

        private static string GetNestedText(Dictionary<string, object> data, string key, string nestedKey)
        {
            var nested = GetValue(data, key) as Dictionary<string, object>;
            return nested == null ? "" : GetValue(nested, nestedKey) as string ?? "";
        }

        private static object GetValue(Dictionary<string, object> data, string key)
        {
            object value;
            return data.TryGetValue(key, out value) ? value : null;
        }

        private static string GetText(Dictionary<string, object> data, string key, string defaultText)
        {
            var text = GetValue(data, key) as string;
            return string.IsNullOrEmpty(text) ? defaultText : text;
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
            var url = string.Format(urlFormat, Uri.EscapeDataString(key.ToLowerInvariant()));
            source = await Task.Run(() => TryDownload(url));
            if (source != null)
            {
                loadedKey = key;
            }
        }

        // The widget is useful without the picture, and the next refresh tries to load it again.
        private static ImageSource TryDownload(string url)
        {
            try
            {
                return Download(url);
            }
            catch (WebException)
            {
                return null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (NotSupportedException)
            {
                return null;
            }
            catch (FormatException)
            {
                return null;
            }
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
        public const int MaxTrafficMb = ConnectionCount * DownloadMb;
        private const string UrlFormat = "https://speed.cloudflare.com/__down?bytes={0}000000";
        private const int DownloadMb = 10;
        private const int ConnectionCount = 6;
        private const int TimeoutMs = 10000;
        private const int BufferSize = 65536;
        // TCP needs time to reach the full speed of the channel, so the beginning is not counted.
        private static readonly TimeSpan WarmUp = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(1.5);
        private static readonly TimeSpan MinDuration = TimeSpan.FromSeconds(0.5);

        public static double MeasureMbps(string ip)
        {
            var requests = Enumerable.Range(0, ConnectionCount).Select(i => CreateRequest(ip)).ToList();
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

        private static HttpWebRequest CreateRequest(string ip)
        {
            var request = (HttpWebRequest)WebRequest.Create(string.Format(UrlFormat, DownloadMb));
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            request.KeepAlive = false;
            request.ServicePoint.ConnectionLimit = ConnectionCount;
            // Another protocol could bypass a VPN and measure a different channel.
            request.ServicePoint.BindIPEndPointDelegate = IpInfoClient.IsIpv6(ip) ? (BindIPEndPoint)IpInfoClient.RejectIpv4 : IpInfoClient.RejectIpv6;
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
            var endTime = stopwatch.Elapsed;
            var endTotal = Interlocked.Read(ref total);
            if (endTime - startTime < MinDuration)
            {
                // A fast channel ends the download right after the warm-up, and such a short period would give a random speed.
                startTime = TimeSpan.Zero;
                startTotal = 0;
            }
            var failed = downloads.FirstOrDefault(download => download.IsFaulted);
            if (failed != null)
            {
                failed.GetAwaiter().GetResult();
            }
            if (endTotal == startTotal)
            {
                throw new IOException("No data was received");
            }
            return (endTotal - startTotal) * 8 / 1e6 / (endTime - startTime).TotalSeconds;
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

    internal sealed class SpeedReading
    {
        private const string Failed = "-";

        private string measuredIp;

        public string Text { get; private set; }

        public bool IsMissing(string ip)
        {
            return ip != measuredIp;
        }

        public void Prepare(string ip)
        {
            if (IsMissing(ip))
            {
                Text = "...";
            }
        }

        public void AllowRetry()
        {
            if (Text == Failed)
            {
                measuredIp = null;
            }
        }

        public async Task Measure(string ip)
        {
            // A failed measurement is not repeated for the same IP either, because every attempt uses a lot of traffic.
            measuredIp = ip;
            try
            {
                var mbps = await Task.Run(() => SpeedMeter.MeasureMbps(ip));
                Text = mbps.ToString(mbps < 10 ? "0.0" : "0");
            }
            catch (WebException)
            {
                Text = Failed;
            }
            catch (IOException)
            {
                Text = Failed;
            }
        }
    }

    internal static class Settings
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        // Task Manager keeps its own switch here. The lowest bit of the first byte means "disabled", no value means "enabled".
        private const string ApprovalKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string RunValueName = "IpWidget";

        private static string RunCommand
        {
            get { return "\"" + Assembly.GetExecutingAssembly().Location + "\""; }
        }

        public static bool IsAutostartEnabled()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                return RunCommand.Equals(key.GetValue(RunValueName) as string, StringComparison.OrdinalIgnoreCase) && !IsDisabledInTaskManager();
            }
        }

        public static void SetAutostart(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled)
                {
                    key.SetValue(RunValueName, RunCommand);
                    EnableInTaskManager();
                }
                else
                {
                    key.DeleteValue(RunValueName, false);
                }
            }
        }

        private static bool IsDisabledInTaskManager()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(ApprovalKey))
            {
                var state = key.GetValue(RunValueName) as byte[];
                return state != null && state.Length > 0 && (state[0] & 1) == 1;
            }
        }

        private static void EnableInTaskManager()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(ApprovalKey))
            {
                key.DeleteValue(RunValueName, false);
            }
        }
    }

    internal sealed class WidgetOptions
    {
        private const string Key = @"HKEY_CURRENT_USER\Software\IpWidget";

        public bool ShowIp { get; set; }
        public bool ShowFlag { get; set; }
        public bool ShowCountry { get; set; }
        public bool UseCountryCode { get; set; }
        public bool ShowCity { get; set; }
        public bool ShowProvider { get; set; }
        public bool ShowSpeed { get; set; }
        public bool ShowIpv6Speed { get; set; }
        public string Language { get; set; }

        public static WidgetOptions Load()
        {
            return new WidgetOptions
            {
                ShowIp = LoadValue("ShowIp"),
                ShowFlag = LoadValue("ShowFlag"),
                ShowCountry = LoadValue("ShowCountry"),
                UseCountryCode = LoadValue("UseCountryCode", false),
                ShowCity = LoadValue("ShowCity"),
                ShowProvider = LoadValue("ShowProvider"),
                ShowSpeed = LoadValue("ShowSpeed", false),
                ShowIpv6Speed = LoadValue("ShowIpv6Speed", false),
                Language = Registry.GetValue(Key, "Language", null) as string ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
            };
        }

        public void Save()
        {
            SaveValue("ShowIp", ShowIp);
            SaveValue("ShowFlag", ShowFlag);
            SaveValue("ShowCountry", ShowCountry);
            SaveValue("UseCountryCode", UseCountryCode);
            SaveValue("ShowCity", ShowCity);
            SaveValue("ShowProvider", ShowProvider);
            SaveValue("ShowSpeed", ShowSpeed);
            SaveValue("ShowIpv6Speed", ShowIpv6Speed);
            Registry.SetValue(Key, "Language", Language);
        }

        private static bool LoadValue(string name, bool defaultValue = true)
        {
            // GetValue returns null instead of the default when the key does not exist.
            return !0.Equals(Registry.GetValue(Key, name, null) ?? (defaultValue ? 1 : 0));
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

        public OptionsWindow(Rect menuArea, Action onChanged)
        {
            this.onChanged = onChanged;
            Width = 250;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStyle = WindowStyle.SingleBorderWindow;
            WindowStartupLocation = WindowStartupLocation.Manual;
            // The height is known only after the content is measured.
            Loaded += (sender, args) => MoveTo(menuArea);
            Content = panel;
            Fill();
        }

        private void MoveTo(Rect menuArea)
        {
            var screen = SystemParameters.WorkArea;
            Left = Math.Max(screen.Left, Math.Min(menuArea.Left, screen.Right - ActualWidth));
            Top = Math.Max(screen.Top, Math.Min(menuArea.Bottom, screen.Bottom) - ActualHeight);
        }

        private void Fill()
        {
            var texts = Texts.For(options.Language);
            Title = texts.OptionsTitle;
            panel.Children.Clear();
            AddOption(texts.ShowIp, options.ShowIp, value => options.ShowIp = value);
            AddOption(texts.ShowFlag, options.ShowFlag, value => options.ShowFlag = value);
            var showCountry = AddOption(texts.ShowCountry, options.ShowCountry, value => options.ShowCountry = value);
            var useCountryCode = AddOption(texts.UseCountryCode, options.UseCountryCode, value => options.UseCountryCode = value);
            useCountryCode.SetBinding(IsEnabledProperty, new Binding("IsChecked") { Source = showCountry });
            AddOption(texts.ShowCity, options.ShowCity, value => options.ShowCity = value);
            AddOption(texts.ShowProvider, options.ShowProvider, value => options.ShowProvider = value);
            AddOption(texts.ShowSpeed, options.ShowSpeed, value => options.ShowSpeed = value);
            AddOption(texts.ShowIpv6Speed, options.ShowIpv6Speed, value => options.ShowIpv6Speed = value);
            AddNote(string.Format(texts.SpeedTraffic, SpeedMeter.MaxTrafficMb));
            AddLanguages(texts);
        }

        private void AddNote(string text)
        {
            panel.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 11,
                Foreground = SystemColors.GrayTextBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(20, -5, 0, 8)
            });
        }

        private void AddLanguages(Texts current)
        {
            panel.Children.Add(new TextBlock { Text = current.Language, Margin = new Thickness(0, 4, 0, 4) });
            var languages = new ComboBox { ItemsSource = Texts.All, DisplayMemberPath = "LanguageName", SelectedItem = current };
            languages.SelectionChanged += (sender, args) =>
            {
                Apply(() => options.Language = ((Texts)languages.SelectedItem).LanguageCode);
                // The list cannot be replaced while it is still handling the selection.
                Dispatcher.BeginInvoke(new Action(Fill));
            };
            panel.Children.Add(languages);
        }

        private CheckBox AddOption(string text, bool isChecked, Action<bool> setValue)
        {
            var checkBox = new CheckBox { Content = text, IsChecked = isChecked, Margin = new Thickness(0, 0, 0, 8) };
            checkBox.Checked += (sender, args) => Apply(() => setValue(true));
            checkBox.Unchecked += (sender, args) => Apply(() => setValue(false));
            panel.Children.Add(checkBox);
            return checkBox;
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
        private bool isDetached;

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
            if (isDetached || ((source == null || source.IsDisposed) && !TryAttach()))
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
            isDetached = true;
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
        private Texts texts;
        private OptionsWindow optionsWindow;
        private Rect menuArea;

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
            texts = Texts.For(WidgetOptions.Load().Language);
            var copyItem = CreateMenuItem(texts.CopyIp, CopyIp);
            var copyIpv6Item = CreateMenuItem(texts.CopyIpv6, CopyIpv6);
            var autostartItem = new MenuItem { Header = texts.Autostart, IsCheckable = true };
            autostartItem.Click += (sender, args) => Settings.SetAutostart(autostartItem.IsChecked);

            var contextMenu = new ContextMenu { Placement = PlacementMode.MousePoint };
            contextMenu.Items.Add(CreateMenuItem(texts.Refresh, refresh));
            contextMenu.Items.Add(copyItem);
            contextMenu.Items.Add(copyIpv6Item);
            contextMenu.Items.Add(autostartItem);
            contextMenu.Items.Add(CreateMenuItem(texts.Options, OpenOptions));
            contextMenu.Items.Add(new Separator());
            contextMenu.Items.Add(CreateMenuItem(texts.Exit, exit));
            contextMenu.Opened += (sender, args) =>
            {
                var info = getInfo();
                copyItem.IsEnabled = info != null;
                copyIpv6Item.IsEnabled = info != null && !string.IsNullOrEmpty(info.Ipv6);
                autostartItem.IsChecked = Settings.IsAutostartEnabled();
                // Without the foreground and the focus the menu would not close on a click outside of it or on Esc.
                var source = (HwndSource)PresentationSource.FromVisual(contextMenu);
                SetForegroundWindow(source.Handle);
                contextMenu.Focus();
                var corner = source.CompositionTarget.TransformFromDevice.Transform(contextMenu.PointToScreen(new Point()));
                menuArea = new Rect(corner, contextMenu.RenderSize);
            };
            return contextMenu;
        }

        private void CopyIp()
        {
            var info = getInfo();
            if (info != null)
            {
                Copy(info.Ip);
            }
        }

        private void CopyIpv6()
        {
            var info = getInfo();
            if (info != null && !string.IsNullOrEmpty(info.Ipv6))
            {
                Copy(info.Ipv6);
            }
        }

        private void Copy(string text)
        {
            try
            {
                Clipboard.SetDataObject(text, true);
            }
            catch (ExternalException)
            {
                MessageBox.Show(texts.CopyFailed, "IP Widget");
            }
        }

        private void OpenOptions()
        {
            if (optionsWindow == null)
            {
                optionsWindow = new OptionsWindow(menuArea, OnOptionsChanged);
                optionsWindow.Closed += (sender, args) => optionsWindow = null;
                optionsWindow.Show();
            }
            optionsWindow.Activate();
        }

        private void OnOptionsChanged()
        {
            menu = CreateMenu();
            applyOptions();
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
        // The height of capital letters in the line with the flag.
        private const double FlagHeight = 8;
        private const int MaxProviderLength = 20;
        private const string ThemeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private static readonly TimeSpan LayoutInterval = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan NetworkSettleDelay = TimeSpan.FromSeconds(3);

        private readonly TextBlock ipText = new TextBlock { FontSize = 12 };
        private readonly TextBlock placeText = new TextBlock { FontSize = 11 };
        private readonly DispatcherTimer layoutTimer = new DispatcherTimer { Interval = LayoutInterval };
        private readonly DispatcherTimer refreshTimer = new DispatcherTimer();
        private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        // The flag from ipwho.is is an SVG, which WPF cannot show.
        private readonly RemoteImage flag = new RemoteImage("https://flagcdn.com/w40/{0}.png");
        private readonly SpeedReading speed = new SpeedReading();
        private readonly SpeedReading ipv6Speed = new SpeedReading();
        private readonly TaskbarHost host;
        private volatile IpInfo currentInfo;
        private WidgetOptions options = WidgetOptions.Load();
        private string status;
        private bool isLoading;
        private bool isReloadRequested;

        public TaskbarWidget()
        {
            var menu = new WidgetMenu(
                () => currentInfo,
                () => dispatcher.BeginInvoke(new Action(RefreshByUser)),
                () => dispatcher.BeginInvoke(new Action(ApplyOptions)),
                () => dispatcher.BeginInvoke(new Action(Exit)));
            host = new TaskbarHost(CreateContent(), menu.Open);
            layoutTimer.Tick += (sender, args) => UpdateLayout();
            refreshTimer.Tick += (sender, args) => Refresh();
        }

        public void Start()
        {
            NetworkChange.NetworkAddressChanged += OnNetworkChanged;
            ShowStatus(Texts.For(options.Language).Loading);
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
            var oldLanguage = options.Language;
            options = WidgetOptions.Load();
            Render();
            // The service translates the names of places, so they have to be loaded again.
            if (options.Language != oldLanguage || (currentInfo != null && IsDataMissing(currentInfo)))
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
                UseLayoutRounding = true,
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

        private void RefreshByUser()
        {
            speed.AllowRetry();
            ipv6Speed.AllowRetry();
            Refresh();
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
            var nextDelay = await LoadAndShow();
            isLoading = false;
            ScheduleRefresh(isReloadRequested ? NetworkSettleDelay : nextDelay);
        }

        private async Task<TimeSpan> LoadAndShow()
        {
            try
            {
                var texts = Texts.For(options.Language);
                var info = await Task.Run(() => IpInfoClient.Load(texts));
                if (currentInfo != null && currentInfo.Ip == info.Ip)
                {
                    info.Ipv6 = currentInfo.Ipv6;
                }
                speed.Prepare(info.Ip);
                ShowInfo(info);
                if (IsFlagMissing(info))
                {
                    await flag.Load(info.CountryCode);
                    ShowInfo(info);
                }
                info.Ipv6 = IpInfoClient.IsIpv6(info.Ip) ? info.Ip : await Task.Run(() => IpInfoClient.LoadIpv6(texts));
                ipv6Speed.Prepare(info.Ipv6);
                ShowInfo(info);
                if (IsSpeedMissing(info))
                {
                    await speed.Measure(info.Ip);
                    ShowInfo(info);
                }
                if (IsIpv6SpeedMissing(info))
                {
                    await ipv6Speed.Measure(info.Ipv6);
                    ShowInfo(info);
                }
                return RefreshInterval;
            }
            catch (WebException e)
            {
                return e.Response == null ? ShowConnectionError() : ShowServiceError();
            }
            catch (IOException)
            {
                return ShowConnectionError();
            }
            catch (InvalidDataException)
            {
                return ShowServiceError();
            }
            catch (ArgumentException)
            {
                return ShowServiceError();
            }
            catch (InvalidOperationException)
            {
                return ShowServiceError();
            }
        }

        private TimeSpan ShowConnectionError()
        {
            ShowStatus(Texts.For(options.Language).NoConnection);
            return RetryInterval;
        }

        // Frequent retries would only prolong a rate limit of the service.
        private TimeSpan ShowServiceError()
        {
            ShowStatus(Texts.For(options.Language).ServiceError);
            return RefreshInterval;
        }

        private bool IsFlagMissing(IpInfo info)
        {
            return options.ShowFlag && !string.IsNullOrEmpty(info.CountryCode) && !flag.IsLoaded(info.CountryCode);
        }

        private bool IsDataMissing(IpInfo info)
        {
            return IsFlagMissing(info) || IsSpeedMissing(info) || IsIpv6SpeedMissing(info);
        }

        private bool IsSpeedMissing(IpInfo info)
        {
            return options.ShowSpeed && speed.IsMissing(info.Ip);
        }

        private bool IsIpv6SpeedMissing(IpInfo info)
        {
            // Without IPv4 the main address is already an IPv6 one, and its speed is measured separately.
            return options.ShowIpv6Speed && !string.IsNullOrEmpty(info.Ipv6) && info.Ipv6 != info.Ip && ipv6Speed.IsMissing(info.Ipv6);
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
            var ipLine = info == null ? status : FormatIpLine(info);
            var placeLine = info == null ? "" : JoinVisible(", ", options.ShowCountry ? GetCountry(info) : "", options.ShowCity ? info.City : "");
            var visibleFlag = info != null && options.ShowFlag ? flag.Get(info.CountryCode) : null;
            if (ipLine.Length == 0 && placeLine.Length == 0 && visibleFlag == null)
            {
                // An empty widget could not be clicked to open the menu and bring the lines back.
                ipLine = "IP";
            }
            SetLine(ipText, ipLine, null);
            ipText.ToolTip = FormatIpv6(info);
            SetLine(placeText, placeLine, visibleFlag);
            UpdateLayout();
        }

        private string FormatIpLine(IpInfo info)
        {
            var provider = options.ShowProvider ? Shorten(info.Provider) : "";
            return JoinVisible(" ", options.ShowIp ? info.Ip : "", options.ShowSpeed ? "↓" + speed.Text : "", provider);
        }

        private string FormatIpv6(IpInfo info)
        {
            if (info == null || info.Ipv6 == null || info.Ipv6 == info.Ip)
            {
                return null;
            }
            if (info.Ipv6.Length == 0)
            {
                return Texts.For(options.Language).NoIpv6;
            }
            return JoinVisible(" ", "IPv6:", info.Ipv6, options.ShowIpv6Speed ? "↓" + ipv6Speed.Text : "");
        }

        private string GetCountry(IpInfo info)
        {
            return options.UseCountryCode && !string.IsNullOrEmpty(info.CountryCode) ? info.CountryCode : info.Country;
        }

        private static string Shorten(string provider)
        {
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
                block.Inlines.Add(new InlineUIContainer(image));
            }
            block.Inlines.Add(new Run(text));
        }
    }
}
