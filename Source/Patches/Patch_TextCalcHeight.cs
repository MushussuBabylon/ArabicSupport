#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using ArabicSupport.Core;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using Verse;

    /// <summary>Makes Text.CalcHeight measure the same wrapped text that Widgets.Label draws.</summary>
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
                text = FullPipeline.ProcessKnownArabic(text, Text.WordWrap ? width : 0f, Text.Font);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Text.CalcHeight failed: {ex}", 102783453);
            }
        }
    }
}
#endif
