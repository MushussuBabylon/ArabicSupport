#if !TEXT_ONLY
namespace ArabicSupport.Caching
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using Verse;

    /// <summary>Two-level cache of wrapped text.</summary>
    public static class ProcessedTextCache
    {
        /// <summary>Text, width and font of one cached label.</summary>
        private struct CacheKey : IEquatable<CacheKey>
        {
            public string Text;
            public int Width;
            public GameFont Font;

            /// <summary>Compares two keys without boxing.</summary>
            public bool Equals(CacheKey other)
            {
                return Text == other.Text && Width == other.Width && Font == other.Font;
            }

            /// <summary>Compares two keys without boxing.</summary>
            public override bool Equals(object obj)
            {
                return obj is CacheKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = 17;
                    hash = hash * 31 + (Text?.GetHashCode() ?? 0);
                    hash = hash * 31 + Width;
                    hash = hash * 31 + (int)Font;
                    return hash;
                }
            }
        }

        private const int MaxCacheEntries = 6000;

        private static readonly GenerationalCache<CacheKey, string> cache =
            new GenerationalCache<CacheKey, string>(MaxCacheEntries);

        /// <summary>Widths are rounded to this many pixels in cache keys.</summary>
        private const int WidthBucketPx = 4;

        private static int BucketWidth(float width)
        {
            return Mathf.RoundToInt(width / WidthBucketPx) * WidthBucketPx;
        }

        /// <summary>One entry of the fast cache.</summary>
        private struct FastSlot
        {
            public string Original; // the exact string instance that was drawn
            public string Value;    // its wrapped result
            public int Width;       // bucketed width
            public GameFont Font;
        }

        /// <summary>Must be a power of two: the index is masked, not divided.</summary>
        private const int FastSlotCount = 4096;
        private const int FastSlotMask = FastSlotCount - 1;

        private static readonly FastSlot[] fastSlots = new FastSlot[FastSlotCount];

        /// <summary>Picks the fast cache slot without allocating memory.</summary>
        private static int FastIndex(string text, int bucketedWidth, GameFont font)
        {
            int len = text.Length;

            unchecked
            {
                int h = len;
                h = h * 31 + text[0];
                h = h * 31 + text[len >> 2];
                h = h * 31 + text[len >> 1];
                h = h * 31 + text[len - 1];
                h = h * 31 + bucketedWidth;
                h = h * 31 + (int)font;
                return (h ^ (h >> 16)) & FastSlotMask;
            }
        }

        private static void PutFast(int slotIndex, string originalText, int bucketedWidth, GameFont font, string value)
        {
            fastSlots[slotIndex] = new FastSlot
            {
                Original = originalText,
                Value = value,
                Width = bucketedWidth,
                Font = font
            };
        }

        public static string TryGet(string originalText, float width, GameFont font)
        {
            if (string.IsNullOrEmpty(originalText))
                return null;

            int bucketedWidth = BucketWidth(width);
            int slotIndex = FastIndex(originalText, bucketedWidth, font);

            FastSlot slot = fastSlots[slotIndex];
            if ((object)slot.Original == (object)originalText &&
                slot.Width == bucketedWidth &&
                slot.Font == font)
            {
                return slot.Value;
            }

            var key = new CacheKey { Text = originalText, Width = bucketedWidth, Font = font };
            if (cache.TryGetValue(key, out string value))
            {
                PutFast(slotIndex, originalText, bucketedWidth, font, value);
                return value;
            }
            return null;
        }

        public static void Store(string originalText, float width, GameFont font, string processedText)
        {
            int bucketedWidth = BucketWidth(width);
            var key = new CacheKey { Text = originalText, Width = bucketedWidth, Font = font };
            cache.Set(key, processedText);

            if (!string.IsNullOrEmpty(originalText))
                PutFast(FastIndex(originalText, bucketedWidth, font), originalText, bucketedWidth, font, processedText);
        }

        public static void Clear()
        {
            cache.Clear();
            Array.Clear(fastSlots, 0, fastSlots.Length);
        }
    }
}
#endif
