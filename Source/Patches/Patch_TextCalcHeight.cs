using System;
using ArabicSupport.Core;
using ArabicSupport.Utils;
using HarmonyLib;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Makes Text.CalcHeight measure the same wrapped text that Widgets.Label draws.
    /// The prefix replaces the text with its processed form and lets the original
    /// method measure that, so the result keeps Verse's font and size handling.
    ///
    /// This runs for every Text.CalcHeight call in the game, so the cheap,
    /// thread-safe rejections come first and the main-thread check only applies
    /// to text that contains Arabic.
    /// </summary>
    [HarmonyPatch(typeof(Text), nameof(Text.CalcHeight), new[] { typeof(string), typeof(float) })]
    [HarmonyPriority(Priority.Last)]
    public static class Patch_TextCalcHeight
    {
        public static void Prefix(ref string text, float width)
        {
            if (string.IsNullOrEmpty(text) || width <= 0f || !ArabicDetector.ContainsArabic(text))
                return;

            if (!UnityData.IsInMainThread) return;

            try
            {
                // With Text.WordWrap off the game expects a single line (buttons, architect
                // tabs, ...), so wrapping anyway would add a line that overlaps its
                // surroundings. A width of 0 means "do not wrap".
                text = FullPipeline.ProcessKnownArabic(text, Text.WordWrap ? width : 0f, Text.Font);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Text.CalcHeight failed: {ex}", 102783453);
            }
        }
    }
}
