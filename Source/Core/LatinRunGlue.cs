#if !TEXT_ONLY
namespace ArabicSupport.Core
{
    using System.Collections.Generic;
    using ArabicSupport.Utils;

    /// <summary>Keeps an English phrase in one piece while an Arabic line is wrapped.</summary>
    internal static class LatinRunGlue
    {
        /// <summary>What kind of word this is.</summary>
        private enum Kind : byte { Rtl, Latin, Number, Neutral }

        /// <summary>The word has at least one letter of a right-to-left script.</summary>
        public static bool HasRtlLetter(string word)
        {
            if (word == null)
                return false;

            for (int i = 0; i < word.Length; i++)
                if (ScriptMix.IsRtlLetter(word[i]))
                    return true;

            return false;
        }

        private static Kind KindOf(string word)
        {
            bool latin = false;
            bool number = false;

            for (int i = 0; i < word.Length; i++)
            {
                char c = word[i];

                if (ScriptMix.IsRtlLetter(c))
                    return Kind.Rtl;

                if (char.IsLetter(c))
                    latin = true;
                else if (char.IsDigit(c))
                    number = true;
            }

            return latin ? Kind.Latin : number ? Kind.Number : Kind.Neutral;
        }

        /// <summary>Joins runs of English words into single entries.</summary>
        public static string[] Glue(string[] words)
        {
            int n = words.Length;
            if (n < 2)
                return words;

            var kinds = new Kind[n];
            bool anyLatin = false;

            for (int i = 0; i < n; i++)
            {
                kinds[i] = KindOf(words[i]);
                if (kinds[i] == Kind.Latin)
                    anyLatin = true;
            }

            if (!anyLatin)
                return words;

            var member = new bool[n];
            for (int i = 0; i < n; i++)
                member[i] = kinds[i] == Kind.Latin;

            for (int i = 0; i < n;)
            {
                if (kinds[i] != Kind.Number && kinds[i] != Kind.Neutral)
                {
                    i++;
                    continue;
                }

                int start = i;
                while (i < n && (kinds[i] == Kind.Number || kinds[i] == Kind.Neutral))
                    i++;
                int end = i;

                bool latinBefore = start > 0 && kinds[start - 1] == Kind.Latin;
                bool latinAfter = end < n && kinds[end] == Kind.Latin;

                int from = start;
                int to = end - 1;

                if (latinBefore && latinAfter)
                {
                }
                else if (latinBefore)
                {
                    to = LastNumber(kinds, start, end);
                    if (to < 0) continue;
                }
                else if (latinAfter)
                {
                    from = FirstNumber(kinds, start, end);
                    if (from < 0) continue;
                }
                else
                {
                    continue;
                }

                for (int k = from; k <= to; k++)
                    member[k] = true;
            }

            bool hasRun = false;
            for (int i = 0; i + 1 < n; i++)
            {
                if (member[i] && member[i + 1])
                {
                    hasRun = true;
                    break;
                }
            }

            if (!hasRun)
                return words;

            var glued = new List<string>(n);

            for (int i = 0; i < n;)
            {
                if (!member[i])
                {
                    glued.Add(words[i]);
                    i++;
                    continue;
                }

                int j = i + 1;
                while (j < n && member[j])
                    j++;

                glued.Add(j - i == 1 ? words[i] : string.Join(" ", words, i, j - i));
                i = j;
            }

            return glued.ToArray();
        }

        private static int FirstNumber(Kind[] kinds, int start, int end)
        {
            for (int k = start; k < end; k++)
                if (kinds[k] == Kind.Number)
                    return k;
            return -1;
        }

        private static int LastNumber(Kind[] kinds, int start, int end)
        {
            for (int k = end - 1; k >= start; k--)
                if (kinds[k] == Kind.Number)
                    return k;
            return -1;
        }
    }
}
#endif
