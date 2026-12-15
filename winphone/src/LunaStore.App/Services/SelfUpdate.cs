using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Management.Deployment;
using Windows.Networking.BackgroundTransfer;
using Windows.Storage;
using Windows.Web.Http;
using Windows.Web.Http.Filters;
using Windows.Security.Cryptography.Certificates;

namespace LunaStore.App.Services
{
    sealed class SelfUpdateInfo
    {
        public string Version { get; set; }
        public string Url { get; set; }
        public string Name { get; set; }
    }

    static class SelfUpdate
    {
        public static async Task<SelfUpdateInfo> CheckAsync()
        {
            var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.TryParseAdd("LunaStoreWinPhone/1.0");
            var response = await client.GetAsync(new Uri("https://api.github.com/repos/timinside/lunastoreClient/releases/latest"));
            var json = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var obj = Windows.Data.Json.JsonObject.Parse(json);
            var version = obj.GetNamedString("tag_name", string.Empty);
            var url = string.Empty;
            var name = string.Empty;
            var arch = Package.Current.Id.Architecture.ToString().ToLowerInvariant();
            if (obj.ContainsKey("assets"))
            {
                var assets = obj.GetNamedArray("assets");
                foreach (var item in assets)
                {
                    var asset = item.GetObject();
                    var assetName = asset.GetNamedString("name", string.Empty);
                    var lower = assetName.ToLowerInvariant();
                    if (lower.Contains(".appx") && (lower.Contains(arch) || string.IsNullOrEmpty(url)))
                    {
                        url = asset.GetNamedString("browser_download_url", string.Empty);
                        name = assetName;
                        if (lower.Contains(arch))
                        {
                            break;
                        }
                    }
                }
            }

            return new SelfUpdateInfo { Version = version, Url = url, Name = name };
        }

        public static async Task<string> DownloadAndInstallAsync(string url, string method, string code, Action<string> status)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new InvalidOperationException(Strings.Get("SelfUpdateNoAsset"));
            }

            if (method == "6")
            {
                await Windows.System.Launcher.LaunchUriAsync(new Uri(url));
                return Strings.Get("SelfUpdateReady");
            }

            if (status != null)
            {
                status(Strings.Get("SelfUpdateDownloading"));
            }

            var uri = new Uri(url);
            var fileName = Path.GetFileName(uri.LocalPath);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = "LunaStore.appx";
            }

            var folder = await ApplicationData.Current.LocalFolder.CreateFolderAsync("Updates", CreationCollisionOption.OpenIfExists);
            var file = await folder.CreateFileAsync(fileName, CreationCollisionOption.ReplaceExisting);
            var downloader = new BackgroundDownloader();
            var download = downloader.CreateDownload(uri, file);
            await download.StartAsync().AsTask();

            if (status != null)
            {
                status(Strings.Get("SelfUpdateInstalling"));
            }

            if (method == "2")
            {
                var pmRemove = new PackageManager();
                await pmRemove.RemovePackageAsync(Package.Current.Id.FullName).AsTask();
                var pmInstall = new PackageManager();
                var op = pmInstall.AddPackageAsync(new Uri(file.Path), null, DeploymentOptions.None);
                var res = await op.AsTask();
                if (!string.IsNullOrWhiteSpace(res.ErrorText))
                {
                    throw new Exception(res.ErrorText);
                }
                return Strings.Get("SelfUpdateInstalled");
            }

            if (method == "4")
            {
                await InstallByDevicePortalAsync(file, code);
                return Strings.Get("SelfUpdateInstalled");
            }

            var pm = new PackageManager();
            var operation = pm.AddPackageAsync(new Uri(file.Path), null, DeploymentOptions.ForceApplicationShutdown);
            var result = await operation.AsTask();
            if (!string.IsNullOrWhiteSpace(result.ErrorText))
            {
                throw new Exception(result.ErrorText);
            }

            return Strings.Get("SelfUpdateInstalled");
        }

        static async Task InstallByDevicePortalAsync(StorageFile file, string code)
        {
            var filter = new HttpBaseProtocolFilter();
            filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Expired);
            filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Untrusted);
            filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.InvalidName);
            var client = new HttpClient(filter);
            var token = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes((code ?? string.Empty) + ":" + (code ?? string.Empty)));
            client.DefaultRequestHeaders.Authorization = new Windows.Web.Http.Headers.HttpCredentialsHeaderValue("Basic", token);
            var content = new HttpMultipartFormDataContent();
            var stream = await file.OpenReadAsync();
            content.Add(new HttpStreamContent(stream), "package", file.Name);
            var response = await client.PostAsync(new Uri("https://127.0.0.1/api/app/packagemanager/package"), content);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(string.IsNullOrWhiteSpace(body) ? response.StatusCode.ToString() : body);
            }
        }
    }
}
