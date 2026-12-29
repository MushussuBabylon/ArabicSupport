#if !TEXT_ONLY
namespace ArabicSupport.Core
{
    using System.Collections.Generic;
    using ArabicSupport.Caching;
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;
    using UnityEngine;
    using Verse;

    /// <summary>Processes label text: protect, shape, order, wrap and cache.</summary>
    public static class FullPipeline
    {
        public static string Process(string original, float maxWidth, GameFont font)
        {
            if (string.IsNullOrEmpty(original))
                return original;

            if (!ArabicDetector.ContainsArabic(original))
                return original;

            if (!UnityData.IsInMainThread)
                return original;

            return ProcessKnownArabic(original, maxWidth, font);
        }

        /// <summary>Same as Process, for text already known to contain Arabic.</summary>
        internal static string ProcessKnownArabic(string original, float maxWidth, GameFont font)
        {
            maxWidth = WrapRules.EffectiveWidth(maxWidth);

            string cached = ProcessedTextCache.TryGet(original, maxWidth, font);

            if (cached != null)
                return cached;

            string result = Fonts.HarakatMapper.Apply(ProcessUncached(original, maxWidth, font));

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
                    string entry = DisplayText.MirrorListMarker(paragraph, protectedResult.Text, placeholders);

                    string restored = PlaceholderProtector.Restore(entry, placeholders);

                    var exitState = PlaceholderProtector.AdvanceTagState(carryState, entry, placeholders);

                    allLines.Add(PlaceholderProtector.WrapLineWithTagState(restored, carryState, exitState));

                    carryState = exitState;
                    continue;
                }

                string normalized = DisplayText.Normalize(paragraph, out bool rightToLeft, placeholders);

                var protectedParagraph = new PlaceholderProtector.ProtectedText
                {
                    Text = normalized,
                    Placeholders = placeholders
                };

                LineWrapper.WrapResult wrapResult = LineWrapper.Wrap(
                    protectedParagraph, maxWidth, font, carryState, rightToLeft);

                allLines.AddRange(wrapResult.Lines);

                carryState = string.Equals(normalized, paragraph, System.StringComparison.Ordinal)
                    ? wrapResult.ExitTagState
                    : PlaceholderProtector.AdvanceTagState(carryState, paragraph, placeholders);
            }

            return string.Join("\n", allLines);
        }
    }
}
#endif
