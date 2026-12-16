using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Management.Deployment;
using Windows.Storage;
using Windows.Web.Http;
using Windows.Web.Http.Filters;
using Windows.Security.Cryptography.Certificates;

namespace LunaStore.App.Services
{
    public static class SelfUpdate
    {
        public const long AppId = 958;
        public static async Task<SelfUpdateInfo> GetLatestAsync()
        {
            var client = new System.Net.Http.HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LunaStoreWinPhone/1.0");
            var json = await client.GetStringAsync("https://api.github.com/repos/timinside/lunastoreClient/releases/latest");
            var release = Newtonsoft.Json.Linq.JObject.Parse(json);
            var name = (string)release["name"] ?? string.Empty;
            var tag = (string)release["tag_name"] ?? string.Empty;
            var m = Regex.Match(name + " " + tag, @"(\d+\.\d+\.\d+(?:\.\d+)?)");
            var version = m.Success ? m.Groups[1].Value : string.Empty;
            if (string.IsNullOrWhiteSpace(version)) return null;

            var arch = Package.Current.Id.Architecture.ToString().ToLowerInvariant();
            var want = arch.Contains("arm") ? "arm" : "x86";
            var assets = release["assets"] as Newtonsoft.Json.Linq.JArray;
            string url = null;
            if (assets != null)
            {
                foreach (var a in assets)
                {
                    var n = (string)a["name"] ?? string.Empty;
                    if (n.EndsWith(".appx", StringComparison.OrdinalIgnoreCase) && n.ToLowerInvariant().Contains(want))
                    {
                        url = (string)a["browser_download_url"];
                        break;
                    }
                }
            }
            if (string.IsNullOrWhiteSpace(url)) url = (string)release["html_url"] ?? "https://github.com/timinside/lunastoreClient/releases/latest";
            return new SelfUpdateInfo(version, url);
        }

        public static async Task<SelfUpdateInfo> CheckAsync()
        {
            var info = await GetLatestAsync();
            if (info == null) return null;
            var current = Package.Current.Id.Version;
            var currentVersion = current.Major + "." + current.Minor + "." + current.Build + "." + current.Revision;
            if (!IsNewer(info.Version, currentVersion)) return null;
            return info;
        }

        static bool IsNewer(string remote, string local)
        {
            Version rv;
            Version lv;
            if (!Version.TryParse(Normalize(remote), out rv)) return false;
            if (!Version.TryParse(Normalize(local), out lv)) return !string.Equals(remote, local, StringComparison.OrdinalIgnoreCase);
            return rv > lv;
        }

        static string Normalize(string v)
        {
            var parts = (v ?? string.Empty).Trim().Split('.');
            if (parts.Length == 3) return v + ".0";
            return v;
        }

        public static async Task<string> DownloadAndInstallAsync(string url, string method, string code, Action<string> status)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new InvalidOperationException(Strings.Get("SelfUpdateNoAsset"));
            }

            if (method == "3")
            {
                var file = await DownloadPackageAsync(url);
                return await InstallLocalFileAsync(file);
            }

            await Windows.System.Launcher.LaunchUriAsync(new Uri(url));
            return Strings.Get("SelfUpdateReady");
        }

        public static async Task<string> InstallLocalFileAsync(StorageFile file)
        {
            var pm = new PackageManager();
            var op = pm.AddPackageAsync(new Uri(file.Path), null, DeploymentOptions.None);
            var result = await op;
            if (string.IsNullOrEmpty(result.ErrorText)) return Strings.Get("SelfUpdateInstalled");
            throw new Exception(FormatInstallError(result.ErrorText, result.ExtendedErrorCode));
        }

        static async Task<StorageFile> DownloadPackageAsync(string url)
        {
            var client = new System.Net.Http.HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LunaStoreWinPhone/1.0");
            var bytes = await client.GetByteArrayAsync(url);
            var name = Path.GetFileName(new Uri(url).LocalPath);
            if (string.IsNullOrWhiteSpace(name) || !name.Contains(".")) name = "update.appx";
            var folder = ApplicationData.Current.TemporaryFolder;
            var file = await folder.CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
            await FileIO.WriteBytesAsync(file, bytes);
            return file;
        }

        static string FormatInstallError(string errorText, Exception extended)
        {
            var text = (errorText ?? string.Empty).Trim();
            var names = new List<string>();
            foreach (Match m in Regex.Matches(text, "\"([^\"]+)\""))
            {
                var v = m.Groups[1].Value;
                if (v.IndexOf("VCLibs", StringComparison.OrdinalIgnoreCase) >= 0 || v.IndexOf(".NET", StringComparison.OrdinalIgnoreCase) >= 0 || v.IndexOf("Framework", StringComparison.OrdinalIgnoreCase) >= 0 || v.EndsWith(".appx", StringComparison.OrdinalIgnoreCase) || v.EndsWith(".appxbundle", StringComparison.OrdinalIgnoreCase))
                    names.Add(v);
            }
            if (names.Count > 0)
            {
                var missing = new List<string>();
                var pm = new PackageManager();
                foreach (var n in names.Distinct())
                {
                    bool installed = false;
                    try
                    {
                        var found = pm.FindPackagesForUser(string.Empty, n);
                        installed = found != null && found.Any();
                    }
                    catch { }
                    if (!installed) missing.Add(n);
                }
                if (missing.Count > 0)
                    return "Install failed: " + string.Join(", ", missing) + (missing.Count == 1 ? " is not installed in system." : " are not installed in system.");
            }
            if (text.Length == 0 && extended != null) text = extended.Message;
            return text.Length > 0 ? text : "Install failed.";
        }
    }

    public sealed class SelfUpdateInfo
    {
        public SelfUpdateInfo(string version, string url)
        {
            Version = version;
            Url = url;
        }

        public string Version { get; }
        public string Url { get; }
    }
}
