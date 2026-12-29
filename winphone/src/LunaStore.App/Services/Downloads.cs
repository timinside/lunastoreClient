using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Windows.ApplicationModel.Core;
using Windows.Storage;
using Windows.UI.Core;

namespace LunaStore.App.Services
{
    public sealed class DownloadItem : INotifyPropertyChanged
    {
        double _progress;
        string _status;
        bool _isActive;
        bool _isInstalling;
        bool _isError;
        long _bytesReceived;
        long _totalBytes;

        public long AppId { get; set; }
        public string Title { get; set; }
        public string IconUrl { get; set; }
        public string Version { get; set; }
        public long DistributionId { get; set; }
        public long BytesReceived { get => _bytesReceived; set { _bytesReceived = value; Changed(nameof(BytesReceived)); Changed(nameof(StatusLine)); } }
        public long TotalBytes { get => _totalBytes; set { _totalBytes = value; Changed(nameof(TotalBytes)); Changed(nameof(StatusLine)); } }
        public double Progress
        {
            get => _progress;
            set
            {
                _progress = value;
                Changed(nameof(Progress));
                Changed(nameof(ProgressText));
                Changed(nameof(StatusLine));
                Changed(nameof(IsPending));
                Changed(nameof(IsDownloading));
                Changed(nameof(RingVisibility));
                Changed(nameof(ProgressRingVisibility));
            }
        }
        public string Status
        {
            get => _status;
            set
            {
                _status = value;
                Changed(nameof(Status));
                Changed(nameof(ProgressText));
                Changed(nameof(StatusLine));
            }
        }
        public bool IsActive
        {
            get => _isActive;
            set
            {
                _isActive = value;
                Changed(nameof(IsActive));
                Changed(nameof(ProgressText));
                Changed(nameof(StatusLine));
                Changed(nameof(IsPending));
                Changed(nameof(IsDownloading));
                Changed(nameof(CanCancel));
                Changed(nameof(RingVisibility));
                Changed(nameof(ProgressRingVisibility));
            }
        }
        public bool IsInstalling
        {
            get => _isInstalling;
            set
            {
                _isInstalling = value;
                Changed(nameof(IsInstalling));
                Changed(nameof(StatusLine));
                Changed(nameof(CanCancel));
                Changed(nameof(RingVisibility));
                Changed(nameof(ProgressRingVisibility));
                Changed(nameof(IsPending));
                Changed(nameof(IsDownloading));
            }
        }
        public bool IsUpdateInstall { get; set; }
        public bool IsError
        {
            get => _isError;
            set
            {
                _isError = value;
                Changed(nameof(IsError));
                Changed(nameof(StatusLine));
                Changed(nameof(CanDismiss));
            }
        }
        public bool IsPending => IsActive && !IsInstalling && Progress <= 0;
        public bool IsDownloading => IsActive && !IsInstalling && Progress > 0;
        public bool CanCancel => IsActive && !IsInstalling;
        public bool CanDismiss => IsError && !IsActive && !IsInstalling;
        public Windows.UI.Xaml.Visibility RingVisibility => (IsPending || IsDownloading) ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;
        public Windows.UI.Xaml.Visibility ProgressRingVisibility => IsDownloading ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;
        public string ProgressText => IsActive ? ((int)(Progress * 100)) + "%" : Status;
        public string StatusLine
        {
            get
            {
                if (IsError) return Status ?? string.Empty;
                if (IsInstalling) { var t = Strings.Get(IsUpdateInstall ? "SelfUpdateInstalling" : "InstallingText"); return TotalBytes > 0 ? FormatSize(TotalBytes) + " \u2022 " + t : t; }
                if (IsDownloading)
                {
                    var percent = (int)(Progress * 100);
                    if (TotalBytes > 0) return string.Format(App.UiCulture, Strings.Get("DownloadProgressOfFormat"), percent, FormatSize(TotalBytes));
                    return percent.ToString(App.UiCulture) + "%";
                }
                if (IsPending) return (TotalBytes > 0 ? FormatSize(TotalBytes) + " \u2022 " : string.Empty) + Strings.Get("PendingText");
                return Status ?? string.Empty;
            }
        }
        public static string FormatSize(long bytes) => Ui.FormatSize(bytes);
        public event PropertyChangedEventHandler PropertyChanged;
        void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public sealed class UpdateItem
    {
        public long AppId { get; set; }
        public string Title { get; set; }
        public string IconUrl { get; set; }
        public string CurrentVersion { get; set; }
        public string NewVersion { get; set; }
        public long DistributionId { get; set; }
        public string StatusTextOverride { get; set; }
        public string ActionUrl { get; set; }
        public string StatusText => string.IsNullOrEmpty(StatusTextOverride) ? (CurrentVersion + " -> " + NewVersion) : StatusTextOverride;
    }

    sealed class DownloadRecord
    {
        public long AppId { get; set; }
        public string Title { get; set; }
        public string IconUrl { get; set; }
        public string Version { get; set; }
        public long DistributionId { get; set; }
        public string FileName { get; set; }
        public DateTimeOffset DownloadedAt { get; set; }
        public bool CountInStorage { get; set; }
        public bool Installed { get; set; }
        public string PackageFamilyName { get; set; }
    }

    public sealed class DownloadRecordInfo
    {
        public long AppId { get; set; }
        public string Title { get; set; }
        public string IconUrl { get; set; }
        public string Version { get; set; }
        public long DistributionId { get; set; }
        public string FileName { get; set; }
        public bool CountInStorage { get; set; }
        public bool Installed { get; set; }
        public string PackageFamilyName { get; set; }
    }
    public sealed class DownloadManager
    {
        readonly HttpClient _http = new HttpClient();
        readonly List<DownloadRecord> _records;
        readonly object _gate = new object();
        readonly System.Collections.Generic.Dictionary<long, System.Threading.CancellationTokenSource> _cancel = new System.Collections.Generic.Dictionary<long, System.Threading.CancellationTokenSource>();
        readonly System.Collections.Generic.Dictionary<long, StorageFile> _files = new System.Collections.Generic.Dictionary<long, StorageFile>();
        readonly object _queueGate = new object();
        int _runningDownloads;
        readonly System.Collections.Generic.Queue<System.Threading.Tasks.TaskCompletionSource<bool>> _downloadQueue = new System.Collections.Generic.Queue<System.Threading.Tasks.TaskCompletionSource<bool>>();

        public ObservableCollection<DownloadItem> Active { get; } = new ObservableCollection<DownloadItem>();
        public ObservableCollection<UpdateItem> Updates { get; } = new ObservableCollection<UpdateItem>();

        public DownloadManager()
        {
            _records = Load();
            Active.CollectionChanged += (s, e) => RefreshLiveTile();
        }

        public void RefreshLiveTile()
        {
            try
            {
                var active = Active.Where(x => x.IsActive || x.IsInstalling).ToList();
                var current = active.FirstOrDefault(x => x.IsDownloading) ?? active.FirstOrDefault();
                var waiting = current == null ? 0 : Math.Max(0, active.Count - 1);
                Tiles.Refresh(active.Count > 0, current == null ? null : current.Title, waiting);
            }
            catch
            {
            }
        }

        async Task WaitDownloadSlotAsync(System.Threading.CancellationToken token)
        {
            System.Threading.Tasks.TaskCompletionSource<bool> tcs = null;
            lock (_queueGate)
            {
                if (_runningDownloads < Settings.MaxConcurrentDownloads)
                {
                    _runningDownloads++;
                    return;
                }
                tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();
                _downloadQueue.Enqueue(tcs);
            }
            using (token.Register(() => tcs.TrySetCanceled()))
            {
                await tcs.Task;
            }
        }

        void ReleaseDownloadSlot()
        {
            lock (_queueGate)
            {
                _runningDownloads--;
                while (_downloadQueue.Count > 0)
                {
                    var next = _downloadQueue.Dequeue();
                    if (next.TrySetResult(true))
                    {
                        _runningDownloads++;
                        return;
                    }
                }
                if (_runningDownloads < 0) _runningDownloads = 0;
            }
        }

        public async Task<StorageFile> DownloadAsync(long appId, string title, string iconUrl, string version, long distributionId, bool countInStorage, string packageFamilyName = null)
        {
            var item = new DownloadItem
            {
                AppId = appId,
                Title = title,
                IconUrl = iconUrl,
                Version = version,
                DistributionId = distributionId,
                IsActive = true,
                Status = Strings.Get("PendingText")
            };
            var cts = new System.Threading.CancellationTokenSource();
            lock (_gate) { _cancel[appId] = cts; }
            await RunOnUi(() => { ClearError(appId); Active.Insert(0, item); });
            var slotTaken = false;
            try
            {
                await WaitDownloadSlotAsync(cts.Token);
                slotTaken = true;
                await RunOnUi(() => item.Status = Strings.Get("DownloadingText"));
                Notify.Toast(Strings.Get("DownloadsTitle.Text"), Strings.Get("DownloadingText") + " " + title);
                var uri = await App.Client.ResolveDownloadAsync(distributionId);
                using (var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cts.Token))
                {
                    response.EnsureSuccessStatusCode();
                    var name = response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        name = title + ".appx";
                    }

                    name = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
                    var managed = countInStorage && IsPackageFile(name);
                    var file = await CreateFileAsync(name, managed);
                    lock (_gate) { _files[appId] = file; }
                    var total = response.Content.Headers.ContentLength ?? -1;
                    if (total > 0)
                    {
                        await RunOnUi(() => item.TotalBytes = total);
                    }
                    using (var source = await response.Content.ReadAsStreamAsync())
                    using (var target = await file.OpenStreamForWriteAsync())
                    {
                        target.SetLength(0);
                        var buffer = new byte[81920];
                        long done = 0;
                        long lastReportedBytes = 0;
                        int read;
                        while ((read = await source.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            cts.Token.ThrowIfCancellationRequested();
                            await target.WriteAsync(buffer, 0, read);
                            done += read;
                            if (done - lastReportedBytes >= 262144 || (total > 0 && done == total) || total <= 0)
                            {
                                lastReportedBytes = done;
                                await RunOnUi(() =>
                                {
                                    item.BytesReceived = done;
                                    if (total > 0) item.Progress = (double)done / total;
                                });
                            }
                        }
                        if (done != lastReportedBytes)
                        {
                            await RunOnUi(() =>
                            {
                                item.BytesReceived = done;
                                if (total > 0) item.Progress = (double)done / total;
                            });
                        }
                    }

                    SaveRecord(new DownloadRecord
                    {
                        AppId = appId,
                        Title = title,
                        IconUrl = iconUrl,
                        Version = version,
                        DistributionId = distributionId,
                        FileName = file.Name,
                        DownloadedAt = DateTimeOffset.UtcNow,
                        CountInStorage = managed,
                        PackageFamilyName = packageFamilyName
                    });
                    await RunOnUi(() =>
                    {
                        item.IsActive = false;
                        item.Progress = 1;
                        item.Status = Strings.Get("SavedText");
                        Active.Remove(item);
                    });
                    Notify.Toast(Strings.Get("DownloadsTitle.Text"), Strings.Get("SavedText") + " " + title);
                    return file;
                }
            }
            catch (Exception ex)
            {
                await RunOnUi(() =>
                {
                    item.IsActive = false;
                    item.IsError = true;
                    item.Status = ex.Message;
                });
                throw;
            }
            finally
            {
                if (slotTaken) ReleaseDownloadSlot();
                lock (_gate) { _cancel.Remove(appId); }
                cts.Dispose();
            }
        }

        public void CancelActive()
        {
            lock (_gate)
            {
                foreach (var pair in _cancel.ToList())
                {
                    try { pair.Value.Cancel(); } catch { }
                }
            }
        }

        public void Cancel(long appId)
        {
            lock (_gate)
            {
                System.Threading.CancellationTokenSource cts;
                if (_cancel.TryGetValue(appId, out cts))
                {
                    try { cts.Cancel(); } catch { }
                }
            }
        }

        public async Task CheckUpdatesAsync()
        {
            List<DownloadRecord> snapshot;
            lock (_gate)
            {
                snapshot = _records
                    .GroupBy(r => r.AppId)
                    .Select(g => g.OrderByDescending(x => x.DownloadedAt).First())
                    .ToList();
            }

            var found = new List<UpdateItem>();
            foreach (var record in snapshot)
            {
                try
                {
                    var distributions = await App.Client.GetAppDistributionsAsync(record.AppId, 100, 0, App.Client.Language);
                    var candidates = distributions.Results.Where(d => d.HasDownload).ToList();
                    var arch = Windows.ApplicationModel.Package.Current.Id.Architecture.ToString().ToLowerInvariant();
                    var want = arch.Contains("arm") ? "arm" : "x86";
                    var latest = candidates
                        .Where(d => MatchesArch(d, want))
                        .OrderByDescending(d => d.Id)
                        .FirstOrDefault() ?? candidates.OrderByDescending(d => d.Id).FirstOrDefault();
                    if (latest == null || latest.Id == record.DistributionId)
                    {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(latest.Version) && string.Equals(latest.Version, record.Version, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    found.Add(new UpdateItem
                    {
                        AppId = record.AppId,
                        Title = record.Title,
                        IconUrl = record.IconUrl,
                        CurrentVersion = record.Version ?? string.Empty,
                        NewVersion = latest.Version ?? latest.Id.ToString(),
                        DistributionId = latest.Id
                    });
                }
                catch
                {
                }
            }

            if (Settings.SelfUpdateEnabled)
            {
                try
                {
                    var info = await SelfUpdate.CheckAsync();
                    if (info != null)
                    {
                        var title = Strings.Get("SelfUpdateItemTitle");
                        var icon = string.Empty;
                        try
                        {
                            var app = await App.Client.GetAppAsync(SelfUpdate.AppId);
                            if (app != null)
                            {
                                if (!string.IsNullOrWhiteSpace(app.Title)) title = app.Title;
                                if (!string.IsNullOrWhiteSpace(app.IconUrl)) icon = app.IconUrl;
                            }
                        }
                        catch
                        {
                        }
                        found.Insert(0, new UpdateItem
                        {
                            AppId = SelfUpdate.AppId,
                            Title = title,
                            IconUrl = icon,
                            CurrentVersion = Windows.ApplicationModel.Package.Current.Id.Version.Major + "." + Windows.ApplicationModel.Package.Current.Id.Version.Minor + "." + Windows.ApplicationModel.Package.Current.Id.Version.Build + "." + Windows.ApplicationModel.Package.Current.Id.Version.Revision,
                            NewVersion = info.Version,
                            DistributionId = 0,
                            ActionUrl = info.Url
                        });
                        Settings.LastDebug = "selfupdate:" + info.Version + "|" + (info.Url ?? string.Empty);
                    }
                }
                catch (Exception ex)
                {
                    Settings.LastDebug = "selfupdate:" + ex.Message;
                }
            }
            await RunOnUi(() =>
            {
                Updates.Clear();
                foreach (var item in found)
                {
                    Updates.Add(item);
                }
            });
            var checkTime = DateTimeOffset.Now;
            Settings.LastCatalogCheck = checkTime.ToString("o");
            Tiles.RememberCheck(found.Count, found.Select(x => x.Title).Where(x => !string.IsNullOrWhiteSpace(x)).Take(2).ToList(), checkTime);
            RefreshLiveTile();
            if (found.Count > 0)
            {
                var names = found.Take(2).Select(x => string.IsNullOrWhiteSpace(x.NewVersion) ? x.Title : (x.Title + " " + x.NewVersion)).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                var body = string.Join(", ", names);
                if (found.Count > names.Count) body += " +" + (found.Count - names.Count);
                Notify.Toast(Strings.Get("UpdatesTitle.Text"), body);
            }
        }

        public List<DownloadItem> RecentCompleted()
        {
            lock (_gate)
            {
                return _records.OrderByDescending(r => r.DownloadedAt).Take(20).Select(r => new DownloadItem
                {
                    AppId = r.AppId,
                    Title = r.Title,
                    IconUrl = r.IconUrl,
                    Version = r.Version,
                    DistributionId = r.DistributionId,
                    Progress = 1,
                    Status = r.FileName
                }).ToList();
            }
        }


        public DownloadRecordInfo GetRecordForApp(long appId)
        {
            lock (_gate)
            {
                var r = _records.Where(x => x.AppId == appId).OrderByDescending(x => x.DownloadedAt).FirstOrDefault();
                if (r == null) return null;
                return new DownloadRecordInfo { AppId = r.AppId, Title = r.Title, IconUrl = r.IconUrl, Version = r.Version, DistributionId = r.DistributionId, FileName = r.FileName, CountInStorage = r.CountInStorage, Installed = r.Installed, PackageFamilyName = r.PackageFamilyName };
            }
        }

        public static string GetInstalledPackageVersion(string packageFamilyName)
        {
            var name = (packageFamilyName ?? string.Empty).Trim();
            if (name.Length == 0) return null;
            try
            {
                var pm = new Windows.Management.Deployment.PackageManager();
                var packages = pm.FindPackagesForUser(string.Empty, name);
                Windows.ApplicationModel.Package best = null;
                foreach (var p in packages)
                {
                    if (p == null || p.Id == null) continue;
                    if (best == null || ComparePackageVersion(p.Id.Version, best.Id.Version) > 0) best = p;
                }
                if (best == null) return null;
                var v = best.Id.Version;
                return v.Major + "." + v.Minor + "." + v.Build + "." + v.Revision;
            }
            catch
            {
                return null;
            }
        }

        public static bool IsPackageInstalled(string packageFamilyName)
        {
            return !string.IsNullOrWhiteSpace(GetInstalledPackageVersion(packageFamilyName));
        }

        static int ComparePackageVersion(Windows.ApplicationModel.PackageVersion a, Windows.ApplicationModel.PackageVersion b)
        {
            if (a.Major != b.Major) return a.Major.CompareTo(b.Major);
            if (a.Minor != b.Minor) return a.Minor.CompareTo(b.Minor);
            if (a.Build != b.Build) return a.Build.CompareTo(b.Build);
            return a.Revision.CompareTo(b.Revision);
        }
        public async Task RemoveRecordForAppAsync(long appId)
        {
            DownloadRecord record;
            lock (_gate)
            {
                record = _records.FirstOrDefault(r => r.AppId == appId);
            }

            if (record == null)
            {
                return;
            }

            StorageFile file;
            lock (_gate)
            {
                _files.TryGetValue(appId, out file);
            }
            if (file == null) file = await TryGetDownloadedFileAsync(record.FileName);
            if (file != null)
            {
                try
                {
                    await file.DeleteAsync(StorageDeleteOption.PermanentDelete);
                }
                catch
                {
                }
            }

            lock (_gate)
            {
                _files.Remove(appId);
                _records.RemoveAll(r => r.AppId == appId);
                Settings.DownloadHistory = JsonConvert.SerializeObject(_records);
            }
        }        public async Task<long> GetManagedStorageBytesAsync()
        {
            List<DownloadRecord> snapshot;
            lock (_gate)
            {
                snapshot = _records.Where(r => r.CountInStorage).ToList();
            }

            long total = 0;
            foreach (var record in snapshot)
            {
                try
                {
                    var file = await TryGetDownloadedFileAsync(record.FileName);
                    if (file == null)
                    {
                        continue;
                    }

                    var props = await file.GetBasicPropertiesAsync();
                    total += (long)props.Size;
                }
                catch
                {
                }
            }

            return total;
        }

        public async Task ClearManagedStorageAsync()
        {
            List<DownloadRecord> snapshot;
            lock (_gate)
            {
                snapshot = _records.Where(r => r.CountInStorage).ToList();
            }

            foreach (var record in snapshot)
            {
                try
                {
                    var file = await TryGetDownloadedFileAsync(record.FileName);
                    if (file != null)
                    {
                        await file.DeleteAsync(StorageDeleteOption.PermanentDelete);
                    }
                }
                catch
                {
                }
            }

            lock (_gate)
            {
                _records.RemoveAll(r => r.CountInStorage);
                Settings.DownloadHistory = JsonConvert.SerializeObject(_records);
            }
        }

        public async Task<bool> HasDownloadedFileAsync(long appId)
        {
            var record = GetRecordForApp(appId);
            if (record == null)
            {
                return false;
            }

            return await TryGetDownloadedFileAsync(record.FileName) != null;
        }

        public async Task<StorageFile> GetDownloadedFileAsync(long appId)
        {
            var record = GetRecordForApp(appId);
            if (record == null)
            {
                return null;
            }

            return await TryGetDownloadedFileAsync(record.FileName);
        }

        static async Task<StorageFile> TryGetDownloadedFileAsync(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            try
            {
                var folder = await ApplicationData.Current.LocalFolder.GetFolderAsync("Downloads");
                return await folder.GetFileAsync(name);
            }
            catch
            {
            }

            try
            {
                return await ApplicationData.Current.LocalFolder.GetFileAsync(name);
            }
            catch
            {
            }

            return null;
        }

        void SaveRecord(DownloadRecord record)
        {
            lock (_gate)
            {
                var old = _records.FirstOrDefault(r => r.AppId == record.AppId);
                if (old != null && old.Installed) record.Installed = true;
                _records.RemoveAll(r => r.AppId == record.AppId);
                _records.Insert(0, record);
                while (_records.Count > 50)
                {
                    _records.RemoveAt(_records.Count - 1);
                }

                Settings.DownloadHistory = JsonConvert.SerializeObject(_records);
            }
        }

        public void MarkInstalled(long appId)
        {
            lock (_gate)
            {
                var r = _records.FirstOrDefault(x => x.AppId == appId);
                if (r == null) return;
                r.Installed = true;
                Settings.DownloadHistory = JsonConvert.SerializeObject(_records);
            }
            RefreshLiveTile();
        }

        public void BeginInstall(long appId, string title, string iconUrl, string version, bool isUpdate = false)
        {
            ClearError(appId);
            var item = Active.FirstOrDefault(x => x.AppId == appId && x.IsActive);
            if (item == null)
            {
                item = new DownloadItem
                {
                    AppId = appId,
                    Title = title,
                    IconUrl = iconUrl,
                    Version = version,
                    IsActive = true,
                    Progress = 1
                };
                Active.Insert(0, item);
            }
            item.IsError = false;
            item.IsUpdateInstall = isUpdate;
            item.IsInstalling = true;
        }

        public async Task EndInstallAsync(long appId, bool installed, string status)
        {
            var item = Active.FirstOrDefault(x => x.AppId == appId && x.IsInstalling);
            if (item != null)
            {
                item.IsInstalling = false;
                item.IsActive = false;
                item.Status = status ?? string.Empty;
                Active.Remove(item);
            }
            if (!installed) return;
            MarkInstalled(appId);
            if (Settings.AutoClearCache) await RemoveRecordForAppAsync(appId);
        }

        public void FailInstall(long appId, string title, string iconUrl, string version, string error)
        {
            ClearError(appId);
            var item = Active.FirstOrDefault(x => x.AppId == appId && (x.IsInstalling || x.IsActive));
            if (item == null)
            {
                item = new DownloadItem { AppId = appId, Title = title, IconUrl = iconUrl, Version = version };
                Active.Insert(0, item);
            }
            item.IsInstalling = false;
            item.IsActive = false;
            item.IsError = true;
            item.Status = error ?? string.Empty;
        }

        public void Dismiss(long appId)
        {
            var item = Active.FirstOrDefault(x => x.AppId == appId && x.IsError);
            if (item != null) Active.Remove(item);
        }

        void ClearError(long appId)
        {
            foreach (var item in Active.Where(x => x.AppId == appId && x.IsError).ToList())
            {
                Active.Remove(item);
            }
        }

        static List<DownloadRecord> Load()
        {
            try
            {
                var json = Settings.DownloadHistory;
                if (string.IsNullOrEmpty(json))
                {
                    return new List<DownloadRecord>();
                }

                return JsonConvert.DeserializeObject<List<DownloadRecord>>(json) ?? new List<DownloadRecord>();
            }
            catch
            {
                return new List<DownloadRecord>();
            }
        }

        static async Task<StorageFile> CreateFileAsync(string name, bool managed)
        {
            if (managed)
            {
                var folder = await ApplicationData.Current.LocalFolder.CreateFolderAsync("Downloads", CreationCollisionOption.OpenIfExists);
                return await folder.CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
            }

            try
            {
                var folder = await DownloadsFolder.CreateFolderAsync("LunaStore", CreationCollisionOption.OpenIfExists);
                return await folder.CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
            }
            catch
            {
                try
                {
                    return await DownloadsFolder.CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
                }
                catch
                {
                    return await ApplicationData.Current.LocalFolder.CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
                }
            }
        }

        public static bool IsPackageFile(string name)
        {
            var ext = System.IO.Path.GetExtension(name ?? string.Empty).ToLowerInvariant();
            return ext == ".appx" || ext == ".appxbundle" || ext == ".msix" || ext == ".msixbundle" || ext == ".xap";
        }

        public static bool MatchesArch(LunaStore.Core.Models.V3Distribution d, string want)
        {
            var hay = ((d == null ? string.Empty : d.Version) ?? string.Empty) + " " + ((d == null ? string.Empty : d.DownloadUrl) ?? string.Empty);
            hay = hay.ToLowerInvariant();
            var hasArm = hay.Contains("arm");
            var hasX86 = hay.Contains("x86") || hay.Contains("x64") || hay.Contains("amd64");
            if (!hasArm && !hasX86) return true;
            if (want == "arm") return hasArm;
            return hasX86 && !hasArm;
        }

        public async Task ShowInFolderAsync(long appId)
        {
            var file = await GetDownloadedFileAsync(appId);
            if (file == null) return;
            var folder = await file.GetParentAsync();
            if (folder != null)
            {
                await Windows.System.Launcher.LaunchFolderAsync(folder);
            }
        }

        static Task RunOnUi(Action action)
        {
            var dispatcher = CoreApplication.MainView.CoreWindow.Dispatcher;
            if (dispatcher.HasThreadAccess)
            {
                action();
                return Task.CompletedTask;
            }

            return dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action()).AsTask();
        }
    }
}

