using System;
using System.Collections.Generic;
using ArabicSupport.Caching;
using UnityEngine;
using Verse;

namespace ArabicSupport.Core
{
    /// <summary>
    /// Measures the pixel width of text with Text.CalcSize, caching results per
    /// (text, font) pair. Main thread only.
    /// </summary>
    public static class TextMeasurer
    {
        private struct WidthKey : IEquatable<WidthKey>
        {
            public string Text;
            public GameFont Font;

            public bool Equals(WidthKey other)
            {
                return Text == other.Text && Font == other.Font;
            }

            public override bool Equals(object obj)
            {
                return obj is WidthKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = 17;
                    hash = hash * 31 + (Text?.GetHashCode() ?? 0);
                    hash = hash * 31 + (int)Font;
                    return hash;
                }
            }
        }

        // Text.CalcSize is the most expensive operation in the pipeline, and words repeat
        // heavily across RimWorld's UI, so each width is measured once and reused by
        // every wrap pass.
        //
        // The cache is generational rather than cleared when full: a miss means a real
        // Text.CalcSize call, and clearing everything at once would force every visible
        // word to be remeasured in the same frame (see GenerationalCache).
        private const int MaxWidthCacheEntries = 8192;

        private static readonly GenerationalCache<WidthKey, float> widthCache =
            new GenerationalCache<WidthKey, float>(MaxWidthCacheEntries);

        public static float MeasureWidth(string text, List<string> placeholders)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;

            string restored = RestorePlaceholders(text, placeholders);

            if (string.IsNullOrEmpty(restored))
                return 0f;

            return MeasureRestored(restored);
        }

        public static float MeasureWidth(string text, List<string> placeholders, GameFont font)
        {
            GameFont previous = Text.Font;

            try
            {
                Text.Font = font;
                return MeasureWidth(text, placeholders);
            }
            finally
            {
                Text.Font = previous;
            }
        }

        // Main thread only: every call path into this class has passed a
        // UnityData.IsInMainThread check in the Harmony patches. Any new call
        // site needs the same guard.
        private static float MeasureRestored(string text)
        {
            var key = new WidthKey { Text = text, Font = Text.Font };

            if (widthCache.TryGetValue(key, out float cached))
                return cached;

            float width = Text.CalcSize(text).x;
            widthCache.Set(key, width);
            return width;
        }

        /// <summary>
        /// Restores visible placeholders for measurement and removes rich-text tags,
        /// since markup has no visible width.
        /// </summary>
        public static string RestorePlaceholders(string text, List<string> placeholders)
        {
            return PlaceholderProtector.RestoreForMeasurement(text, placeholders);
        }

        public static void ClearCache()
        {
            widthCache.Clear();
        }
    }
}
