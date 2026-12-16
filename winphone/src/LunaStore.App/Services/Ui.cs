using System;
using System.Threading.Tasks;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using LunaStore.Core.Models;

namespace LunaStore.App.Services
{
    public sealed class AppRow
    {
        public V3Application App { get; set; }
        public long Id { get; set; }
        public string Title { get; set; }
        public string Slogan { get; set; }
        public string IconUrl { get; set; }
        public string PrivateLabel { get; set; }
        public Visibility PrivateVisibility { get; set; }
    }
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
