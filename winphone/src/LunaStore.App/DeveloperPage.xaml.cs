using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LunaStore.App.Services;
using LunaStore.Core.Models;
using Windows.UI.Xaml.Controls;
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

        async Task LoadAsync(long id)
        {
            try
            {
                var user = await App.Client.GetUserAsync(id);
                NameText.Text = user.Username;
                DescText.Text = user.Description ?? string.Empty;
                var page = await App.Client.GetAppsAsync(new LunaStore.Core.AppQuery { Author = id, Limit = 100 });
                AppsList.ItemsSource = page.Results;
                EmptyText.Visibility = page.Results.Count == 0 ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;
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
            if (e.ClickedItem is V3Application app)
            {
                Frame.Navigate(typeof(AppDetailPage), app.Id);
            }
        }
    }
}
