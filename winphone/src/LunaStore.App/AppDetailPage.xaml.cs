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
        bool _canLaunch;
        bool _hasFile;
        int _rating = 5;
        long? _collectionIdWithApp;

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
                if (!string.IsNullOrEmpty(_app.Version))
                {
                    meta.Add(_app.Version);
                }
                Meta.Text = string.Join("  ·  ", meta);

                ScreenshotsList.ItemsSource = _app.ScreenshotUrls ?? new List<string>();
                NoScreenshotsText.Visibility = _app.ScreenshotUrls != null && _app.ScreenshotUrls.Count > 0 ? Visibility.Collapsed : Visibility.Visible;

                Markdown.Render(DescriptionBlock, PickLocalized(_app.Description, _app.DescriptionEn));
                Markdown.Render(RequirementsBlock, string.IsNullOrWhiteSpace(PickLocalized(_app.Requirements, _app.RequirementsEn)) ? "-" : PickLocalized(_app.Requirements, _app.RequirementsEn));
                SupportedPlatformsText.Text = Strings.Get("SupportedPlatformsText") + ": " + string.Join(", ", _app.Platforms.Select(p => p.Name));

                var compatible = _app.Platforms.Any(p => p.Code == PhonePlatform);
                var distributions = await App.Client.GetAppDistributionsAsync(id, 100);
                var compatibleDistribution = distributions.Results.FirstOrDefault(d => d.HasDownload && d.Platform != null && d.Platform.Code == PhonePlatform);
                var anyDistribution = distributions.Results.FirstOrDefault(d => d.HasDownload);
                _record = App.Downloads.GetRecordForApp(id);
                _hasFile = _record != null && await App.Downloads.HasDownloadedFileAsync(id);

                Compatibility.Text = string.Empty;
                Compatibility.Visibility = Visibility.Collapsed;
                Install.Visibility = Visibility.Collapsed;
                AlreadyDownloaded.Visibility = Visibility.Collapsed;
                ClearContentButton.Visibility = Visibility.Collapsed;
                _canLaunch = false;
                _distribution = null;

                if (compatible && compatibleDistribution != null)
                {
                    _distribution = compatibleDistribution;
                    _canLaunch = true;
                    if (_record != null && _record.Installed && _hasFile)
                    {
                        Install.Content = Strings.Get("LaunchText");
                        Install.Visibility = Visibility.Visible;
                        ClearContentButton.Content = Strings.Get("UninstallText");
                        ClearContentButton.Visibility = Visibility.Visible;
                    }
                    else if (_hasFile)
                    {
                        AlreadyDownloaded.Text = Strings.Get("AlreadyDownloadedText");
                        AlreadyDownloaded.Visibility = Visibility.Visible;
                        Install.Content = Strings.Get("InstallText");
                        Install.Visibility = Visibility.Visible;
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
                    if (_record != null && _record.Installed && _hasFile)
                    {
                        Install.Content = Strings.Get("LaunchText");
                        Install.Visibility = Visibility.Visible;
                        ClearContentButton.Content = Strings.Get("UninstallText");
                        ClearContentButton.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        if (_hasFile)
                        {
                            AlreadyDownloaded.Text = Strings.Get("AlreadyDownloadedText");
                            AlreadyDownloaded.Visibility = Visibility.Visible;
                            ClearContentButton.Content = Strings.Get("ClearContentButton.Content");
                            ClearContentButton.Visibility = Visibility.Visible;
                        }
                        if (Settings.AllowIncompatibleDownloads && anyDistribution != null)
                        {
                            _distribution = anyDistribution;
                            _canLaunch = false;
                            Install.Content = Strings.Get("DownloadOnlyText");
                            Install.Visibility = Visibility.Visible;
                        }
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

        async void Install_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                return;
            }

            if (_hasFile && _canLaunch)
            {
                var file = await App.Downloads.GetDownloadedFileAsync(_app.Id);
                if (file != null)
                {
                    try
                    {
                        await Launcher.LaunchFileAsync(file);
                        App.Downloads.MarkInstalled(_app.Id);
                        await LoadAsync(_app.Id);
                        return;
                    }
                    catch (Exception ex)
                    {
                        Status.Text = ex.Message;
                    }
                }
            }

            if (_distribution == null)
            {
                return;
            }

            Install.IsEnabled = false;
            Progress.Visibility = Visibility.Visible;
            Progress.IsIndeterminate = true;
            Status.Text = Strings.Get("DownloadingText");
            try
            {
                var file = await App.Downloads.DownloadAsync(_app.Id, _app.Title, _app.IconUrl, _distribution.Version, _distribution.Id, _canLaunch);
                Status.Text = Strings.Get("SavedText") + " " + file.Path;
                _hasFile = true;
                if (_canLaunch)
                {
                    try
                    {
                        await Launcher.LaunchFileAsync(file);
                        App.Downloads.MarkInstalled(_app.Id);
                    }
                    catch
                    {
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

        async Task UpdateCollectionActionAsync()
        {
            _collectionIdWithApp = null;
            CollectionActionButton.Content = Strings.Get("AddToCollectionButton.Content");
            if (_app == null || !App.Client.IsAuthenticated)
            {
                return;
            }

            try
            {
                var me = await App.Client.GetMeAsync();
                var collections = await App.Client.GetCollectionsAsync(me.Id, 100);
                foreach (var collection in collections.Results)
                {
                    var apps = await App.Client.GetCollectionAppsAsync(collection.Id, 1, 100);
                    if (apps.Results.Any(a => a.Id == _app.Id))
                    {
                        _collectionIdWithApp = collection.Id;
                        CollectionActionButton.Content = Strings.Get("RemoveFromCollectionButton.Content");
                        return;
                    }
                }
            }
            catch
            {
            }
        }

        async void CollectionAction_Click(object sender, RoutedEventArgs e)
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

            if (_collectionIdWithApp.HasValue)
            {
                try
                {
                    await App.Client.RemoveCollectionAppAsync(_collectionIdWithApp.Value, _app.Id);
                    Status.Text = Strings.Get("RemovedFromCollectionText");
                    await UpdateCollectionActionAsync();
                }
                catch (Exception ex)
                {
                    Status.Text = ex.Message;
                }
                return;
            }

            try
            {
                var me = await App.Client.GetMeAsync();
                var collections = await App.Client.GetCollectionsAsync(me.Id, 100);
                var list = new ListView
                {
                    ItemsSource = collections.Results,
                    DisplayMemberPath = "Title",
                    SelectionMode = ListViewSelectionMode.Single,
                    MaxHeight = 300
                };
                if (collections.Results.Count > 0)
                {
                    list.SelectedIndex = 0;
                }

                var panel = new StackPanel();
                panel.Children.Add(list);

                var dialog = new ContentDialog
                {
                    Title = Strings.Get("ChooseCollectionTitle"),
                    Content = panel,
                    PrimaryButtonText = Strings.Get("AddToCollectionButton.Content"),
                    SecondaryButtonText = Strings.Get("CreateCollectionButton"),
                    CloseButtonText = Strings.Get("CancelText")
                };

                var result = await dialog.ShowAsync();
                if (result == ContentDialogResult.Primary)
                {
                    var target = list.SelectedItem as V3Collection;
                    if (target == null)
                    {
                        return;
                    }

                    await App.Client.AddCollectionAppAsync(target.Id, _app.Id);
                    Status.Text = Strings.Get("AddedToCollectionText");
                    await UpdateCollectionActionAsync();
                }
                else if (result == ContentDialogResult.Secondary)
                {
                    await CreateCollectionAndAddAsync();
                }
            }
            catch (Exception ex)
            {
                Status.Text = ex.Message;
            }
        }
        async Task CreateCollectionAndAddAsync()
        {
            var nameBox = new TextBox { PlaceholderText = Strings.Get("CollectionNamePlaceholder") };
            var dialog = new ContentDialog
            {
                Title = Strings.Get("CreateCollectionTitle"),
                Content = nameBox,
                PrimaryButtonText = Strings.Get("CreateCollectionButton"),
                CloseButtonText = Strings.Get("CancelText")
            };

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary)
            {
                return;
            }

            var title = (nameBox.Text ?? string.Empty).Trim();
            if (title.Length == 0)
            {
                return;
            }

            var collection = await App.Client.CreateCollectionAsync(title, string.Empty, false);
            if (collection != null && _app != null)
            {
                await App.Client.AddCollectionAppAsync(collection.Id, _app.Id);
                Status.Text = Strings.Get("AddedToCollectionText");
                await UpdateCollectionActionAsync();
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
