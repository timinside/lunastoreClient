using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace LunaStore.App.Services
{
    public sealed class InstalledPackageInfo
    {
        public string PackageFamilyName { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }
    }

    public static class InstalledApps
    {
        static readonly object Gate = new object();
        static Dictionary<string, InstalledPackageInfo> _cache;

        public static async Task<int> ScanAsync()
        {
            var list = await Task.Run(() => ScanCore());
            lock (Gate)
            {
                _cache = list.ToDictionary(x => x.PackageFamilyName, x => x, StringComparer.OrdinalIgnoreCase);
            }
            Save(list);
            Settings.InstalledScanCompleted = true;
            return list.Count;
        }

        static List<InstalledPackageInfo> ScanCore()
        {
            var result = new List<InstalledPackageInfo>();
            try
            {
                var pm = new PackageManager();
                IEnumerable<Package> packages = null;
                try { packages = pm.FindPackagesForUser(string.Empty); } catch { packages = null; }
                if (packages == null)
                {
                    try { packages = pm.FindPackages(); } catch { packages = null; }
                }
                if (packages == null) return result;
                foreach (var p in packages)
                {
                    try
                    {
                        if (p == null || p.Id == null) continue;
                        var family = p.Id.FamilyName ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(family)) continue;
                        var v = p.Id.Version;
                        var version = v.Major + "." + v.Minor + "." + v.Build + "." + v.Revision;
                        result.Add(new InstalledPackageInfo
                        {
                            PackageFamilyName = family,
                            Name = p.Id.Name ?? string.Empty,
                            Version = version
                        });
                    }
                    catch { }
                }
            }
            catch { }
            return result;
        }

        static void Save(List<InstalledPackageInfo> list)
        {
            try { Settings.InstalledPackagesJson = JsonConvert.SerializeObject(list ?? new List<InstalledPackageInfo>()); }
            catch { }
        }

        static void EnsureLoaded()
        {
            lock (Gate)
            {
                if (_cache != null) return;
                _cache = new Dictionary<string, InstalledPackageInfo>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    var json = Settings.InstalledPackagesJson;
                    if (string.IsNullOrWhiteSpace(json)) return;
                    var list = JsonConvert.DeserializeObject<List<InstalledPackageInfo>>(json) ?? new List<InstalledPackageInfo>();
                    foreach (var item in list)
                    {
                        if (item == null || string.IsNullOrWhiteSpace(item.PackageFamilyName)) continue;
                        _cache[item.PackageFamilyName] = item;
                    }
                }
                catch { }
            }
        }

        public static InstalledPackageInfo GetInstalled(string packageFamilyName)
        {
            var name = (packageFamilyName ?? string.Empty).Trim();
            if (name.Length == 0) return null;
            EnsureLoaded();
            lock (Gate)
            {
                InstalledPackageInfo info;
                if (_cache.TryGetValue(name, out info)) return info;
            }
            var version = DownloadManager.GetInstalledPackageVersion(name);
            if (string.IsNullOrWhiteSpace(version)) return null;
            return new InstalledPackageInfo { PackageFamilyName = name, Version = version };
        }

        public static string GetInstalledVersion(string packageFamilyName)
        {
            var info = GetInstalled(packageFamilyName);
            return info == null ? null : info.Version;
        }

        public static bool IsInstalled(string packageFamilyName)
        {
            return !string.IsNullOrWhiteSpace(GetInstalledVersion(packageFamilyName));
        }

        public static async Task<bool> LaunchAsync(string packageFamilyName)
        {
            var name = (packageFamilyName ?? string.Empty).Trim();
            if (name.Length == 0) return false;
            try
            {
                var pm = new PackageManager();
                IEnumerable<Package> packages = null;
                try { packages = pm.FindPackagesForUser(string.Empty, name); } catch { packages = null; }
                if (packages == null)
                {
                    try { packages = pm.FindPackages(); } catch { packages = null; }
                }
                var package = packages == null ? null : packages.FirstOrDefault();
                if (package == null) return false;
                var entries = await package.GetAppListEntriesAsync();
                var entry = entries == null ? null : entries.FirstOrDefault();
                if (entry == null) return false;
                return await entry.LaunchAsync();
            }
            catch
            {
                return false;
            }
        }

        public static async Task<string> UninstallAsync(string packageFamilyName)
        {
            var name = (packageFamilyName ?? string.Empty).Trim();
            if (name.Length == 0) return null;
            try
            {
                var pm = new PackageManager();
                IEnumerable<Package> packages = null;
                try { packages = pm.FindPackagesForUser(string.Empty, name); } catch { packages = null; }
                if (packages == null)
                {
                    try { packages = pm.FindPackages(); } catch { packages = null; }
                }
                var package = packages == null ? null : packages.FirstOrDefault();
                if (package == null) return Strings.Get("PackageNotFoundText");
                var fullName = package.Id.FullName;
                var op = pm.RemovePackageAsync(fullName);
                var tcs = new TaskCompletionSource<DeploymentResult>();
                op.Completed = (o, s) =>
                {
                    try
                    {
                        if (s == Windows.Foundation.AsyncStatus.Completed) tcs.TrySetResult(o.GetResults());
                        else if (s == Windows.Foundation.AsyncStatus.Canceled) tcs.TrySetCanceled();
                        else tcs.TrySetException(o.ErrorCode);
                    }
                    catch (Exception ex) { tcs.TrySetException(ex); }
                };
                var result = await tcs.Task;
                if (result == null) return Strings.Get("UninstallFailedText");
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        public static void RemoveCached(string packageFamilyName)
        {
            var name = (packageFamilyName ?? string.Empty).Trim();
            if (name.Length == 0) return;
            EnsureLoaded();
            lock (Gate)
            {
                if (_cache.ContainsKey(name)) _cache.Remove(name);
                Save(_cache.Values.ToList());
            }
        }
    }
}
