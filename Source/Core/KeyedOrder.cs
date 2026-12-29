namespace ArabicSupport.Core
{
    using System.Collections.Generic;
    using ArabicSupport.TextInput;
    using ArabicSupport.Translation;

    /// <summary>Puts the Keyed strings of a raw translation into reading order.</summary>
    public static class KeyedOrder
    {
        /// <summary>True when the strings are plain Arabic in reading order.</summary>
        public static bool IsRaw(IList<string> values)
        {
            if (values == null || values.Count == 0)
                return false;

            int baseLetters = 0;
            int joinedLetters = 0;

            for (int i = 0; i < values.Count; i++)
            {
                string value = values[i];
                if (string.IsNullOrEmpty(value))
                    continue;

                for (int k = 0; k < value.Length; k++)
                {
                    char c = value[k];
                    if (c < '\u0600')
                        continue;

                    if (DisplayText.IsPresentationForm(c))
                        joinedLetters++;
                    else if (DisplayText.IsLogicalArabicLetter(c))
                        baseLetters++;
                }
            }

            return baseLetters > joinedLetters;
        }

        /// <summary>Rewrites strings that are in drawn order; returns how many.</summary>
        public static int Rewrite(IList<string> values, out bool raw)
        {
            raw = IsRaw(values);
            if (!raw)
                return 0;

            int changed = 0;

            for (int i = 0; i < values.Count; i++)
            {
                string value = values[i];
                string rewritten = TranslationText.ToReadingOrderPhrase(value);

                if (!string.Equals(rewritten, value, System.StringComparison.Ordinal))
                {
                    values[i] = rewritten;
                    changed++;
                }
            }

            return changed;
        }
    }
}
