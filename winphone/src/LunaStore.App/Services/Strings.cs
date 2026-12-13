using Windows.ApplicationModel.Resources;

namespace LunaStore.App.Services
{
    public static class Strings
    {
        public static string Get(string key)
        {
            try
            {
                return ResourceLoader.GetForCurrentView().GetString(key);
            }
            catch
            {
                return key;
            }
        }
    }
}
