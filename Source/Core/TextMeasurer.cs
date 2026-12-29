#if !TEXT_ONLY
namespace ArabicSupport.Core
{
    using System;
    using System.Collections.Generic;
    using ArabicSupport.Caching;
    using UnityEngine;
    using Verse;

    /// <summary>Measures text width in pixels and caches the results.</summary>
    public static class TextMeasurer
    {
        /// <summary>Cache key: text and font.</summary>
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

        /// <summary>Largest number of measured widths kept in the cache.</summary>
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

        /// <summary>Measures text with the game (main thread only).</summary>
        private static float MeasureRestored(string text)
        {
            var key = new WidthKey { Text = text, Font = Text.Font };

            if (widthCache.TryGetValue(key, out float cached))
                return cached;

            float width = Text.CalcSize(text).x;
            widthCache.Set(key, width);
            return width;
        }

        /// <summary>Prepares text for measuring: restores placeholders and drops tags.</summary>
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
#endif
