namespace ArabicSupport.Utils
{
    /// <summary>Detects whether a string contains Arabic (or other right-to-left) characters.</summary>
    public static class ArabicDetector
    {
        public static bool ContainsArabic(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c < '\u0590')
                    continue;

                if (c <= '\u06FF' ||
                    (c >= '\u0750' && c <= '\u077F') ||
                    (c >= '\u0870' && c <= '\u08FF') ||
                    (c >= '\uFB50' && c <= '\uFDFF') ||
                    (c >= '\uFE70' && c <= '\uFEFF'))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
