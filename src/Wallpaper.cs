using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

namespace DailyBing
{
    internal sealed class Preferences
    {
        public bool Desktop = true, Lock = true, Silent = true, Enabled;
        public string DesktopId, LockId;
        public Photo Current;
        public DateTime LastCheck, LastApplied;

        public bool Pending(Photo photo)
        {
            return (Desktop && DesktopId != photo.Id) || (Lock && LockId != photo.Id);
        }

        public bool NeedsFetch(DateTime now)
        {
            return Current == null || now.Date != LastCheck.Date || now < LastCheck ||
                (now - LastCheck).TotalHours >= 2 || !File.Exists(Current.Path);
        }

        public bool Due(DateTime now)
        {
            return Enabled && (Desktop || Lock) && (NeedsFetch(now) || Pending(Current));
        }
    }

    internal sealed class Photo
    {
        public string Id, Title, Credit, Day;
        [ScriptIgnore]
        public string Path { get { return System.IO.Path.Combine(Store.Images, Id + ".jpg"); } }

        public static bool ValidId(string id)
        {
            return id != null && Regex.IsMatch(id, @"\AOHR\.[a-zA-Z0-9_-]{1,140}\z");
        }
    }

    internal static class Store
    {
        internal static string Root = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "DailyBing");
        public static string Images { get { return Path.Combine(Root, "Wallpapers"); } }
        static string Settings { get { return Path.Combine(Root, "settings.json"); } }

        public static Preferences Load()
        {
            Directory.CreateDirectory(Images);
            if (File.Exists(Settings))
            {
                try
                {
                    var p = new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(Settings));
                    if (p != null)
                    {
                        // JavaScriptSerializer reads JSON timestamps back in UTC.
                        p.LastCheck = p.LastCheck.ToLocalTime();
                        p.LastApplied = p.LastApplied.ToLocalTime();
                        if (p.Current != null && !Photo.ValidId(p.Current.Id)) p.Current = null;
                        return p;
                    }
                }
                catch (Exception ex) { Log(ex); }
            }
            return new Preferences();
        }

        public static void Save(Preferences p)
        {
            string temp = Settings + ".tmp";
            File.WriteAllText(temp, new JavaScriptSerializer().Serialize(p), Encoding.UTF8);
            Commit(temp, Settings);
        }

        public static void Commit(string temp, string path)
        {
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        public static void Log(Exception ex)
        {
            try
            {
                var file = new FileInfo(Path.Combine(Root, "errors.log"));
                if (file.Exists && file.Length > 256 * 1024) file.Delete();
                File.AppendAllText(file.FullName, DateTime.Now.ToString("s") + " " + ex + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void Prune(Preferences p)
        {
            try
            {
                foreach (var file in new DirectoryInfo(Images).GetFiles("OHR.*.jpg")
                    .OrderByDescending(f => f.LastWriteTimeUtc).Skip(7))
                {
                    string id = Path.GetFileNameWithoutExtension(file.Name);
                    if (Photo.ValidId(id) && id != p.DesktopId && id != p.LockId && id != p.Current.Id)
                        file.Delete();
                }
            }
            catch (Exception ex) { Log(ex); }
        }
    }

    internal static class Bing
    {
        const string Archive = "/HPImageArchive.aspx?format=js&idx=0&n=1&mkt=zh-CN&uhd=1&uhdwidth=3840&uhdheight=2160";
        static readonly string[] Hosts = { "https://www.bing.com", "https://cn.bing.com" };
        static readonly HttpClient Client = new HttpClient {
            Timeout = TimeSpan.FromSeconds(25), MaxResponseContentBufferSize = 32 * 1024 * 1024
        };

        static Bing()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) DailyBing/1.0");
            Client.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
        }

        sealed class Feed { public Entry[] images { get; set; } }
        sealed class Entry
        {
            public string urlbase { get; set; }
            public string copyright { get; set; }
            public string title { get; set; }
            public string enddate { get; set; }
            public bool? wp { get; set; }
        }

        internal static Photo Parse(string json)
        {
            var feed = new JavaScriptSerializer().Deserialize<Feed>(json);
            var item = feed == null || feed.images == null ? null : feed.images.FirstOrDefault();
            const string prefix = "/th?id=";
            if (item == null || item.urlbase == null || !item.urlbase.StartsWith(prefix, StringComparison.Ordinal)
                || !Photo.ValidId(item.urlbase.Substring(prefix.Length)))
                throw new InvalidDataException("无法识别必应图片");
            if (item.wp == false) throw new InvalidDataException("必应今日图片不可用作壁纸");
            string caption = item.copyright ?? "";
            int pos = caption.LastIndexOf("(©", StringComparison.Ordinal);
            string title = (pos < 0 ? caption : caption.Substring(0, pos)).Trim();
            DateTime day;
            if (!DateTime.TryParseExact(item.enddate, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out day)) day = DateTime.Today;
            return new Photo {
                Id = item.urlbase.Substring(prefix.Length), Day = day.ToString("MM 月 dd 日"),
                Title = title.Length > 0 ? title : item.title ?? "必应每日壁纸",
                Credit = pos < 0 ? "Bing" : caption.Substring(pos + 1).TrimEnd(')')
            };
        }

        internal static BitmapSource Preview(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                var decoder = new JpegBitmapDecoder(stream, BitmapCreateOptions.DelayCreation,
                    BitmapCacheOption.None);
                var frame = decoder.Frames[0];
                if (frame.PixelWidth < 3840 || frame.PixelHeight < 2160)
                    throw new InvalidDataException("必应暂未提供 4K 图片");
            }
            // Decode a small, detached preview so the tray process never pins the JPEG.
            using (var stream = File.OpenRead(path))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bitmap.StreamSource = stream;
                bitmap.DecodePixelWidth = 1080;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
        }

        internal static async Task<Photo> Fetch()
        {
            Exception error = null;
            foreach (string host in Hosts)
            {
                try
                {
                    byte[] data = await Client.GetByteArrayAsync(host + Archive);
                    var photo = Parse(Encoding.UTF8.GetString(data).TrimStart('\uFEFF'));
                    if (File.Exists(photo.Path))
                    {
                        try { Preview(photo.Path); return photo; }
                        catch (Exception ex) { Store.Log(ex); }
                    }
                    string url = host + "/th?id=" + photo.Id + "_UHD.jpg&pid=hp&w=3840&h=2160&rs=1&c=4";
                    byte[] bytes = await Client.GetByteArrayAsync(url);
                    string temp = photo.Path + ".part";
                    try
                    {
                        File.WriteAllBytes(temp, bytes);
                        Preview(temp);
                        Store.Commit(temp, photo.Path);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                    return photo;
                }
                catch (Exception ex) { error = ex; }
            }
            throw error;
        }
    }
}
