using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LunaStore.App.Services;
using LunaStore.Core.Models;
using Windows.UI.Xaml.Media.Imaging;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace LunaStore.App
{
    public sealed partial class AppDetailPage : Page
    {
        const string PhonePlatform = "windows_10_mobile";

        V3Application _app;
        V3Distribution _distribution;
        bool _canLaunch;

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
                AppDescription.Text = _app.Description;
                if (!string.IsNullOrEmpty(_app.IconUrl))
                {
                    Icon.Source = new BitmapImage(new Uri(_app.IconUrl));
                }

                var meta = new List<string>();
                if (!string.IsNullOrEmpty(_app.Version))
                {
                    meta.Add(_app.Version);
                }

                if (_app.Price.HasValue)
                {
                    meta.Add(_app.Price.Value == 0 ? Strings.Get("FreeText") : _app.Price.Value.ToString());
                }

                meta.Add(Strings.Get("PlatformsText") + ": " + _app.Platforms.Count);
                Meta.Text = string.Join("  ·  ", meta);

                var compatible = _app.Platforms.Any(p => p.Code == PhonePlatform);
                var distributions = await App.Client.GetAppDistributionsAsync(id, 100);
                var compatibleDistribution = distributions.Results.FirstOrDefault(d => d.HasDownload && d.Platform != null && d.Platform.Code == PhonePlatform);
                var anyDistribution = distributions.Results.FirstOrDefault(d => d.HasDownload);

                Compatibility.Text = string.Empty;
                Compatibility.Visibility = Visibility.Collapsed;
                Install.Visibility = Visibility.Collapsed;
                _canLaunch = false;

                if (compatible && compatibleDistribution != null)
                {
                    _distribution = compatibleDistribution;
                    _canLaunch = true;
                    Install.Content = Strings.Get("DownloadAndInstallText");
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
                    if (Settings.AllowIncompatibleDownloads && anyDistribution != null)
                    {
                        _distribution = anyDistribution;
                        _canLaunch = false;
                        Install.Content = Strings.Get("DownloadOnlyText");
                        Install.Visibility = Visibility.Visible;
                    }
                }

                var reviews = await App.Client.GetAppReviewsAsync(id);
                ReviewList.ItemsSource = reviews.Results;
                NoReviewsText.Visibility = reviews.Results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                Status.Text = ex.Message;
            }
        }

        async void Install_Click(object sender, RoutedEventArgs e)
        {
            if (_distribution == null || _app == null)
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

        void Back_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }
    }
}
