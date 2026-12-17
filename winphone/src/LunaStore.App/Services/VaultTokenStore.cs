using System;
using System.Diagnostics;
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
            Save(string.Empty, string.Empty);
        }

        static string Read(string name)
        {
            try
            {
                var vault = new PasswordVault();
                return vault.Retrieve(Resource, name).Password;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("VaultTokenStore.Read: " + ex);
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
            catch (Exception ex)
            {
                Debug.WriteLine("VaultTokenStore.Write: " + ex);
            }
        }
    }
}
