using System.Collections.Generic;
using ArabicSupport.Caching;
using ArabicSupport.TextInput;
using ArabicSupport.Utils;
using UnityEngine;
using Verse;

namespace ArabicSupport.Core
{
    /// <summary>
    /// Entry point of the label pipeline: protects tags and placeholders, shapes and
    /// orders each paragraph, wraps it by pixel width and caches the result.
    ///
    /// Rich-text tags are protected individually and their open/close state is carried
    /// across wrapped lines and paragraph boundaries, so a tag can open on one line
    /// and close on another.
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
        /// Same as Process, for callers that have already confirmed that the text
        /// contains Arabic (the Harmony patches need that check anyway), which skips
        /// a second scan.
        ///
        /// Main thread only: the caller must already have checked
        /// UnityData.IsInMainThread, as the Harmony patches do.
        /// </summary>
        internal static string ProcessKnownArabic(string original, float maxWidth, GameFont font)
        {
            // The settings can turn pixel wrapping off or reserve a margin. The cache key
            // holds the width actually used, so entries are never shared between different
            // setups (the other wrapping options clear the cache when they change; see
            // TextCaches.ClearProcessed).
            maxWidth = WrapRules.EffectiveWidth(maxWidth);

            string cached = ProcessedTextCache.TryGet(original, maxWidth, font);

            if (cached != null)
                return cached;

            string result = Fonts.HarakatMapper.Apply(ProcessUncached(original, maxWidth, font));

            // A label that fits on one line comes back identical to its input. Returning the
            // original instance makes later "did it change?" checks a reference comparison
            // and avoids keeping a second copy of the string in the cache.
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
                    // A list entry without Arabic of its own ("  - Ruiz", a colonist's name after
                    // a dash) inside an Arabic label gets its dash on the right-hand side too.
                    string entry = DisplayText.MirrorListMarker(paragraph, protectedResult.Text, placeholders);

                    string restored = PlaceholderProtector.Restore(entry, placeholders);

                    var exitState = PlaceholderProtector.AdvanceTagState(carryState, entry, placeholders);

                    allLines.Add(PlaceholderProtector.WrapLineWithTagState(restored, carryState, exitState));

                    carryState = exitState;
                    continue;
                }

                // Shape and order the text before measuring it: lines must break by the
                // width of the glyphs that are drawn, and the paragraph direction from the
                // bidi pass decides which end the first line starts at. Text that is
                // already in visual order is returned unchanged.
                string normalized = DisplayText.Normalize(paragraph, out bool rightToLeft, placeholders);

                var protectedParagraph = new PlaceholderProtector.ProtectedText
                {
                    Text = normalized,
                    Placeholders = placeholders
                };

                LineWrapper.WrapResult wrapResult = LineWrapper.Wrap(
                    protectedParagraph, maxWidth, font, carryState, rightToLeft);

                allLines.AddRange(wrapResult.Lines);

                // Tag balance belongs to the logical paragraph, not to the reordered
                // characters, so the state carried to the next paragraph is computed
                // from the original text.
                carryState = string.Equals(normalized, paragraph, System.StringComparison.Ordinal)
                    ? wrapResult.ExitTagState
                    : PlaceholderProtector.AdvanceTagState(carryState, paragraph, placeholders);
            }

            return string.Join("\n", allLines);
        }
    }
}
