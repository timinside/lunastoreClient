using System;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace LunaStore.App
{
    public sealed partial class ScreenshotPage : Page
    {
        public ScreenshotPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            var url = e.Parameter as string;
            if (!string.IsNullOrEmpty(url))
            {
                ImageView.Source = new BitmapImage(new Uri(url));
            }
        }

        void Back_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }
    }
}
