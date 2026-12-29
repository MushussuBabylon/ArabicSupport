#if !TEXT_ONLY
namespace ArabicSupport.Caching
{
    using ArabicSupport.TextInput;

    /// <summary>Caches converted text for text fields.</summary>
    internal static class FieldTextCache
    {
        private const int MaxEntries = 256;

        private static readonly GenerationalCache<string, string> cache =
            new GenerationalCache<string, string>(MaxEntries, System.StringComparer.Ordinal);

        /// <summary>Returns the text to put in the field.</summary>
        public static string Get(string text)
        {
            if (!FieldText.IsReadingOrder(text))
                return text;

            if (cache.TryGetValue(text, out string cached))
                return cached;

            string converted = FieldText.TryConvert(text, out string visual, out _) ? visual : text;

            cache.Set(text, converted);
            return converted;
        }

        public static void Clear()
        {
            cache.Clear();
        }
    }
}
#endif
