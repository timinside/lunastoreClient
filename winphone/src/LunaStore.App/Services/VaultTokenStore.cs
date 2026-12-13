using LunaStore.Core;
using Windows.Security.Credentials;

namespace LunaStore.App.Services
{
    public sealed class VaultTokenStore : ITokenStore
    {
        const string Resource = "LunaStore";

        public string AccessToken { get; private set; }

        public string RefreshToken { get; private set; }

        public VaultTokenStore()
        {
            AccessToken = Read("access");
            RefreshToken = Read("refresh");
        }

        public void Save(string access, string refresh)
        {
            AccessToken = access;
            RefreshToken = refresh;
            Write("access", access);
            Write("refresh", refresh);
        }

        public void Clear()
        {
            AccessToken = null;
            RefreshToken = null;
            Write("access", null);
            Write("refresh", null);
        }

        static string Read(string name)
        {
            try
            {
                var credential = new PasswordVault().Retrieve(Resource, name);
                credential.RetrievePassword();
                return credential.Password;
            }
            catch
            {
                return null;
            }
        }

        static void Write(string name, string value)
        {
            try
            {
                var vault = new PasswordVault();
                try
                {
                    vault.Remove(vault.Retrieve(Resource, name));
                }
                catch
                {
                }

                if (!string.IsNullOrEmpty(value))
                {
                    vault.Add(new PasswordCredential(Resource, name, value));
                }
            }
            catch
            {
            }
        }
    }
}
