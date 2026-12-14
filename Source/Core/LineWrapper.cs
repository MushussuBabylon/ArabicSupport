using System.Collections.Generic;
using ArabicSupport.TextInput;
using UnityEngine;
using Verse;

namespace ArabicSupport.Core
{
    /// <summary>
    /// Pixel-based line wrapper that understands right-to-left text.
    ///
    /// The incoming Arabic text is already shaped and in visual order, so a right-to-left
    /// paragraph is wrapped by scanning its words backward (the first line is at the right end
    /// of the string). The rich-text tag state is computed before wrapping, in the string's own
    /// word order, and looked up per segment, so every line opens and closes its own tags.
    ///
    /// Two refinements can be switched off in the settings window:
    ///  - an English phrase inside Arabic text is kept as one unit, so a line never breaks in the
    ///    middle of it (see LatinRunGlue);
    ///  - an Arabic word wider than the whole line is cut in reading order (right-hand piece first)
    ///    instead of being left to the game, which cuts from the left and shows the pieces in the
    ///    wrong order.
    /// </summary>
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

        /// <summary>
        /// Wraps <paramref name="protectedResult"/> to <paramref name="maxWidth"/> pixels.
        /// A non-positive width disables wrapping and returns the text as a single line.
        /// </summary>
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

            // Text that fits on one line, measured as a whole like the game does, is not broken.
            // Summing word widths can overshoot the real width by a pixel, which would split short
            // labels that the game sized to fit (trait boxes, tabs). The test uses the box's real
            // width, because the safety margin applies only to the end of a line that must be
            // broken (see WrapRules.FitWidth).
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

            // A Latin run only needs to be kept together when lines are read from the right;
            // left-to-right wrapping already reads it in its own order.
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
                // The first line of a right-to-left paragraph is at the right end of the visual
                // string, so words are taken from the end.
                int i2 = words.Length - 1;

                while (i2 >= 0)
                {
                    // Only the first word of a line can be wider than the line; every other word
                    // was accepted because it fit next to the words before it.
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
                // Left-to-right paragraph: the first line is at the left.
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

        /// <summary>Joins words start..end into a line and wraps it in the tags that are open at its start and end.</summary>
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

        /// <summary>
        /// Cuts an Arabic word that is wider than a whole line.
        ///
        /// The word is in visual order, so the letters the reader meets first are at its right
        /// end. The right-hand pieces are therefore written out as lines first, and the remaining
        /// left part replaces the word in the arrays, so the normal loop continues with it (it
        /// can share a line with the words before it).
        ///
        /// Nothing is cut when the word is an English run, has no Arabic letter, or has no safe
        /// cut point; the game then handles it. The tag state of every piece is derived from the
        /// tags inside the word, so each line opens and closes its own tags.
        /// </summary>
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
            int end = word.Length;      // everything from here to the right has already been written out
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

        /// <summary>
        /// Cuts a word wider than the whole line in a left-to-right paragraph.
        /// Reading starts at the left end, so the left-hand pieces are written out first and the
        /// remaining tail is wrapped together with the words after it.
        /// </summary>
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

        /// <summary>
        /// Returns the end of the longest prefix of word[start..] that fits, or -1 when there is
        /// no safe cut. Width grows with length, so a binary search is used. A cut is moved left
        /// off a haraka, which belongs to the letter before it in logical order.
        /// </summary>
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

        /// <summary>A left-to-right cut before word[at] must not separate a mark from its letter or split a surrogate pair.</summary>
        private static bool CanCutLeftToRight(string word, int at)
        {
            if (ArabicShaper.IsMark(word[at]))
                return false;

            if (char.IsHighSurrogate(word[at - 1]) && char.IsLowSurrogate(word[at]))
                return false;

            return true;
        }

        /// <summary>
        /// Returns where the right-hand piece of word[0..end) starts: the longest tail that fits
        /// in <paramref name="maxWidth"/>. A tail is never shorter than one character, so the
        /// loop in SplitWideWord always progresses. Returns -1 when there is no safe cut.
        /// Width grows with length, so a binary search is used.
        /// </summary>
        private static int FindCut(string word, int end, float maxWidth, List<string> placeholders)
        {
            int cut = end - 1;      // fallback: a single character

            if (TailFits(word, end - 1, end, maxWidth, placeholders))
            {
                int low = 1;
                int high = end - 1;     // the tail word[high..end) is known to fit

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

            // Moving the cut to the right only shortens the tail, so it still fits.
            while (cut < end && !CanCutAt(word, cut))
                cut++;

            return cut < end ? cut : -1;
        }

        /// <summary>True when word[start..end) is no wider than <paramref name="maxWidth"/>.</summary>
        private static bool TailFits(string word, int start, int end, float maxWidth, List<string> placeholders)
        {
            return TextMeasurer.MeasureWidth(word.Substring(start, end - start), placeholders) <= maxWidth;
        }

        /// <summary>
        /// A cut between word[at - 1] and word[at] is not allowed when it would separate a haraka
        /// from its letter (in visual order the mark comes right before its letter) or split a
        /// surrogate pair.
        /// </summary>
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

        // Width of a space in the current font, derived from "i i" so that kerning and rounding match the game.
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
