using System;
using System.Collections.Generic;
using System.IO;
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
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("IP Widget")]
[assembly: AssemblyVersion("1.0.0.0")]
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
                    new Application().Run(new WidgetWindow());
                }
            }
        }
    }

    internal sealed class IpInfo
    {
        public string Ip { get; set; }
        public string Country { get; set; }
        public string City { get; set; }
    }

    internal static class IpInfoClient
    {
        private const string Url = "https://ipwho.is/?lang=ru&fields=success,message,ip,country,city";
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
            return new IpInfo { Ip = GetText(data, "ip"), Country = GetText(data, "country"), City = GetText(data, "city") };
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

    internal static class Settings
    {
        private const string AppKey = @"HKEY_CURRENT_USER\Software\IpWidget";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "IpWidget";

        private static string RunCommand
        {
            get { return "\"" + Assembly.GetExecutingAssembly().Location + "\""; }
        }

        public static Point? LoadPosition()
        {
            var left = Registry.GetValue(AppKey, "Left", null) as int?;
            var top = Registry.GetValue(AppKey, "Top", null) as int?;
            return left.HasValue && top.HasValue ? new Point(left.Value, top.Value) : (Point?)null;
        }

        public static void SavePosition(double left, double top)
        {
            Registry.SetValue(AppKey, "Left", (int)left, RegistryValueKind.DWord);
            Registry.SetValue(AppKey, "Top", (int)top, RegistryValueKind.DWord);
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

    internal static class DesktopLayer
    {
        private const int WmWindowPosChanging = 0x0046;
        private const int GwlExStyle = -20;
        private const int WsExToolWindow = 0x00000080;
        private static readonly IntPtr HwndBottom = new IntPtr(1);

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowPos
        {
            public IntPtr Hwnd;
            public IntPtr InsertAfter;
            public int X;
            public int Y;
            public int Width;
            public int Height;
            public uint Flags;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

        public static void Attach(Window window)
        {
            // Owned by the desktop window, the widget stays visible after Win+D.
            var helper = new WindowInteropHelper(window) { Owner = FindWindow("Progman", null) };
            var hwnd = helper.EnsureHandle();
            SetWindowLong(hwnd, GwlExStyle, GetWindowLong(hwnd, GwlExStyle) | WsExToolWindow);
            HwndSource.FromHwnd(hwnd).AddHook(KeepAtBottom);
        }

        private static IntPtr KeepAtBottom(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == WmWindowPosChanging)
            {
                var position = (WindowPos)Marshal.PtrToStructure(lParam, typeof(WindowPos));
                position.InsertAfter = HwndBottom;
                Marshal.StructureToPtr(position, lParam, false);
            }
            return IntPtr.Zero;
        }
    }

    internal sealed class WidgetWindow : Window
    {
        private const double ScreenMargin = 24;
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan NetworkSettleDelay = TimeSpan.FromSeconds(3);

        private readonly TextBlock ipText = CreateText(22, Brushes.White, FontWeights.SemiBold);
        private readonly TextBlock countryText = CreateText(15, Brushes.White, FontWeights.Normal);
        private readonly TextBlock cityText = CreateText(15, Brushes.LightGray, FontWeights.Normal);
        private readonly DispatcherTimer refreshTimer = new DispatcherTimer();
        private MenuItem copyItem;
        private bool isLoading;
        private bool isReloadRequested;

        public WidgetWindow()
        {
            Title = "IP Widget";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Content = CreateCard();
            ContextMenu = CreateMenu();
            ShowStatus("Загрузка...");

            DesktopLayer.Attach(this);
            Loaded += OnLoaded;
            Closed += OnClosed;
            MouseLeftButtonDown += OnDrag;
            refreshTimer.Tick += (sender, args) => Refresh();
            NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        }

        private static TextBlock CreateText(double size, Brush color, FontWeight weight)
        {
            return new TextBlock { FontSize = size, Foreground = color, FontWeight = weight };
        }

        private UIElement CreateCard()
        {
            var panel = new StackPanel();
            panel.Children.Add(ipText);
            panel.Children.Add(countryText);
            panel.Children.Add(cityText);
            return new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(200, 24, 28, 36)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 12, 18, 14),
                MinWidth = 190,
                Child = panel
            };
        }

        private ContextMenu CreateMenu()
        {
            copyItem = CreateMenuItem("Копировать IP", () => Clipboard.SetDataObject(ipText.Text));
            var autostartItem = new MenuItem { Header = "Запускать вместе с Windows", IsCheckable = true };
            autostartItem.Click += (sender, args) => Settings.SetAutostart(autostartItem.IsChecked);

            var menu = new ContextMenu();
            menu.Items.Add(CreateMenuItem("Обновить", Refresh));
            menu.Items.Add(copyItem);
            menu.Items.Add(autostartItem);
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateMenuItem("Выход", Close));
            menu.Opened += (sender, args) => autostartItem.IsChecked = Settings.IsAutostartEnabled();
            return menu;
        }

        private static MenuItem CreateMenuItem(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (sender, args) => action();
            return item;
        }

        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            var position = Settings.LoadPosition() ?? new Point(SystemParameters.WorkArea.Right - 260, SystemParameters.WorkArea.Top + ScreenMargin);
            MoveInsideScreen(position);
            Refresh();
        }

        private void MoveInsideScreen(Point position)
        {
            var maxLeft = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - ActualWidth;
            var maxTop = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - ActualHeight;
            Left = Math.Max(SystemParameters.VirtualScreenLeft, Math.Min(position.X, maxLeft));
            Top = Math.Max(SystemParameters.VirtualScreenTop, Math.Min(position.Y, maxTop));
        }

        private void OnDrag(object sender, MouseButtonEventArgs args)
        {
            DragMove();
            Settings.SavePosition(Left, Top);
        }

        private void OnClosed(object sender, EventArgs args)
        {
            NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
            refreshTimer.Stop();
        }

        private void OnNetworkChanged(object sender, EventArgs args)
        {
            Dispatcher.BeginInvoke(new Action(() => ScheduleRefresh(NetworkSettleDelay)));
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
                ShowInfo(await Task.Run(() => IpInfoClient.Load()));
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

        private void ShowInfo(IpInfo info)
        {
            ipText.Text = info.Ip;
            countryText.Text = info.Country;
            cityText.Text = info.City;
            copyItem.IsEnabled = true;
        }

        private void ShowStatus(string status)
        {
            ipText.Text = status;
            countryText.Text = "Страна: -";
            cityText.Text = "Город: -";
            copyItem.IsEnabled = false;
        }
    }
}
