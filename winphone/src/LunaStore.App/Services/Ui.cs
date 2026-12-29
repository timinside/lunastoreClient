using System;
using System.Threading.Tasks;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using LunaStore.Core;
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

        public sealed class InstallCredentials
        {
            public string Method { get; set; }
            public string Code { get; set; }
        }

        public static async Task<InstallCredentials> ResolveInstallAsync()
        {
            var method = await SelfUpdate.ResolveInstallMethodAsync();
            if (method == null)
            {
                return null;
            }
            string code = null;
            if (method == "4")
            {
                var panel = new StackPanel();
                var urlBox = new TextBox { Header = Strings.Get("DevicePortalUrlLabel"), Text = Settings.DevicePortalUrl };
                var passBox = new PasswordBox { PlaceholderText = Strings.Get("DevicePortalPasswordPlaceholder"), Password = Settings.DevicePortalPassword };
                panel.Children.Add(urlBox);
                panel.Children.Add(passBox);
                var dlg = new ContentDialog
                {
                    Title = Strings.Get("InstallMethod4"),
                    Content = panel,
                    PrimaryButtonText = Strings.Get("OkButtonText"),
                    SecondaryButtonText = Strings.Get("CancelText")
                };
                if (await dlg.ShowAsync() != ContentDialogResult.Primary)
                {
                    return null;
                }
                code = passBox.Password ?? string.Empty;
                Settings.DevicePortalUrl = string.IsNullOrWhiteSpace(urlBox.Text) ? "http://127.0.0.1:10080" : urlBox.Text.Trim();
                Settings.DevicePortalPassword = code;
            }
            return new InstallCredentials { Method = method, Code = code };
        }

        public static string DescribeError(Exception error)
        {
            if (error is LunaStoreException store)
            {
                switch (store.Code)
                {
                    case "notifications_unavailable":
                        return Strings.Get("NotificationsUnavailableText");
                    case "review_rejected":
                        return Strings.Get("ReviewRejectedText");
                    case "reviews_disabled":
                        return Strings.Get("ReviewsDisabledText");
                    case "search_unavailable":
                        return Strings.Get("SearchUnavailableText");
                }
                if (store.StatusCode == 429)
                {
                    var baseText = string.IsNullOrWhiteSpace(store.Message) ? Strings.Get("RateLimitText") : store.Message;
                    if (store.RetryAfter.HasValue && store.RetryAfter.Value.TotalSeconds > 0)
                    {
                        var seconds = Math.Ceiling(store.RetryAfter.Value.TotalSeconds).ToString(App.UiCulture);
                        baseText += " " + Strings.Get("RateLimitRetryText") + " " + seconds + " " + Strings.Get("SecondsShort");
                    }
                    return baseText;
                }
            }
            return error == null ? string.Empty : error.Message;
        }

        public static string FormatSize(long bytes)
        {
            var culture = App.UiCulture;
            if (bytes >= 1024 * 1024) return (bytes / 1024d / 1024d).ToString("0.#", culture) + " " + Strings.Get("SizeUnitMb");
            if (bytes >= 1024) return (bytes / 1024d).ToString("0.#", culture) + " " + Strings.Get("SizeUnitKb");
            return bytes.ToString(culture) + " " + Strings.Get("SizeUnitB");
        }
    }
}
