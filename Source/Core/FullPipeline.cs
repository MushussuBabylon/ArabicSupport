using System.Collections.Generic;
using ArabicSupport.Caching;
using ArabicSupport.TextInput;
using ArabicSupport.Utils;
using UnityEngine;
using Verse;

namespace ArabicSupport.Core
{
    /// <summary>
    /// Main entry point for Arabic pixel-based text wrapping.
    ///
    /// Rich-text tags are protected individually and their logical open/close
    /// state is carried across paragraphs, so tags can start on one wrapped
    /// line and close on another, even across paragraph boundaries.
    /// </summary>
    public static class FullPipeline
    {
        public static string Process(string original, float maxWidth, GameFont font)
        {
            if (string.IsNullOrEmpty(original))
                return original;

            if (!ArabicDetector.ContainsArabic(original))
                return original;

            // The caches behind ProcessKnownArabic are main-thread only.
            if (!UnityData.IsInMainThread)
                return original;

            return ProcessKnownArabic(original, maxWidth, font);
        }

        /// <summary>
        /// Same as Process, but for callers that already confirmed the text
        /// contains Arabic (the Harmony patches need that check anyway to
        /// decide whether to touch the label at all) - skips the redundant
        /// second scan.
        ///
        /// MAIN THREAD ONLY: the caller must already have checked
        /// UnityData.IsInMainThread (all three Harmony patches do).
        /// </summary>
        internal static string ProcessKnownArabic(string original, float maxWidth, GameFont font)
        {
            // The settings window can turn pixel wrapping off or leave a margin; the cache
            // key then holds the width that was really used, so no entry is ever shared
            // between two different wrapping setups (the other wrapping options clear the
            // cache when they change: see TextCaches.ClearProcessed).
            maxWidth = WrapRules.EffectiveWidth(maxWidth);

            string cached = ProcessedTextCache.TryGet(original, maxWidth, font);

            if (cached != null)
                return cached;

            string result = Fonts.HarakatMapper.Apply(ProcessUncached(original, maxWidth, font));

            // A label that fits on one line comes back identical to its input.
            // Return the original instance in that case: later "did anything
            // change?" checks become a pointer compare instead of a
            // character-by-character compare, and the cache does not keep a
            // second copy of the same string.
            if (string.Equals(result, original))
                result = original;

            ProcessedTextCache.Store(original, maxWidth, font, result);

            return result;
        }

        private static string ProcessUncached(string original, float maxWidth, GameFont font)
        {
            var protectedResult = PlaceholderProtector.Protect(original);
            var placeholders = protectedResult.Placeholders;

            string[] paragraphs =
                protectedResult.Text.IndexOf('\n') == -1
                    ? new[] { protectedResult.Text }
                    : protectedResult.Text.Split('\n');

            var allLines = new List<string>();
            var carryState = PlaceholderProtector.EmptyState();

            foreach (string paragraph in paragraphs)
            {
                if (string.IsNullOrEmpty(paragraph))
                {
                    allLines.Add(string.Empty);
                    continue;
                }

                if (!ArabicDetector.ContainsArabic(paragraph))
                {
                    // A list entry with no Arabic of its own ("  - Ruiz": the game puts a colonist's
                    // name after the dash) inside an Arabic label gets its dash at the right end too.
                    string entry = DisplayText.MirrorListMarker(paragraph, protectedResult.Text, placeholders);

                    string restored = PlaceholderProtector.Restore(entry, placeholders);

                    var exitState = PlaceholderProtector.AdvanceTagState(carryState, entry, placeholders);

                    allLines.Add(PlaceholderProtector.WrapLineWithTagState(restored, carryState, exitState));

                    carryState = exitState;
                    continue;
                }

                // Shape and order the text before it is measured or wrapped:
                // a line has to be broken by the width of the glyphs that will
                // really be drawn, and the direction that comes out of the
                // bidi pass decides which end of the paragraph the first line
                // starts at. Visual translation text is returned untouched.
                string normalized = DisplayText.Normalize(paragraph, out bool rightToLeft, placeholders);

                var protectedParagraph = new PlaceholderProtector.ProtectedText
                {
                    Text = normalized,
                    Placeholders = placeholders
                };

                LineWrapper.WrapResult wrapResult = LineWrapper.Wrap(
                    protectedParagraph, maxWidth, font, carryState, rightToLeft);

                allLines.AddRange(wrapResult.Lines);

                // Tag balance is a property of the logical paragraph, not of the
                // order its characters ended up in, so the state that carries to
                // the next paragraph comes from the original text.
                carryState = string.Equals(normalized, paragraph, System.StringComparison.Ordinal)
                    ? wrapResult.ExitTagState
                    : PlaceholderProtector.AdvanceTagState(carryState, paragraph, placeholders);
            }

            return string.Join("\n", allLines);
        }
    }
}
