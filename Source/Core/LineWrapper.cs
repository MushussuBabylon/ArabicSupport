#if !TEXT_ONLY
namespace ArabicSupport.Core
{
    using System.Collections.Generic;
    using ArabicSupport.TextInput;
    using UnityEngine;
    using Verse;

    /// <summary>Pixel-based line wrapper that understands right-to-left text.</summary>
    public static class LineWrapper
    {
        /// <summary>The wrapped lines and the rich-text tags still open after the last line.</summary>
        public struct WrapResult
        {
            public List<string> Lines;
            public List<PlaceholderProtector.OpenTag> ExitTagState;
        }

        /// <summary>Wraps a right-to-left paragraph with the current settings.</summary>
        public static WrapResult Wrap(
            PlaceholderProtector.ProtectedText protectedResult,
            float maxWidth,
            List<PlaceholderProtector.OpenTag> enteringTagState)
        {
            return Wrap(protectedResult, maxWidth, enteringTagState,
                WrapRules.KeepLatinRuns, WrapRules.SplitWideWords, true);
        }

        /// <summary>Wraps protectedResult to maxWidth pixels.</summary>
        public static WrapResult Wrap(
            PlaceholderProtector.ProtectedText protectedResult,
            float maxWidth,
            List<PlaceholderProtector.OpenTag> enteringTagState,
            bool keepLatinRuns,
            bool splitWideWords,
            bool rightToLeft)
        {
            enteringTagState = enteringTagState ?? PlaceholderProtector.EmptyState();

            if (string.IsNullOrEmpty(protectedResult.Text))
            {
                return new WrapResult
                {
                    Lines = new List<string> { string.Empty },
                    ExitTagState = enteringTagState
                };
            }

            var placeholders = protectedResult.Placeholders;

            if (maxWidth > 0f && TextMeasurer.MeasureWidth(protectedResult.Text, placeholders) <= WrapRules.FitWidth(maxWidth))
                maxWidth = 0f;

            if (maxWidth <= 0f)
            {
                var exit = PlaceholderProtector.AdvanceTagState(enteringTagState, protectedResult.Text, placeholders);

                string whole = PlaceholderProtector.WrapLineWithTagState(
                    PlaceholderProtector.Restore(protectedResult.Text, placeholders),
                    enteringTagState,
                    exit
                );

                return new WrapResult
                {
                    Lines = new List<string> { whole },
                    ExitTagState = exit
                };
            }

            string[] words = protectedResult.Text.Split(' ');

            if (keepLatinRuns && rightToLeft)
                words = LatinRunGlue.Glue(words);

            var stateBefore = new List<PlaceholderProtector.OpenTag>[words.Length];
            var stateAfter = new List<PlaceholderProtector.OpenTag>[words.Length];

            var running = enteringTagState;

            for (int i = 0; i < words.Length; i++)
            {
                stateBefore[i] = running;
                running = PlaceholderProtector.AdvanceTagState(running, words[i], placeholders);
                stateAfter[i] = running;
            }

            var exitState = running;

            float spaceWidth = MeasureSpaceWidth();

            var wordWidths = new float[words.Length];
            for (int i = 0; i < words.Length; i++)
            {
                wordWidths[i] = TextMeasurer.MeasureWidth(words[i], placeholders);
            }

            var lines = new List<string>();

            if (rightToLeft)
            {
                int i2 = words.Length - 1;

                while (i2 >= 0)
                {
                    if (splitWideWords && wordWidths[i2] > maxWidth)
                        SplitWideWord(words, wordWidths, stateBefore, stateAfter, i2, maxWidth, placeholders, lines);

                    int segEnd = i2;
                    int segStart = i2;

                    float width = wordWidths[i2];
                    i2--;

                    while (i2 >= 0)
                    {
                        float candidate = width + spaceWidth + wordWidths[i2];
                        if (candidate > maxWidth)
                            break;

                        width = candidate;
                        segStart = i2;
                        i2--;
                    }

                    lines.Add(MakeLine(words, stateBefore, stateAfter, segStart, segEnd, placeholders));
                }
            }
            else
            {
                for (int i = 0; i < words.Length;)
                {
                    if (splitWideWords && wordWidths[i] > maxWidth)
                        SplitWideWordLeftToRight(words, wordWidths, stateBefore, stateAfter, i, maxWidth, placeholders, lines);

                    int segStart = i;
                    int segEnd = i;
                    float width = wordWidths[i];
                    i++;

                    while (i < words.Length)
                    {
                        float candidate = width + spaceWidth + wordWidths[i];
                        if (candidate > maxWidth)
                            break;

                        width = candidate;
                        segEnd = i;
                        i++;
                    }

                    lines.Add(MakeLine(words, stateBefore, stateAfter, segStart, segEnd, placeholders));
                }
            }

            if (lines.Count == 0)
            {
                lines.Add(PlaceholderProtector.WrapLineWithTagState(
                    PlaceholderProtector.Restore(protectedResult.Text, placeholders),
                    enteringTagState,
                    exitState
                ));
            }

            return new WrapResult
            {
                Lines = lines,
                ExitTagState = exitState
            };
        }

        /// <summary>Builds one line from words, with its opening and closing tags.</summary>
        private static string MakeLine(
            string[] words,
            List<PlaceholderProtector.OpenTag>[] before,
            List<PlaceholderProtector.OpenTag>[] after,
            int start,
            int end,
            List<string> placeholders)
        {
            string protectedSegment = start == end
                ? words[start]
                : string.Join(" ", words, start, end - start + 1);

            return PlaceholderProtector.WrapLineWithTagState(
                PlaceholderProtector.Restore(protectedSegment, placeholders),
                before[start],
                after[end]);
        }

        /// <summary>Cuts an Arabic word that is wider than a whole line.</summary>
        private static void SplitWideWord(
            string[] words,
            float[] widths,
            List<PlaceholderProtector.OpenTag>[] before,
            List<PlaceholderProtector.OpenTag>[] after,
            int index,
            float maxWidth,
            List<string> placeholders,
            List<string> lines)
        {
            string word = words[index];

            if (word.Length < 2 || word.IndexOf(' ') >= 0 || !LatinRunGlue.HasRtlLetter(word))
                return;

            var startState = before[index];
            int end = word.Length;
            bool cutAny = false;

            while (end > 1)
            {
                float headWidth = cutAny
                    ? TextMeasurer.MeasureWidth(word.Substring(0, end), placeholders)
                    : widths[index];

                if (headWidth <= maxWidth)
                    break;

                int cut = FindCut(word, end, maxWidth, placeholders);
                if (cut <= 0)
                    break;

                var pieceBefore = PlaceholderProtector.AdvanceTagState(startState, word.Substring(0, cut), placeholders);
                var pieceAfter = PlaceholderProtector.AdvanceTagState(startState, word.Substring(0, end), placeholders);

                lines.Add(PlaceholderProtector.WrapLineWithTagState(
                    PlaceholderProtector.Restore(word.Substring(cut, end - cut), placeholders),
                    pieceBefore,
                    pieceAfter));

                end = cut;
                cutAny = true;
            }

            if (!cutAny)
                return;

            string head = word.Substring(0, end);
            words[index] = head;
            widths[index] = TextMeasurer.MeasureWidth(head, placeholders);
            after[index] = PlaceholderProtector.AdvanceTagState(startState, head, placeholders);
        }

        /// <summary>Cuts a word wider than the whole line in a left-to-right paragraph.</summary>
        private static void SplitWideWordLeftToRight(
            string[] words,
            float[] widths,
            List<PlaceholderProtector.OpenTag>[] before,
            List<PlaceholderProtector.OpenTag>[] after,
            int index,
            float maxWidth,
            List<string> placeholders,
            List<string> lines)
        {
            string word = words[index];

            if (word.Length < 2 || word.IndexOf(' ') >= 0 || !LatinRunGlue.HasRtlLetter(word))
                return;

            var startState = before[index];
            int start = 0;
            bool cutAny = false;

            while (start < word.Length - 1)
            {
                if (TextMeasurer.MeasureWidth(word.Substring(start), placeholders) <= maxWidth)
                    break;

                int cut = FindCutLeftToRight(word, start, maxWidth, placeholders);
                if (cut <= start)
                    break;

                var pieceBefore = PlaceholderProtector.AdvanceTagState(startState, word.Substring(0, start), placeholders);
                var pieceAfter = PlaceholderProtector.AdvanceTagState(startState, word.Substring(0, cut), placeholders);

                lines.Add(PlaceholderProtector.WrapLineWithTagState(
                    PlaceholderProtector.Restore(word.Substring(start, cut - start), placeholders),
                    pieceBefore,
                    pieceAfter));

                start = cut;
                cutAny = true;
            }

            if (!cutAny)
                return;

            string tail = word.Substring(start);
            words[index] = tail;
            widths[index] = TextMeasurer.MeasureWidth(tail, placeholders);
            before[index] = PlaceholderProtector.AdvanceTagState(startState, word.Substring(0, start), placeholders);
        }

        /// <summary>Finds where to cut a long left-to-right word, or -1.</summary>
        private static int FindCutLeftToRight(string word, int start, float maxWidth, List<string> placeholders)
        {
            int low = start + 1;
            int high = word.Length - 1;
            int best = start;

            while (low <= high)
            {
                int mid = (low + high) / 2;

                if (TextMeasurer.MeasureWidth(word.Substring(start, mid - start), placeholders) <= maxWidth)
                {
                    best = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            int cut = best > start ? best : start + 1;

            while (cut > start && !CanCutLeftToRight(word, cut))
                cut--;

            return cut > start ? cut : -1;
        }

        /// <summary>True when a left-to-right word can safely be cut here.</summary>
        private static bool CanCutLeftToRight(string word, int at)
        {
            if (ArabicShaper.IsMark(word[at]))
                return false;

            if (char.IsHighSurrogate(word[at - 1]) && char.IsLowSurrogate(word[at]))
                return false;

            return true;
        }

        /// <summary>Finds where to cut a long word so its end fits the width.</summary>
        private static int FindCut(string word, int end, float maxWidth, List<string> placeholders)
        {
            int cut = end - 1;

            if (TailFits(word, end - 1, end, maxWidth, placeholders))
            {
                int low = 1;
                int high = end - 1;

                while (low < high)
                {
                    int mid = (low + high) / 2;
                    if (TailFits(word, mid, end, maxWidth, placeholders))
                        high = mid;
                    else
                        low = mid + 1;
                }

                cut = low;
            }

            while (cut < end && !CanCutAt(word, cut))
                cut++;

            return cut < end ? cut : -1;
        }

        /// <summary>True when word[start..end) is no wider than maxWidth.</summary>
        private static bool TailFits(string word, int start, int end, float maxWidth, List<string> placeholders)
        {
            return TextMeasurer.MeasureWidth(word.Substring(start, end - start), placeholders) <= maxWidth;
        }

        /// <summary>True when a word can safely be cut here.</summary>
        private static bool CanCutAt(string word, int at)
        {
            if (ArabicShaper.IsMark(word[at - 1]))
                return false;

            if (char.IsHighSurrogate(word[at - 1]) && char.IsLowSurrogate(word[at]))
                return false;

            return true;
        }

        private static readonly float[] SpaceWidths = new float[8];
        private static readonly bool[] SpaceWidthsCached = new bool[8];

        /// <summary>Clears the cached space widths; call it when the UI font changes.</summary>
        public static void ClearCache()
        {
            System.Array.Clear(SpaceWidthsCached, 0, SpaceWidthsCached.Length);
        }

        /// <summary>Measures the width of a space in the current font.</summary>
        private static float MeasureSpaceWidth()
        {
            int fontIndex = (int)Text.Font;
            bool validIndex = fontIndex >= 0 && fontIndex < SpaceWidths.Length;

            if (validIndex && SpaceWidthsCached[fontIndex])
                return SpaceWidths[fontIndex];

            float indirect = Text.CalcSize("i i").x - 2f * Text.CalcSize("i").x;
            float result;

            if (indirect > 0.01f)
            {
                result = indirect;
            }
            else
            {
                float direct = Text.CalcSize(" ").x;
                result = direct > 0.01f ? direct : 1f;
            }

            if (validIndex)
            {
                SpaceWidths[fontIndex] = result;
                SpaceWidthsCached[fontIndex] = true;
            }

            return result;
        }

        /// <summary>Wraps text measured in the given game font; the previous font is restored afterwards.</summary>
        public static WrapResult Wrap(
            PlaceholderProtector.ProtectedText protectedResult,
            float maxWidth,
            GameFont font,
            List<PlaceholderProtector.OpenTag> enteringTagState,
            bool rightToLeft = true)
        {
            GameFont previous = Text.Font;

            try
            {
                Text.Font = font;
                return Wrap(protectedResult, maxWidth, enteringTagState,
                    WrapRules.KeepLatinRuns, WrapRules.SplitWideWords, rightToLeft);
            }
            finally
            {
                Text.Font = previous;
            }
        }
    }
}
#endif
