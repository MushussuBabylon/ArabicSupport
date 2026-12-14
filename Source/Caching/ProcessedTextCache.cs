using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ArabicSupport.Caching
{
    /// <summary>
    /// Two-level cache of wrapped text.
    ///
    /// Level 1 (fast path): a fixed-size table indexed by a cheap hash of the string,
    /// width and font, and trusted only when it holds the exact same string instance.
    /// It serves most calls, where the same widget redraws the same text at the same
    /// width many times per frame. A hit is a few array reads with no allocation and
    /// nothing for the garbage collector to track.
    ///
    /// Level 2 (slow path): a generational cache keyed by text content. It catches text
    /// that is rebuilt as a new string instance every frame (formatted labels) and
    /// refills level 1 on a hit.
    ///
    /// Main thread only. Level 1 is a plain array and is not safe for concurrent use.
    /// Every path into this class passes a UnityData.IsInMainThread check (the Harmony
    /// patches and FullPipeline.Process); any new call site needs the same guard.
    /// </summary>
    public static class ProcessedTextCache
    {
        private struct CacheKey : IEquatable<CacheKey>
        {
            public string Text;
            public int Width;
            public GameFont Font;

            // Implementing IEquatable<CacheKey> keeps Dictionary from boxing this
            // struct on every lookup and insert.
            public bool Equals(CacheKey other)
            {
                return Text == other.Text && Width == other.Width && Font == other.Font;
            }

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


        // Cache keys use the width rounded to a 4 px bucket, so labels whose widths
        // differ by a pixel or two share one entry.
        private const int WidthBucketPx = 4;

        private static int BucketWidth(float width)
        {
            return Mathf.RoundToInt(width / WidthBucketPx) * WidthBucketPx;
        }

        // ---- Level 1: fast table, matched by string instance ----

        private struct FastSlot
        {
            public string Original; // the exact string instance that was drawn
            public string Value;    // its wrapped result
            public int Width;       // bucketed width
            public GameFont Font;
        }

        // Must be a power of two: the index is masked, not divided.
        private const int FastSlotCount = 4096;
        private const int FastSlotMask = FastSlotCount - 1;

        private static readonly FastSlot[] fastSlots = new FastSlot[FastSlotCount];

        // Allocation-free slot choice from the string's length, four sample characters,
        // the bucketed width and the font. Different strings can share a slot; that only
        // costs a level-2 lookup, because a slot is used only when it holds the same
        // string instance, so a collision can never return the wrong text.
        private static int FastIndex(string text, int bucketedWidth, GameFont font)
        {
            int len = text.Length; // callers guarantee len >= 1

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

            // Level 1: a reference comparison, since the same widget redrawing the same
            // string instance is the most common case.
            FastSlot slot = fastSlots[slotIndex];
            if ((object)slot.Original == (object)originalText &&
                slot.Width == bucketedWidth &&
                slot.Font == font)
            {
                return slot.Value;
            }

            // Level 2: by content.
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
