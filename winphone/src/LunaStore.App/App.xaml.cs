using System;
using LunaStore.App.Services;
using LunaStore.Core;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.Background;
using Windows.ApplicationModel.Core;
using Windows.Globalization;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace LunaStore.App
{
    sealed partial class App : Application
    {
        public static LunaStoreClient Client { get; private set; }

        public static DownloadManager Downloads { get; private set; }

        public static Frame RootFrame { get; private set; }

        public static System.Collections.Generic.List<string> DebugLog { get; } = new System.Collections.Generic.List<string>();

        public static string PendingDocsUrl { get; set; }

        public static bool IsForeground { get; private set; } = true;

        static bool _visHooked;

        public App()
        {
            if (!string.IsNullOrEmpty(Settings.Language))
            {
                ApplicationLanguages.PrimaryLanguageOverride = Settings.Language;
            }

            InitializeComponent();
            Client = new LunaStoreClient(new VaultTokenStore(), baseUrl: Settings.ApiBaseUrl);
            Client.Language = ResolveApiLanguage(Settings.Language);
            Downloads = new DownloadManager();
        }

        public static void RecreateClient()
        {
            Client?.Dispose();
            Client = new LunaStoreClient(new VaultTokenStore(), baseUrl: Settings.ApiBaseUrl);
            ApplyApiLanguage();
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            RootFrame = Window.Current.Content as Frame;
            if (RootFrame == null)
            {
                RootFrame = new Frame();
                Window.Current.Content = RootFrame;
            }

            if (!e.PrelaunchActivated && RootFrame.Content == null)
            {
                RootFrame.Navigate(typeof(MainPage), e.Arguments);
            }

            SystemNavigationManager.GetForCurrentView().BackRequested += OnBackRequested;
            if (!_visHooked) { _visHooked = true; Window.Current.VisibilityChanged += (s, ev) => { IsForeground = ev.Visible; }; }
            ThemeService.Apply();
            Tiles.RestoreLastCheck();
            Tiles.Refresh(false, null, 0);
            Window.Current.Activate();
        }

        protected override void OnActivated(IActivatedEventArgs args)
        {
            base.OnActivated(args);
            var toast = args as ToastNotificationActivatedEventArgs;
            if (toast != null)
            {
                var a = toast.Argument ?? string.Empty;
                if (a.StartsWith("notif-read:"))
                {
                    long id;
                    if (long.TryParse(a.Substring("notif-read:".Length), out id)) NotificationPoller.MarkSeen(id);
                }
                else if (a.StartsWith("notif:"))
                {
                    long id;
                    if (long.TryParse(a.Substring("notif:".Length), out id)) NotificationPoller.MarkSeen(id);
                }
            }
            var protocol = args as IProtocolActivatedEventArgs;
            if (protocol != null && protocol.Uri != null)
            {
                PendingDocsUrl = protocol.Uri.Host.Equals("docs.lunastore.app", StringComparison.OrdinalIgnoreCase)
                    ? protocol.Uri.AbsoluteUri
                    : null;
            }
            RootFrame = Window.Current.Content as Frame;
            if (RootFrame == null)
            {
                RootFrame = new Frame();
                Window.Current.Content = RootFrame;
            }
            if (protocol != null && !(RootFrame.Content is MainPage)) RootFrame.Navigate(typeof(MainPage));
            if (RootFrame.Content == null) RootFrame.Navigate(typeof(MainPage));
            if (protocol != null && RootFrame.Content is MainPage mainPage) mainPage.OpenDocsFromActivation();
            ThemeService.Apply();
            Window.Current.Activate();
        }

        public static void Restart()
        {
            try
            {
                _ = CoreApplication.RequestRestartAsync(string.Empty);
            }
            catch
            {
                try
                {
                    Application.Current.Exit();
                }
                catch
                {
                }
            }
        }

        static string ResolveApiLanguage(string setting)
        {
            var lang = setting;
            if (string.IsNullOrWhiteSpace(lang)) lang = System.Globalization.CultureInfo.CurrentUICulture.Name;
            if (lang.StartsWith("ru", StringComparison.OrdinalIgnoreCase)) return "ru";
            if (lang.StartsWith("uk", StringComparison.OrdinalIgnoreCase)) return "uk";
            if (lang.StartsWith("be", StringComparison.OrdinalIgnoreCase)) return "be";
            if (lang.StartsWith("kk", StringComparison.OrdinalIgnoreCase)) return "kk";
            return "en";
        }

        public static void ApplyApiLanguage()
        {
            if (Client != null) Client.Language = ResolveApiLanguage(Settings.Language);
        }

        protected override async void OnBackgroundActivated(BackgroundActivatedEventArgs args)
        {
            base.OnBackgroundActivated(args);
            if (args.TaskInstance.Task.Name == "LunaStoreNotifications")
            {
                await NotificationPoller.RunBackgroundAsync(args.TaskInstance);
            }
        }

        void OnBackRequested(object sender, BackRequestedEventArgs e)
        {
            if (RootFrame != null && RootFrame.CanGoBack)
            {
                RootFrame.GoBack();
                e.Handled = true;
            }
        }
    }
}
