#if !TEXT_ONLY
namespace ArabicSupport.Fonts
{
    using UnityEngine;

    /// <summary>Positions harakat (fatha, tanween, shadda, ...) above their letter.</summary>
    public static class HarakatMapper
    {
        private const int Pua = 0xE400;
        private const char Shadda = '\u0651';

        /// <summary>True when the active font has the pre-placed harakat glyphs and the feature is enabled.</summary>
        public static bool Active { get; private set; }

        private static bool IsMark(char c) => (c >= '\u064B' && c <= '\u0655') || c == '\u0670';

        private static int MarkIndex(char c)
        {
            if (c >= '\u064B' && c <= '\u0652') return c - '\u064B';
            switch (c)
            {
                case '\u0670': return 8;
                case '\u0653': return 9;
                case '\u0654': return 10;
                case '\u0655': return 11;
                default: return -1;
            }
        }

        /// <summary>Fathatan, dammatan, fatha, damma stack on top of a shadda.</summary>
        private static int OnShaddaIndex(char c)
        {
            switch (c)
            {
                case '\u064B': return 12;
                case '\u064C': return 13;
                case '\u064E': return 14;
                case '\u064F': return 15;
                default: return -1;
            }
        }

        private static int BaseSlot(char c)
        {
            if (c >= '\uFE80' && c <= '\uFEFC') return c - 0xFE80;
            if (c >= '\u0621' && c <= '\u064A') return 125 + (c - 0x0621);
            return -1;
        }

#if V1_7
        /// <summary>Called after the font changes (main thread).</summary>
        public static void Refresh(bool fontHasHarakatGlyphs, bool enabled)
        {
            Active = enabled && fontHasHarakatGlyphs;
        }

        /// <summary>Glyph that identifies fonts built for this mod.</summary>
        public static int ProbeCodePoint => Pua + BaseSlot('\uFE8E') * 16 + 0;
#else
        /// <summary>Called after the font changes (main thread).</summary>
        public static void Refresh(Font font, bool enabled)
        {
            char probe = (char)(Pua + BaseSlot('\uFE8E') * 16 + 0);
            bool has = false;
            try { has = font != null && font.HasCharacter(probe); }
            catch { has = false; }
            Active = enabled && has;
        }
#endif

        /// <summary>Turns the mapping off (used when the font is being replaced).</summary>
        public static void Disable() => Active = false;

        /// <summary>Replaces each haraka with the copy made for the letter after it (visual order).</summary>
        public static string Apply(string text)
        {
            if (!Active || string.IsNullOrEmpty(text))
                return text;

            int n = text.Length;
            int i = 0;
            while (i < n && !IsMark(text[i]))
                i++;
            if (i == n)
                return text;

            char[] buffer = null;

            while (i < n)
            {
                if (!IsMark(text[i]))
                {
                    i++;
                    continue;
                }

                int j = i;
                bool hasShadda = false;
                while (j < n && IsMark(text[j]))
                {
                    if (text[j] == Shadda)
                        hasShadda = true;
                    j++;
                }

                int slot = j < n ? BaseSlot(text[j]) : -1;
                if (slot >= 0)
                {
                    for (int k = i; k < j; k++)
                    {
                        char c = text[k];
                        int idx = hasShadda ? OnShaddaIndex(c) : -1;
                        if (idx < 0)
                            idx = MarkIndex(c);
                        if (idx < 0)
                            continue;

                        if (buffer == null)
                            buffer = text.ToCharArray();
                        buffer[k] = (char)(Pua + slot * 16 + idx);
                    }
                }

                i = j;
            }

            return buffer == null ? text : new string(buffer);
        }
    }
}
#endif
