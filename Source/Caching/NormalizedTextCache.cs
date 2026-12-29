#if !TEXT_ONLY
namespace ArabicSupport.Caching
{
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;

    /// <summary>Caches shaped and ordered strings used for measuring.</summary>
    internal static class NormalizedTextCache
    {
        private const int MaxEntries = 4096;

        private static readonly GenerationalCache<string, string> cache =
            new GenerationalCache<string, string>(MaxEntries, System.StringComparer.Ordinal);

        public static string Get(string text)
        {
            if (string.IsNullOrEmpty(text) || !ArabicDetector.ContainsArabic(text))
                return text;

            if (cache.TryGetValue(text, out string cached))
                return cached;

            string normalized = DisplayText.NormalizeLines(text);

            if (string.Equals(normalized, text))
                normalized = text;

            cache.Set(text, normalized);
            return normalized;
        }

        public static void Clear()
        {
            cache.Clear();
        }
    }
}
#endif
