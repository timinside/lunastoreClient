using System;
using System.Threading.Tasks;
using Windows.System;
using Windows.UI.Xaml.Controls;

namespace LunaStore.App.Services
{
    public static class Ui
    {
        public static async Task<bool> ConfirmAsync(string title, string content, string primary)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = content,
                PrimaryButtonText = primary,
                SecondaryButtonText = Strings.Get("CancelText")
            };
            var result = await dialog.ShowAsync();
            return result == ContentDialogResult.Primary;
        }

        public static async Task OpenUrlAsync(string url)
        {
            Uri uri;
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out uri))
            {
                return;
            }

            var ok = await ConfirmAsync(Strings.Get("OpenLinkTitle"), url, Strings.Get("OpenLinkButton"));
            if (ok)
            {
                await Launcher.LaunchUriAsync(uri);
            }
        }
    }
}
