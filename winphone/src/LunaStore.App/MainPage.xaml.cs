using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LunaStore.App.Services;
using LunaStore.Core;
using LunaStore.Core.Models;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace LunaStore.App
{
    public sealed partial class MainPage : Page
    {
        List<V3Platform> _platforms;
        List<V3Category> _categories = new List<V3Category>();
        List<V3Collection> _collections;
        bool _loadingPlatforms;
        bool _languageReady;
        bool _collectionsMode = true;
        bool _initialized;
        bool _startupReady;
        int _logoTaps;
        Windows.UI.Xaml.DispatcherTimer _headerSearchTimer;
        Windows.UI.Xaml.DispatcherTimer _downloadsTimer;
        Windows.UI.Xaml.DispatcherTimer _updateTimer;
        Windows.UI.Xaml.DispatcherTimer _logoTapTimer;
        int _searchRequestSeq;
        string _docsUrl = App.DocsBaseUrl;
        internal static bool ReopenSettingsOnNextMain;
        bool _docsReady;
        long _appOfDayId;
        List<V3Application> _catalogItems = new List<V3Application>();

        int _catalogOffset;
        const int CatalogPageSize = 50;
        bool _catalogLoading;
        int _notificationsPage = 1;
        const int NotificationsPageSize = 20;
        bool _notificationsLoading;

        public MainPage()
        {
            InitializeComponent();
            var v = Windows.ApplicationModel.Package.Current.Id.Version;
            VersionText.Text = v.Major + "." + v.Minor + "." + v.Build + "." + v.Revision;
            UpdateHeaderUser(null, null);
            SizeChanged += MainPage_SizeChanged;
            _downloadsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _downloadsTimer.Tick += (s, e) => { if (DownloadsOverlay.Visibility == Visibility.Visible && App.Downloads.Active.Count > 0) RefreshDownloads(); };
            App.Downloads.Active.CollectionChanged += Downloads_CollectionChanged;
            App.Downloads.Updates.CollectionChanged += Downloads_CollectionChanged;
            Unloaded += MainPage_Unloaded;
        }

        void Downloads_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            UpdateDownloadsBadge();
            if (DownloadsOverlay.Visibility == Visibility.Visible) RefreshDownloads();
        }

        void MainPage_Unloaded(object sender, RoutedEventArgs e)
        {
            App.Downloads.Active.CollectionChanged -= Downloads_CollectionChanged;
            App.Downloads.Updates.CollectionChanged -= Downloads_CollectionChanged;
            _headerSearchTimer?.Stop();
            _downloadsTimer?.Stop();
            _updateTimer?.Stop();
            _logoTapTimer?.Stop();
        }

        void UpdateSetupBanner()
        {
            SetupBannerButton.Visibility = Settings.InstalledScanCompleted ? Visibility.Collapsed : Visibility.Visible;
            SetupBannerText.Text = Strings.Get("SetupIncompleteBannerText");
        }

        async void SetupBanner_Click(object sender, RoutedEventArgs e)
        {
            SetupBannerButton.IsEnabled = false;
            SetupBannerText.Text = Strings.Get("SetupScanningText");
            try
            {
                await InstalledApps.ScanAsync();
                UpdateSetupBanner();
            }
            catch (Exception ex)
            {
                RecordDebug("installed-scan", ex);
                SetupBannerText.Text = Strings.Get("SetupIncompleteBannerText");
            }
            finally
            {
                SetupBannerButton.IsEnabled = true;
                UpdateSetupBanner();
            }
        }

        async void RefreshTab_Click(object sender, RoutedEventArgs e)
        {
            if (HealthErrorOverlay.Visibility == Visibility.Visible)
            {
                await RetryConnectionAsync();
                return;
            }
            if (DownloadsOverlay.Visibility == Visibility.Visible)
            {
                await App.Downloads.CheckUpdatesAsync();
                RefreshDownloads();
                return;
            }
            if (CatalogOverlay.Visibility == Visibility.Visible) await LoadCatalogAsync();
            else await LoadHomeAsync();
        }

        async void ProfileHeader_Click(object sender, RoutedEventArgs e)
        {
            if (HealthErrorOverlay.Visibility == Visibility.Visible) return;
            SettingsOverlay.Visibility = Visibility.Collapsed;
            ProfileOverlay.Visibility = Visibility.Visible;
            await LoadProfileAsync();
        }

        async void SettingsHeader_Click(object sender, RoutedEventArgs e)
        {
            ProfileOverlay.Visibility = Visibility.Collapsed;
            ApplySettingsMode();
            SettingsOverlay.Visibility = Visibility.Visible;
            await RefreshStorageAsync();
        }

        void ApplySettingsMode()
        {
            var limited = HealthErrorOverlay.Visibility == Visibility.Visible;
            SettingsPlatformPanel.Visibility = limited ? Visibility.Collapsed : Visibility.Visible;
            SettingsStoragePanel.Visibility = limited ? Visibility.Collapsed : Visibility.Visible;
            SettingsUpdatesPanel.Visibility = limited ? Visibility.Collapsed : Visibility.Visible;
            var err = App.DebugLog.LastOrDefault();
            SettingsLastErrorText.Text = err ?? string.Empty;
            SettingsLastErrorText.Visibility = string.IsNullOrWhiteSpace(err) ? Visibility.Collapsed : Visibility.Visible;
        }

        void CloseSettingsOverlay_Click(object sender, RoutedEventArgs e)
        {
            SettingsOverlay.Visibility = Visibility.Collapsed;
        }

        void CloseProfileOverlay_Click(object sender, RoutedEventArgs e)
        {
            ProfileOverlay.Visibility = Visibility.Collapsed;
        }

        void CloseDocsOverlay_Click(object sender, RoutedEventArgs e)
        {
            DocsOverlay.Visibility = Visibility.Collapsed;
        }

        async void Documentation_Click(object sender, RoutedEventArgs e)
        {
            ProfileOverlay.Visibility = Visibility.Collapsed;
            SettingsOverlay.Visibility = Visibility.Collapsed;
            await Launcher.LaunchUriAsync(new Uri(App.DocsBaseUrl));
        }


        public void OpenDocsFromActivation()
        {
            var url = App.PendingDocsUrl;
            if (string.IsNullOrWhiteSpace(url)) return;
            App.PendingDocsUrl = null;
            ProfileOverlay.Visibility = Visibility.Collapsed;
            _ = OpenDocsAsync(url);
        }

        async Task OpenDocsAsync(string url, bool raw = false)
        {
            DocsOverlay.Visibility = Visibility.Visible;
            DocsPageBox.Visibility = raw ? Visibility.Collapsed : Visibility.Visible;
            _docsUrl = url;
            _docsReady = false;
            try
            {
                using (var client = new System.Net.Http.HttpClient())
                {
                    var text = await client.GetStringAsync(url);
                    Markdown.Render(DocsContent, raw ? text : Markdown.FromHtml(text));
                    DocsPageBox.Items.Clear();
                    if (!raw)
                    {
                        foreach (var link in Markdown.DocsLinks(text))
                        {
                            DocsPageBox.Items.Add(new ComboBoxItem { Content = link, Tag = ResolveDocsUrl(link) });
                        }
                        var path = new Uri(_docsUrl).AbsolutePath;
                        DocsPageBox.SelectedItem = DocsPageBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => string.Equals(new Uri((string)i.Tag).AbsolutePath, path, StringComparison.OrdinalIgnoreCase));
                    }
                }
            }
            catch (Exception ex)
            {
                Markdown.Render(DocsContent, Ui.DescribeError(ex));
            }
            _docsReady = true;
        }

        static string ResolveDocsUrl(string link)
        {
            if (string.IsNullOrWhiteSpace(link)) return App.DocsBaseUrl;
            if (link.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || link.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return link;
            var baseUri = new Uri(App.DocsBaseUrl);
            var origin = baseUri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);
            return origin + (link.StartsWith("/", StringComparison.Ordinal) ? link : "/" + link);
        }

        void DocsPageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_docsReady || !(DocsPageBox.SelectedItem is ComboBoxItem item)) return;
            var url = item.Tag as string;
            if (string.IsNullOrWhiteSpace(url) || string.Equals(url, _docsUrl, StringComparison.OrdinalIgnoreCase)) return;
            _ = OpenDocsAsync(url);
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            SystemNavigationManager.GetForCurrentView().BackRequested -= MainPage_BackRequested;
            SystemNavigationManager.GetForCurrentView().BackRequested += MainPage_BackRequested;
            if (!_initialized)
            {
                _initialized = true;
                SplashOverlay.Visibility = Visibility.Visible;
                if (await EnsureLanguageChosenAsync())
                {
                    SystemNavigationManager.GetForCurrentView().BackRequested -= MainPage_BackRequested;
                    return;
                }
                SetupLanguages();
                SplashStatusText.Text = Strings.Get("HealthCheckingText");
                var ok = await CheckHealthAsync();
                if (!ok)
                {
                    SplashOverlay.Visibility = Visibility.Collapsed;
                    ShowHealthError(Strings.Get("HealthErrorText"));
                    return;
                }
                SplashStatusText.Text = Strings.Get("LoadingText");
                Tiles.RestoreLastCheck();
                await LoadPlatformsAsync();
                await LoadCategoriesAsync();
                await LoadHomeAsync();
                if (Settings.CheckUpdatesOnLaunch)
                {
                    _ = RunUpdateCheckAsync();
                }
                ScheduleUpdateCheck();
                NotificationPoller.Start();
                _ = NotificationPoller.CheckAsync();
                App.Downloads.RefreshLiveTile();
                _startupReady = true;
                SplashOverlay.Visibility = Visibility.Collapsed;
                if (Windows.ApplicationModel.Package.Current.Id.Architecture == ProcessorArchitecture.X86)
                {
                    await new ContentDialog
                    {
                        Title = Strings.Get("X86WarningTitle"),
                        Content = new TextBlock { Text = Strings.Get("X86WarningText"), TextWrapping = TextWrapping.Wrap },
                        CloseButtonText = Strings.Get("OkButtonText")
                    }.ShowAsync();
                }
                OpenDocsFromActivation();
            }

            if (!_startupReady) return;
            ApplySettingsState();
            await LoadCatalogAsync();
            if (App.Client.IsAuthenticated)
            {
                await LoadProfileAsync();
                NotificationPoller.Start();
            }

            RefreshDownloads();
            await RefreshStorageAsync();
            if (ReopenSettingsOnNextMain)
            {
                ReopenSettingsOnNextMain = false;
                ApplySettingsMode();
                SettingsOverlay.Visibility = Visibility.Visible;
            }
        }

        async Task ShowLanguageApplyScreenAsync(string lang)
        {
            Settings.LanguageChosen = true;
            App.ApplyLanguage(lang, false);
            SplashOverlay.Visibility = Visibility.Visible;
            SplashRing.IsActive = true;
            SplashRing.Visibility = Visibility.Visible;
            SplashExitButton.Visibility = Visibility.Collapsed;
            SplashStatusText.Text = Strings.Get("SelfUpdateInstalling");
            await Task.Delay(3000);
            SplashRing.IsActive = false;
            SplashRing.Visibility = Visibility.Collapsed;
            SplashStatusText.Text = Strings.Get("FirstRunRestartText");
            SplashExitButton.Content = Strings.Get("HealthExitButton.Content");
            SplashExitButton.Visibility = Visibility.Visible;
        }

        async Task<bool> EnsureLanguageChosenAsync()
        {
            if (Settings.LanguageChosen) return false;
            var effective = App.EffectiveLocaleTag();
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = Strings.Get("ChooseLanguageTitle"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
            var options = new[]
            {
                new RadioButton { Content = Strings.Get("LangEn"), Tag = "en-US" },
                new RadioButton { Content = Strings.Get("LangRu"), Tag = "ru-RU" },
                new RadioButton { Content = Strings.Get("LangUk"), Tag = "uk-UA" },
                new RadioButton { Content = Strings.Get("LangBe"), Tag = "be-BY" },
                new RadioButton { Content = Strings.Get("LangKk"), Tag = "kk-KZ" }
            };
            var preselected = options.FirstOrDefault(r => string.Equals((string)r.Tag, effective, StringComparison.OrdinalIgnoreCase)) ?? options[0];
            preselected.IsChecked = true;
            foreach (var rb in options)
            {
                rb.Margin = new Thickness(0, 2, 0, 2);
                panel.Children.Add(rb);
            }
            var dialog = new ContentDialog { Title = Strings.Get("LanguageLabel"), Content = panel, PrimaryButtonText = Strings.Get("OkButtonText") };
            await dialog.ShowAsync();
            var lang = effective;
            foreach (var rb in options)
            {
                if (rb.IsChecked == true) { lang = (string)rb.Tag; break; }
            }
            await ShowLanguageApplyScreenAsync(lang);
            return true;
        }

        void SplashExit_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Exit();
        }

        async Task<bool> CheckHealthAsync()
        {
            try
            {
                var h = await App.Client.GetHealthAsync();
                return h != null && string.Equals(h.Status, "ok", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        SelfUpdateInfo _healthUpdate;

        void ShowHealthError(string text)
        {
            HealthErrorText.Text = text ?? string.Empty;
            HealthErrorOverlay.Visibility = Visibility.Visible;
            HealthUpdateButton.Visibility = Visibility.Collapsed;
            HealthUpdateStatusText.Visibility = Visibility.Collapsed;
            HealthUpdateStatusText.Text = string.Empty;
            UpdateOfflineHeader();
            _ = CheckHealthUpdateAsync();
        }

        async Task CheckHealthUpdateAsync()
        {
            try
            {
                var info = await SelfUpdate.CheckAsync();
                _healthUpdate = info;
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    if (info != null && HealthErrorOverlay.Visibility == Visibility.Visible)
                    {
                        HealthUpdateButton.Content = Strings.Get("SelfAppUpdateText");
                        HealthUpdateButton.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        HealthUpdateButton.Visibility = Visibility.Collapsed;
                    }
                });
            }
            catch
            {
                _healthUpdate = null;
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => { HealthUpdateButton.Visibility = Visibility.Collapsed; });
            }
        }

        async void HealthUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_healthUpdate == null || string.IsNullOrWhiteSpace(_healthUpdate.Url)) return;
            var install = await Ui.ResolveInstallAsync();
            if (install == null) return;
            var method = install.Method;
            var code = install.Code;
            HealthUpdateButton.IsEnabled = false;
            HealthUpdateStatusText.Text = Strings.Get("DownloadingText");
            HealthUpdateStatusText.Visibility = Visibility.Visible;
            try
            {
                var result = await SelfUpdate.DownloadAndInstallAsync(_healthUpdate.Url, method, code, null);
                HealthUpdateStatusText.Text = result;
            }
            catch (Exception ex)
            {
                HealthUpdateStatusText.Text = ex.Message;
            }
            finally
            {
                HealthUpdateButton.IsEnabled = true;
            }
        }

        void HideHealthError()
        {
            HealthErrorOverlay.Visibility = Visibility.Collapsed;
            HealthUpdateButton.Visibility = Visibility.Collapsed;
            HealthUpdateStatusText.Visibility = Visibility.Collapsed;
            _healthUpdate = null;
            UpdateOfflineHeader();
        }

        void UpdateOfflineHeader()
        {
            var offline = HealthErrorOverlay.Visibility == Visibility.Visible;
            if (offline && SearchHeaderPanel.Visibility == Visibility.Visible) ExitHeaderSearch();
            SearchHeaderButton.Visibility = offline ? Visibility.Collapsed : Visibility.Visible;
            ProfileHeaderButton.Visibility = offline ? Visibility.Collapsed : Visibility.Visible;
            NotificationsButton.Visibility = (!offline && App.Client.IsAuthenticated) ? Visibility.Visible : Visibility.Collapsed;
            DownloadsButton.Visibility = offline ? Visibility.Collapsed : Visibility.Visible;
            RefreshTabButton.Visibility = Visibility.Visible;
            SettingsHeaderButton.Visibility = Visibility.Visible;
        }



        async Task RetryConnectionAsync()
        {
            HealthErrorOverlay.Visibility = Visibility.Collapsed;
            SplashOverlay.Visibility = Visibility.Visible;
            SplashStatusText.Text = Strings.Get("HealthCheckingText");
            var ok = await CheckHealthAsync();
            if (!ok)
            {
                SplashOverlay.Visibility = Visibility.Collapsed;
                ShowHealthError(Strings.Get("HealthErrorText"));
                return;
            }
            if (!_startupReady)
            {
                SplashStatusText.Text = Strings.Get("LoadingText");
                try
                {
                    await LoadPlatformsAsync();
                    await LoadCategoriesAsync();
                    await LoadHomeAsync();
                    if (Settings.CheckUpdatesOnLaunch) _ = RunUpdateCheckAsync();
                    ScheduleUpdateCheck();
                    NotificationPoller.Start();
                    _ = NotificationPoller.CheckAsync();
                    App.Downloads.RefreshLiveTile();
                    _startupReady = true;
                    ApplySettingsState();
                    await LoadCatalogAsync();
                    if (App.Client.IsAuthenticated) await LoadProfileAsync();
                    RefreshDownloads();
                    await RefreshStorageAsync();
                }
                catch (Exception ex)
                {
                    RecordDebug("init", ex);
                    SplashOverlay.Visibility = Visibility.Collapsed;
                    ShowHealthError(ex.Message);
                    return;
                }
            }
            SplashOverlay.Visibility = Visibility.Collapsed;
            HideHealthError();
        }

        async void Logo_Click(object sender, RoutedEventArgs e)
        {
            if (HealthErrorOverlay.Visibility == Visibility.Visible) return;
            _logoTaps++;
            if (_logoTapTimer == null)
            {
                _logoTapTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                _logoTapTimer.Tick += (s, a) => { _logoTapTimer.Stop(); _logoTaps = 0; };
            }
            _logoTapTimer.Stop();
            _logoTapTimer.Start();
            if (_logoTaps >= 5)
            {
                _logoTaps = 0;
                _logoTapTimer.Stop();
                HealthCheckOverlay.Visibility = Visibility.Visible;
                var v = Windows.ApplicationModel.Package.Current.Id.Version;
                var cur = v.Major + "." + v.Minor + "." + v.Build + "." + v.Revision;
                SelfUpdateCurrentText.Text = string.Format(Strings.Get("SelfUpdateCurrentVersionText"), cur);
                SelfUpdateLatestText.Text = Strings.Get("SelfUpdateLatestUnknownText");
                HealthCheckRing.IsActive = true;
                HealthCheckStatusText.Text = Strings.Get("HealthCheckingText");
                var ok = await CheckHealthAsync();
                HealthCheckRing.IsActive = false;
                HealthCheckStatusText.Text = ok ? ("\u2713 " + Strings.Get("HealthOkText")) : Strings.Get("HealthErrorText");
            }
        }

        void CloseHealthCheck_Click(object sender, RoutedEventArgs e)
        {
            HealthCheckOverlay.Visibility = Visibility.Collapsed;
        }

        async void HealthCheckRun_Click(object sender, RoutedEventArgs e)
        {
            HealthCheckRing.IsActive = true;
            HealthCheckStatusText.Text = Strings.Get("HealthCheckingText");
            var ok = await CheckHealthAsync();
            HealthCheckRing.IsActive = false;
            HealthCheckStatusText.Text = ok ? ("\u2713 " + Strings.Get("HealthOkText")) : Strings.Get("HealthErrorText");
        }

        async void SelfUpdateCheck_Click(object sender, RoutedEventArgs e)
        {
            SelfUpdateLatestText.Text = Strings.Get("HealthCheckingText");
            try
            {
                var info = await SelfUpdate.GetLatestAsync();
                if (info != null && !string.IsNullOrWhiteSpace(info.Version))
                    SelfUpdateLatestText.Text = string.Format(Strings.Get("SelfUpdateLatestVersionText"), info.Version);
                else
                    SelfUpdateLatestText.Text = Strings.Get("SelfUpdateLatestUnknownText");
            }
            catch
            {
                SelfUpdateLatestText.Text = Strings.Get("SelfUpdateLatestUnknownText");
            }
        }

        void SetupLanguages()
        {
            _languageReady = false;
            LanguageBox.Items.Clear();
            ThemeBox.Items.Clear();
            ProfileDisplayBox.Items.Clear();
            TimeFormatBox.Items.Clear();
            InstallMethodBox.Items.Clear();
            UpdateCheckIntervalBox.Items.Clear();
            NotificationCheckIntervalBox.Items.Clear();
            MaxDownloadsBox.Items.Clear();
            ForceUpdateMethodBox.Items.Clear();
            LanguageBox.Items.Add(Item("en-US", Strings.Get("LangEn")));
            LanguageBox.Items.Add(Item("ru-RU", Strings.Get("LangRu")));
            LanguageBox.Items.Add(Item("uk-UA", Strings.Get("LangUk")));
            LanguageBox.Items.Add(Item("be-BY", Strings.Get("LangBe")));
            LanguageBox.Items.Add(Item("kk-KZ", Strings.Get("LangKk")));
            var current = App.EffectiveLocaleTag();
            LanguageBox.SelectedItem = LanguageBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == current) ?? LanguageBox.Items[0];
            ThemeBox.Items.Add(Item("system", Strings.Get("ThemeSystem")));
            ThemeBox.Items.Add(Item("dark", Strings.Get("ThemeDark")));
            ThemeBox.Items.Add(Item("light", Strings.Get("ThemeLight")));
            var theme = Settings.Theme;
            ThemeBox.SelectedItem = ThemeBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == theme) ?? ThemeBox.Items[0];
            ProfileDisplayBox.Items.Add(Item("avatar_name", Strings.Get("ProfileDisplayAvatarName")));
            ProfileDisplayBox.Items.Add(Item("avatar", Strings.Get("ProfileDisplayAvatarOnly")));
            ProfileDisplayBox.Items.Add(Item("name", Strings.Get("ProfileDisplayNameOnly")));
            var pd = Settings.ProfileDisplayMode;
            ProfileDisplayBox.SelectedItem = ProfileDisplayBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == pd) ?? ProfileDisplayBox.Items[0];
            TimeFormatBox.Items.Add(Item("system", Strings.Get("TimeFormatSystem")));
            TimeFormatBox.Items.Add(Item("24", Strings.Get("TimeFormat24")));
            TimeFormatBox.Items.Add(Item("12", Strings.Get("TimeFormat12")));
            TimeFormatBox.SelectedItem = TimeFormatBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == (Settings.TimeFormat ?? "system")) ?? TimeFormatBox.Items[0];
            SettingsServerBox.Text = Settings.ApiServer;
            InstallMethodBox.Items.Add(Item(Strings.Get("InstallMethodLaunch"), "launch"));
            InstallMethodBox.SelectedItem = InstallMethodBox.Items[0];
            Settings.InstallMethod = "launch";

            int[] hours = { 0, 1, 2, 4, 6, 8, 12, 24, 48 };
            foreach (var h in hours)
            {
                var label = h == 0 ? Strings.Get("UpdateCheckNever") : string.Format(App.UiCulture, Strings.Get(h == 1 ? "UpdateCheckHour" : "UpdateCheckHours"), h);
                UpdateCheckIntervalBox.Items.Add(Item(h.ToString(), label));
            }
            var curH = Settings.UpdateCheckIntervalHours;
            UpdateCheckIntervalBox.SelectedItem = UpdateCheckIntervalBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == curH.ToString()) ?? UpdateCheckIntervalBox.Items[0];

            int[] notifMins = { 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 120 };
            foreach (var m in notifMins)
            {
                var label = m == 0 ? Strings.Get("NotificationCheckNever") : string.Format(App.UiCulture, Strings.Get("NotificationCheckMinutes"), m);
                NotificationCheckIntervalBox.Items.Add(Item(m.ToString(), label));
            }
            var curN = Settings.NotificationCheckIntervalMinutes;
            NotificationCheckIntervalBox.SelectedItem = NotificationCheckIntervalBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == curN.ToString()) ?? NotificationCheckIntervalBox.Items[0];

            for (var n = 1; n <= 5; n++) MaxDownloadsBox.Items.Add(Item(n.ToString(), n.ToString()));
            var curMax = Settings.MaxConcurrentDownloads.ToString();
            MaxDownloadsBox.SelectedItem = MaxDownloadsBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == curMax) ?? MaxDownloadsBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == "2") ?? MaxDownloadsBox.Items[0];

            ForceUpdateMethodBox.Items.Add(Item("ask", Strings.Get("InstallMethodAsk")));
            ForceUpdateMethodBox.Items.Add(Item("6", Strings.Get("InstallMethod6")));
            ForceUpdateMethodBox.Items.Add(Item("4", Strings.Get("InstallMethod4")));
            ForceUpdateMethodBox.Items.Add(Item("3", Strings.Get("InstallMethod3")));
            ForceUpdateMethodBox.Items.Add(Item("2", Strings.Get("InstallMethod2")));
            var forceMethod = Settings.ForceUpdateMethod;
            ForceUpdateMethodBox.SelectedItem = ForceUpdateMethodBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == forceMethod) ?? ForceUpdateMethodBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == "3");
            UpdateForceMethodHint();
            _languageReady = true;
        }

        void ApplySettingsState()
        {
            AllowIncompatibleToggle.IsOn = Settings.AllowIncompatibleDownloads;
            AutoClearCacheToggle.IsOn = Settings.AutoClearCache;
            CheckUpdatesOnLaunchToggle.IsOn = Settings.CheckUpdatesOnLaunch;
        }

        static ComboBoxItem Item(string tag, string text) => new ComboBoxItem { Tag = tag, Content = text };

        async void LanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_languageReady || !(LanguageBox.SelectedItem is ComboBoxItem item))
            {
                return;
            }

            var tag = item.Tag as string;
            if (string.IsNullOrWhiteSpace(tag)) return;
            if (string.Equals(Settings.Language, tag, StringComparison.OrdinalIgnoreCase)) return;
            SettingsOverlay.Visibility = Visibility.Collapsed;
            ProfileOverlay.Visibility = Visibility.Collapsed;
            await ShowLanguageApplyScreenAsync(tag);
        }

        void ThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_languageReady || !(ThemeBox.SelectedItem is ComboBoxItem item))
            {
                return;
            }

            Settings.Theme = (string)item.Tag;
            ThemeService.Apply();
        }

        void ProfileDisplayBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_languageReady || !(ProfileDisplayBox.SelectedItem is ComboBoxItem item)) return;
            Settings.ProfileDisplayMode = (string)item.Tag;
            ApplyProfileDisplayMode();
        }

        void TimeFormatBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_languageReady || !(TimeFormatBox.SelectedItem is ComboBoxItem item)) return;
            Settings.TimeFormat = (string)item.Tag;
            App.Downloads.RefreshLiveTile();
        }

        async void ServerReset_Click(object sender, RoutedEventArgs e)
        {
            SettingsServerBox.Text = "api.lunastore.app";
            await ApplyServerAsync("api.lunastore.app");
        }

        void SettingsServerBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            var s = (SettingsServerBox.Text ?? string.Empty).Trim();
            var ok = string.IsNullOrEmpty(s) || System.Text.RegularExpressions.Regex.IsMatch(s, @"^[A-Za-z0-9.-]+\.[A-Za-z]{2,}$");
            ServerValidationText.Text = ok ? string.Empty : Strings.Get("ServerInvalidText");
            ServerValidationText.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
        }

        async void SettingsServerBox_LostFocus(object sender, RoutedEventArgs e)
        {
            var s = (SettingsServerBox.Text ?? string.Empty).Trim();
            var ok = !string.IsNullOrEmpty(s) && System.Text.RegularExpressions.Regex.IsMatch(s, @"^[A-Za-z0-9.-]+\.[A-Za-z]{2,}$");
            if (!ok || string.Equals(s, Settings.ApiServer, StringComparison.OrdinalIgnoreCase)) return;
            await ApplyServerAsync(s);
        }

        async Task ApplyServerAsync(string server)
        {
            Settings.ApiServer = server;
            App.RecreateClient();
            SyncServerPickers(server);
            if (HealthErrorOverlay.Visibility == Visibility.Visible) return;
            try { await LoadPlatformsAsync(); await LoadCategoriesAsync(); await LoadHomeAsync(); } catch { }
        }

        void SyncServerPickers(string server)
        {
            if (SettingsServerBox != null && !string.Equals(SettingsServerBox.Text?.Trim(), server, StringComparison.OrdinalIgnoreCase))
                SettingsServerBox.Text = server;
        }

        void InstallMethodBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_languageReady || !(InstallMethodBox.SelectedItem is ComboBoxItem item))
            {
                return;
            }

            Settings.InstallMethod = (string)item.Tag;
        }

        void ForceUpdateMethodBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!(ForceUpdateMethodBox.SelectedItem is ComboBoxItem item))
            {
                return;
            }

            UpdateForceMethodHint();
            if (!_languageReady) return;
            Settings.ForceUpdateMethod = (string)item.Tag;
        }

        void UpdateForceMethodHint()
        {
            var item = ForceUpdateMethodBox.SelectedItem as ComboBoxItem;
            var tag = item == null ? Settings.ForceUpdateMethod : (string)item.Tag;
            var key = "InstallMethod" + tag + "Desc";
            var text = Strings.Get(key);
            ForceUpdateMethodHintText.Text = string.IsNullOrEmpty(text) || text == key ? Strings.Get("InstallMethodHint") : text;
        }

        void CheckUpdatesOnLaunchToggle_Toggled(object sender, RoutedEventArgs e)
        {
            Settings.CheckUpdatesOnLaunch = CheckUpdatesOnLaunchToggle.IsOn;
        }

        void UpdateCheckIntervalBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_languageReady || !(UpdateCheckIntervalBox.SelectedItem is ComboBoxItem item)) return;
            int h;
            if (int.TryParse((string)item.Tag, out h)) Settings.UpdateCheckIntervalHours = h;
            ScheduleUpdateCheck();
        }

        void NotificationCheckIntervalBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_languageReady || !(NotificationCheckIntervalBox.SelectedItem is ComboBoxItem item)) return;
            int m;
            if (int.TryParse((string)item.Tag, out m)) Settings.NotificationCheckIntervalMinutes = m;
            NotificationPoller.Start();
        }

        void MaxDownloadsBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_languageReady || !(MaxDownloadsBox.SelectedItem is ComboBoxItem item)) return;
            int n;
            if (int.TryParse((string)item.Tag, out n)) Settings.MaxConcurrentDownloads = n;
        }


        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            _headerSearchTimer?.Stop();
            _searchRequestSeq++;
            SystemNavigationManager.GetForCurrentView().BackRequested -= MainPage_BackRequested;
        }

        void MainPage_BackRequested(object sender, BackRequestedEventArgs e)
        {
            if (App.RootFrame != null && !ReferenceEquals(App.RootFrame.Content, this))
            {
                SystemNavigationManager.GetForCurrentView().BackRequested -= MainPage_BackRequested;
                return;
            }
            if (SplashOverlay.Visibility == Visibility.Visible || HealthErrorOverlay.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                return;
            }
            if (SearchHeaderPanel.Visibility == Visibility.Visible)
            {
                ExitHeaderSearch();
                e.Handled = true;
                return;
            }
            if (CatalogOverlay.Visibility == Visibility.Visible)
            {
                CatalogOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
            if (HealthCheckOverlay.Visibility == Visibility.Visible)
            {
                HealthCheckOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
            if (DownloadsOverlay.Visibility == Visibility.Visible)
            {
                DownloadsOverlay.Visibility = Visibility.Collapsed;
                _downloadsTimer?.Stop();
                e.Handled = true;
                return;
            }
            if (CategoryOverlay.Visibility == Visibility.Visible)
            {
                CategoryOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
            if (NotificationsOverlay.Visibility == Visibility.Visible)
            {
                NotificationsOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
            if (SettingsOverlay.Visibility == Visibility.Visible)
            {
                SettingsOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
            if (DocsOverlay.Visibility == Visibility.Visible)
            {
                DocsOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
            if (ProfileOverlay.Visibility == Visibility.Visible)
            {
                if (!_collectionsMode)
                {
                    ShowCollections();
                }
                else
                {
                    ProfileOverlay.Visibility = Visibility.Collapsed;
                }
                e.Handled = true;
                return;
            }
            if (Frame != null && Frame.CanGoBack)
            {
                Frame.GoBack();
                e.Handled = true;
            }
        }

        async Task LoadPlatformsAsync()
        {
            _loadingPlatforms = true;
            CatalogRing.IsActive = true;
            try
            {
                var page = await App.Client.GetPlatformsAsync();
                _platforms = new List<V3Platform> { new V3Platform { Code = string.Empty, Name = Strings.Get("PlatformAll") } };
                _platforms.AddRange(page.Results);
                PlatformBox.ItemsSource = _platforms;
                var saved = Settings.Platform ?? string.Empty;
                var current = _platforms.FirstOrDefault(p => p.Code == saved) ?? _platforms.FirstOrDefault();
                PlatformBox.SelectedItem = current;
                if (current != null)
                {
                    Settings.Platform = current.Code ?? string.Empty;
                }
            }
            catch (Exception ex)
            {
                RecordDebug("platforms", ex);
                ShowEmpty(CatalogEmpty, ex);
            }
            finally
            {
                CatalogRing.IsActive = false;
                _loadingPlatforms = false;
            }
        }

        void SyncPlatform(V3Platform platform)
        {
            if (platform == null)
            {
                return;
            }

            Settings.Platform = platform.Code ?? string.Empty;
            _loadingPlatforms = true;
            PlatformBox.SelectedItem = platform;
            _loadingPlatforms = false;
        }

        async void PlatformBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingPlatforms || !(PlatformBox.SelectedItem is V3Platform platform))
            {
                return;
            }

            SyncPlatform(platform);
            await LoadCatalogAsync();
            await LoadHomeAsync();
        }



        string GetSelectedPlatform()

        {

            return Settings.Platform;

        }



        static List<V3Application> Visible(IEnumerable<V3Application> apps)

        {

            if (apps == null) return new List<V3Application>();

            return apps.Where(a => a != null && a.Id != SelfUpdate.AppId).ToList();

        }

        async Task LoadCatalogAsync(bool append = false)
        {
            if (_catalogLoading) return;
            _catalogLoading = true;
            CatalogMoreButton.IsEnabled = false;
            var scroll = FindScrollViewer(CatalogList);
            var oldOffset = scroll != null ? scroll.VerticalOffset : 0d;
            try
            {
                CatalogRing.IsActive = true;
                CatalogRing.Visibility = Visibility.Visible;
                if (!append)
                {
                    _catalogOffset = 0;
                    _catalogItems.Clear();
                }
                var page = await App.Client.GetAppsAsync(new AppQuery
                {
                    Q = null,
                    Platform = GetSelectedPlatform(),
                    FreeOnly = CatalogFreeOnlyCheck.IsChecked == true,
                    Limit = CatalogPageSize,
                    Offset = _catalogOffset
                });
                var raw = page.Results ?? new List<V3Application>();
                var fresh = Visible(page.Results);
                _catalogOffset += raw.Count;
                _catalogItems.AddRange(fresh);
                CatalogList.ItemsSource = null;
                CatalogList.ItemsSource = _catalogItems;
                if (append)
                {
                    await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        var sv = FindScrollViewer(CatalogList);
                        if (sv != null) sv.ChangeView(null, oldOffset, null, true);
                    });
                }
                var hasMore = (!string.IsNullOrEmpty(page.Next) || _catalogOffset < page.Count) && raw.Count > 0;
                CatalogMoreButton.Visibility = hasMore ? Visibility.Visible : Visibility.Collapsed;
                ShowEmpty(CatalogEmpty, _catalogItems.Count == 0, Strings.Get("CatalogEmpty.Text"));
            }
            catch (Exception ex)
            {
                RecordDebug("catalog", ex);
                if (!append)
                {
                    CatalogList.ItemsSource = null;
                    ShowEmpty(CatalogEmpty, ex);
                }
                CatalogMoreButton.Visibility = Visibility.Collapsed;
            }
            finally
            {
                CatalogRing.IsActive = false;
                CatalogRing.Visibility = Visibility.Collapsed;
                CatalogMoreButton.IsEnabled = true;
                _catalogLoading = false;
            }
        }

        static ScrollViewer FindScrollViewer(DependencyObject root)
        {
            if (root == null) return null;
            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                var sv = child as ScrollViewer;
                if (sv != null) return sv;
                var found = FindScrollViewer(child);
                if (found != null) return found;
            }
            return null;
        }
        async Task LoadCategoriesAsync()
        {
            try
            {
                var page = await App.Client.GetCategoriesAsync(100);
                _categories = (page.Results ?? new List<V3Category>()).Where(c => c != null).ToList();
            }
            catch (Exception ex)
            {
                RecordDebug("categories", ex);
                _categories = _categories ?? new List<V3Category>();
            }
            RenderHomeCategories();
        }

        async Task LoadHomeAsync()
        {
            try
            {
                var page = await App.Client.GetAppsAsync(new AppQuery { Platform = Settings.Platform, Limit = 20 });
                var items = Visible(page.Results);
                HomeList.ItemsSource = items;
            }
            catch (Exception ex)
            {
                RecordDebug("home", ex);
            }
        }

        void RenderHomeCategories()
        {
            HomeCategoriesPanel.Children.Clear();
            var items = BuildQuickCategories();
            foreach (var item in items)
            {
                var icon = new FontIcon { Glyph = item.Glyph, FontSize = 18, VerticalAlignment = Windows.UI.Xaml.VerticalAlignment.Center };
                var text = new TextBlock { Text = item.Title, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = Windows.UI.Xaml.VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(icon);
                row.Children.Add(text);
                var btn = new Button
                {
                    Content = row,
                    Tag = item.Category,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 8),
                    Padding = new Thickness(12, 10, 12, 10)
                };
                btn.Click += CategoryQuick_Click;
                HomeCategoriesPanel.Children.Add(btn);
            }
        }

        sealed class QuickCategoryItem
        {
            public string Title { get; set; }
            public string Glyph { get; set; }
            public V3Category Category { get; set; }
        }

        List<QuickCategoryItem> BuildQuickCategories()
        {
            var list = new List<QuickCategoryItem>();
            list.Add(new QuickCategoryItem { Title = Strings.Get("CatalogTitle"), Glyph = "\uE71D", Category = null });
            list.Add(MakeQuickCategory("games", "\uE7FC", Strings.Get("QuickCategoryGames"), new[] { "игры и развлечения", "игры", "games and entertainment", "games", "ігри та розваги", "ігри", "гульні і забавы", "гульні", "ойындар және ойын-сауық", "ойындар" }));
            list.Add(MakeQuickCategory("internet", "\uE909", Strings.Get("QuickCategoryInternet"), new[] { "интернет и сети", "интернет", "internet and networks", "internet", "інтернет і мережі", "інтернет", "інтэрнэт і сеткі", "інтэрнэт", "интернет және желілер", "интернет" }));
            list.Add(MakeQuickCategory("tools", "\uE90F", Strings.Get("QuickCategoryTools"), new[] { "инструменты", "tools", "інструменти", "інструменты", "құралдар" }));
            list.Add(MakeQuickCategory("system", "\uE770", Strings.Get("QuickCategorySystem"), new[] { "система и дополнения", "system and add-ons", "system and addons", "система і доповнення", "сістэма і дапаўненні", "жүйе және қосымшалар" }));
            return list.Where(x => x != null).ToList();
        }

        QuickCategoryItem MakeQuickCategory(string key, string glyph, string fallbackTitle, string[] names)
        {
            V3Category found = null;
            var cats = _categories ?? new List<V3Category>();
            foreach (var c in cats)
            {
                if (c == null) continue;
                var name = (c.Name ?? string.Empty).Trim().ToLowerInvariant();
                for (var i = 0; i < names.Length; i++)
                {
                    if (name == names[i])
                    {
                        found = c;
                        break;
                    }
                }
                if (found != null) break;
            }
            if (found == null)
            {
                foreach (var c in cats)
                {
                    if (c == null) continue;
                    var name = (c.Name ?? string.Empty).Trim().ToLowerInvariant();
                    for (var i = 0; i < names.Length; i++)
                    {
                        var n = names[i];
                        if (name.Length > 0 && n.Length > 0 && (name.Contains(n) || n.Contains(name)))
                        {
                            found = c;
                            break;
                        }
                    }
                    if (found != null) break;
                }
            }
            if (found == null)
            {
                return new QuickCategoryItem { Title = fallbackTitle, Glyph = glyph, Category = null };
            }
            return new QuickCategoryItem { Title = found.Name ?? string.Empty, Glyph = glyph, Category = found };
        }

        async void CategoryQuick_Click(object sender, RoutedEventArgs e)
        {
            var cat = (sender as FrameworkElement)?.Tag as V3Category;
            if (cat == null)
            {
                CatalogOverlay.Visibility = Visibility.Visible;
                if (_catalogItems == null || _catalogItems.Count == 0)
                {
                    await LoadCatalogAsync();
                }
                return;
            }
            CategoryTitleText.Text = (cat.Name ?? string.Empty);
            CategoryAppsList.ItemsSource = null;
            CategoryOverlay.Visibility = Visibility.Visible;
            try
            {
                var page = await App.Client.GetAppsAsync(new AppQuery { Category = cat.Id, Platform = Settings.Platform, Limit = 100 });
                var items = Visible(page.Results);
                CategoryAppsList.ItemsSource = items;
                UpdateCategoryItemWidth();
            }
            catch (Exception ex)
            {
                RecordDebug("category", ex);
            }
        }

        void CategoryClose_Click(object sender, RoutedEventArgs e)
        {
            CategoryOverlay.Visibility = Visibility.Collapsed;
        }

        void CategoryAppsList_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateCategoryItemWidth();
        }

        void UpdateCategoryItemWidth()
        {
            var panel = CategoryAppsList.ItemsPanelRoot as ItemsWrapGrid;
            if (panel == null) return;
            var w = CategoryAppsList.ActualWidth - CategoryAppsList.Padding.Left - CategoryAppsList.Padding.Right;
            if (w > 0) panel.ItemWidth = Math.Floor(w / 2);
        }

        void SearchHeader_Click(object sender, RoutedEventArgs e)
        {
            if (HealthErrorOverlay.Visibility == Visibility.Visible) return;
            if (_headerSearchTimer == null)
            {
                _headerSearchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                _headerSearchTimer.Tick += HeaderSearchTimer_Tick;
            }
            _headerSearchTimer.Stop();
            ++_searchRequestSeq;
            NormalHeaderPanel.Visibility = Visibility.Collapsed;
            SearchHeaderPanel.Visibility = Visibility.Visible;
            HeaderSearchInput.Text = string.Empty;
            SearchPreviewList.ItemsSource = null;
            SearchPreviewPanel.Visibility = Visibility.Collapsed;
            HeaderSearchInput.Focus(FocusState.Programmatic);
        }

        void SearchHeaderClose_Click(object sender, RoutedEventArgs e)
        {
            ExitHeaderSearch();
        }

        void ExitHeaderSearch()
        {
            _headerSearchTimer?.Stop();
            ++_searchRequestSeq;
            if (HeaderSearchInput != null) HeaderSearchInput.Text = string.Empty;
            if (SearchPreviewList != null) SearchPreviewList.ItemsSource = null;
            if (SearchPreviewPanel != null) SearchPreviewPanel.Visibility = Visibility.Collapsed;
            if (SearchHeaderPanel != null) SearchHeaderPanel.Visibility = Visibility.Collapsed;
            if (NormalHeaderPanel != null) NormalHeaderPanel.Visibility = Visibility.Visible;
        }

        void HeaderSearchInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            _headerSearchTimer?.Stop();
            ++_searchRequestSeq;
            var text = (HeaderSearchInput.Text ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                SearchPreviewPanel.Visibility = Visibility.Collapsed;
                SearchPreviewList.ItemsSource = null;
                SearchPreviewMoreButton.Visibility = Visibility.Collapsed;
                SearchPreviewStatus.Visibility = Visibility.Collapsed;
                return;
            }

            if (_headerSearchTimer == null)
            {
                _headerSearchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                _headerSearchTimer.Tick += HeaderSearchTimer_Tick;
            }
            _headerSearchTimer.Interval = TimeSpan.FromSeconds(3);
            _headerSearchTimer.Start();
        }

        async void HeaderSearchTimer_Tick(object sender, object e)
        {
            _headerSearchTimer?.Stop();
            if (SearchHeaderPanel.Visibility != Visibility.Visible) return;
            var text = (HeaderSearchInput.Text ?? string.Empty).Trim();
            if (text.Length == 0) return;

            var seq = ++_searchRequestSeq;
            SearchPreviewPanel.Visibility = Visibility.Visible;
            SearchPreviewRing.Visibility = Visibility.Visible;
            SearchPreviewRing.IsActive = true;
            SearchPreviewStatus.Visibility = Visibility.Collapsed;
            SearchPreviewMoreButton.Visibility = Visibility.Collapsed;
            SearchPreviewList.ItemsSource = null;
            try
            {
                var page = await App.Client.GetAppsAsync(new AppQuery
                {
                    Q = text,
                    Limit = 4,
                    Offset = 0
                });
                if (seq != _searchRequestSeq || SearchHeaderPanel.Visibility != Visibility.Visible) return;
                var visible = Visible(page.Results);
                var top = visible.Take(2).ToList();
                SearchPreviewList.ItemsSource = top;
                var hasMore = page.Count > 2 || visible.Count > 2 || !string.IsNullOrEmpty(page.Next);
                SearchPreviewMoreButton.Visibility = hasMore ? Visibility.Visible : Visibility.Collapsed;
                if (top.Count == 0)
                {
                    SearchPreviewStatus.Text = Strings.Get("SearchEmpty.Text");
                    SearchPreviewStatus.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                if (seq != _searchRequestSeq || SearchHeaderPanel.Visibility != Visibility.Visible) return;
                RecordDebug("search-preview", ex);
                SearchPreviewStatus.Text = Ui.DescribeError(ex);
                SearchPreviewStatus.Visibility = Visibility.Visible;
            }
            finally
            {
                if (seq == _searchRequestSeq)
                {
                    SearchPreviewRing.IsActive = false;
                    SearchPreviewRing.Visibility = Visibility.Collapsed;
                }
            }
        }

        void HeaderSearchInput_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                OpenFullSearchResults();
            }
        }

        void SearchPreviewMore_Click(object sender, RoutedEventArgs e)
        {
            OpenFullSearchResults();
        }

        void OpenFullSearchResults()
        {
            var q = (HeaderSearchInput.Text ?? string.Empty).Trim();
            ExitHeaderSearch();
            if (!string.IsNullOrEmpty(q) && Frame != null)
            {
                Frame.Navigate(typeof(SearchResultsPage), q);
            }
        }

        void SearchPreviewList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var app = e.ClickedItem as V3Application;
            if (app == null || app.Id <= 0) return;
            ExitHeaderSearch();
            Frame.Navigate(typeof(AppDetailPage), app.Id);
        }
        DateTimeOffset _suppressNavUntil;

        void OnAppClick(object sender, ItemClickEventArgs e)
        {
            if (DateTimeOffset.UtcNow < _suppressNavUntil)
            {
                return;
            }

            var clicked = e.ClickedItem as V3Application;
            if (clicked == null)
            {
                var row = e.ClickedItem as AppRow;
                if (row != null) clicked = row.App;
            }
            if (clicked is V3Application app)
            {
                Frame.Navigate(typeof(AppDetailPage), app.Id);
            }
        }

        void ExpandCard_Click(object sender, RoutedEventArgs e)
        {
            _suppressNavUntil = DateTimeOffset.UtcNow.AddMilliseconds(500);
            var btn = sender as FrameworkElement;
            var grid = btn?.Parent as Grid;
            var root = grid?.Parent as Grid;
            if (root == null || root.Children.Count < 2)
            {
                return;
            }

            var expanded = root.Children[1] as FrameworkElement;
            if (expanded != null)
            {
                expanded.Visibility = expanded.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        void ScreenshotCard_Tapped(object sender, TappedRoutedEventArgs e)
        {
            _suppressNavUntil = DateTimeOffset.UtcNow.AddMilliseconds(500);
            var url = (sender as FrameworkElement)?.Tag as string;
            if (!string.IsNullOrEmpty(url))
            {
                Frame.Navigate(typeof(ScreenshotPage), url);
            }
        }

        async void OpenCatalog_Click(object sender, RoutedEventArgs e)
        {
            CatalogOverlay.Visibility = Visibility.Visible;
            if (_catalogItems == null || _catalogItems.Count == 0)
            {
                await LoadCatalogAsync();
            }
        }

        void CatalogClose_Click(object sender, RoutedEventArgs e)
        {
            CatalogOverlay.Visibility = Visibility.Collapsed;
        }

        async void CatalogFilter_Changed(object sender, RoutedEventArgs e)
        {
            if (!_initialized) return;
            await LoadCatalogAsync();
        }

        async void CatalogMore_Click(object sender, RoutedEventArgs e)
        {
            await LoadCatalogAsync(true);
        }
        void ShowCollections()
        {
            _collectionsMode = true;
            CollectionsList.ItemTemplate = (DataTemplate)Resources["CollectionTemplate"];
            CollectionsList.ItemsSource = _collections == null ? null : _collections.Where(c => c != null && !c.IsSystem).ToList();
            CollectionsBack.Visibility = Visibility.Collapsed;
            CollectionsTitle.Text = Strings.Get("MyCollectionsHeader");
            ShowEmpty(CollectionsEmpty, _collections == null || _collections.Count == 0, Strings.Get("CollectionsEmpty.Text"));
        }

        async void OnCollectionClick(object sender, ItemClickEventArgs e)
        {
            if (!_collectionsMode)
            {
                OnAppClick(sender, e);
                return;
            }

            if (!(e.ClickedItem is V3Collection collection))
            {
                return;
            }

            try
            {
                var page = await App.Client.GetCollectionAppsAsync(collection.Id, 100);
                var items = Visible(page.Results);
                _collectionsMode = false;
                CollectionsList.ItemTemplate = (DataTemplate)Resources["AppTemplate"];
                CollectionsList.ItemsSource = items;
                CollectionsBack.Visibility = Visibility.Visible;
                CollectionsTitle.Text = collection.Title;
                ShowEmpty(CollectionsEmpty, items.Count == 0, Strings.Get("CollectionsEmpty.Text"));
            }
            catch (Exception ex)
            {
                RecordDebug("collection-apps", ex);
                ShowEmpty(CollectionsEmpty, ex);
            }
        }

        void CollectionsBack_Click(object sender, RoutedEventArgs e)
        {
            ShowCollections();
        }

        void MainPage_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            ApplyProfileDisplayMode();
        }

        void UpdateHeaderUser(string name, string avatarUrl)
        {
            HeaderUserName.Text = string.IsNullOrWhiteSpace(name) ? Strings.Get("GuestText") : name;
            if (!string.IsNullOrWhiteSpace(avatarUrl))
            {
                HeaderAvatarBrush.ImageSource = new BitmapImage(new Uri(avatarUrl));
                HeaderAvatarPlaceholder.Visibility = Visibility.Collapsed;
            }
            else
            {
                HeaderAvatarBrush.ImageSource = null;
                HeaderAvatarPlaceholder.Visibility = Visibility.Visible;
            }
            ApplyProfileDisplayMode();
        }

        void ApplyProfileDisplayMode()
        {
            var mode = Settings.ProfileDisplayMode ?? "avatar";
            var showAvatar = mode != "name";
            var showName = mode != "avatar";
            HeaderAvatarGrid.Visibility = showAvatar ? Visibility.Visible : Visibility.Collapsed;
            HeaderUserName.Visibility = showName ? Visibility.Visible : Visibility.Collapsed;
            HeaderAvatarGrid.Margin = showName && showAvatar ? new Thickness(0, 0, 6, 0) : new Thickness(0);
        }

        async Task LoadProfileAsync()
        {
            if (!App.Client.IsAuthenticated)
            {
                UpdateHeaderUser(null, null);
                SignedOut.Visibility = Visibility.Visible;
                SignedIn.Visibility = Visibility.Collapsed;
                ProfileStatus.Text = string.Empty;
                ProfileDescription.Text = string.Empty;
                ProfileBadge.Visibility = Visibility.Collapsed;
                ProfileAvatarBrush.ImageSource = null;
                NotificationsButton.Visibility = Visibility.Collapsed;
                NotificationsBadge.Visibility = Visibility.Collapsed;
                _collections = null;
                ShowCollections();
                return;
            }

            try
            {
                var me = await App.Client.GetMeAsync();
                var notifications = await App.Client.GetNotificationsAsync(1, 1);
                UpdateHeaderUser(me.Username, me.AvatarUrl);
                NotificationsButton.Visibility = Visibility.Visible;
                UpdateNotificationsBadge(notifications.UnreadCount);
                ProfileName.Text = me.Username;
                ProfileDescription.Text = me.Description ?? string.Empty;
                ProfileBadge.Text = me.IsDeveloper ? Strings.Get("DeveloperBadge") : string.Empty;
                ProfileBadge.Visibility = me.IsDeveloper ? Visibility.Visible : Visibility.Collapsed;
                if (!string.IsNullOrEmpty(me.AvatarUrl))
                {
                    ProfileAvatarBrush.ImageSource = new BitmapImage(new Uri(me.AvatarUrl));
                }
                else
                {
                    ProfileAvatarBrush.ImageSource = null;
                }

                try
                {
                    var user = await App.Client.GetUserAsync(me.Id);
                    var contacts = new List<string>();
                    if (!string.IsNullOrWhiteSpace(user.Website)) contacts.Add(Strings.Get("WebsiteLabel") + ": " + user.Website);
                    if (!string.IsNullOrWhiteSpace(user.Telegram)) contacts.Add("Telegram: " + user.Telegram);
                    if (!string.IsNullOrWhiteSpace(user.Discord)) contacts.Add("Discord: " + user.Discord);
                    if (!string.IsNullOrWhiteSpace(user.OpenVk)) contacts.Add("OpenVK: " + user.OpenVk);
                    ProfileContact.Text = contacts.Count > 0 ? string.Join("\n", contacts) : "-";
                }
                catch
                {
                    ProfileContact.Text = "-";
                }

                try
                {
                    var apps = await App.Client.GetAppsAsync(new AppQuery { Author = me.Id, Limit = 100 });
                    var list = Visible(apps.Results);
                    ProfileAppsList.ItemsSource = list.Select(a => new AppRow { App = a, Id = a.Id, Title = a.Title, Slogan = a.Slogan, IconUrl = a.IconUrl, PrivateLabel = Strings.Get("PrivateBadgeText"), PrivateVisibility = a.IsPrivate ? Visibility.Visible : Visibility.Collapsed }).ToList();
                }
                catch
                {
                    ProfileAppsList.ItemsSource = null;
                }

                try
                {
                    var colPage = await App.Client.GetCollectionsAsync(me.Id, 100);
                    _collections = (colPage.Results ?? new List<V3Collection>()).Where(c => c != null && !c.IsSystem).ToList();
                    ShowCollections();
                }
                catch (Exception ex)
                {
                    _collections = new List<V3Collection>();
                    RecordDebug("collections", ex);
                    ShowCollections();
                    ShowEmpty(CollectionsEmpty, ex);
                }

                SignedOut.Visibility = Visibility.Collapsed;
                SignedIn.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                RecordDebug("profile", ex);
                ProfileStatus.Text = Describe(ex);
            }
        }

        async void Login_Click(object sender, RoutedEventArgs e)
        {
            ProfileStatus.Text = string.Empty;
            var user = LoginUser.Text.Trim();
            var password = LoginPassword.Password;
            if (user.Length == 0 || password.Length == 0)
            {
                ProfileStatus.Text = Strings.Get("LoginRequired");
                return;
            }

            try
            {
                await App.Client.LoginAsync(user, password, string.IsNullOrWhiteSpace(LoginTotp.Text) ? null : LoginTotp.Text.Trim());
                LoginPassword.Password = string.Empty;
                LoginTotp.Text = string.Empty;
                await LoadProfileAsync();
                NotificationPoller.Start();
                _ = NotificationPoller.CheckAsync();
                await ShowRateDialogAsync();
            }
            catch (Exception ex)
            {
                RecordDebug("login", ex);
                ProfileStatus.Text = Describe(ex);
            }
        }

        async Task ShowRateDialogAsync()
        {
            int rating = 0;
            var stars = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            var dialog = new ContentDialog
            {
                Title = Strings.Get("RateUsTitle"),
                PrimaryButtonText = Strings.Get("GotSomethingToSayButton"),
                CloseButtonText = Strings.Get("NoThanksButton")
            };
            var buttons = new List<Button>();
            Action refresh = () =>
            {
                for (int i = 0; i < buttons.Count; i++) buttons[i].Content = i < rating ? "\u2605" : "\u2606";
            };
            for (int i = 1; i <= 5; i++)
            {
                var value = i;
                var b = new Button { Content = "\u2606", Tag = value, Margin = new Thickness(0, 0, 4, 0), MinWidth = 40 };
                b.Click += async (s, e) =>
                {
                    rating = value;
                    refresh();
                    try { await App.Client.UpsertReviewAsync(SelfUpdate.AppId, rating, string.Empty); } catch { }
                    dialog.Hide();
                };
                buttons.Add(b);
                stars.Children.Add(b);
            }
            refresh();
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = Strings.Get("WelcomePopupText"), TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(stars);
            dialog.Content = panel;
            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                Frame.Navigate(typeof(AppDetailPage), SelfUpdate.AppId);
            }
        }

        async void Logout_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await App.Client.LogoutAsync();
            }
            catch
            {
            }

            await LoadProfileAsync();
        }

        async void ProfileRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadProfileAsync();
        }

        void Downloads_Click(object sender, RoutedEventArgs e)
        {
            RefreshDownloads();
            DownloadsOverlay.Visibility = Visibility.Visible;
            _downloadsTimer?.Start();
            _ = App.Downloads.CheckUpdatesAsync();
        }

        void DownloadsClose_Click(object sender, RoutedEventArgs e)
        {
            DownloadsOverlay.Visibility = Visibility.Collapsed;
            _downloadsTimer?.Stop();
        }

        void CancelDownloads_Click(object sender, RoutedEventArgs e)
        {
            App.Downloads.CancelActive();
            RefreshDownloads();
        }

        async void CheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn != null) btn.IsEnabled = false;
            CheckUpdatesRing.Visibility = Visibility.Visible;
            CheckUpdatesRing.IsActive = true;
            try
            {
                await App.Downloads.CheckUpdatesAsync();
                RefreshDownloads();
            }
            finally
            {
                CheckUpdatesRing.IsActive = false;
                CheckUpdatesRing.Visibility = Visibility.Collapsed;
                if (btn != null) btn.IsEnabled = true;
            }
        }

        async void InstallFile_Click(object sender, RoutedEventArgs e)
        {
            var picker = new Windows.Storage.Pickers.FileOpenPicker();
            picker.FileTypeFilter.Add(".appx");
            picker.FileTypeFilter.Add(".appxbundle");
            picker.FileTypeFilter.Add(".msix");
            picker.FileTypeFilter.Add(".msixbundle");
            picker.FileTypeFilter.Add(".xap");
            var file = await picker.PickSingleFileAsync();
            if (file == null) return;
            var install = await Ui.ResolveInstallAsync();
            if (install == null) return;
            var method = install.Method;
            var code = install.Code;
            InstallFileButton.IsEnabled = false;
            try
            {
                var result = await SelfUpdate.InstallDownloadedFileAsync(file, method, code, false);
                await new ContentDialog { Title = Strings.Get("DownloadsTitle.Text"), Content = result, CloseButtonText = Strings.Get("OkButtonText") }.ShowAsync();
            }
            catch (Exception ex)
            {
                await new ContentDialog { Title = Strings.Get("DownloadsTitle.Text"), Content = ex.Message, CloseButtonText = Strings.Get("OkButtonText") }.ShowAsync();
            }
            finally
            {
                InstallFileButton.IsEnabled = true;
            }
        }

        async void DownloadsAction_Click(object sender, RoutedEventArgs e)
        {
            var label = DownloadsActionButton.Content as string;
            if (label == Strings.Get("CancelAllButton.Content"))
            {
                App.Downloads.CancelActive();
                RefreshDownloads();
                return;
            }

            var btn = sender as Button;
            if (btn != null) btn.IsEnabled = false;
            try
            {
                await App.Downloads.CheckUpdatesAsync();
                var updates = App.Downloads.Updates.Where(u => !(u.AppId == SelfUpdate.AppId && string.IsNullOrWhiteSpace(u.ActionUrl))).ToList();
                foreach (var update in updates)
                {
                    if (update.AppId == SelfUpdate.AppId && !string.IsNullOrWhiteSpace(update.ActionUrl))
                    {
                        continue;
                    }
                    try
                    {
                        await App.Downloads.DownloadAsync(update.AppId, update.Title, update.IconUrl, update.NewVersion, update.DistributionId, true);
                    }
                    catch
                    {
                    }
                    RefreshDownloads();
                }
                RefreshDownloads();
            }
            finally
            {
                if (btn != null) btn.IsEnabled = true;
            }
        }

        void CancelDownloadItem_Click(object sender, RoutedEventArgs e)
        {
            var row = (sender as FrameworkElement)?.Tag as PendingRow;
            if (row == null) return;
            App.Downloads.Cancel(row.AppId);
            RefreshDownloads();
        }

        void DownloadsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var row = e.ClickedItem as PendingRow;
            if (row == null || row.AppId <= 0) return;
            DownloadsOverlay.Visibility = Visibility.Collapsed;
            _downloadsTimer?.Stop();
            Frame.Navigate(typeof(AppDetailPage), row.AppId);
        }

        void DismissDownloadItem_Click(object sender, RoutedEventArgs e)
        {
            var row = (sender as FrameworkElement)?.Tag as PendingRow;
            if (row == null) return;
            App.Downloads.Dismiss(row.AppId);
            RefreshDownloads();
        }

        async void Update_Click(object sender, RoutedEventArgs e)
        {
            var tag = (sender as FrameworkElement)?.Tag;
            var update = tag as UpdateItem;
            var row = tag as PendingRow;
            if (update == null && row != null) update = row.Update;
            if (update == null)
            {
                return;
            }

            if (update.AppId == SelfUpdate.AppId && !string.IsNullOrWhiteSpace(update.ActionUrl))
            {
                if (string.IsNullOrWhiteSpace(update.ActionUrl))
                {
                    RecordDebug("update", new Exception(Strings.Get("SelfUpdateNotConfigured")));
                    return;
                }

                var install = await Ui.ResolveInstallAsync();
                if (install == null) return;
                var method = install.Method;
                var code = install.Code;
                try
                {
                    var result = await SelfUpdate.DownloadAndInstallAsync(update.ActionUrl, method, code, null);
                    await new ContentDialog { Title = Strings.Get("SelfUpdateItemTitle"), Content = result, CloseButtonText = Strings.Get("CancelText") }.ShowAsync();
                }
                catch (Exception ex)
                {
                    RecordDebug("selfupdate", ex);
                    await new ContentDialog { Title = Strings.Get("SelfUpdateItemTitle"), Content = ex.Message, CloseButtonText = Strings.Get("CancelText") }.ShowAsync();
                }
                return;
            }

            try
            {
                var file = await App.Downloads.DownloadAsync(update.AppId, update.Title, update.IconUrl, update.NewVersion, update.DistributionId, true);
                RefreshDownloads();
                App.Downloads.BeginInstall(update.AppId, update.Title, update.IconUrl, update.NewVersion, true);
                try
                {
                    await Launcher.LaunchFileAsync(file);
                    await App.Downloads.EndInstallAsync(update.AppId, false, Strings.Get("SelfUpdateReady"));
                }
                catch (Exception ex)
                {
                    RecordDebug("update-launch", ex);
                    App.Downloads.FailInstall(update.AppId, update.Title, update.IconUrl, update.NewVersion, ex.Message);
                }
            }
            catch (Exception ex)
            {
                RecordDebug("update", ex);
            }
        }

        void UpdateDownloadsBadge()
        {
            var count = App.Downloads.Active.Count + App.Downloads.Updates.Count(u => !(u.AppId < 0 && string.IsNullOrWhiteSpace(u.ActionUrl)));
            if (count <= 0)
            {
                DownloadsBadge.Visibility = Visibility.Collapsed;
                return;
            }
            DownloadsBadgeText.Text = count > 9 ? "9+" : count.ToString();
            DownloadsBadge.Visibility = Visibility.Visible;
        }

        void UpdateNotificationsBadge(int count)
        {
            if (count <= 0)
            {
                NotificationsBadge.Visibility = Visibility.Collapsed;
                return;
            }
            NotificationsBadgeText.Text = count > 9 ? "9+" : count.ToString();
            NotificationsBadge.Visibility = Visibility.Visible;
        }

        async void Notifications_Click(object sender, RoutedEventArgs e)
        {
            _notificationsPage = 1;
            NotificationsOverlay.Visibility = Visibility.Visible;
            await LoadNotificationsAsync();
        }

        void NotificationsClose_Click(object sender, RoutedEventArgs e)
        {
            NotificationsOverlay.Visibility = Visibility.Collapsed;
        }

        Task LoadNotificationsAsync() => LoadNotificationsAsync(_notificationsPage);

        async Task LoadNotificationsAsync(int targetPage)
        {
            if (_notificationsLoading || targetPage < 1)
            {
                return;
            }
            _notificationsLoading = true;
            NotificationsStatusText.Visibility = Visibility.Collapsed;
            try
            {
                var page = await App.Client.GetNotificationsAsync(targetPage, NotificationsPageSize);
                _notificationsPage = targetPage;
                var results = page.Results ?? new List<Notification>();
                var rows = results.Select(n => new NotificationRow
                {
                    Title = n.Title ?? string.Empty,
                    Content = n.Content ?? string.Empty,
                    MetaLine = (n.CreatedAt.HasValue ? App.FormatDateTime(n.CreatedAt.Value) : string.Empty)
                        + (n.ReadAt == null ? "  \u00B7  " + Strings.Get("UnreadLabel") : string.Empty),
                    UnreadDotVisibility = n.ReadAt == null ? Visibility.Visible : Visibility.Collapsed,
                    ItemOpacity = n.ReadAt == null ? 1.0 : 0.75
                }).ToList();
                NotificationsList.ItemsSource = rows;
                ShowEmpty(NotificationsEmptyText, rows.Count == 0, Strings.Get("NotificationsEmptyText"));
                UpdateNotificationsBadge(page.UnreadCount);

                var maxPage = Math.Max(_notificationsPage, (int)Math.Ceiling(page.Count / (double)NotificationsPageSize));
                if (rows.Count == 0 && _notificationsPage > 1)
                {
                    maxPage = _notificationsPage - 1;
                }
                NotificationsPageText.Text = Strings.Get("PageLabel") + " " + _notificationsPage + " / " + maxPage
                    + "  \u00B7  " + Strings.Get("UnreadLabel") + ": " + page.UnreadCount;
                NotificationsPrevButton.IsEnabled = _notificationsPage > 1;
                NotificationsNextButton.IsEnabled = !string.IsNullOrEmpty(page.Next) || _notificationsPage < maxPage;
            }
            catch (Exception ex)
            {
                RecordDebug("notifications", ex);
                NotificationsStatusText.Text = Ui.DescribeError(ex);
                NotificationsStatusText.Visibility = Visibility.Visible;
                NotificationsPrevButton.IsEnabled = _notificationsPage > 1;
                NotificationsNextButton.IsEnabled = true;
            }
            finally
            {
                _notificationsLoading = false;
            }
        }

        async void NotificationsPrev_Click(object sender, RoutedEventArgs e)
        {
            if (_notificationsPage <= 1) return;
            await LoadNotificationsAsync(_notificationsPage - 1);
        }

        async void NotificationsNext_Click(object sender, RoutedEventArgs e)
        {
            if (!NotificationsNextButton.IsEnabled) return;
            await LoadNotificationsAsync(_notificationsPage + 1);
        }

        public sealed class NotificationRow
        {
            public string Title { get; set; }
            public string Content { get; set; }
            public string MetaLine { get; set; }
            public Visibility UnreadDotVisibility { get; set; }
            public double ItemOpacity { get; set; }
        }

        async void MarkAllRead_Click(object sender, RoutedEventArgs e)
        {
            MarkAllReadButton.IsEnabled = false;
            try
            {
                await App.Client.MarkAllNotificationsReadAsync();
                await LoadNotificationsAsync();
            }
            catch (Exception ex)
            {
                RecordDebug("notifications-read", ex);
                NotificationsStatusText.Text = Ui.DescribeError(ex);
                NotificationsStatusText.Visibility = Visibility.Visible;
            }
            finally
            {
                MarkAllReadButton.IsEnabled = true;
            }
        }

        void RefreshDownloads()
        {
            var rows = new List<PendingRow>();
            foreach (var item in App.Downloads.Active)
            {
                rows.Add(new PendingRow
                {
                    AppId = item.AppId,
                    Title = item.Title,
                    IconUrl = item.IconUrl,
                    StatusLine = item.StatusLine,
                    IsPending = item.IsPending,
                    IsDownloading = item.IsDownloading,
                    IsInstalling = item.IsInstalling,
                    IsError = item.IsError,
                    CanCancel = item.CanCancel,
                    CanDismiss = item.CanDismiss,
                    CanUpdate = false,
                    ActionLabel = string.Empty,
                    Tag = item
                });
            }
            foreach (var update in App.Downloads.Updates)
            {
                if (update.AppId < 0 && string.IsNullOrWhiteSpace(update.ActionUrl)) continue;
                rows.Add(new PendingRow
                {
                    AppId = update.AppId,
                    Title = update.Title,
                    IconUrl = update.IconUrl,
                    StatusLine = update.StatusText,
                    IsPending = false,
                    IsDownloading = false,
                    IsInstalling = false,
                    CanCancel = false,
                    CanUpdate = true,
                    ActionLabel = Strings.Get("UpdateButton.Content"),
                    Tag = update,
                    Update = update
                });
            }

            DownloadsList.ItemsSource = rows;
            DownloadsCountText.Text = Strings.Get("AppsCountText") + " (" + rows.Count + ")";

            var hasActive = App.Downloads.Active.Any();
            var hasCancelable = App.Downloads.Active.Any(x => x.CanCancel);
            var hasUpdates = App.Downloads.Updates.Any(u => !(u.AppId < 0 && string.IsNullOrWhiteSpace(u.ActionUrl)));

            if (hasCancelable)
            {
                DownloadsActionButton.Content = Strings.Get("CancelAllButton.Content");
                DownloadsActionButton.Visibility = Visibility.Visible;
            }
            else if (hasUpdates)
            {
                DownloadsActionButton.Content = Strings.Get("UpdateAllButton.Content");
                DownloadsActionButton.Visibility = Visibility.Visible;
            }
            else
            {
                DownloadsActionButton.Visibility = Visibility.Collapsed;
            }

            var empty = rows.Count == 0;
            DownloadsSummaryRow.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            DownloadsList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            DownloadsEmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            UpdateDownloadsBadge();
        }

        public sealed class PendingRow
        {
            public long AppId { get; set; }
            public string Title { get; set; }
            public string IconUrl { get; set; }
            public string StatusLine { get; set; }
            public bool IsPending { get; set; }
            public bool IsDownloading { get; set; }
            public bool IsInstalling { get; set; }
            public bool IsError { get; set; }
            public bool CanCancel { get; set; }
            public bool CanDismiss { get; set; }
            public bool CanUpdate { get; set; }
            public string ActionLabel { get; set; }
            public object Tag { get; set; }
            public UpdateItem Update { get; set; }
            public Windows.UI.Xaml.Visibility RingVisibility => (IsPending || IsDownloading) ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;
            public Windows.UI.Xaml.Visibility CancelVisibility => CanCancel ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;
            public Windows.UI.Xaml.Visibility DismissVisibility => CanDismiss ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;
            public Windows.UI.Xaml.Visibility UpdateVisibility => CanUpdate ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;
        }

        void AllowIncompatibleToggle_Toggled(object sender, RoutedEventArgs e)
        {
            Settings.AllowIncompatibleDownloads = AllowIncompatibleToggle.IsOn;
        }

        void AutoClearCacheToggle_Toggled(object sender, RoutedEventArgs e)
        {
            Settings.AutoClearCache = AutoClearCacheToggle.IsOn;
        }



        async Task RunUpdateCheckAsync()
        {
            try
            {
                await App.Downloads.CheckUpdatesAsync();
                Settings.LastUpdateCheckUtc = DateTime.UtcNow.ToString("o");
                RefreshDownloads();
            }
            catch
            {
            }
        }

        void ScheduleUpdateCheck()
        {
            if (_updateTimer == null)
            {
                _updateTimer = new DispatcherTimer();
                _updateTimer.Tick += UpdateTimer_Tick;
            }
            _updateTimer.Stop();
            var h = Settings.UpdateCheckIntervalHours;
            if (h <= 0) return;
            _updateTimer.Interval = TimeSpan.FromHours(h);
            _updateTimer.Start();
        }

        async void UpdateTimer_Tick(object sender, object e)
        {
            await RunUpdateCheckAsync();
        }

        async Task RefreshStorageAsync()
        {
            var bytes = await App.Downloads.GetManagedStorageBytesAsync();
            StorageUsageText.Text = Strings.Get("StorageUsedText") + ": " + Ui.FormatSize(bytes);
            ClearCacheButton.IsEnabled = bytes > 0;
        }

        async void ClearCache_Click(object sender, RoutedEventArgs e)
        {
            await App.Downloads.ClearManagedStorageAsync();
            await RefreshStorageAsync();
            StorageUsageText.Text = Strings.Get("CacheClearedText");
        }

        void RecordDebug(string area, Exception ex)
        {
            var line = DateTimeOffset.Now.ToString("u") + " " + area + ": " + (ex == null ? string.Empty : ex.Message);
            App.DebugLog.Add(line);
            Settings.LastDebug = line;
        }


        static void ShowEmpty(TextBlock block, bool empty, string message)
        {
            block.Text = message;
            block.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        }

        static void ShowEmpty(TextBlock block, string message)
        {
            block.Text = message;
            block.Visibility = Visibility.Visible;
        }

        static void ShowEmpty(TextBlock block, Exception error)
        {
            block.Text = Describe(error);
            block.Visibility = Visibility.Visible;
        }

        static string Describe(Exception error) => Ui.DescribeError(error);
    }
}
