namespace ArabicSupport.Core
{
    using System;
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

        /// <summary>
        /// True when the strings are Arabic, plain or joined: more Arabic letters than
        /// letters of any other script. Placeholders and tags count against it, but a
        /// translation's own words outweigh them.
        /// </summary>
        public static bool IsArabic(IList<string> values)
        {
            if (values == null || values.Count == 0)
                return false;

            int arabicLetters = 0;
            int otherLetters = 0;

            for (int i = 0; i < values.Count; i++)
            {
                string value = values[i];
                if (string.IsNullOrEmpty(value))
                    continue;

                for (int k = 0; k < value.Length; k++)
                {
                    char c = value[k];

                    if (DisplayText.IsPresentationForm(c) || DisplayText.IsLogicalArabicLetter(c))
                        arabicLetters++;
                    else if (char.IsLetter(c) && UnicodeBidi.ClassOf(c) != BidiClass.AL)
                        otherLetters++;
                }
            }

            return arabicLetters > otherLetters;
        }

        /// <summary>
        /// True when a language's names say it is Arabic, false when they name another
        /// language, and null when no name could be read.
        /// </summary>
        public static bool? IsArabicLanguage(string folderName, string friendlyNameEnglish, string friendlyNameNative)
        {
            if (NamesArabic(folderName) || NamesArabic(friendlyNameEnglish) || NamesArabic(friendlyNameNative))
                return true;

            if (!string.IsNullOrEmpty(folderName) || !string.IsNullOrEmpty(friendlyNameEnglish) ||
                !string.IsNullOrEmpty(friendlyNameNative))
                return false;

            return null;
        }

        private static bool NamesArabic(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            return name.IndexOf("arab", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("عرب", StringComparison.Ordinal) >= 0 ||
                   string.Equals(name, "ar", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("ar-", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("ar_", StringComparison.OrdinalIgnoreCase);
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
