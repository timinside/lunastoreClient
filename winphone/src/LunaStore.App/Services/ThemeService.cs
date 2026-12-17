using System;
using System.Diagnostics;
using Windows.UI.Xaml;

namespace LunaStore.App.Services
{
    public static class ThemeService
    {
        public static void Apply()
        {
            try
            {
                var value = Settings.Theme;
                if (App.RootFrame != null)
                {
                    if (value == "light")
                    {
                        App.RootFrame.RequestedTheme = ElementTheme.Light;
                    }
                    else if (value == "dark")
                    {
                        App.RootFrame.RequestedTheme = ElementTheme.Dark;
                    }
                    else
                    {
                        App.RootFrame.RequestedTheme = ElementTheme.Default;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("ThemeService.Apply: " + ex);
            }
        }
    }
}
