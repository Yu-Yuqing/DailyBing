using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.System.UserProfile;
using Windows.Storage;

namespace DailyBing
{
    class Tests : Targets
    {
        int desktops, locks;
        public override Task Desktop(string file) { desktops++; return Task.FromResult(true); }
        public override Task Lock(string file)
        {
            if (++locks == 1) throw new InvalidOperationException("Simulated lock failure");
            return Task.FromResult(true);
        }

        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception("Failed: " + label);
            Console.WriteLine("PASS " + label);
        }

        static void Render(Window view, string name)
        {
            var content = (FrameworkElement)view.Content;
            content.Measure(new Size(532, double.PositiveInfinity));
            content.Arrange(new Rect(0,0,532,content.DesiredSize.Height));
            content.UpdateLayout();
            var bmp = new RenderTargetBitmap(532, (int)Math.Ceiling(content.ActualHeight), 96,96,PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var bounds = new Rect(0,0,532,content.ActualHeight);
                dc.DrawRectangle(view.Background,null,bounds);
                var brush = new VisualBrush(content) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = bounds };
                dc.DrawRectangle(brush,null,bounds);
            }
            bmp.Render(visual);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var file = File.Create("obj/" + name + ".png")) enc.Save(file);
        }

        async Task Run()
        {
            Store.Root = Path.GetFullPath("obj/test-data");
            Store.Load();
            Check(!Photo.ValidId("../x") && !Photo.ValidId("OHR.abc/def"), "reject invalid image paths");
            var prefs = new Preferences();
            Check(!prefs.Enabled && !prefs.Due(DateTime.Now), "preview before consent");
            var photo = await Task.Run(() => Bing.Fetch());
            Console.WriteLine("Bing " + photo.Id);
            using(var f = File.OpenRead(photo.Path))
            {
                var img = new JpegBitmapDecoder(f,BitmapCreateOptions.None,BitmapCacheOption.None).Frames[0];
                Check(img.PixelWidth >= 3840 && img.PixelHeight >= 2160, "resolution " + img.PixelWidth + "x" + img.PixelHeight);
            }
            var storageFile = await WindowsSettings.OpenImage(photo.Path);
            Check(storageFile.Path == photo.Path, "WinRT opening of JPEG");
            Console.WriteLine("Lock screen API accessible: " + (LockScreen.OriginalImageFile != null));
            prefs.Current = photo;
            prefs.LastCheck = DateTime.Now;
            Store.Save(prefs);
            prefs = Store.Load();
            Check(prefs.Current != null && prefs.Current.Id == photo.Id && !prefs.NeedsFetch(DateTime.Now), "settings and local time round trip");
            var checkFile = Path.Combine(Store.Root, "check.txt");
            File.WriteAllText(checkFile, "");
            var output = await WindowsSettings.OpenImage(checkFile);
            await WindowsSettings.AsTask(FileIO.WriteTextAsync(output, "okay"), null);
            Check(File.ReadAllText(checkFile) == "okay", "WinRT async action adapter");
            Check(!String.IsNullOrEmpty(WindowsSettings.Command) && WindowsSettings.Command.EndsWith("\" --startup"),
                "quoted startup command");
            using (var panel = new PanelHost(prefs, this))
            {
                await panel.Update(false);
                Check(locks == 0 && desktops == 0, "first run leaves both unchanged");
                Render(panel.View,"preview");
                prefs.Enabled = true;
                Check(prefs.Due(DateTime.Now), "first update due");
                await panel.Update(true);
                Check(locks == 1 && desktops == 1 && prefs.Pending(photo), "partial failure");
                await panel.Update(false);
                Check(locks == 2 && desktops == 1 && !prefs.Pending(photo), "retry only failed target");
                await panel.Update(false);
                Check(locks == 2 && desktops == 1 && !prefs.Due(DateTime.Now), "avoid duplicate updates");
                Check(prefs.Due(DateTime.Today.AddDays(1)), "calendar rollover");
                Render(panel.View,"synced");
                prefs.Lock = false;
                await panel.Update(true);
                Check(locks == 2 && desktops == 2, "desktop only");
                prefs.Lock = true;
                prefs.Desktop = false;
                await panel.Update(true);
                Check(locks == 3 && desktops == 2, "lock only");
                prefs.Lock = false;
                Check(!prefs.Due(DateTime.Now.AddDays(1)), "pause both");
                panel.View.Close();
            }
            using (var trayTest = new PanelHost(prefs, this))
            {
                trayTest.Start(true);
                Check(!trayTest.View.IsVisible, "silent launch with tray");
                trayTest.View.ShowActivated = false;
                trayTest.View.ShowInTaskbar = false;
                trayTest.View.Opacity = 0;
                trayTest.View.Show();
                await Task.Delay(250);
                Check(trayTest.View.IsVisible, "show settings");
                trayTest.View.Close();
                Check(!trayTest.View.IsVisible, "close to tray");
                trayTest.View.Show();
                Check(trayTest.View.IsVisible, "restore settings window");
            }
        }

        [STAThread]
        static int Main()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Startup += async delegate {
                try { await new Tests().Run(); app.Shutdown(0); }
                catch (Exception ex) { Console.WriteLine(ex); app.Shutdown(1); }
            };
            return app.Run();
        }
    }
}
