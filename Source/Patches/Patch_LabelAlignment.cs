#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using ArabicSupport.Core;
    using ArabicSupport.Settings;
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using UnityEngine;
    using Verse;

    /// <summary>Aligns right-to-left labels to the right edge of their rectangle.</summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.Label), new[] { typeof(Rect), typeof(string) })]
    public static class Patch_LabelAlignment
    {
        public static void Prefix(ref Rect rect, string label, out TextAnchor __state)
        {
            __state = Text.Anchor;

            if (string.IsNullOrEmpty(label))
                return;

            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings == null || !settings.rightAlignArabic)
                return;

            TextAnchor flipped = Flip(__state);
            if (flipped == __state)
                return;

            if (LabelLayout.KeepsAnchors)
                return;

            if (!ArabicDetector.ContainsArabic(label) || !UnityData.IsInMainThread)
                return;

            try
            {
                if (!DisplayText.IsRightToLeft(label))
                    return;

                int lines = LabelLayout.IsHandledWidget ? 1 : LineCount(label, rect.width);

                if (!LabelLayout.ShouldRightAlign(lines, rect.width, settings.rightAlignArabic))
                    return;

                Text.Anchor = flipped;

                rect = LabelLayout.Fit(rect);

                rect = LabelLayout.KeepInsideClip(rect);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Label alignment failed: {ex}", 102783481);
            }
        }

        /// <summary>Returns how many lines the label is drawn in.</summary>
        private static int LineCount(string label, float width)
        {
            string processed = FullPipeline.ProcessKnownArabic(label, Text.WordWrap ? width : 0f, Text.Font);
            return LabelLayout.CountLines(processed ?? label);
        }

        public static Exception Finalizer(Exception __exception, TextAnchor __state)
        {
            Text.Anchor = __state;
            return __exception;
        }

        internal static TextAnchor Flip(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAnchor.UpperRight;
                case TextAnchor.MiddleLeft: return TextAnchor.MiddleRight;
                case TextAnchor.LowerLeft: return TextAnchor.LowerRight;
                default: return anchor;
            }
        }
    }
}
#endif
