using ArabicSupport.TextInput;

namespace ArabicSupport.Utils
{
    /// <summary>
    /// Classifies characters as letters of a right-to-left script. The line wrapper
    /// uses it to decide how to treat a word (see LatinRunGlue).
    /// </summary>
    internal static class ScriptMix
    {
        /// <summary>True for a letter of a right-to-left script (Arabic, Hebrew, ...), joined or not.</summary>
        public static bool IsRtlLetter(char c)
        {
            if (Bidi.IsStrongRtl(c))
                return true;

            // Letters in the Hebrew and Arabic blocks that the bidi table does not classify as strong.
            bool block = (c >= '\u0590' && c <= '\u08FF') ||
                         (c >= '\uFB1D' && c <= '\uFDFF') ||
                         (c >= '\uFE70' && c <= '\uFEFF');
            return block && char.IsLetter(c);
        }
    }
}
