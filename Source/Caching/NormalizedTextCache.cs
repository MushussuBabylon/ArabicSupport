using ArabicSupport.TextInput;
using ArabicSupport.Utils;

namespace ArabicSupport.Caching
{
    /// <summary>
    /// Caches the shaped, ordered form of a string so that text measured with
    /// Text.CalcSize is not shaped again every frame.
    ///
    /// Entries are keyed by content, because the game rebuilds formatted strings every
    /// frame and an instance-keyed cache would never hit. A string that needs no work is
    /// stored as itself, so the common case (text that is already in visual order) costs
    /// one dictionary lookup and no allocation.
    ///
    /// Main thread only, like every cache in this mod.
    /// </summary>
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
