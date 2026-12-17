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
        public static async Task<string> ResolveInstallMethodAsync()
        {
            var method = Settings.ForceUpdateMethod;
            if (method != "ask") return method;
            var box = new Windows.UI.Xaml.Controls.ComboBox { HorizontalAlignment = Windows.UI.Xaml.HorizontalAlignment.Stretch };
            void Add(string tag, string key) { box.Items.Add(new Windows.UI.Xaml.Controls.ComboBoxItem { Tag = tag, Content = Strings.Get(key) }); }
            Add("3", "InstallMethod3");
            Add("6", "InstallMethod6");
            Add("4", "InstallMethod4");
            Add("2", "InstallMethod2");
            box.SelectedIndex = 0;
            var dlg = new Windows.UI.Xaml.Controls.ContentDialog { Title = Strings.Get("InstallMethodAsk"), Content = box, PrimaryButtonText = "OK", SecondaryButtonText = Strings.Get("CancelText") };
            if (await dlg.ShowAsync() != Windows.UI.Xaml.Controls.ContentDialogResult.Primary) return null;
            var item = box.SelectedItem as Windows.UI.Xaml.Controls.ComboBoxItem;
            return item == null ? null : (string)item.Tag;
        }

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
            string bundleUrl = null;
            if (assets != null)
            {
                foreach (var a in assets)
                {
                    var n = (string)a["name"] ?? string.Empty;
                    var lower = n.ToLowerInvariant();
                    if (lower.EndsWith(".appxbundle"))
                    {
                        if (lower.Contains(want)) { url = (string)a["browser_download_url"]; break; }
                        if (bundleUrl == null) bundleUrl = (string)a["browser_download_url"];
                    }
                    else if (lower.EndsWith(".appx") && lower.Contains(want))
                    {
                        url = (string)a["browser_download_url"];
                        break;
                    }
                }
            }
            if (string.IsNullOrWhiteSpace(url)) url = bundleUrl;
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

        public static async Task<string> DownloadAndInstallAsync(string url, string method, string code, Action<string> status, bool isUpdate = true)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new InvalidOperationException(Strings.Get("SelfUpdateNoAsset"));
            }

            if (method == "3")
            {
                var file = await DownloadPackageAsync(url);
                return await InstallLocalFileAsync(file, isUpdate);
            }

            if (method == "4")
            {
                var file = await DownloadPackageAsync(url);
                return await InstallViaDevicePortalAsync(file, Settings.DevicePortalUrl, code, isUpdate);
            }

            var pkg = await DownloadPackageAsync(url);
            await Windows.System.Launcher.LaunchFileAsync(pkg);
            return Strings.Get("SelfUpdateReady");
        }

        public static async Task<string> InstallViaDevicePortalAsync(StorageFile file, string portalUrl, string password, bool isUpdate = true)
        {
            if (!DownloadManager.IsPackageFile(file.Name))
                throw new Exception(Strings.Get("InstallUnsupportedFile"));
            var baseUrl = (portalUrl ?? string.Empty).Trim().TrimEnd('/');
            if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = "http://127.0.0.1:10080";
            var filter = new HttpBaseProtocolFilter();
            filter.AllowUI = false;
            filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Expired);
            filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Untrusted);
            filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.InvalidName);
            var client = new Windows.Web.Http.HttpClient(filter);
            if (!string.IsNullOrWhiteSpace(password))
            {
                var token = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("auto:" + password));
                client.DefaultRequestHeaders.Authorization = new Windows.Web.Http.Headers.HttpCredentialsHeaderValue("Basic", token);
            }
            var buffer = await FileIO.ReadBufferAsync(file);
            var content = new HttpMultipartFormDataContent();
            content.Add(new HttpBufferContent(buffer), "package", file.Name);
            var resp = await client.PostAsync(new Uri(baseUrl + "/api/app/packagemanager/package?package=" + Uri.EscapeDataString(file.Name)), content);
            var body = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) throw new Exception(string.IsNullOrWhiteSpace(body) ? ("Device Portal: " + (int)resp.StatusCode) : body);
            return Strings.Get(isUpdate ? "UpdateCompleted" : "InstallCompleted");
        }

        public static async Task<string> InstallDownloadedFileAsync(StorageFile file, string method, string code, bool isUpdate = true)
        {
            if (!DownloadManager.IsPackageFile(file.Name))
                throw new Exception(Strings.Get("InstallUnsupportedFile"));
            if (method == "3") return await InstallLocalFileAsync(file, isUpdate);
            if (method == "4") return await InstallViaDevicePortalAsync(file, Settings.DevicePortalUrl, code, isUpdate);
            await Windows.System.Launcher.LaunchFileAsync(file);
            return Strings.Get("SelfUpdateReady");
        }

        public static async Task<string> InstallLocalFileAsync(StorageFile file, bool isUpdate = true)
        {
            if (!DownloadManager.IsPackageFile(file.Name))
                throw new Exception(Strings.Get("InstallUnsupportedFile"));
            try
            {
                var pm = new PackageManager();
                var op = pm.AddPackageAsync(new Uri(file.Path), null, DeploymentOptions.None);
                var result = await op;
                if (string.IsNullOrEmpty(result.ErrorText)) return Strings.Get(isUpdate ? "UpdateCompleted" : "InstallCompleted");
                throw new Exception(FormatInstallError(result.ErrorText, result.ExtendedErrorCode));
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new Exception(FormatInstallError(ex.Message, ex));
            }
        }

        static async Task<StorageFile> DownloadPackageAsync(string url)
        {
            var client = new System.Net.Http.HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LunaStoreWinPhone/1.0");
            var bytes = await client.GetByteArrayAsync(url);
            var name = Path.GetFileName(new Uri(url).LocalPath);
            if (string.IsNullOrWhiteSpace(name) || !name.Contains(".")) name = "update.appxbundle";
            var folder = ApplicationData.Current.TemporaryFolder;
            var file = await folder.CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
            await FileIO.WriteBytesAsync(file, bytes);
            return file;
        }

        static string FormatInstallError(string errorText, Exception extended)
        {
            var text = (errorText ?? string.Empty).Trim();
            var code = extended == null ? string.Empty : extended.HResult.ToString("X8");
            if (text.IndexOf("80070005", StringComparison.OrdinalIgnoreCase) >= 0 || code.IndexOf("80070005", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("access is denied", StringComparison.OrdinalIgnoreCase) >= 0)
                return Strings.Get("InstallAccessDenied");
            if (text.IndexOf("80073D10", StringComparison.OrdinalIgnoreCase) >= 0 || code.IndexOf("80073D10", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("processor architecture", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("requires architecture", StringComparison.OrdinalIgnoreCase) >= 0)
                return Strings.Get("InstallWrongArchitecture");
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



