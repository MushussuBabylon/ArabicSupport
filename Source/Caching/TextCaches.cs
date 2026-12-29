#if !TEXT_ONLY
namespace ArabicSupport.Caching
{
    using ArabicSupport.Core;
    using ArabicSupport.Utils;

    /// <summary>Single entry point for emptying the text caches.</summary>
    public static class TextCaches
    {
        /// <summary>Forgets every wrapped label (a wrapping option changed).</summary>
        public static void ClearProcessed()
        {
            ProcessedTextCache.Clear();

            GameTextCaches.Reset();
        }

        /// <summary>Clears every text cache.</summary>
        public static void ClearAll()
        {
            ProcessedTextCache.Clear();
            NormalizedTextCache.Clear();
            FieldTextCache.Clear();
            TextMeasurer.ClearCache();
            LineWrapper.ClearCache();
            GameTextCaches.Reset();
        }
    }
}
#endif
