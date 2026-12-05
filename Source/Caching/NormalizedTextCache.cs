using ArabicSupport.TextInput;
using ArabicSupport.Utils;

namespace ArabicSupport.Caching
{
    /// <summary>
    /// Remembers the shaped, ordered form of a string, so a label measured
    /// with Text.CalcSize does not shape the same text again on every frame.
    ///
    /// Keyed by content: the game rebuilds formatted strings every frame, so a
    /// cache keyed by instance would never hit. A string that needs no work is
    /// stored as itself, which makes the common case (the translation's
    /// already-visual text) one dictionary lookup and no allocation.
    ///
    /// MAIN THREAD ONLY, like every other cache in this mod.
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
