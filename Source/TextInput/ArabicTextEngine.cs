namespace ArabicSupport.TextInput
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using ArabicSupport.Caching;
    using ArabicSupport.Utils;

    /// <summary>A small bidi algorithm used for typing.</summary>
    internal static class Bidi
    {
        /// <summary>Kind of character for reordering.</summary>
        private enum CharType : byte { R, L, EN, AN, ES, ET, CS, ON }

        /// <summary>Returns the drawing order of the characters.</summary>
        public static int[] VisualOrder(string s, out byte[] levels)
        {
            int n = s.Length;
            levels = new byte[n];
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            if (n == 0) return order;

            var types = new CharType[n];
            for (int i = 0; i < n; i++)
            {
                char c = s[i];
                if (ArabicShaper.IsMark(c))
                    types[i] = i == 0 ? CharType.R : types[i - 1];
                else
                    types[i] = Classify(c);
            }

            for (int i = 1; i < n - 1; i++)
            {
                if (types[i] != CharType.CS && types[i] != CharType.ES) continue;

                if (types[i - 1] == CharType.EN && types[i + 1] == CharType.EN)
                    types[i] = CharType.EN;
                else if (types[i] == CharType.CS && types[i - 1] == CharType.AN && types[i + 1] == CharType.AN)
                    types[i] = CharType.AN;
            }

            for (int i = 0; i < n;)
            {
                if (types[i] != CharType.ET) { i++; continue; }

                int j = i;
                while (j < n && types[j] == CharType.ET) j++;

                bool nextToNumber = (i > 0 && types[i - 1] == CharType.EN) ||
                                    (j < n && types[j] == CharType.EN);
                if (nextToNumber)
                    for (int k = i; k < j; k++) types[k] = CharType.EN;

                i = j;
            }

            for (int i = 0; i < n; i++)
            {
                if (types[i] == CharType.ES || types[i] == CharType.ET || types[i] == CharType.CS)
                    types[i] = CharType.ON;
            }

            CharType lastStrong = CharType.R;
            for (int i = 0; i < n; i++)
            {
                if (types[i] == CharType.R || types[i] == CharType.L)
                    lastStrong = types[i];
                else if (types[i] == CharType.EN && lastStrong == CharType.L)
                    types[i] = CharType.L;
            }

            for (int i = 0; i < n;)
            {
                if (types[i] != CharType.ON) { i++; continue; }

                int j = i;
                while (j < n && types[j] == CharType.ON) j++;

                CharType left = i == 0 ? CharType.R : Direction(types[i - 1]);
                CharType right = j == n ? CharType.R : Direction(types[j]);
                CharType resolved = (left == CharType.L && right == CharType.L) ? CharType.L : CharType.R;

                for (int k = i; k < j; k++) types[k] = resolved;
                i = j;
            }

            for (int i = 0; i < n; i++)
                levels[i] = types[i] == CharType.R ? (byte)1 : (byte)2;

            for (int i = 0; i < n;)
            {
                if (levels[i] != 2) { i++; continue; }

                int j = i;
                while (j < n && levels[j] == 2) j++;

                Array.Reverse(order, i, j - i);
                i = j;
            }

            Array.Reverse(order);
            return order;
        }

        private static CharType Direction(CharType t)
        {
            return t == CharType.L ? CharType.L : CharType.R;
        }

        private static CharType Classify(char c)
        {
            if (c >= '0' && c <= '9') return CharType.EN;
            if (c >= '\u0660' && c <= '\u0669') return CharType.AN;
            if (c >= '\u06F0' && c <= '\u06F9') return CharType.EN;

            switch (c)
            {
                case '+':
                case '-':
                case '\u2212':
                    return CharType.ES;

                case '#':
                case '$':
                case '%':
                case '\u00A2':
                case '\u00A3':
                case '\u00A4':
                case '\u00A5':
                case '\u00B0':
                case '\u20AC':
                case '\u066A':
                    return CharType.ET;

                case ',':
                case '.':
                case '/':
                case ':':
                case '\u060C':
                    return CharType.CS;
            }

            if ((c >= '\u0590' && c <= '\u08FF') ||
                (c >= '\uFB1D' && c <= '\uFDFF') ||
                (c >= '\uFE70' && c <= '\uFEFF') ||
                c == '\u200F')
                return CharType.R;

            if (char.IsLetter(c)) return CharType.L;

            return CharType.ON;
        }

        /// <summary>True for a strong right-to-left letter (Arabic or Hebrew), not a digit, mark or neutral.</summary>
        public static bool IsStrongRtl(char c)
        {
            return !ArabicShaper.IsMark(c) && Classify(c) == CharType.R;
        }

        /// <summary>The mirrored counterpart of a bracket character, or the character itself.</summary>
        public static char Mirror(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '{': return '}';
                case '}': return '{';
                case '<': return '>';
                case '>': return '<';
                case '\u00AB': return '\u00BB';
                case '\u00BB': return '\u00AB';
                default: return c;
            }
        }
    }

    /// <summary>Converts between typed text and visual text.</summary>
    public static class ArabicText
    {
        /// <summary>Logical to visual. logToVisual[i] is the index in the result of logical character i.</summary>
        public static string ToVisual(string logical, out int[] logToVisual)
        {
            string shaped = ArabicShaper.Shape(logical, out int[] logToShaped);
            int n = shaped.Length;

            int[] order = Bidi.VisualOrder(shaped, out byte[] levels);

            var chars = new char[n];
            var shapedToVisual = new int[n];

            for (int k = 0; k < n; k++)
            {
                int src = order[k];
                char ch = shaped[src];
                if (levels[src] == 1) ch = Bidi.Mirror(ch);

                chars[k] = ch;
                shapedToVisual[src] = k;
            }

            logToVisual = new int[logical.Length];
            for (int i = 0; i < logical.Length; i++)
                logToVisual[i] = shapedToVisual[logToShaped[i]];

            return new string(chars);
        }

        /// <summary>Converts visual text to logical text.</summary>
        public static string ToLogical(string visual, out int[] logToVisual)
        {
            int[] order = Bidi.VisualOrder(visual, out byte[] levels);

            var sb = new StringBuilder(visual.Length + 2);
            var map = new List<int>(visual.Length + 2);

            for (int k = 0; k < order.Length; k++)
            {
                int src = order[k];
                char ch = visual[src];
                if (levels[src] == 1) ch = Bidi.Mirror(ch);

                int added = ArabicShaper.AppendUnshaped(ch, sb);
                for (int a = 0; a < added; a++) map.Add(src);
            }

            logToVisual = map.ToArray();
            return sb.ToString();
        }

        /// <summary>Converts visual text to logical text.</summary>
        public static string ToLogical(string visual)
        {
            return ToLogical(visual, out _);
        }

        /// <summary>True when the text stays the same after a round trip.</summary>
        public static bool IsOrderConsistent(string visual)
        {
            if (string.IsNullOrEmpty(visual)) return true;

            string logical = ToLogical(visual, out _);
            string rebuilt = ToVisual(logical, out _);
            return ArabicShaper.UnshapeAll(rebuilt) == ArabicShaper.UnshapeAll(visual);
        }

        /// <summary>Builds the visual text and the caret position.</summary>
        public static bool TryBuildVisual(string logical, out string visual, out int caret)
        {
            visual = ToVisual(logical, out int[] map);
            caret = 0;

            if (ToLogical(visual, out _) != logical) return false;
            if (logical.Length == 0) return true;

            int index = map[logical.Length - 1];
            Bidi.VisualOrder(visual, out byte[] levels);

            if (levels[index] == 1)
            {
                caret = index;
                return true;
            }

            // The text ends with an English word or a number drawn at the left
            // of a line with Arabic. The caret stands at the left edge of that
            // run, as it does after pasting the same run, so the next Arabic
            // letter is added at the end instead of jumping before the run.
            bool hasRtl = false;

            for (int i = 0; i < levels.Length; i++)
                if (levels[i] == 1) { hasRtl = true; break; }

            if (!hasRtl)
            {
                caret = index + 1;
                return true;
            }

            int run = index;
            while (run > 0 && levels[run - 1] == 2) run--;

            caret = run;
            return true;
        }

        /// <summary>True when typing at the caret adds to the end of the text.</summary>
        public static bool IsAtLogicalEnd(string visual, int caret)
        {
            if (caret <= 0) return true;
            if (string.IsNullOrEmpty(visual)) return true;

            Bidi.VisualOrder(visual, out byte[] levels);

            int run = 0;
            while (run < levels.Length && levels[run] == 2) run++;

            return caret == run && run < levels.Length;
        }

        /// <summary>The number of leading characters that a and b share.</summary>
        public static int CommonPrefixLength(string a, string b)
        {
            int max = Math.Min(a.Length, b.Length);
            int i = 0;
            while (i < max && a[i] == b[i]) i++;
            return i;
        }

        /// <summary>Reshapes and reorders the edited line.</summary>
        public static bool TryRenormalize(string oldText, string newText, int anchor, bool inserted,
            out string result, out int caret)
        {
            result = newText;
            caret = anchor;

            if (string.IsNullOrEmpty(newText)) return false;

            if (anchor < 0) anchor = 0;
            if (anchor > newText.Length) anchor = newText.Length;

            int lineStart = anchor > 0 ? newText.LastIndexOf('\n', anchor - 1) + 1 : 0;
            int lineEnd = newText.IndexOf('\n', anchor);
            if (lineEnd < 0) lineEnd = newText.Length;

            string line = newText.Substring(lineStart, lineEnd - lineStart);
            int local = anchor - lineStart;

            if (!ArabicDetector.ContainsArabic(line)) return false;

            if (oldText != null && CountNewlines(oldText, oldText.Length) == CountNewlines(newText, newText.Length))
            {
                string oldLine = LineAt(oldText, CountNewlines(newText, lineStart));
                if (!IsOrderConsistent(oldLine)) return false;
            }

            string logical = ToLogical(line, out int[] logToOld);

            int k = logical.Length;
            if (local < line.Length)
            {
                for (int i = 0; i < logToOld.Length; i++)
                {
                    if (logToOld[i] == local) { k = i; break; }
                }
            }

            string visual = ToVisual(logical, out int[] logToNew);
            if (ToLogical(visual, out _) != logical) return false;

            int newLocal = k < logical.Length ? logToNew[k] : visual.Length;

            if (inserted && newLocal < visual.Length)
            {
                Bidi.VisualOrder(visual, out byte[] levels);
                if (levels[newLocal] == 2) newLocal++;
            }

            result = newText.Substring(0, lineStart) + visual + newText.Substring(lineEnd);
            caret = lineStart + newLocal;
            return true;
        }

        private static int CountNewlines(string s, int length)
        {
            int count = 0;
            for (int i = 0; i < length && i < s.Length; i++)
                if (s[i] == '\n') count++;
            return count;
        }

        private static string LineAt(string text, int lineIndex)
        {
            int start = 0;
            for (int i = 0; i < lineIndex; i++)
            {
                int nl = text.IndexOf('\n', start);
                if (nl < 0) return string.Empty;
                start = nl + 1;
            }

            int end = text.IndexOf('\n', start);
            return end < 0 ? text.Substring(start) : text.Substring(start, end - start);
        }
    }

    /// <summary>Form-insensitive matching for search boxes.</summary>
    public static class ArabicSearch
    {
        private const int MaxCacheEntries = 8192;
        private static readonly GenerationalCache<string, string> Cache =
            new GenerationalCache<string, string>(MaxCacheEntries, StringComparer.Ordinal);
        private static readonly char[] Separators = { ' ', '\t', '\n' };

        // The game may search on a worker thread, so the cache and the last
        // query are only touched under this lock.
        private static readonly object Gate = new object();

        private static string lastQuery;
        private static string[] lastQueryWords;

        /// <summary>True when every word of the query is in the text.</summary>
        public static bool Matches(string queryVisual, string textVisual)
        {
            return Matches(queryVisual, textVisual, true);
        }

        /// <summary>
        /// As above. The normalised-label retry is left out when
        /// <paramref name="allowNormalizeRetry"/> is false, for a search on a
        /// worker thread: laying a label out as drawn touches caches that are
        /// not safe to use off the main thread.
        /// </summary>
        public static bool Matches(string queryVisual, string textVisual, bool allowNormalizeRetry)
        {
            lock (Gate)
            {
                string[] words = QueryWords(queryVisual);
                if (words.Length == 0)
                    return true;

                if (WordsIn(words, Skeleton(textVisual)))
                    return true;

                // A label that mixes pre-shaped words with ordinary ones, such as
                // an item plus a typed name, reads wrongly either way round. Lay
                // it out as it is drawn and try once more.
                if (!allowNormalizeRetry || !FieldText.HasJoinedArabic(textVisual))
                    return false;

                return WordsIn(words, Skeleton(DisplayText.Normalize(textVisual, out _)));
            }
        }

        private static bool WordsIn(string[] words, string text)
        {
            for (int i = 0; i < words.Length; i++)
            {
                if (text.IndexOf(words[i], StringComparison.OrdinalIgnoreCase) < 0)
                    return false;
            }

            return true;
        }

        private static string[] QueryWords(string queryVisual)
        {
            if (!ReferenceEquals(queryVisual, lastQuery) && queryVisual != lastQuery)
            {
                lastQueryWords = Skeleton(queryVisual).Split(Separators, StringSplitOptions.RemoveEmptyEntries);
                lastQuery = queryVisual;
            }
            return lastQueryWords;
        }

        /// <summary>Forgets the cached skeletons and the current query.</summary>
        public static void ClearCache()
        {
            lock (Gate)
            {
                Cache.Clear();
                lastQuery = null;
                lastQueryWords = null;
            }
        }

        /// <summary>Reduces text to plain letters so different spellings match.</summary>
        private static string Skeleton(string visual)
        {
            if (string.IsNullOrEmpty(visual))
                return string.Empty;

            if (Cache.TryGetValue(visual, out string cached))
                return cached;

            // Only drawn text is turned back. A label already in logical order
            // must be used as it is, or "فولاذ" is reversed and finds nothing
            // while a single letter still matches.
            string logical = FieldText.HasJoinedArabic(visual) ? ArabicText.ToLogical(visual, out _) : visual;

            // ﷲ and ﷺ are found by the words they draw, and the words find them.
            logical = ArabicShaper.ExpandWholeWordLigatures(logical);
            var sb = new StringBuilder(logical.Length);

            foreach (char c in logical)
            {
                if (ArabicShaper.IsMark(c) || c == '\u0640' || c == '\u200C' || c == '\u200D' ||
                    c == '\u061C' || c == '\u200E' || c == '\u200F' || c == '\uFEFF' ||
                    (c >= '\u202A' && c <= '\u202E') || (c >= '\u2066' && c <= '\u2069'))
                    continue;

                // Arabic-Indic and Eastern Arabic-Indic digits match the Western digits.
                if (c >= '\u0660' && c <= '\u0669')
                {
                    sb.Append((char)('0' + (c - '\u0660')));
                    continue;
                }

                if (c >= '\u06F0' && c <= '\u06F9')
                {
                    sb.Append((char)('0' + (c - '\u06F0')));
                    continue;
                }

                switch (c)
                {
                    case '\u0622':
                    case '\u0623':
                    case '\u0625':
                    case '\u0671':
                        sb.Append('\u0627');
                        break;
                    case '\u0624':
                        sb.Append('\u0648');
                        break;
                    case '\u0626':
                    case '\u0649':
                    case '\u06CC':
                    case '\u06D0':
                    case '\u06D2':
                    case '\u06D3':
                        sb.Append('\u064A');
                        break;
                    case '\u06A9':
                        sb.Append('\u0643');
                        break;
                    case '\u0629':
                    case '\u06BE':
                    case '\u06C1':
                        sb.Append('\u0647');
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }

            string skeleton = sb.ToString();
            Cache.Set(visual, skeleton);
            return skeleton;
        }
    }
}
