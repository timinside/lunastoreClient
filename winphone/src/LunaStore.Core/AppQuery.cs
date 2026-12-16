namespace LunaStore.Core
{
    public sealed class AppQuery
    {
        public string Q { get; set; }

        public long? Category { get; set; }

        public long? Author { get; set; }

        public string Platform { get; set; }

        public bool FreeOnly { get; set; }

        public bool IncludePrivate { get; set; }

        public int Limit { get; set; } = 20;

        public int Offset { get; set; }
    }
}
