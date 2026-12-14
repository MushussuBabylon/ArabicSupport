using ArabicSupport.Core;
using ArabicSupport.Utils;

namespace ArabicSupport.Caching
{
    /// <summary>
    /// Single entry point for emptying the text caches. The settings window calls it
    /// when a wrapping option changes; the font manager keeps its own equivalent
    /// for font changes.
    ///
    /// Main thread only, like the caches themselves.
    /// </summary>
    public static class TextCaches
    {
        /// <summary>Forgets every wrapped label (a wrapping option changed). Measured widths stay valid.</summary>
        public static void ClearProcessed()
        {
            ProcessedTextCache.Clear();

            // Label sizes the game measured from the previous text are stale as well.
            GameTextCaches.Reset();
        }

        /// <summary>Forgets everything: wrapped labels, normalized text, measured widths and space widths.</summary>
        public static void ClearAll()
        {
            ProcessedTextCache.Clear();
            NormalizedTextCache.Clear();
            TextMeasurer.ClearCache();
            LineWrapper.ClearCache();
            GameTextCaches.Reset();
        }
    }
}
