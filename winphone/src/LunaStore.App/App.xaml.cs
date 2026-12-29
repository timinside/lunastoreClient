using System;
using System.Globalization;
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
        static CultureInfo _uiCulture;

        public App()
        {
            var tag = EffectiveLocaleTag();
            try { ApplicationLanguages.PrimaryLanguageOverride = tag; } catch { }
            SetGlobalLanguage(tag);
            ApplyCulture(tag);
            Strings.Reset();
            InitializeComponent();
            Client = new LunaStoreClient(new VaultTokenStore(), baseUrl: Settings.ApiBaseUrl);
            Client.Language = ResolveApiLanguage(tag);
            Downloads = new DownloadManager();
        }

        public static string NormalizeLocaleTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            var t = tag.Trim();
            if (t.StartsWith("ru", StringComparison.OrdinalIgnoreCase)) return "ru-RU";
            if (t.StartsWith("uk", StringComparison.OrdinalIgnoreCase)) return "uk-UA";
            if (t.StartsWith("be", StringComparison.OrdinalIgnoreCase)) return "be-BY";
            if (t.StartsWith("kk", StringComparison.OrdinalIgnoreCase)) return "kk-KZ";
            if (t.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return "en-US";
            return null;
        }

        public static string EffectiveLocaleTag()
        {
            var fromSetting = NormalizeLocaleTag(Settings.Language);
            if (fromSetting != null) return fromSetting;

            try
            {
                foreach (var lang in ApplicationLanguages.Languages)
                {
                    var m = NormalizeLocaleTag(lang);
                    if (m != null) return m;
                }
            }
            catch { }

            try
            {
                var sys = NormalizeLocaleTag(CultureInfo.CurrentUICulture.Name);
                if (sys != null) return sys;
            }
            catch { }

            return "en-US";
        }

        public static CultureInfo UiCulture
        {
            get
            {
                if (_uiCulture == null) ApplyCulture(EffectiveLocaleTag());
                return _uiCulture ?? CultureInfo.InvariantCulture;
            }
        }

        static void ApplyCulture(string tag)
        {
            CultureInfo culture;
            try { culture = new CultureInfo(tag); }
            catch { culture = CultureInfo.InvariantCulture; }
            _uiCulture = culture;
            try { CultureInfo.DefaultThreadCurrentCulture = culture; } catch { }
            try { CultureInfo.DefaultThreadCurrentUICulture = culture; } catch { }
            try { CultureInfo.CurrentCulture = culture; } catch { }
            try { CultureInfo.CurrentUICulture = culture; } catch { }
        }

        static void SetGlobalLanguage(string tag)
        {
            try
            {
                Windows.ApplicationModel.Resources.Core.ResourceContext.SetGlobalQualifierValue("Language", tag);
                Windows.ApplicationModel.Resources.Core.ResourceContext.SetGlobalQualifierValue("language", tag);
            }
            catch { }
        }

        public static string ResolveApiLanguage(string setting)
        {
            var tag = NormalizeLocaleTag(string.IsNullOrWhiteSpace(setting) ? EffectiveLocaleTag() : setting) ?? "en-US";
            return tag.Substring(0, 2).ToLowerInvariant();
        }

        public static void ApplyApiLanguage()
        {
            if (Client != null) Client.Language = ResolveApiLanguage(EffectiveLocaleTag());
        }

        public static void ApplyLanguage(string localeTag, bool reloadUi)
        {
            var normalized = NormalizeLocaleTag(localeTag) ?? "en-US";
            Settings.Language = normalized;
            try { ApplicationLanguages.PrimaryLanguageOverride = normalized; } catch { }
            SetGlobalLanguage(normalized);
            ApplyCulture(normalized);
            Strings.Reset();
            ApplyApiLanguage();
            try { Tiles.Refresh(false, null, 0); } catch { }
            if (reloadUi)
            {
                ReloadRootUi();
            }
        }

        public static void Restart()
        {
            ReloadRootUi();
        }

        public static void ReloadRootUi()
        {
            Strings.Reset();
            var frame = new Frame();
            Window.Current.Content = frame;
            RootFrame = frame;
            ThemeService.Apply();
            var app = Current as App;
            if (app != null)
            {
                var nav = SystemNavigationManager.GetForCurrentView();
                nav.BackRequested -= app.OnBackRequested;
                nav.BackRequested += app.OnBackRequested;
            }
            frame.Navigate(typeof(MainPage));
            Window.Current.Activate();
        }

        public static string FormatDateTime(DateTimeOffset value)
        {
            var dt = value.ToLocalTime();
            var culture = UiCulture;
            var format = Settings.TimeFormat ?? "system";
            try
            {
                if (format == "24") return dt.ToString("d", culture) + " " + dt.ToString("HH:mm", CultureInfo.InvariantCulture);
                if (format == "12") return dt.ToString("d", culture) + " " + dt.ToString("h:mm tt", culture);
                return dt.ToString("g", culture);
            }
            catch
            {
                return dt.ToString("g");
            }
        }

        public static string DocsBaseUrl
        {
            get
            {
                var lang = Client != null ? Client.Language : ResolveApiLanguage(null);
                return string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase)
                    ? "https://docs.lunastore.app/en/"
                    : "https://docs.lunastore.app/";
            }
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

            SystemNavigationManager.GetForCurrentView().BackRequested -= OnBackRequested;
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
            if (e.Handled || RootFrame == null || RootFrame.Content is MainPage) return;
            if (RootFrame.CanGoBack)
            {
                RootFrame.GoBack();
                e.Handled = true;
            }
        }
    }
}
