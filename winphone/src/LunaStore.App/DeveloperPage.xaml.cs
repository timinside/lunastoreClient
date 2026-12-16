using System;
using System.Collections.Generic;
using System.Linq;
using LunaStore.App.Services;
using LunaStore.Core.Models;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace LunaStore.App
{
    public sealed partial class DeveloperPage : Page
    {
        public DeveloperPage()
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

        async System.Threading.Tasks.Task LoadAsync(long id)
        {
            try
            {
                var user = await App.Client.GetUserAsync(id);
                NameText.Text = user.Username;
                DescText.Text = user.Description ?? string.Empty;
                var status = user.IsDeveloper ? Strings.Get("DeveloperStatusText") : (string.IsNullOrWhiteSpace(user.Status) ? null : user.Status);
                DevStatusText.Text = status ?? string.Empty;
                DevStatusText.Visibility = string.IsNullOrWhiteSpace(status) ? Windows.UI.Xaml.Visibility.Collapsed : Windows.UI.Xaml.Visibility.Visible;
                if (!string.IsNullOrEmpty(user.AvatarUrl))
                {
                    AvatarBrush.ImageSource = new BitmapImage(new Uri(user.AvatarUrl));
                }

                var contacts = new List<string>();
                if (!string.IsNullOrWhiteSpace(user.Website)) contacts.Add(Strings.Get("WebsiteLabel") + ": " + user.Website);
                if (!string.IsNullOrWhiteSpace(user.Telegram)) contacts.Add("Telegram: " + user.Telegram);
                if (!string.IsNullOrWhiteSpace(user.Discord)) contacts.Add("Discord: " + user.Discord);
                if (!string.IsNullOrWhiteSpace(user.OpenVk)) contacts.Add("OpenVK: " + user.OpenVk);
                ContactText.Text = contacts.Count > 0 ? string.Join("\n", contacts) : "-";

                var page = await App.Client.GetAppsAsync(new LunaStore.Core.AppQuery { Author = id, Limit = 100 });
                var items = page.Results.Where(a => a.Id != SelfUpdate.AppId).ToList();
                if (((Settings.Language ?? System.Globalization.CultureInfo.CurrentUICulture.Name) ?? string.Empty).StartsWith("en", StringComparison.OrdinalIgnoreCase)) { foreach (var a in items) { if (!string.IsNullOrWhiteSpace(a.SloganEn)) a.Slogan = a.SloganEn; if (!string.IsNullOrWhiteSpace(a.DescriptionEn)) a.Description = a.DescriptionEn; } }
                AppsList.ItemsSource = items.Select(a => new { App = a, a.Id, a.Title, a.Slogan, a.IconUrl, PrivateLabel = Strings.Get("PrivateBadgeText"), PrivateVisibility = a.IsPrivate ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed }).ToList();
                EmptyText.Visibility = items.Count == 0 ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;

                try
                {
                    var reviews = await App.Client.GetUserReviewsAsync(id, 20);
                    ReviewsList.ItemsSource = reviews.Results.Select(r => new { AppTitle = "#" + r.AppId, Text = (new string((char)0x2605, Math.Max(0, Math.Min(5, r.Rating)))) + " " + (string.IsNullOrWhiteSpace(r.Text) ? Strings.Get("EmptyReview1") : r.Text) }).ToList();
                }
                catch
                {
                    ReviewsList.ItemsSource = null;
                }
            }
            catch (Exception ex)
            {
                EmptyText.Text = ex.Message;
                EmptyText.Visibility = Windows.UI.Xaml.Visibility.Visible;
            }
        }

        void Back_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }

        void AppsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var p = e.ClickedItem?.GetType().GetProperty("Id");
            if (p != null)
            {
                var id = p.GetValue(e.ClickedItem);
                if (id is long) { Frame.Navigate(typeof(AppDetailPage), (long)id); return; }
            }
            if (e.ClickedItem is V3Application app)
            {
                Frame.Navigate(typeof(AppDetailPage), app.Id);
            }
        }
    }
}
