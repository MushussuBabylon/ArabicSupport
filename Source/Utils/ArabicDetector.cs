namespace ArabicSupport.Utils
{
    /// <summary>
    /// Detects whether a string contains Arabic (or other right-to-left) characters.
    ///
    /// This runs on every Widgets.Label and Text.CalcHeight call in the game, often
    /// thousands of times per frame, so it is a plain scan with no cache, no lock and
    /// no allocation. Ordinary text is rejected with one comparison per character and
    /// Arabic text is accepted at its first Arabic character, which is as cheap as a
    /// cache lookup. A cache would also have to remember every string instance, and
    /// many labels are rebuilt as new strings every frame.
    ///
    /// Thread-safe, because it holds no shared state.
    /// </summary>
    public static class ArabicDetector
    {
        public static bool ContainsArabic(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                // Every range below starts at U+0590, so ordinary characters
                // are rejected here with a single comparison.
                if (c < '\u0590')
                    continue;

                if (c <= '\u06FF' ||                    // Hebrew + Arabic (U+0590-U+06FF)
                    (c >= '\u0750' && c <= '\u077F') || // Arabic Supplement
                    (c >= '\u0870' && c <= '\u08FF') || // Arabic Extended-B + Extended-A
                    (c >= '\uFB50' && c <= '\uFDFF') || // Arabic Presentation Forms-A
                    (c >= '\uFE70' && c <= '\uFEFF'))   // Arabic Presentation Forms-B
                {
                    return true;
                }
            }

            return false;
        }
    }
}
