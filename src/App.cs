using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("日景 · Bing 每日壁纸")]
[assembly: AssemblyProduct("DailyBing")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace DailyBing
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool startup = Array.IndexOf(args, "--startup") >= 0;
            bool first;
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset,
                @"Local\DailyBing.Show.72E66ECD", out first))
            {
                if (!first)
                {
                    if (!startup) wake.Set();
                    return;
                }
                try
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    var panel = new PanelHost(Store.Load());
                    var listener = ThreadPool.RegisterWaitForSingleObject(wake, delegate {
                        app.Dispatcher.BeginInvoke(new Action(panel.Show));
                    }, null, Timeout.Infinite, false);
                    app.Startup += delegate { panel.Start(startup); };
                    app.Exit += delegate { listener.Unregister(null); panel.Dispose(); };
                    app.Run();
                }
                catch (Exception ex)
                {
                    Store.Log(ex);
                    if (!startup) MessageBox.Show("无法启动日景。\n" + ex.GetBaseException().Message, "日景");
                }
            }
        }
    }

    internal class Targets
    {
        public virtual Task Desktop(string file) { return Task.Run(() => WindowsSettings.SetDesktop(file)); }
        public virtual Task Lock(string file) { return WindowsSettings.SetLockScreen(file); }

        public async Task<string> Update(Preferences p, bool force)
        {
            string failed = "";
            if (p.Desktop && (force || p.DesktopId != p.Current.Id))
            {
                try
                {
                    await Desktop(p.Current.Path);
                    p.DesktopId = p.Current.Id;
                    p.LastApplied = DateTime.Now;
                }
                catch (Exception ex) { Store.Log(ex); p.DesktopId = null; failed = "桌面"; }
            }
            if (p.Lock && (force || p.LockId != p.Current.Id))
            {
                try
                {
                    await Lock(p.Current.Path);
                    p.LockId = p.Current.Id;
                    p.LastApplied = DateTime.Now;
                }
                catch (Exception ex)
                {
                    Store.Log(ex);
                    p.LockId = null;
                    failed = failed.Length == 0 ? "锁屏" : "桌面和锁屏";
                }
            }
            return failed;
        }
    }

    internal sealed class PanelHost : IDisposable
    {
        public readonly Window View;
        readonly Preferences prefs;
        readonly Targets targets;
        readonly CheckBox desktop, lockScreen, startup, silent;
        readonly Button apply;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        readonly System.Drawing.Icon icon;
        Forms.NotifyIcon tray;
        Forms.ToolStripItem refresh;
        DateTime retryAt;
        bool busy, quitting, visibleImage, saveFailed;

        T Find<T>(string name) where T : FrameworkElement { return (T)View.FindName(name); }

        public PanelHost(Preferences p, Targets backend = null)
        {
            prefs = p;
            targets = backend ?? new Targets();
            var assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream("Main.xaml"))
                View = (Window)XamlReader.Load(stream);
            icon = System.Drawing.Icon.ExtractAssociatedIcon(assembly.Location);
            View.Icon = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty,
                System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            View.MaxHeight = SystemParameters.WorkArea.Height;
            View.Closing += delegate(object sender, CancelEventArgs e) {
                if (!quitting) { e.Cancel = true; View.Hide(); }
            };

            desktop = Find<CheckBox>("Desktop");
            lockScreen = Find<CheckBox>("Lock");
            startup = Find<CheckBox>("Startup");
            silent = Find<CheckBox>("Silent");
            apply = Find<Button>("Apply");
            desktop.IsChecked = p.Desktop;
            lockScreen.IsChecked = p.Lock;
            startup.IsChecked = WindowsSettings.AutoStart;
            silent.IsChecked = p.Silent;
            silent.IsEnabled = startup.IsChecked == true;
            desktop.Click += SelectionChanged;
            lockScreen.Click += SelectionChanged;
            startup.Click += delegate {
                try { WindowsSettings.AutoStart = startup.IsChecked == true; }
                catch (Exception ex)
                {
                    Store.Log(ex);
                    startup.IsChecked = !startup.IsChecked;
                    MessageBox.Show(View, "无法更改开机启动设置。\n" + ex.Message, "日景");
                }
                silent.IsEnabled = startup.IsChecked == true;
            };
            silent.Click += delegate { prefs.Silent = silent.IsChecked == true; Save(); };
            apply.Click += delegate { ManualUpdate(); };
            Find<Button>("Folder").Click += delegate {
                try { Directory.CreateDirectory(Store.Images); Process.Start("explorer.exe", "\"" + Store.Images + "\""); }
                catch (Exception ex) { Store.Log(ex); MessageBox.Show(View, ex.Message, "日景"); }
            };
            timer.Tick += delegate {
                DateTime now = DateTime.Now;
                if (retryAt > now.AddMinutes(15)) retryAt = DateTime.MinValue;
                if (now < retryAt) return;
                if (prefs.Due(now) || (prefs.Enabled && Selected && retryAt != DateTime.MinValue))
                    BeginUpdate(false);
            };
            Controls();
        }

        public void Start(bool login)
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("打开日景", null, delegate { Show(); });
            refresh = menu.Items.Add("立即更新", null, delegate {
                if (!prefs.Enabled || !Selected) Show();
                else ManualUpdate();
            });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { quitting = true; Application.Current.Shutdown(); });
            tray = new Forms.NotifyIcon { Icon = icon, Text = "日景 · Bing 每日壁纸", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += delegate(object s, Forms.MouseEventArgs e) {
                if (e.Button == Forms.MouseButtons.Left) Show();
            };
            if (!login || !prefs.Silent) Show();
            timer.Start();
            BeginUpdate(false);
        }

        public void Show()
        {
            View.Show();
            if (View.WindowState == WindowState.Minimized) View.WindowState = WindowState.Normal;
            View.Activate();
        }

        bool Selected { get { return prefs.Desktop || prefs.Lock; } }

        void SelectionChanged(object sender, RoutedEventArgs e)
        {
            prefs.Desktop = desktop.IsChecked == true;
            prefs.Lock = lockScreen.IsChecked == true;
            if (!prefs.Desktop) prefs.DesktopId = null;
            if (!prefs.Lock) prefs.LockId = null;
            Save();
            Controls();
            if (prefs.Enabled && Selected) BeginUpdate(false);
            else Ready();
        }

        void Save()
        {
            try { Store.Save(prefs); saveFailed = false; }
            catch (Exception ex) { Store.Log(ex); saveFailed = true; Ready(); }
        }

        void Controls()
        {
            desktop.IsEnabled = lockScreen.IsEnabled = !busy;
            apply.IsEnabled = !busy && Selected;
            if (refresh != null) refresh.Enabled = !busy;
            Find<TextBlock>("ActionLabel").Text = busy ? "更新中…" :
                !visibleImage ? "重新获取" : prefs.Enabled ? "立即更新" : "应用并启用";
        }

        void Status(string title, string detail, bool alert = false)
        {
            Find<TextBlock>("Status").Text = title;
            var line = Find<TextBlock>("Detail");
            line.Text = detail;
            line.ToolTip = detail;
            Find<System.Windows.Shapes.Ellipse>("Dot").Fill = alert ?
                Brushes.DarkOrange : (Brush)View.Resources["Accent"];
            if (tray != null) tray.Text = "日景 · " + title;
        }

        void Ready()
        {
            if (saveFailed) Status("设置保存失败", "请检查本地文件夹写入权限", true);
            else if (!Selected) Status("每日更换已暂停", "请至少开启一项壁纸设置");
            else if (!visibleImage) Status("暂时无法获取壁纸", "请检查网络后重新获取", true);
            else if (!prefs.Enabled) Status("预览今日壁纸", "首次应用后，将每天自动更换");
            else
            {
                string which = prefs.Desktop && prefs.Lock ? "桌面和锁屏" : prefs.Desktop ? "桌面" : "锁屏";
                Status(which + "已更新", "上次应用 " + prefs.LastApplied.ToString("MM-dd HH:mm") + "   ·   每日自动更换");
            }
        }

        void Display(Photo photo)
        {
            var brush = new ImageBrush(Bing.Preview(photo.Path)) { Stretch = Stretch.UniformToFill };
            Find<Border>("Picture").Background = brush;
            Find<Border>("Badge").Visibility = Visibility.Visible;
            Find<TextBlock>("Day").Text = "Bing   ·   " + photo.Day;
            Find<TextBlock>("Caption").Text = photo.Title;
            Find<TextBlock>("Credit").Text = photo.Credit;
            visibleImage = true;
        }

        void ManualUpdate()
        {
            if (!Selected || busy) return;
            if (!prefs.Enabled && visibleImage) { prefs.Enabled = true; Save(); }
            BeginUpdate(true);
        }

        async void BeginUpdate(bool manual) { await Update(manual); }

        internal async Task Update(bool manual)
        {
            if (busy) return;
            busy = true;
            Controls();
            try
            {
                if (prefs.Current != null && !visibleImage && File.Exists(prefs.Current.Path))
                {
                    try { Display(prefs.Current); }
                    catch (Exception ex) { Store.Log(ex); }
                }
                if (prefs.Enabled && !Selected)
                {
                    if (!visibleImage) Find<TextBlock>("Caption").Text = "每日更换已暂停";
                    Ready();
                    return;
                }
                bool recheck = (manual || retryAt != DateTime.MinValue) &&
                    (DateTime.Now - prefs.LastCheck).TotalMinutes >= 1 && prefs.Current != null && !prefs.Pending(prefs.Current);
                if (!visibleImage || prefs.NeedsFetch(DateTime.Now) || recheck)
                {
                    Status("正在获取今日壁纸", "Bing 中国 · 4K UHD");
                    Photo photo = await Task.Run(() => Bing.Fetch());
                    Display(photo);
                    prefs.Current = photo;
                    prefs.LastCheck = DateTime.Now;
                    Store.Prune(prefs);
                    Save();
                }
                if (prefs.Enabled && (manual || prefs.Pending(prefs.Current)))
                {
                    Status("正在应用壁纸", "请稍候");
                    string failed = await targets.Update(prefs, manual);
                    Save();
                    if (failed.Length > 0)
                    {
                        Status(failed + "更新失败", failed.Contains("锁屏") ?
                            "请将锁屏背景设为“图片”后重试" : "请检查系统个性化设置，稍后会重试", true);
                        retryAt = DateTime.Now.AddMinutes(15);
                        return;
                    }
                }
                retryAt = DateTime.MinValue;
                Ready();
            }
            catch (Exception ex)
            {
                Store.Log(ex);
                if (!visibleImage) Find<TextBlock>("Caption").Text = "暂时无法获取壁纸";
                Status(ex is InvalidDataException ? ex.Message : "无法获取 4K 壁纸",
                    prefs.Enabled ? "已保留当前壁纸，15 分钟后重试" : "请检查网络后重新获取", true);
                retryAt = DateTime.Now.AddMinutes(15);
            }
            finally { busy = false; Controls(); }
        }

        public void Dispose()
        {
            quitting = true;
            timer.Stop();
            if (tray != null)
            {
                tray.Visible = false;
                tray.ContextMenuStrip.Dispose();
                tray.Dispose();
            }
            icon.Dispose();
        }
    }
}
