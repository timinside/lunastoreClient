using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LunaStore.App.Services;
using LunaStore.Core;
using LunaStore.Core.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace LunaStore.App
{
    public sealed partial class SearchResultsPage : Page
    {
        const int PageSize = 50;
        string _query = string.Empty;
        int _offset;
        bool _loading;

        public SearchResultsPage()
        {
            InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _query = (e.Parameter as string ?? string.Empty).Trim();
            TitleText.Text = Strings.Get("SearchResultsTitle");
            SubtitleText.Text = _query;
            SubtitleText.Visibility = string.IsNullOrEmpty(_query) ? Visibility.Collapsed : Visibility.Visible;
            await LoadAsync(false);
        }

        async Task LoadAsync(bool append)
        {
            if (_loading) return;
            if (string.IsNullOrEmpty(_query))
            {
                ResultsList.ItemsSource = null;
                MoreButton.Visibility = Visibility.Collapsed;
                StatusText.Text = Strings.Get("SearchEmpty.Text");
                StatusText.Visibility = Visibility.Visible;
                return;
            }

            _loading = true;
            MoreButton.IsEnabled = false;
            Ring.Visibility = Visibility.Visible;
            Ring.IsActive = true;
            if (!append)
            {
                ResultsList.ItemsSource = null;
                StatusText.Text = Strings.Get("LoadingText");
                StatusText.Visibility = Visibility.Visible;
            }
            try
            {
                var offset = append ? _offset : 0;
                var page = await App.Client.GetAppsAsync(new AppQuery
                {
                    Q = _query,
                    Limit = PageSize,
                    Offset = offset
                });
                var raw = page.Results ?? new List<V3Application>();
                var fresh = raw.Where(a => a != null && a.Id != SelfUpdate.AppId).ToList();
                _offset = offset + raw.Count;

                List<V3Application> items;
                if (append)
                {
                    items = new List<V3Application>(ResultsList.ItemsSource as List<V3Application> ?? new List<V3Application>());
                    foreach (var item in fresh)
                    {
                        if (!items.Any(x => x.Id == item.Id)) items.Add(item);
                    }
                }
                else
                {
                    items = fresh;
                }

                var scroll = FindScrollViewer(ResultsList);
                var oldOffset = scroll != null ? scroll.VerticalOffset : 0d;
                ResultsList.ItemsSource = null;
                ResultsList.ItemsSource = items;
                if (append)
                {
                    await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        var sv = FindScrollViewer(ResultsList);
                        if (sv != null) sv.ChangeView(null, oldOffset, null, true);
                    });
                }
                var hasMore = (!string.IsNullOrEmpty(page.Next) || _offset < page.Count) && raw.Count > 0;
                MoreButton.Visibility = hasMore ? Visibility.Visible : Visibility.Collapsed;
                StatusText.Text = Strings.Get("SearchEmpty.Text");
                StatusText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                if (!append)
                {
                    ResultsList.ItemsSource = null;
                    StatusText.Text = Ui.DescribeError(ex);
                    StatusText.Visibility = Visibility.Visible;
                }
                MoreButton.Visibility = Visibility.Collapsed;
            }
            finally
            {
                Ring.IsActive = false;
                Ring.Visibility = Visibility.Collapsed;
                MoreButton.IsEnabled = true;
                _loading = false;
            }
        }

        async void More_Click(object sender, RoutedEventArgs e)
        {
            await LoadAsync(true);
        }

        void ResultsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is V3Application app && app.Id > 0)
            {
                Frame.Navigate(typeof(AppDetailPage), app.Id);
            }
        }


        static Windows.UI.Xaml.Controls.ScrollViewer FindScrollViewer(Windows.UI.Xaml.DependencyObject root)
        {
            if (root == null) return null;
            var count = Windows.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                var child = Windows.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
                var sv = child as Windows.UI.Xaml.Controls.ScrollViewer;
                if (sv != null) return sv;
                var found = FindScrollViewer(child);
                if (found != null) return found;
            }
            return null;
        }        void Back_Click(object sender, RoutedEventArgs e)
        {
            if (Frame != null && Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }
    }
}
