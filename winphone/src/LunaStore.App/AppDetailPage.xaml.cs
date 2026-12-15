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

        public AppDetailPage()
        {
            InitializeComponent();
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
                AppAuthor.Text = _app.User == null ? string.Empty : _app.User.Username;
                if (!string.IsNullOrWhiteSpace(_app.OriginalAuthor))
                {
                    OriginalAuthorText.Text = Strings.Get("OriginalAuthorText") + ": " + _app.OriginalAuthor;
                    OriginalAuthorText.Visibility = Visibility.Visible;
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

                Markdown.Render(DescriptionBlock, _app.Description ?? string.Empty);
                RequirementsText.Text = string.IsNullOrWhiteSpace(_app.Requirements) ? "-" : _app.Requirements;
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
                    if (_hasFile)
                    {
                        AlreadyDownloaded.Text = Strings.Get("AlreadyDownloadedText");
                        AlreadyDownloaded.Visibility = Visibility.Visible;
                        Install.Content = Strings.Get("InstallText");
                        ClearContentButton.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        Install.Content = Strings.Get("DownloadAndInstallText");
                    }
                    Install.Visibility = Visibility.Visible;
                }
                else if (compatible)
                {
                    Compatibility.Text = Strings.Get("NoFilesText");
                    Compatibility.Visibility = Visibility.Visible;
                }
                else
                {
                    Compatibility.Text = Strings.Get("IncompatibleText");
                    Compatibility.Visibility = Visibility.Visible;
                    if (_hasFile)
                    {
                        AlreadyDownloaded.Text = Strings.Get("AlreadyDownloadedText");
                        AlreadyDownloaded.Visibility = Visibility.Visible;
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

                var reviews = await App.Client.GetAppReviewsAsync(id);
                ReviewList.ItemsSource = reviews.Results.Select((r, i) => new ReviewView(r, i)).ToList();
                NoReviewsText.Visibility = reviews.Results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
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

            Uri uri;
            if (Uri.TryCreate(_app.DeveloperSite, UriKind.Absolute, out uri))
            {
                await Launcher.LaunchUriAsync(uri);
            }
            else
            {
                Status.Text = Strings.Get("NoDeveloperSiteText");
            }
        }

        async void Report_Click(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                return;
            }

            var uri = new Uri("https://lunastore.app/report_app.php?id=" + _app.Id);
            try
            {
                await Launcher.LaunchUriAsync(uri);
            }
            catch
            {
                Status.Text = Strings.Get("ReportSentText");
            }
        }

        async void AddToCollection_Click(object sender, RoutedEventArgs e)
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
                var me = await App.Client.GetMeAsync();
                var collections = await App.Client.GetCollectionsAsync(me.Id, 100);
                var target = collections.Results.FirstOrDefault(c => !c.IsSystem) ?? collections.Results.FirstOrDefault();
                if (target == null)
                {
                    await App.Client.LikeAsync(_app.Id);
                    Status.Text = Strings.Get("AddedToCollectionText");
                    return;
                }

                await App.Client.AddCollectionAppAsync(target.Id, _app.Id);
                Status.Text = Strings.Get("AddedToCollectionText");
            }
            catch (Exception ex)
            {
                Status.Text = ex.Message;
            }
        }

        async void Screenshot_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var url = (sender as Image)?.Source?.ToString();
            if (string.IsNullOrEmpty(url))
            {
                url = (sender as FrameworkElement)?.DataContext as string;
            }
            Uri uri;
            if (!string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out uri))
            {
                await Launcher.LaunchUriAsync(uri);
            }
        }

        void Back_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }

        sealed class ReviewView
        {
            public ReviewView(V3Review review, int index)
            {
                User = review.User;
                Rating = review.Rating;
                var text = (review.Text ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(text))
                {
                    var options = new[]
                    {
                        Strings.Get("EmptyReview1"),
                        Strings.Get("EmptyReview2"),
                        Strings.Get("EmptyReview3"),
                        "★ " + review.Rating + "/5"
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
            public string DisplayText { get; }
        }
    }
}
