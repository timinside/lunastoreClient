namespace LunaStore.Core
{
    public interface ITokenStore
    {
        string AccessToken { get; }

        string RefreshToken { get; }

        void Save(string access, string refresh);

        void Clear();
    }
}
