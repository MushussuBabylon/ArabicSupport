#if !TEXT_ONLY
namespace ArabicSupport.Utils
{
    using ArabicSupport.TextInput;

    /// <summary>Classifies characters as letters of a right-to-left script.</summary>
    internal static class ScriptMix
    {
        /// <summary>True for a letter of a right-to-left script (Arabic, Hebrew, ...), joined or not.</summary>
        public static bool IsRtlLetter(char c)
        {
            if (Bidi.IsStrongRtl(c))
                return true;

            bool block = (c >= '\u0590' && c <= '\u08FF') ||
                         (c >= '\uFB1D' && c <= '\uFDFF') ||
                         (c >= '\uFE70' && c <= '\uFEFF');
            return block && char.IsLetter(c);
        }
    }
}
#endif
