namespace ArabicSupport.TextInput
{
    using System.Collections.Generic;
    using System.Text;

    /// <summary>Arabic and Persian contextual shaping: base letters to presentation forms, and back.</summary>
    public static class ArabicShaper
    {
        private const char Tatweel = '\u0640';
        private const char Lam = '\u0644';
        private const char ZeroWidthJoiner = '\u200D';
        private const char ZeroWidthNonJoiner = '\u200C';

        /// <summary>{ base letter, isolated, final, initial, medial }; 0 = the form does not exist.</summary>
        private static readonly ushort[][] Rows =
        {
            new ushort[] { 0x0621, 0xFE80, 0,      0,      0      },
            new ushort[] { 0x0622, 0xFE81, 0xFE82, 0,      0      },
            new ushort[] { 0x0623, 0xFE83, 0xFE84, 0,      0      },
            new ushort[] { 0x0624, 0xFE85, 0xFE86, 0,      0      },
            new ushort[] { 0x0625, 0xFE87, 0xFE88, 0,      0      },
            new ushort[] { 0x0626, 0xFE89, 0xFE8A, 0xFE8B, 0xFE8C },
            new ushort[] { 0x0627, 0xFE8D, 0xFE8E, 0,      0      },
            new ushort[] { 0x0628, 0xFE8F, 0xFE90, 0xFE91, 0xFE92 },
            new ushort[] { 0x0629, 0xFE93, 0xFE94, 0,      0      },
            new ushort[] { 0x062A, 0xFE95, 0xFE96, 0xFE97, 0xFE98 },
            new ushort[] { 0x062B, 0xFE99, 0xFE9A, 0xFE9B, 0xFE9C },
            new ushort[] { 0x062C, 0xFE9D, 0xFE9E, 0xFE9F, 0xFEA0 },
            new ushort[] { 0x062D, 0xFEA1, 0xFEA2, 0xFEA3, 0xFEA4 },
            new ushort[] { 0x062E, 0xFEA5, 0xFEA6, 0xFEA7, 0xFEA8 },
            new ushort[] { 0x062F, 0xFEA9, 0xFEAA, 0,      0      },
            new ushort[] { 0x0630, 0xFEAB, 0xFEAC, 0,      0      },
            new ushort[] { 0x0631, 0xFEAD, 0xFEAE, 0,      0      },
            new ushort[] { 0x0632, 0xFEAF, 0xFEB0, 0,      0      },
            new ushort[] { 0x0633, 0xFEB1, 0xFEB2, 0xFEB3, 0xFEB4 },
            new ushort[] { 0x0634, 0xFEB5, 0xFEB6, 0xFEB7, 0xFEB8 },
            new ushort[] { 0x0635, 0xFEB9, 0xFEBA, 0xFEBB, 0xFEBC },
            new ushort[] { 0x0636, 0xFEBD, 0xFEBE, 0xFEBF, 0xFEC0 },
            new ushort[] { 0x0637, 0xFEC1, 0xFEC2, 0xFEC3, 0xFEC4 },
            new ushort[] { 0x0638, 0xFEC5, 0xFEC6, 0xFEC7, 0xFEC8 },
            new ushort[] { 0x0639, 0xFEC9, 0xFECA, 0xFECB, 0xFECC },
            new ushort[] { 0x063A, 0xFECD, 0xFECE, 0xFECF, 0xFED0 },
            new ushort[] { 0x0641, 0xFED1, 0xFED2, 0xFED3, 0xFED4 },
            new ushort[] { 0x0642, 0xFED5, 0xFED6, 0xFED7, 0xFED8 },
            new ushort[] { 0x0643, 0xFED9, 0xFEDA, 0xFEDB, 0xFEDC },
            new ushort[] { 0x0644, 0xFEDD, 0xFEDE, 0xFEDF, 0xFEE0 },
            new ushort[] { 0x0645, 0xFEE1, 0xFEE2, 0xFEE3, 0xFEE4 },
            new ushort[] { 0x0646, 0xFEE5, 0xFEE6, 0xFEE7, 0xFEE8 },
            new ushort[] { 0x0647, 0xFEE9, 0xFEEA, 0xFEEB, 0xFEEC },
            new ushort[] { 0x0648, 0xFEED, 0xFEEE, 0,      0      },
            new ushort[] { 0x0649, 0xFEEF, 0xFEF0, 0,      0      },
            new ushort[] { 0x064A, 0xFEF1, 0xFEF2, 0xFEF3, 0xFEF4 },

            new ushort[] { 0x067E, 0xFB56, 0xFB57, 0xFB58, 0xFB59 },
            new ushort[] { 0x0686, 0xFB7A, 0xFB7B, 0xFB7C, 0xFB7D },
            new ushort[] { 0x0698, 0xFB8A, 0xFB8B, 0,      0      },
            new ushort[] { 0x06A9, 0xFB8E, 0xFB8F, 0xFB90, 0xFB91 },
            new ushort[] { 0x06AF, 0xFB92, 0xFB93, 0xFB94, 0xFB95 },
            new ushort[] { 0x06CC, 0xFBFC, 0xFBFD, 0xFBFE, 0xFBFF },

            // More Arabic-script letters with presentation forms: alef wasla, veh (\u06A4, used for "v" in Iraq),
            // and the Urdu, Sindhi, Pashto, Uyghur and Kazakh letters the shipped fonts already carry.
            new ushort[] { 0x0671, 0xFB50, 0xFB51, 0,      0      },
            new ushort[] { 0x0679, 0xFB66, 0xFB67, 0xFB68, 0xFB69 },
            new ushort[] { 0x067A, 0xFB5E, 0xFB5F, 0xFB60, 0xFB61 },
            new ushort[] { 0x067B, 0xFB52, 0xFB53, 0xFB54, 0xFB55 },
            new ushort[] { 0x067F, 0xFB62, 0xFB63, 0xFB64, 0xFB65 },
            new ushort[] { 0x0680, 0xFB5A, 0xFB5B, 0xFB5C, 0xFB5D },
            new ushort[] { 0x0683, 0xFB76, 0xFB77, 0xFB78, 0xFB79 },
            new ushort[] { 0x0684, 0xFB72, 0xFB73, 0xFB74, 0xFB75 },
            new ushort[] { 0x0687, 0xFB7E, 0xFB7F, 0xFB80, 0xFB81 },
            new ushort[] { 0x0688, 0xFB88, 0xFB89, 0,      0      },
            new ushort[] { 0x068C, 0xFB84, 0xFB85, 0,      0      },
            new ushort[] { 0x068D, 0xFB82, 0xFB83, 0,      0      },
            new ushort[] { 0x068E, 0xFB86, 0xFB87, 0,      0      },
            new ushort[] { 0x0691, 0xFB8C, 0xFB8D, 0,      0      },
            new ushort[] { 0x06A4, 0xFB6A, 0xFB6B, 0xFB6C, 0xFB6D },
            new ushort[] { 0x06A6, 0xFB6E, 0xFB6F, 0xFB70, 0xFB71 },
            new ushort[] { 0x06AD, 0xFBD3, 0xFBD4, 0xFBD5, 0xFBD6 },
            new ushort[] { 0x06B1, 0xFB9A, 0xFB9B, 0xFB9C, 0xFB9D },
            new ushort[] { 0x06B3, 0xFB96, 0xFB97, 0xFB98, 0xFB99 },
            new ushort[] { 0x06BA, 0xFB9E, 0xFB9F, 0,      0      },
            new ushort[] { 0x06BB, 0xFBA0, 0xFBA1, 0xFBA2, 0xFBA3 },
            new ushort[] { 0x06BE, 0xFBAA, 0xFBAB, 0xFBAC, 0xFBAD },
            new ushort[] { 0x06C0, 0xFBA4, 0xFBA5, 0,      0      },
            new ushort[] { 0x06C1, 0xFBA6, 0xFBA7, 0xFBA8, 0xFBA9 },
            new ushort[] { 0x06C5, 0xFBE0, 0xFBE1, 0,      0      },
            new ushort[] { 0x06C6, 0xFBD9, 0xFBDA, 0,      0      },
            new ushort[] { 0x06C7, 0xFBD7, 0xFBD8, 0,      0      },
            new ushort[] { 0x06C8, 0xFBDB, 0xFBDC, 0,      0      },
            new ushort[] { 0x06C9, 0xFBE2, 0xFBE3, 0,      0      },
            new ushort[] { 0x06CB, 0xFBDE, 0xFBDF, 0,      0      },
            new ushort[] { 0x06D0, 0xFBE4, 0xFBE5, 0xFBE6, 0xFBE7 },
            new ushort[] { 0x06D2, 0xFBAE, 0xFBAF, 0,      0      },
            new ushort[] { 0x06D3, 0xFBB0, 0xFBB1, 0,      0      },
        };

        /// <summary>Lam-alef ligatures: isolated and final form.</summary>
        private static readonly Dictionary<char, ushort[]> LamAlef = new Dictionary<char, ushort[]>
        {
            { '\u0622', new ushort[] { 0xFEF5, 0xFEF6 } },
            { '\u0623', new ushort[] { 0xFEF7, 0xFEF8 } },
            { '\u0625', new ushort[] { 0xFEF9, 0xFEFA } },
            { '\u0627', new ushort[] { 0xFEFB, 0xFEFC } },
        };

        private static readonly Dictionary<char, ushort[]> ByBase = new Dictionary<char, ushort[]>();
        private static readonly Dictionary<char, char> FormToBase = new Dictionary<char, char>();
        private static readonly Dictionary<char, string> LigatureToBase = new Dictionary<char, string>();

        /// <summary>Whole-word ligatures and the words they draw. Search reads them expanded; editing keeps them.</summary>
        private static readonly Dictionary<char, string> WholeWordLigatures = new Dictionary<char, string>();

        static ArabicShaper()
        {
            foreach (ushort[] row in Rows)
            {
                char baseLetter = (char)row[0];
                ByBase[baseLetter] = row;

                for (int i = 1; i < row.Length; i++)
                {
                    if (row[i] != 0)
                        FormToBase[(char)row[i]] = baseLetter;
                }
            }

            foreach (KeyValuePair<char, ushort[]> pair in LamAlef)
            {
                string expanded = Lam.ToString() + pair.Key;
                LigatureToBase[(char)pair.Value[0]] = expanded;
                LigatureToBase[(char)pair.Value[1]] = expanded;
            }

            // Whole-word ligatures. They are not unshaped: a name typed with ﷲ or ﷺ keeps
            // the single character when it is edited. Only search expands them (below).
            WholeWordLigatures['\uFDF2'] = "\u0627\u0644\u0644\u0647";
            WholeWordLigatures['\uFDFA'] = "\u0635\u0644\u0649 \u0627\u0644\u0644\u0647 \u0639\u0644\u064A\u0647 \u0648\u0633\u0644\u0645";
            WholeWordLigatures['\uFDFB'] = "\u062C\u0644 \u062C\u0644\u0627\u0644\u0647";
            WholeWordLigatures['\uFDFC'] = "\u0631\u06CC\u0627\u0644";
            WholeWordLigatures['\uFDFD'] = "\u0628\u0633\u0645 \u0627\u0644\u0644\u0647 \u0627\u0644\u0631\u062D\u0645\u0646 \u0627\u0644\u0631\u062D\u064A\u0645";
            WholeWordLigatures['\uFDFE'] = "\u0633\u0628\u062D\u0627\u0646\u0647 \u0648\u062A\u0639\u0627\u0644\u0649";
            WholeWordLigatures['\uFDFF'] = "\u0639\u0632 \u0648\u062C\u0644";
        }

        /// <summary>True for a base letter that has joined forms, as produced by a keyboard.</summary>
        public static bool IsShapeableBase(char c)
        {
            return ByBase.ContainsKey(c);
        }

        /// <summary>Gets the isolated presentation form of a base letter.</summary>
        public static bool TryGetIsolated(char c, out char isolated)
        {
            if (ByBase.TryGetValue(c, out ushort[] row))
            {
                isolated = (char)row[1];
                return true;
            }

            isolated = c;
            return false;
        }

        /// <summary>True for a ligature that draws a whole word or phrase (ﷲ, ﷺ, ﷽, ...).</summary>
        public static bool IsWholeWordLigature(char c)
        {
            return WholeWordLigatures.ContainsKey(c);
        }

        /// <summary>Writes whole-word ligatures out as their words, for search matching only.</summary>
        public static string ExpandWholeWordLigatures(string s)
        {
            bool any = false;

            for (int i = 0; i < s.Length; i++)
                any |= IsWholeWordLigature(s[i]);

            if (!any)
                return s;

            var sb = new StringBuilder(s.Length + 16);

            for (int i = 0; i < s.Length; i++)
            {
                if (WholeWordLigatures.TryGetValue(s[i], out string expanded))
                    sb.Append(expanded);
                else
                    sb.Append(s[i]);
            }

            return sb.ToString();
        }

        /// <summary>True for a combining mark (tashkeel and similar).</summary>
        public static bool IsMark(char c)
        {
            return (c >= '\u064B' && c <= '\u065F') ||
                   c == '\u0670' ||
                   (c >= '\u0610' && c <= '\u061A') ||
                   (c >= '\u06D6' && c <= '\u06DC') ||
                   (c >= '\u06DF' && c <= '\u06E4') ||
                   c == '\u06E7' || c == '\u06E8' ||
                   (c >= '\u06EA' && c <= '\u06ED');
        }

        private static bool PrevJoinsForward(string s, int i)
        {
            int k = i - 1;
            while (k >= 0 && IsMark(s[k])) k--;
            if (k < 0) return false;

            char p = s[k];
            if (p == Tatweel || p == ZeroWidthJoiner) return true;
            if (p == ZeroWidthNonJoiner) return false;
            return ByBase.TryGetValue(p, out ushort[] row) && row[3] != 0;
        }

        private static bool NextJoinsBackward(string s, int i)
        {
            int k = i + 1;
            while (k < s.Length && IsMark(s[k])) k++;
            if (k >= s.Length) return false;

            char p = s[k];
            if (p == Tatweel || p == ZeroWidthJoiner) return true;
            if (p == ZeroWidthNonJoiner) return false;
            return ByBase.TryGetValue(p, out ushort[] row) && row[2] != 0;
        }

        /// <summary>Joins the letters of logical text.</summary>
        public static string Shape(string logical, out int[] logToShaped)
        {
            int n = logical.Length;
            logToShaped = new int[n];
            var sb = new StringBuilder(n);

            for (int i = 0; i < n; i++)
            {
                char c = logical[i];

                if (!ByBase.TryGetValue(c, out ushort[] row))
                {
                    logToShaped[i] = sb.Length;
                    sb.Append(c);
                    continue;
                }

                bool joinPrev = PrevJoinsForward(logical, i);

                if (c == Lam && i + 1 < n && LamAlef.TryGetValue(logical[i + 1], out ushort[] ligature))
                {
                    sb.Append((char)(joinPrev ? ligature[1] : ligature[0]));
                    logToShaped[i] = sb.Length - 1;
                    logToShaped[i + 1] = sb.Length - 1;
                    i++;
                    continue;
                }

                bool joinNext = row[3] != 0 && NextJoinsBackward(logical, i);

                ushort form;
                if (joinPrev && row[2] != 0)
                    form = joinNext ? row[4] : row[2];
                else
                    form = joinNext ? row[3] : row[1];

                logToShaped[i] = sb.Length;
                sb.Append((char)form);
            }

            return sb.ToString();
        }

        /// <summary>Appends the base letter of a joined form.</summary>
        public static int AppendUnshaped(char c, StringBuilder sb)
        {
            if (FormToBase.TryGetValue(c, out char baseLetter))
            {
                sb.Append(baseLetter);
                return 1;
            }

            if (LigatureToBase.TryGetValue(c, out string expanded))
            {
                sb.Append(expanded);
                return expanded.Length;
            }

            sb.Append(c);
            return 1;
        }

        /// <summary>Converts presentation forms to base letters, character by character, without reordering.</summary>
        public static string UnshapeAll(string s)
        {
            var sb = new StringBuilder(s.Length + 2);
            for (int i = 0; i < s.Length; i++)
                AppendUnshaped(s[i], sb);
            return sb.ToString();
        }
    }
}
