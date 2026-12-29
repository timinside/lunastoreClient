using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using LunaStore.App.Services;
using LunaStore.Core;
using LunaStore.Core.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace LunaStore.App
{
    public sealed partial class AppDetailPage : Page
    {
        const string PhonePlatform = "windows_10_mobile";
        const int ReviewPageSize = 20;

        V3Application _app;
        V3Distribution _distribution;
        DownloadRecordInfo _record;
        SelfUpdateInfo _selfUpdate;

        string _installedFamilyName = string.Empty;
        bool _isInstalledBySystem;
        List<V3Distribution> _distributions = new List<V3Distribution>();
        bool _canLaunch;
        bool _hasFile;
        string _fileName;
        int _rating = 5;
        string _reviewOrdering = "-created_at";
        int? _reviewRating;
        int _reviewsOffset;
        bool _reviewFiltersReady;
        bool _reviewsLoading;
        long? _myUserId;
        bool _meLoaded;

        public AppDetailPage()
        {
            InitializeComponent();
            InitializeReviewFilters();
            UpdateStars();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (e.Parameter is long id)
            {
                await LoadAsync(id);
            }
        }

        void InitializeReviewFilters()
        {
            ReviewSortBox.Items.Add(new ComboBoxItem { Content = Strings.Get("ReviewSortNewest"), Tag = "-created_at" });
            ReviewSortBox.Items.Add(new ComboBoxItem { Content = Strings.Get("ReviewSortOldest"), Tag = "created_at" });
            ReviewSortBox.Items.Add(new ComboBoxItem { Content = Strings.Get("ReviewSortRatingDesc"), Tag = "-rating" });
            ReviewSortBox.Items.Add(new ComboBoxItem { Content = Strings.Get("ReviewSortRatingAsc"), Tag = "rating" });
            ReviewSortBox.SelectedIndex = 0;

            ReviewRatingFilterBox.Items.Add(new ComboBoxItem { Content = Strings.Get("ReviewFilterAllRatings"), Tag = string.Empty });
            for (int i = 5; i >= 1; i--)
            {
                ReviewRatingFilterBox.Items.Add(new ComboBoxItem { Content = new string((char)0x2605, i), Tag = i.ToString(CultureInfo.InvariantCulture) });
            }
            ReviewRatingFilterBox.SelectedIndex = 0;
            _reviewFiltersReady = true;
        }

        async Task LoadAsync(long id)
        {
            try
            {
                _app = await App.Client.GetAppAsync(id);
                AppTitle.Text = _app.Title;
                var official = _app.IsOfficialPublisher || _app.IsOfficial;
                OfficialBadge.Visibility = official ? Visibility.Visible : Visibility.Collapsed;
                OfficialBadgeText.Text = Strings.Get("OfficialPublisherBadge");
                DemoBadgeText.Text = Strings.Get("DemoBadgeText");
                DemoBadge.Visibility = _app.IsDemo ? Visibility.Visible : Visibility.Collapsed;
                DmcaBadge.Visibility = _app.IsUnderDmca ? Visibility.Visible : Visibility.Collapsed;

                var publisher = _app.User == null ? string.Empty : (_app.User.Username ?? string.Empty);
                AppAuthor.Text = string.IsNullOrEmpty(publisher) ? string.Empty : (Strings.Get("PublishedByText") + " " + publisher);
                var original = _app.OriginalAuthor ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(original) && !string.Equals(original.Trim(), publisher.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    OriginalAuthorText.Text = Strings.Get("OriginalAuthorText") + ": " + original;
                    OriginalAuthorText.Visibility = Visibility.Visible;
                }
                else
                {
                    OriginalAuthorText.Visibility = Visibility.Collapsed;
                }

                if (!string.IsNullOrEmpty(_app.IconUrl))
                {
                    Icon.Source = new BitmapImage(new Uri(_app.IconUrl));
                }

                UpdateMeta();
                UpdateReviewPanels();

                ScreenshotsList.ItemsSource = _app.ScreenshotUrls ?? new List<string>();
                NoScreenshotsText.Visibility = _app.ScreenshotUrls != null && _app.ScreenshotUrls.Count > 0 ? Visibility.Collapsed : Visibility.Visible;

                var description = !string.IsNullOrWhiteSpace(_app.Description) ? _app.Description : _app.DescriptionEn;
                var requirements = !string.IsNullOrWhiteSpace(_app.Requirements) ? _app.Requirements : _app.RequirementsEn;
                Markdown.Render(DescriptionBlock, description ?? string.Empty);
                Markdown.Render(RequirementsBlock, string.IsNullOrWhiteSpace(requirements) ? "-" : requirements);
                SupportedPlatformsText.Text = Strings.Get("SupportedPlatformsText") + ": " + string.Join(", ", (_app.Platforms ?? new List<V3Platform>()).Select(p => p.Name));

                ParentAppButton.Content = Strings.Get("ParentAppButtonText");
                ParentAppButton.Visibility = _app.ParentAppId.HasValue && _app.ParentAppId.Value > 0 ? Visibility.Visible : Visibility.Collapsed;

                var compatible = (_app.Platforms ?? new List<V3Platform>()).Any(p => p.Code == PhonePlatform);
                var language = App.Client.Language;
                var distributions = await App.Client.GetAppDistributionsAsync(id, 100, 0, language);
                _distributions = distributions.Results == null ? new List<V3Distribution>() : distributions.Results.Where(d => d.HasDownload).ToList();
                var arch = Windows.ApplicationModel.Package.Current.Id.Architecture.ToString().ToLowerInvariant();
                var want = arch.Contains("arm") ? "arm" : "x86";
                var compatibleDistribution = _distributions.FirstOrDefault(d => d.Platform != null && d.Platform.Code == PhonePlatform && DownloadManager.MatchesArch(d, want)) ?? _distributions.FirstOrDefault(d => d.Platform != null && d.Platform.Code == PhonePlatform);
                var anyDistribution = _distributions.FirstOrDefault(d => DownloadManager.MatchesArch(d, want)) ?? _distributions.FirstOrDefault();
                _record = App.Downloads.GetRecordForApp(id);
                _hasFile = _record != null && await App.Downloads.HasDownloadedFileAsync(id);
                _fileName = _record?.FileName ?? string.Empty;
                var isPackage = DownloadManager.IsPackageFile(_fileName);
                Compatibility.Text = string.Empty;
                Compatibility.Visibility = Visibility.Collapsed;
                Install.Visibility = Visibility.Collapsed;
                AlreadyDownloaded.Visibility = Visibility.Collapsed;
                ClearContentButton.Visibility = Visibility.Collapsed;
                ShowInFolderButton.Visibility = Visibility.Collapsed;
                OpenInstalledButton.Visibility = Visibility.Collapsed;
                ReinstallButton.Visibility = Visibility.Collapsed;
                UninstallButton.Visibility = Visibility.Collapsed;
                _canLaunch = false;
                _distribution = null;
                _selfUpdate = null;
                _installedFamilyName = compatibleDistribution?.PackageFamilyName ?? anyDistribution?.PackageFamilyName ?? _record?.PackageFamilyName ?? string.Empty;
                _isInstalledBySystem = InstalledApps.IsInstalled(_installedFamilyName);

                if (_app.Id == SelfUpdate.AppId)
                {
                    SelfUpdateInfo self = null;
                    try { self = await SelfUpdate.CheckAsync(); } catch { }
                    _selfUpdate = self;
                    if (self != null)
                    {
                        Install.Content = Strings.Get("SelfAppUpdateText");
                        Install.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        Compatibility.Text = Strings.Get("SelfAppPageText");
                        Compatibility.Visibility = Visibility.Visible;
                    }
                }
                else if (compatible && compatibleDistribution != null)
                {
                    _distribution = compatibleDistribution;
                    _canLaunch = true;
                    if (_isInstalledBySystem)
                    {
                        AlreadyDownloaded.Text = Strings.Get("InstalledOnDeviceText");
                        AlreadyDownloaded.Visibility = Visibility.Visible;
                        OpenInstalledButton.Visibility = Visibility.Visible;
                        ReinstallButton.Visibility = Visibility.Visible;
                        UninstallButton.Visibility = Visibility.Visible;
                        if (_hasFile && !isPackage)
                        {
                            ShowInFolderButton.Content = Strings.Get("ShowInFolderButton.Content");
                            ShowInFolderButton.Visibility = Visibility.Visible;
                            ClearContentButton.Content = Strings.Get("ClearContentButton.Content");
                            ClearContentButton.Visibility = Visibility.Visible;
                        }
                        else if (_hasFile)
                        {
                            ClearContentButton.Content = Strings.Get("ClearContentButton.Content");
                            ClearContentButton.Visibility = Visibility.Visible;
                        }
                    }
                    else if (_hasFile)
                    {
                        AlreadyDownloaded.Text = Strings.Get("AlreadyDownloadedText");
                        AlreadyDownloaded.Visibility = Visibility.Visible;
                        if (isPackage)
                        {
                            Install.Content = Strings.Get("InstallText");
                            Install.Visibility = Visibility.Visible;
                        }
                        else
                        {
                            ShowInFolderButton.Content = Strings.Get("ShowInFolderButton.Content");
                            ShowInFolderButton.Visibility = Visibility.Visible;
                        }
                        ClearContentButton.Content = Strings.Get("ClearContentButton.Content");
                        ClearContentButton.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        Install.Content = Strings.Get("DownloadAndInstallText");
                        Install.Visibility = Visibility.Visible;
                    }
                }
                else if (compatible)
                {
                    Compatibility.Text = Strings.Get("NoContentForDownloadText");
                    Compatibility.Visibility = Visibility.Visible;
                    if (_isInstalledBySystem)
                    {
                        AlreadyDownloaded.Text = Strings.Get("InstalledOnDeviceText");
                        AlreadyDownloaded.Visibility = Visibility.Visible;
                        OpenInstalledButton.Visibility = Visibility.Visible;
                        UninstallButton.Visibility = Visibility.Visible;
                    }
                }
                else
                {
                    Compatibility.Text = anyDistribution == null ? Strings.Get("NoContentForDownloadText") : Strings.Get("IncompatibleText");
                    Compatibility.Visibility = Visibility.Visible;
                    if (_isInstalledBySystem)
                    {
                        AlreadyDownloaded.Text = Strings.Get("InstalledOnDeviceText");
                        AlreadyDownloaded.Visibility = Visibility.Visible;
                        OpenInstalledButton.Visibility = Visibility.Visible;
                        UninstallButton.Visibility = Visibility.Visible;
                    }
                    else if (_hasFile)
                    {
                        AlreadyDownloaded.Text = Strings.Get("AlreadyDownloadedText");
                        AlreadyDownloaded.Visibility = Visibility.Visible;
                        ShowInFolderButton.Content = Strings.Get("ShowInFolderButton.Content");
                        ShowInFolderButton.Visibility = Visibility.Visible;
                        ClearContentButton.Content = Strings.Get("ClearContentButton.Content");
                        ClearContentButton.Visibility = Visibility.Visible;
                    }
                    if (Settings.AllowIncompatibleDownloads && anyDistribution != null)
                    {
                        _distribution = anyDistribution;
                        _canLaunch = false;
                        Install.Content = Strings.Get("DownloadOnlyText");
                        Install.Visibility = _hasFile ? Visibility.Collapsed : Visibility.Visible;
                        if (_isInstalledBySystem)
                        {
                            ReinstallButton.Visibility = Visibility.Visible;
                        }
                    }
                }

                UpdateDependenciesText();

                try
                {
                    await LoadAddonsAsync();
                }
                catch (Exception ex)
                {
                    AddonsPanel.Visibility = Visibility.Collapsed;
                    RecordPageDebug("addons", ex);
                }

                await UpdateCollectionActionAsync();
                await LoadReviewsAsync(false);
            }
            catch (Exception ex)
            {
                Status.Text = Ui.DescribeError(ex);
            }
        }

        void RecordPageDebug(string scope, Exception ex)
        {
            Settings.LastDebug = scope + ": " + (ex == null ? string.Empty : ex.Message);
        }

        void UpdateMeta()
        {
            if (_app == null) return;
            var meta = new List<string>();
            if (_app.Id > 0) meta.Add("#" + _app.Id);
            if (!string.IsNullOrWhiteSpace(_app.Version)) meta.Add(_app.Version);
            meta.Add((char)0x2605 + " " + _app.Rating.ToString("0.0", App.UiCulture) + " (" + _app.ReviewsCount.ToString(App.UiCulture) + ")");
            Meta.Text = string.Join("  \u00B7  ", meta);
        }

        void UpdateReviewPanels()
        {
            if (_app == null) return;
            var allow = _app.AllowReviews;
            WriteReviewPanel.Visibility = allow ? Visibility.Visible : Visibility.Collapsed;
            ReviewsDisabledText.Visibility = allow ? Visibility.Collapsed : Visibility.Visible;
            DeleteReviewButton.Visibility = App.Client.IsAuthenticated ? Visibility.Visible : Visibility.Collapsed;
        }

        async Task LoadAddonsAsync()
        {
            if (_app == null || !_app.HasAddons)
            {
                AddonsPanel.Visibility = Visibility.Collapsed;
                AddonsList.ItemsSource = null;
                return;
            }
            var page = await App.Client.GetAppAddonsAsync(_app.Id, 100, 0);
            var items = page.Results ?? new List<V3Application>();
            AddonsList.ItemsSource = items;
            AddonsPanel.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void AddonItem_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is V3Application addon && addon.Id > 0)
            {
                Frame.Navigate(typeof(AppDetailPage), addon.Id);
            }
        }

        void ParentApp_Click(object sender, RoutedEventArgs e)
        {
            if (_app?.ParentAppId != null && _app.ParentAppId.Value > 0)
            {
                Frame.Navigate(typeof(AppDetailPage), _app.ParentAppId.Value);
            }
        }

        void UpdateDependenciesText()
        {
            var deps = _distribution?.Dependencies ?? new List<V3DistributionDependency>();
            var downloadable = deps.Where(d => d.HasDownload).ToList();
            if (deps.Count == 0)
            {
                DependenciesText.Visibility = Visibility.Collapsed;
                DependenciesText.Text = string.Empty;
                return;
            }
            var lines = new List<string> { Strings.Get("DependenciesLabel") + ":" };
            foreach (var d in deps)
            {
                var line = "\u2022 " + (d.AppTitle ?? string.Empty) + (string.IsNullOrWhiteSpace(d.Version) ? string.Empty : " " + d.Version);
                if (!d.HasDownload) line += " (" + Strings.Get("DependencyNoDownloadText") + ")";
                lines.Add(line);
            }
            DependenciesText.Text = string.Join("\n", lines);
            DependenciesText.Visibility = Visibility.Visible;
        }

        async Task<V3Distribution> PickDistributionAsync(bool compatibleOnly)
        {
            var arch = Windows.ApplicationModel.Package.Current.Id.Architecture.ToString().ToLowerInvariant();
            var want = arch.Contains("arm") ? "arm" : "x86";
            var list = (compatibleOnly
                ? _distributions.Where(d => d.Platform != null && d.Platform.Code == PhonePlatform)
                : _distributions).OrderByDescending(d => DownloadManager.MatchesArch(d, want)).ToList();
            if (list.Count == 0) return null;

            var lv = new ListView { SelectionMode = ListViewSelectionMode.Single, MaxHeight = 200 };
            var metaText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 153, 153, 153)), Margin = new Thickness(0, 6, 0, 0) };
            var metaScroll = new ScrollViewer { MaxHeight = 120, Content = metaText, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
            var noteLabel = new TextBlock { Text = Strings.Get("VersionChangelogLabel"), Margin = new Thickness(0, 8, 0, 4), FontWeight = Windows.UI.Text.FontWeights.SemiBold };
            var noteText = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var noteScroll = new ScrollViewer { MaxHeight = 140, Content = noteText, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            foreach (var d in list)
            {
                var name = string.IsNullOrWhiteSpace(d.Version) ? ("#" + d.Id) : d.Version;
                var platform = d.Platform == null ? string.Empty : (d.Platform.Name ?? d.Platform.Code ?? string.Empty);
                var text = string.IsNullOrWhiteSpace(platform) ? name : (name + " - " + platform);
                if (!string.IsNullOrWhiteSpace(d.Language))
                {
                    text += " [" + FormatDistributionLanguage(d.Language) + "]";
                }
                if (d.IsDefault)
                {
                    text += " *";
                }
                lv.Items.Add(new ListViewItem { Content = text, Tag = d });
            }
            void ShowNote()
            {
                var d = (lv.SelectedItem as ListViewItem)?.Tag as V3Distribution;
                if (d == null)
                {
                    noteText.Text = string.Empty;
                    metaScroll.Visibility = Visibility.Collapsed;
                    noteLabel.Visibility = Visibility.Collapsed;
                    noteScroll.Visibility = Visibility.Collapsed;
                    return;
                }
                var meta = new List<string>();
                if (!string.IsNullOrWhiteSpace(d.Language)) meta.Add(Strings.Get("DistributionLanguageLabel") + ": " + FormatDistributionLanguage(d.Language) + (d.IsDefault ? " (" + Strings.Get("DefaultDistributionLabel") + ")" : string.Empty));
                if (!string.IsNullOrWhiteSpace(d.PackageFamilyName)) meta.Add("PFN: " + d.PackageFamilyName);
                var deps = d.Dependencies ?? new List<V3DistributionDependency>();
                if (deps.Count > 0)
                {
                    meta.Add(Strings.Get("DependenciesLabel") + ":");
                    foreach (var dep in deps)
                    {
                        meta.Add("  \u2022 " + dep.AppTitle + (string.IsNullOrWhiteSpace(dep.Version) ? string.Empty : " " + dep.Version) + (dep.HasDownload ? string.Empty : " (" + Strings.Get("DependencyNoDownloadText") + ")"));
                    }
                }
                metaText.Text = string.Join("\n", meta);
                metaScroll.Visibility = meta.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

                var n = string.IsNullOrWhiteSpace(d.ReleaseDescription) ? (string.IsNullOrWhiteSpace(d.Changelog) ? d.Note : d.Changelog) : d.ReleaseDescription;
                noteText.Text = string.IsNullOrWhiteSpace(n) ? string.Empty : n.Trim();
                var show = !string.IsNullOrWhiteSpace(noteText.Text);
                noteLabel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                noteScroll.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            }
            lv.SelectionChanged += (s, e) => ShowNote();
            lv.SelectedIndex = 0;
            ShowNote();
            var panel = new StackPanel();
            panel.Children.Add(lv);
            panel.Children.Add(metaScroll);
            panel.Children.Add(noteLabel);
            panel.Children.Add(noteScroll);
            var dialog = new ContentDialog
            {
                Title = Strings.Get("VersionSelectTitle"),
                Content = panel,
                PrimaryButtonText = Strings.Get("OkButtonText"),
                CloseButtonText = Strings.Get("CancelText")
            };
            var res = await dialog.ShowAsync();
            if (res != ContentDialogResult.Primary) return null;
            return (lv.SelectedItem as ListViewItem)?.Tag as V3Distribution;
        }


        async void OpenInstalled_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_installedFamilyName)) return;
            var ok = await InstalledApps.LaunchAsync(_installedFamilyName);
            if (!ok)
            {
                Status.Text = Strings.Get("OpenInstalledFailedText");
            }
        }

        async void Reinstall_Click(object sender, RoutedEventArgs e)
        {
            Install_Click(sender, e);
        }

        async void Uninstall_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_installedFamilyName)) return;
            var ok = await Ui.ConfirmAsync(Strings.Get("UninstallConfirmTitle"), Strings.Get("UninstallConfirmText"), Strings.Get("UninstallText"));
            if (!ok) return;
            Status.Text = Strings.Get("UninstallingText");
            var error = await InstalledApps.UninstallAsync(_installedFamilyName);
            if (string.IsNullOrWhiteSpace(error))
            {
                Status.Text = Strings.Get("UninstallDoneText");
                InstalledApps.RemoveCached(_installedFamilyName);
                await LoadAsync(_app == null ? 0 : _app.Id);
            }
            else
            {
                Status.Text = error;
            }
        }
        async void Install_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                return;
            }

            if (_app.Id == SelfUpdate.AppId)
            {
                if (_selfUpdate == null || string.IsNullOrWhiteSpace(_selfUpdate.Url)) return;
                var installSelf = await Ui.ResolveInstallAsync();
                if (installSelf == null) return;
                Install.IsEnabled = false;
                Progress.Visibility = Visibility.Visible;
                Progress.IsIndeterminate = true;
                Status.Text = Strings.Get("DownloadingText");
                try
                {
                    var result = await SelfUpdate.DownloadAndInstallAsync(_selfUpdate.Url, installSelf.Method, installSelf.Code, null);
                    Status.Text = result;
                }
                catch (Exception ex)
                {
                    Status.Text = Ui.DescribeError(ex);
                }
                finally
                {
                    Progress.IsIndeterminate = false;
                    Progress.Visibility = Visibility.Collapsed;
                    Install.IsEnabled = true;
                }
                return;
            }

            if (_hasFile && _canLaunch && _app.Id != SelfUpdate.AppId)
            {
                var file = await App.Downloads.GetDownloadedFileAsync(_app.Id);
                if (file != null && DownloadManager.IsPackageFile(file.Name))
                {
                    var installLocal = await Ui.ResolveInstallAsync();
                    if (installLocal == null) return;
                    await InstallExistingFileAsync(file, installLocal.Method, installLocal.Code, _record?.Version ?? _app.Version);
                    return;
                }
            }

            var pick = await PickDistributionAsync(_canLaunch);
            if (pick == null) return;
            _distribution = pick;
            UpdateDependenciesText();

            Ui.InstallCredentials cachedInstall = null;
            async Task<Ui.InstallCredentials> GetInstallAsync()
            {
                if (cachedInstall == null)
                {
                    cachedInstall = await Ui.ResolveInstallAsync();
                }
                return cachedInstall;
            }

            var deps = SelectDependencies(_distribution.Dependencies, CurrentArchWant());
            var installDeps = false;
            if (_canLaunch && deps.Count > 0)
            {
                var lines = new List<string> { Strings.Get("DependenciesPromptText") };
                foreach (var d in deps)
                {
                    lines.Add("\u2022 " + d.AppTitle + (string.IsNullOrWhiteSpace(d.Version) ? string.Empty : " " + d.Version));
                }
                var ask = new ContentDialog
                {
                    Title = Strings.Get("DependenciesLabel"),
                    Content = new TextBlock { Text = string.Join("\n", lines), TextWrapping = TextWrapping.Wrap },
                    PrimaryButtonText = Strings.Get("InstallWithDependenciesButton"),
                    SecondaryButtonText = Strings.Get("InstallWithoutDependenciesButton"),
                    CloseButtonText = Strings.Get("CancelText")
                };
                var choice = await ask.ShowAsync();
                if (choice == ContentDialogResult.None) return;
                installDeps = choice == ContentDialogResult.Primary;
            }

            Install.IsEnabled = false;
            Progress.Visibility = Visibility.Visible;
            Progress.IsIndeterminate = true;
            try
            {
                if (installDeps)
                {
                    foreach (var dep in deps)
                    {
                        Status.Text = Strings.Get("DependencyDownloadingText") + " " + dep.AppTitle;
                        var depFile = await App.Downloads.DownloadAsync(dep.App, dep.AppTitle, null, dep.Version, dep.Id, false, dep.PackageFamilyName);
                        if (_canLaunch && DownloadManager.IsPackageFile(depFile.Name))
                        {
                            var depInstall = await GetInstallAsync();
                            if (depInstall == null) return;
                            Status.Text = Strings.Get("InstallingText") + " " + dep.AppTitle;
                            await SelfUpdate.InstallDownloadedFileAsync(depFile, depInstall.Method, depInstall.Code, false);
                        }
                    }
                }

                Status.Text = Strings.Get("DownloadingText");
                var file = await App.Downloads.DownloadAsync(_app.Id, _app.Title, _app.IconUrl, _distribution.Version, _distribution.Id, _canLaunch, _distribution.PackageFamilyName);
                Status.Text = Strings.Get("SavedText") + " " + file.Path;
                _hasFile = true;
                if (_canLaunch && DownloadManager.IsPackageFile(file.Name))
                {
                    var mainInstall = await GetInstallAsync();
                    if (mainInstall != null)
                    {
                        await InstallExistingFileAsync(file, mainInstall.Method, mainInstall.Code, _distribution.Version);
                    }
                }
                await LoadAsync(_app.Id);
            }
            catch (Exception ex)
            {
                Status.Text = Ui.DescribeError(ex);
            }
            finally
            {
                Progress.IsIndeterminate = false;
                Progress.Visibility = Visibility.Collapsed;
                Install.IsEnabled = true;
            }
        }

        async Task InstallExistingFileAsync(Windows.Storage.StorageFile file, string method, string code, string version)
        {
            var isUpdate = App.Downloads.Updates.Any(x => x.AppId == _app.Id);
            Status.Text = Strings.Get(isUpdate ? "SelfUpdateInstalling" : "InstallingText");
            App.Downloads.BeginInstall(_app.Id, _app.Title, _app.IconUrl, version, isUpdate);
            try
            {
                var result = await SelfUpdate.InstallDownloadedFileAsync(file, method, code, isUpdate);
                Status.Text = result;
                await App.Downloads.EndInstallAsync(_app.Id, method == "3" || method == "4", result);
            }
            catch (Exception ex)
            {
                Status.Text = Ui.DescribeError(ex);
                App.Downloads.FailInstall(_app.Id, _app.Title, _app.IconUrl, version, ex.Message);
            }
        }

        async void ClearContent_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                return;
            }

            await App.Downloads.RemoveRecordForAppAsync(_app.Id);
            _hasFile = false;
            Status.Text = Strings.Get("CacheClearedText");
            await LoadAsync(_app.Id);
        }

        async void ShowInFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null) return;
            await App.Downloads.ShowInFolderAsync(_app.Id);
        }

        void Author_Click(object sender, RoutedEventArgs e)
        {
            if (_app?.User != null)
            {
                Frame.Navigate(typeof(DeveloperPage), _app.User.Id);
            }
        }

        void OtherDeveloper_Click(object sender, RoutedEventArgs e)
        {
            if (_app?.User != null)
            {
                Frame.Navigate(typeof(DeveloperPage), _app.User.Id);
            }
        }

        async void DeveloperSite_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null || string.IsNullOrWhiteSpace(_app.DeveloperSite))
            {
                Status.Text = Strings.Get("NoDeveloperSiteText");
                return;
            }

            await Ui.OpenUrlAsync(_app.DeveloperSite);
        }

        async void Report_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                return;
            }

            await Ui.OpenUrlAsync("https://lunastore.app/report_app.php?id=" + _app.Id);
        }

        async Task EnsureMeLoadedAsync()
        {
            if (_meLoaded) return;
            if (!App.Client.IsAuthenticated)
            {
                _myUserId = null;
                _meLoaded = true;
                return;
            }
            try
            {
                var me = await App.Client.GetMeAsync();
                _myUserId = me?.Id;
                _meLoaded = true;
            }
            catch
            {
                _myUserId = null;
            }
        }

        Task UpdateCollectionActionAsync()
        {
            if (_app == null) return Task.CompletedTask;
            var count = _app.CollectionIds?.Count ?? 0;
            var label = Strings.Get("CollectionButtonText");
            CollectionActionButton.Content = count > 0 ? label + " (" + count.ToString(App.UiCulture) + ")" : label;
            return Task.CompletedTask;
        }

        void ApplyMembership(V3CollectionMembership membership, long collectionId, bool added)
        {
            if (_app == null) return;
            if (membership != null)
            {
                _app.CollectionIds = membership.CollectionIds ?? new List<long>();
                _app.InCollection = membership.InCollection;
                return;
            }

            var ids = new List<long>(_app.CollectionIds ?? new List<long>());
            if (added && !ids.Contains(collectionId)) ids.Add(collectionId);
            if (!added) ids.RemoveAll(x => x == collectionId);
            _app.CollectionIds = ids;
            _app.InCollection = ids.Count > 0;
        }

        async void CollectionAction_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null) return;
            if (!App.Client.IsAuthenticated)
            {
                Status.Text = Strings.Get("SignInToCollectText");
                return;
            }

            try
            {
                var me = await App.Client.GetMeAsync();
                var collections = await App.Client.GetCollectionsAsync(me.Id, 100);
                var panel = new StackPanel();
                var items = new List<Tuple<V3Collection, CheckBox, bool>>();
                var ids = new HashSet<long>(_app.CollectionIds ?? new List<long>());
                foreach (var collection in collections.Results ?? new List<V3Collection>())
                {
                    if (collection == null || collection.IsSystem) continue;
                    var has = ids.Contains(collection.Id);
                    var title = string.IsNullOrWhiteSpace(collection.Title) ? ("#" + collection.Id) : collection.Title;
                    var cb = new CheckBox { Content = title, IsChecked = has, Tag = collection };
                    panel.Children.Add(cb);
                    items.Add(Tuple.Create(collection, cb, has));
                }
                if (items.Count == 0)
                {
                    panel.Children.Add(new TextBlock { Text = Strings.Get("CollectionsEmpty.Text"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) });
                }

                var dialog = new ContentDialog
                {
                    Title = Strings.Get("ChooseCollectionTitle"),
                    Content = new ScrollViewer { Content = panel, MaxHeight = 360 },
                    PrimaryButtonText = Strings.Get("DoneText"),
                    CloseButtonText = Strings.Get("CancelText")
                };

                var result = await dialog.ShowAsync();
                if (result != ContentDialogResult.Primary) return;

                foreach (var item in items)
                {
                    var now = item.Item2.IsChecked == true;
                    if (now && !item.Item3)
                    {
                        var membership = await App.Client.AddCollectionAppAsync(item.Item1.Id, _app.Id);
                        ApplyMembership(membership, item.Item1.Id, true);
                    }
                    else if (!now && item.Item3)
                    {
                        var membership = await App.Client.RemoveCollectionAppAsync(item.Item1.Id, _app.Id);
                        ApplyMembership(membership, item.Item1.Id, false);
                    }
                }
                await UpdateCollectionActionAsync();
            }
            catch (Exception ex)
            {
                Status.Text = Ui.DescribeError(ex);
            }
        }

        void Screenshot_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var url = (sender as FrameworkElement)?.DataContext as string;
            if (string.IsNullOrEmpty(url))
            {
                url = (sender as Image)?.Source?.ToString();
            }

            if (!string.IsNullOrEmpty(url))
            {
                Frame.Navigate(typeof(ScreenshotPage), url);
            }
        }

        void Star_Click(object sender, RoutedEventArgs e)
        {
            var tag = (sender as FrameworkElement)?.Tag?.ToString();
            int value;
            if (int.TryParse(tag, out value))
            {
                _rating = value;
                UpdateStars();
            }
        }

        void UpdateStars()
        {
            Star1.Content = _rating >= 1 ? "\u2605" : "\u2606";
            Star2.Content = _rating >= 2 ? "\u2605" : "\u2606";
            Star3.Content = _rating >= 3 ? "\u2605" : "\u2606";
            Star4.Content = _rating >= 4 ? "\u2605" : "\u2606";
            Star5.Content = _rating >= 5 ? "\u2605" : "\u2606";
        }

        async void ReviewFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_reviewFiltersReady || _app == null) return;
            _reviewOrdering = (ReviewSortBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "-created_at";
            var ratingTag = (ReviewRatingFilterBox.SelectedItem as ComboBoxItem)?.Tag as string;
            int parsed;
            _reviewRating = int.TryParse(ratingTag, out parsed) ? (int?)parsed : null;
            await LoadReviewsAsync(false);
        }

        async void LoadMoreReviews_Click(object sender, RoutedEventArgs e)
        {
            await LoadReviewsAsync(true);
        }

        async Task LoadReviewsAsync(bool append)
        {
            if (_app == null || _reviewsLoading) return;
            _reviewsLoading = true;
            LoadMoreReviewsButton.IsEnabled = false;
            try
            {
                await EnsureMeLoadedAsync();
                var offset = append ? _reviewsOffset : 0;
                var page = await App.Client.GetAppReviewsAsync(_app.Id, _reviewOrdering, _reviewRating, ReviewPageSize, offset);
                var fresh = (page.Results ?? new List<V3Review>()).Select(r => new ReviewView(r)).ToList();
                List<ReviewView> merged;
                if (append)
                {
                    merged = new List<ReviewView>(ReviewList.ItemsSource as List<ReviewView> ?? new List<ReviewView>());
                    foreach (var item in fresh)
                    {
                        if (!merged.Any(x => x.Id == item.Id)) merged.Add(item);
                    }
                }
                else
                {
                    merged = fresh;
                }
                _reviewsOffset = offset + fresh.Count;
                ReviewList.ItemsSource = merged;
                NoReviewsText.Text = Strings.Get("NoReviewsText.Text");
                NoReviewsText.Visibility = merged.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                LoadMoreReviewsButton.Visibility = (!string.IsNullOrEmpty(page.Next) || _reviewsOffset < page.Count) && merged.Count > 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                if (!append)
                {
                    ReviewList.ItemsSource = null;
                    NoReviewsText.Text = Ui.DescribeError(ex);
                    NoReviewsText.Visibility = Visibility.Visible;
                }
                LoadMoreReviewsButton.Visibility = Visibility.Collapsed;
            }
            finally
            {
                LoadMoreReviewsButton.IsEnabled = true;
                _reviewsLoading = false;
            }
        }

        async void SendReview_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                return;
            }

            if (!_app.AllowReviews)
            {
                Status.Text = Strings.Get("ReviewsDisabledText");
                return;
            }

            if (!App.Client.IsAuthenticated)
            {
                Status.Text = Strings.Get("SignInToCollectText");
                return;
            }

            SendReviewButton.IsEnabled = false;
            try
            {
                var saved = await App.Client.UpsertReviewAsync(_app.Id, _rating, ReviewInput.Text ?? string.Empty);
                ReviewInput.Text = string.Empty;
                if (saved != null && string.Equals(saved.Status, "pending", StringComparison.OrdinalIgnoreCase))
                {
                    Status.Text = Strings.Get("ReviewPendingText");
                }
                else
                {
                    Status.Text = Strings.Get("ReviewSavedText");
                }
                await LoadReviewsAsync(false);
                await RefreshRatingAsync();
            }
            catch (Exception ex)
            {
                Status.Text = Ui.DescribeError(ex);
            }
            finally
            {
                SendReviewButton.IsEnabled = true;
            }
        }

        async void DeleteReview_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null) return;
            if (!App.Client.IsAuthenticated)
            {
                Status.Text = Strings.Get("SignInToCollectText");
                return;
            }

            var confirm = new ContentDialog
            {
                Title = Strings.Get("DeleteReviewButton"),
                Content = Strings.Get("DeleteReviewConfirmText"),
                PrimaryButtonText = Strings.Get("DeleteReviewButton"),
                CloseButtonText = Strings.Get("CancelText")
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;

            DeleteReviewButton.IsEnabled = false;
            try
            {
                await App.Client.DeleteReviewAsync(_app.Id);
                Status.Text = Strings.Get("ReviewDeletedText");
                await LoadReviewsAsync(false);
                await RefreshRatingAsync();
            }
            catch (LunaStoreException ex) when (ex.StatusCode == 404)
            {
                Status.Text = Strings.Get("NoOwnReviewText");
            }
            catch (Exception ex)
            {
                Status.Text = Ui.DescribeError(ex);
            }
            finally
            {
                DeleteReviewButton.IsEnabled = true;
            }
        }

        async Task RefreshRatingAsync()
        {
            if (_app == null) return;
            try
            {
                var fresh = await App.Client.GetAppAsync(_app.Id);
                if (fresh != null)
                {
                    _app.Rating = fresh.Rating;
                    _app.ReviewsCount = fresh.ReviewsCount;
                    _app.AllowReviews = fresh.AllowReviews;
                    UpdateMeta();
                    UpdateReviewPanels();
                }
            }
            catch
            {
            }
        }

        void ReviewAuthor_Click(object sender, RoutedEventArgs e)
        {
            var tag = (sender as FrameworkElement)?.Tag;
            long userId = 0;
            if (tag is long l) userId = l;
            else if (tag != null) long.TryParse(tag.ToString(), out userId);
            if (userId > 0)
            {
                Frame.Navigate(typeof(DeveloperPage), userId);
            }
        }

        void Back_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }

        static string CurrentArchWant()
        {
            var arch = Windows.ApplicationModel.Package.Current.Id.Architecture.ToString().ToLowerInvariant();
            return arch.Contains("arm") ? "arm" : "x86";
        }

        static bool DependencyMatchesArch(V3DistributionDependency d, string want)
        {
            var hay = ((d == null ? string.Empty : d.Version) ?? string.Empty) + " " + ((d == null ? string.Empty : d.DownloadUrl) ?? string.Empty);
            hay = hay.ToLowerInvariant();
            var hasArm = hay.Contains("arm");
            var hasX86 = hay.Contains("x86") || hay.Contains("x64") || hay.Contains("amd64");
            if (!hasArm && !hasX86) return true;
            if (want == "arm") return hasArm;
            return hasX86 && !hasArm;
        }

        static int DependencyArchScore(V3DistributionDependency d, string want)
        {
            var hay = ((d == null ? string.Empty : d.Version) ?? string.Empty) + " " + ((d == null ? string.Empty : d.DownloadUrl) ?? string.Empty);
            hay = hay.ToLowerInvariant();
            var hasArm = hay.Contains("arm");
            var hasX86 = hay.Contains("x86") || hay.Contains("x64") || hay.Contains("amd64");
            if (want == "arm")
            {
                if (hasArm && !hasX86) return 3;
                if (hasArm) return 2;
                if (!hasArm && !hasX86) return 1;
                return 0;
            }
            if (hasX86 && !hasArm) return 3;
            if (hasX86) return 2;
            if (!hasArm && !hasX86) return 1;
            return 0;
        }

        static List<V3DistributionDependency> SelectDependencies(IEnumerable<V3DistributionDependency> deps, string want)
        {
            var list = (deps ?? new List<V3DistributionDependency>()).Where(d => d != null && d.HasDownload && d.Id > 0).ToList();
            var groups = new Dictionary<string, V3DistributionDependency>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (var d in list)
            {
                if (!DependencyMatchesArch(d, want))
                {
                    continue;
                }
                var key = !string.IsNullOrWhiteSpace(d.PackageFamilyName)
                    ? "pfn:" + d.PackageFamilyName.Trim()
                    : (d.App > 0 ? "app:" + d.App.ToString(CultureInfo.InvariantCulture) : "id:" + d.Id.ToString(CultureInfo.InvariantCulture));
                V3DistributionDependency existing;
                if (!groups.TryGetValue(key, out existing))
                {
                    groups[key] = d;
                    order.Add(key);
                    continue;
                }
                if (DependencyArchScore(d, want) > DependencyArchScore(existing, want))
                {
                    groups[key] = d;
                }
            }
            var result = new List<V3DistributionDependency>();
            foreach (var key in order)
            {
                V3DistributionDependency value;
                if (groups.TryGetValue(key, out value)) result.Add(value);
            }
            return result;
        }
        static string FormatDistributionLanguage(string code)
        {
            switch ((code ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "all": return Strings.Get("LanguageAllText");
                case "ru": return Strings.Get("LangRu");
                case "en": return Strings.Get("LangEn");
                case "uk": return Strings.Get("LangUk");
                case "be": return Strings.Get("LangBe");
                case "kk": return Strings.Get("LangKk");
                default: return code;
            }
        }

        sealed class ReviewView
        {
            public ReviewView(V3Review review)
            {
                Id = review.Id;
                User = review.User ?? new V3User();
                UserId = User.Id;
                Rating = review.Rating;
                var stars = Math.Max(0, Math.Min(5, review.Rating));
                RatingStars = new string((char)0x2605, stars) + new string((char)0x2606, 5 - stars);
                var text = (review.Text ?? string.Empty).Trim();
                DisplayText = text;
                DisplayTextVisibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
                CreatedAtText = review.CreatedAt.HasValue ? App.FormatDateTime(review.CreatedAt.Value) : string.Empty;
                CreatedAtVisibility = review.CreatedAt.HasValue ? Visibility.Visible : Visibility.Collapsed;

                var pending = string.Equals(review.Status, "pending", StringComparison.OrdinalIgnoreCase);
                StatusText = pending ? Strings.Get("ReviewPendingBadgeText") : string.Empty;
                StatusVisibility = pending ? Visibility.Visible : Visibility.Collapsed;

                ReplyText = review.DeveloperReply ?? string.Empty;
                ReplyVisibility = string.IsNullOrWhiteSpace(ReplyText) ? Visibility.Collapsed : Visibility.Visible;
                var replyParts = new List<string> { Strings.Get("DeveloperReplyLabel") };
                if (!string.IsNullOrWhiteSpace(review.DeveloperReplyBy?.Username)) replyParts.Add(review.DeveloperReplyBy.Username);
                if (review.DeveloperReplyAt.HasValue) replyParts.Add(App.FormatDateTime(review.DeveloperReplyAt.Value));
                ReplyHeader = string.Join(" \u00B7 ", replyParts);
            }

            public long Id { get; }
            public long UserId { get; }
            public V3User User { get; }
            public int Rating { get; }
            public string RatingStars { get; }
            public string DisplayText { get; }
            public Visibility DisplayTextVisibility { get; }
            public string CreatedAtText { get; }
            public Visibility CreatedAtVisibility { get; }
            public string StatusText { get; }
            public Visibility StatusVisibility { get; }
            public string ReplyHeader { get; }
            public string ReplyText { get; }
            public Visibility ReplyVisibility { get; }
        }
    }
}
