using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LunaStore.App.Services;
using LunaStore.Core.Models;
using Windows.System;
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

        V3Application _app;
        V3Distribution _distribution;
        DownloadRecordInfo _record;
        SelfUpdateInfo _selfUpdate;
        List<V3Distribution> _distributions = new List<V3Distribution>();
        bool _canLaunch;
        bool _hasFile;
        string _fileName;
        int _rating = 5;

        public AppDetailPage()
        {
            InitializeComponent();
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

        async Task LoadAsync(long id)
        {
            try
            {
                _app = await App.Client.GetAppAsync(id);
                AppTitle.Text = _app.Title;
                var official = _app.IsOfficialPublisher || _app.IsOfficial;
                OfficialBadge.Visibility = official ? Visibility.Visible : Visibility.Collapsed;
                OfficialBadgeText.Text = Strings.Get("OfficialPublisherBadge");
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

                var meta = new List<string>();
                if (_app.Id > 0) meta.Add("#" + _app.Id);
                Meta.Text = string.Join("  ·  ", meta);

                ScreenshotsList.ItemsSource = _app.ScreenshotUrls ?? new List<string>();
                NoScreenshotsText.Visibility = _app.ScreenshotUrls != null && _app.ScreenshotUrls.Count > 0 ? Visibility.Collapsed : Visibility.Visible;

                Markdown.Render(DescriptionBlock, PickLocalized(_app.Description, _app.DescriptionEn));
                Markdown.Render(RequirementsBlock, string.IsNullOrWhiteSpace(PickLocalized(_app.Requirements, _app.RequirementsEn)) ? "-" : PickLocalized(_app.Requirements, _app.RequirementsEn));
                SupportedPlatformsText.Text = Strings.Get("SupportedPlatformsText") + ": " + string.Join(", ", _app.Platforms.Select(p => p.Name));

                var compatible = _app.Platforms.Any(p => p.Code == PhonePlatform);
                var distributions = await App.Client.GetAppDistributionsAsync(id, 100);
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
                _canLaunch = false;
                _distribution = null;
                _selfUpdate = null;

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
                    if (_hasFile)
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
                }
                else
                {
                    Compatibility.Text = anyDistribution == null ? Strings.Get("NoContentForDownloadText") : Strings.Get("IncompatibleText");
                    Compatibility.Visibility = Visibility.Visible;
                    if (_hasFile)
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
                    }
                }

                var reviews = await App.Client.GetAppReviewsAsync(id);
                ReviewList.ItemsSource = reviews.Results.Select((r, i) => new ReviewView(r, i)).ToList();
                NoReviewsText.Visibility = reviews.Results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                await UpdateCollectionActionAsync();
            }
            catch (Exception ex)
            {
                Status.Text = ex.Message;
            }
        }

        async Task<V3Distribution> PickDistributionAsync(bool compatibleOnly)
        {
            var arch = Windows.ApplicationModel.Package.Current.Id.Architecture.ToString().ToLowerInvariant();
            var want = arch.Contains("arm") ? "arm" : "x86";
            var list = (compatibleOnly
                ? _distributions.Where(d => d.Platform != null && d.Platform.Code == PhonePlatform)
                : _distributions).OrderByDescending(d => DownloadManager.MatchesArch(d, want)).ToList();
            if (list.Count == 0) return null;

            var lv = new ListView { SelectionMode = ListViewSelectionMode.Single, MaxHeight = 220 };
            var noteLabel = new TextBlock { Text = Strings.Get("VersionChangelogLabel"), Margin = new Thickness(0, 8, 0, 4), FontWeight = Windows.UI.Text.FontWeights.SemiBold };
            var noteText = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var noteScroll = new ScrollViewer { MaxHeight = 180, Content = noteText, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            foreach (var d in list)
            {
                var name = string.IsNullOrWhiteSpace(d.Version) ? ("#" + d.Id) : d.Version;
                var platform = d.Platform == null ? string.Empty : (d.Platform.Name ?? d.Platform.Code ?? string.Empty);
                var text = string.IsNullOrWhiteSpace(platform) ? name : (name + " - " + platform);
                lv.Items.Add(new ListViewItem { Content = text, Tag = d });
            }
            void ShowNote()
            {
                var d = (lv.SelectedItem as ListViewItem)?.Tag as V3Distribution;
                var n = d == null ? null : (string.IsNullOrWhiteSpace(d.ReleaseDescription) ? (string.IsNullOrWhiteSpace(d.Changelog) ? d.Note : d.Changelog) : d.ReleaseDescription);
                noteText.Text = string.IsNullOrWhiteSpace(n) ? string.Empty : n.Trim();
                var show = !string.IsNullOrWhiteSpace(noteText.Text); noteLabel.Visibility = show ? Visibility.Visible : Visibility.Collapsed; noteScroll.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            }
            lv.SelectionChanged += (s, e) => ShowNote();
            lv.SelectedIndex = 0;
            ShowNote();
            var panel = new StackPanel();
            panel.Children.Add(lv);
            panel.Children.Add(noteLabel);
            panel.Children.Add(noteScroll);
            var dialog = new ContentDialog
            {
                Title = Strings.Get("VersionSelectTitle"),
                Content = panel,
                PrimaryButtonText = "OK",
                CloseButtonText = Strings.Get("CancelText")
            };
            var res = await dialog.ShowAsync();
            if (res != ContentDialogResult.Primary) return null;
            return (lv.SelectedItem as ListViewItem)?.Tag as V3Distribution;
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
                var method = await SelfUpdate.ResolveInstallMethodAsync();
                if (method == null) return;
                string code = null;
                if (method == "4")
                {
                    var panel = new StackPanel();
                    var urlBox = new TextBox { Header = Strings.Get("DevicePortalUrlLabel"), Text = Settings.DevicePortalUrl };
                    var passBox = new PasswordBox { PlaceholderText = Strings.Get("DevicePortalPasswordPlaceholder") };
                    passBox.Password = Settings.DevicePortalPassword;
                    panel.Children.Add(urlBox);
                    panel.Children.Add(passBox);
                    var dlg = new ContentDialog { Title = Strings.Get("InstallMethod4"), Content = panel, PrimaryButtonText = "OK", SecondaryButtonText = Strings.Get("CancelText") };
                    if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;
                    code = passBox.Password ?? string.Empty;
                    Settings.DevicePortalUrl = string.IsNullOrWhiteSpace(urlBox.Text) ? "http://127.0.0.1:10080" : urlBox.Text.Trim();
                    Settings.DevicePortalPassword = code;
                }
                Install.IsEnabled = false;
                Progress.Visibility = Visibility.Visible;
                Progress.IsIndeterminate = true;
                Status.Text = Strings.Get("DownloadingText");
                try
                {
                    var result = await SelfUpdate.DownloadAndInstallAsync(_selfUpdate.Url, method, code, null);
                    Status.Text = result;
                }
                catch (Exception ex)
                {
                    Status.Text = ex.Message;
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
                    var method = await SelfUpdate.ResolveInstallMethodAsync();
                    if (method == null) return;
                    string code = null;
                    if (method == "4")
                    {
                        var panel = new StackPanel();
                        var urlBox = new TextBox { Header = Strings.Get("DevicePortalUrlLabel"), Text = Settings.DevicePortalUrl };
                        var passBox = new PasswordBox { PlaceholderText = Strings.Get("DevicePortalPasswordPlaceholder") };
                        passBox.Password = Settings.DevicePortalPassword;
                        panel.Children.Add(urlBox);
                        panel.Children.Add(passBox);
                        var dlg = new ContentDialog { Title = Strings.Get("InstallMethod4"), Content = panel, PrimaryButtonText = "OK", SecondaryButtonText = Strings.Get("CancelText") };
                        if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;
                        code = passBox.Password ?? string.Empty;
                        Settings.DevicePortalUrl = string.IsNullOrWhiteSpace(urlBox.Text) ? "http://127.0.0.1:10080" : urlBox.Text.Trim();
                        Settings.DevicePortalPassword = code;
                    }
                    var isUpdate = App.Downloads.Updates.Any(x => x.AppId == _app.Id);
                    Status.Text = Strings.Get(isUpdate ? "SelfUpdateInstalling" : "InstallingText");
                    App.Downloads.BeginInstall(_app.Id, _app.Title, _app.IconUrl, _record?.Version ?? _app.Version, isUpdate);
                    try
                    {
                        var result = await SelfUpdate.InstallDownloadedFileAsync(file, method, code, isUpdate);
                        Status.Text = result;
                        await App.Downloads.EndInstallAsync(_app.Id, method == "3" || method == "4", result);
                    }
                    catch (Exception ex)
                    {
                        Status.Text = ex.Message;
                        App.Downloads.FailInstall(_app.Id, _app.Title, _app.IconUrl, _record?.Version ?? _app.Version, ex.Message);
                    }
                    return;
                }
            }

            var pick = await PickDistributionAsync(_canLaunch);
            if (pick == null) return;
            _distribution = pick;

            Install.IsEnabled = false;
            Progress.Visibility = Visibility.Visible;
            Progress.IsIndeterminate = true;
            Status.Text = Strings.Get("DownloadingText");
            try
            {
                var file = await App.Downloads.DownloadAsync(_app.Id, _app.Title, _app.IconUrl, _distribution.Version, _distribution.Id, _canLaunch);
                Status.Text = Strings.Get("SavedText") + " " + file.Path;
                _hasFile = true;
                if (_canLaunch && DownloadManager.IsPackageFile(file.Name))
                {
                    var method = await SelfUpdate.ResolveInstallMethodAsync();
                    if (method == null) return;
                    string code = null;
                    if (method == "4")
                    {
                        var panel = new StackPanel();
                        var urlBox = new TextBox { Header = Strings.Get("DevicePortalUrlLabel"), Text = Settings.DevicePortalUrl };
                        var passBox = new PasswordBox { PlaceholderText = Strings.Get("DevicePortalPasswordPlaceholder") };
                        passBox.Password = Settings.DevicePortalPassword;
                        panel.Children.Add(urlBox);
                        panel.Children.Add(passBox);
                        var dlg = new ContentDialog { Title = Strings.Get("InstallMethod4"), Content = panel, PrimaryButtonText = "OK", SecondaryButtonText = Strings.Get("CancelText") };
                        if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;
                        code = passBox.Password ?? string.Empty;
                        Settings.DevicePortalUrl = string.IsNullOrWhiteSpace(urlBox.Text) ? "http://127.0.0.1:10080" : urlBox.Text.Trim();
                        Settings.DevicePortalPassword = code;
                    }
                    var isUpdate = App.Downloads.Updates.Any(x => x.AppId == _app.Id);
                    Status.Text = Strings.Get(isUpdate ? "SelfUpdateInstalling" : "InstallingText");
                    App.Downloads.BeginInstall(_app.Id, _app.Title, _app.IconUrl, _distribution.Version, isUpdate);
                    try
                    {
                        var result = await SelfUpdate.InstallDownloadedFileAsync(file, method, code, isUpdate);
                        Status.Text = result;
                        await App.Downloads.EndInstallAsync(_app.Id, method == "3" || method == "4", result);
                    }
                    catch (Exception ex)
                    {
                        Status.Text = ex.Message;
                        App.Downloads.FailInstall(_app.Id, _app.Title, _app.IconUrl, _distribution?.Version ?? _app.Version, ex.Message);
                    }
                }
                await LoadAsync(_app.Id);
            }
            catch (Exception ex)
            {
                Status.Text = ex.Message;
            }
            finally
            {
                Progress.IsIndeterminate = false;
                Progress.Visibility = Visibility.Collapsed;
                Install.IsEnabled = true;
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

        Task UpdateCollectionActionAsync()
        {
            CollectionActionButton.Content = Strings.Get("AddToCollectionButton.Content");
            return Task.CompletedTask;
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
                foreach (var collection in collections.Results)
                {
                    var apps = await App.Client.GetCollectionAppsAsync(collection.Id, 100);
                    var has = apps.Results.Any(a => a.Id == _app.Id);
                    var cb = new CheckBox { Content = collection.Title, IsChecked = has, Tag = collection };
                    panel.Children.Add(cb);
                    items.Add(Tuple.Create(collection, cb, has));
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
                        await App.Client.AddCollectionAppAsync(item.Item1.Id, _app.Id);
                    }
                    else if (!now && item.Item3)
                    {
                        await App.Client.RemoveCollectionAppAsync(item.Item1.Id, _app.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                Status.Text = ex.Message;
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

        async void SendReview_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                return;
            }

            if (!App.Client.IsAuthenticated)
            {
                Status.Text = Strings.Get("SignInToCollectText");
                return;
            }

            try
            {
                await App.Client.UpsertReviewAsync(_app.Id, _rating, ReviewInput.Text ?? string.Empty);
                ReviewInput.Text = string.Empty;
                await LoadAsync(_app.Id);
            }
            catch (Exception ex)
            {
                Status.Text = ex.Message;
            }
        }

        void Back_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }

        static string PickLocalized(string ru, string en)
        {
            if (((Settings.Language ?? System.Globalization.CultureInfo.CurrentUICulture.Name) ?? string.Empty).StartsWith("en", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(en)) return en;
            return ru ?? string.Empty;
        }

        sealed class ReviewView
        {
            public ReviewView(V3Review review, int index)
            {
                User = review.User;
                Rating = review.Rating;
                var stars = Math.Max(0, Math.Min(5, review.Rating));
                RatingStars = new string((char)0x2605, stars) + new string((char)0x2606, 5 - stars);
                var text = (review.Text ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(text))
                {
                    var options = new[]
                    {
                        Strings.Get("EmptyReview1"),
                        Strings.Get("EmptyReview2"),
                        Strings.Get("EmptyReview3"),
                        RatingStars
                    };
                    DisplayText = options[Math.Abs(index) % options.Length];
                }
                else
                {
                    DisplayText = text;
                }
            }

            public V3User User { get; }
            public int Rating { get; }
            public string RatingStars { get; }
            public string DisplayText { get; }
        }
    }
}
