#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Collections.Generic;
    using ArabicSupport.Core;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using UnityEngine;
    using Verse;

    /// <summary>Shapes, orders and wraps Arabic text before Widgets.Label draws it.</summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.Label), new[] { typeof(Rect), typeof(string) })]
    [HarmonyPriority(Priority.Last)]
    public static class Patch_WidgetsLabel
    {
        public static void Prefix(ref Rect rect, ref string label)
        {
            if (string.IsNullOrEmpty(label) || rect.width <= 0f || !ArabicDetector.ContainsArabic(label))
                return;

            if (!UnityData.IsInMainThread) return;

            try
            {
                string original = label;
                float boxHeight = rect.height;

                string processed = FullPipeline.ProcessKnownArabic(label, Text.WordWrap ? rect.width : 0f, Text.Font);
                if (processed != null)
                    label = processed;

                LabelRoom.Grow(ref rect, label);

                rect = LabelLayout.KeepInsideClipVertically(rect);

                if (Prefs.DevMode)
                    ReportHiddenLines(original, label, rect.width, boxHeight);
            }
            catch (Exception ex)
            {
                DeferredLog.Shared.EnqueueErrorOnce($"[Arabic Support] Widgets.Label failed: {ex}", 102783451);
            }
        }

        private static readonly HashSet<int> reportedHidden = new HashSet<int>();

        /// <summary>Developer mode only.</summary>
        private static void ReportHiddenLines(string original, string drawn, float boxWidth, float boxHeight)
        {
            try
            {
                // Text that already had line breaks was not wrapped by us,
                // and our own log lines are never reported.
                if (ReferenceEquals(original, drawn) || drawn.IndexOf('\n') < 0 ||
                    original.IndexOf('\n') >= 0 ||
                    original.IndexOf("[Arabic Support]", StringComparison.Ordinal) >= 0)
                    return;

                float line = Text.LineHeightOf(Text.Font);
                if (line <= 0f || boxHeight >= line * 1.5f)
                    return;

                if (!reportedHidden.Add(original.GetHashCode() * 31 + (int)Text.Font))
                    return;

                var settings = ArabicSupport.Settings.ArabicSupportMod.Settings;
                int margin = settings != null ? settings.wrapMargin : 0;
                float whole = Text.CalcSize(original).x;

                DeferredLog.Shared.EnqueueWarning(
                    "[Arabic Support] This label was wrapped into several lines, but its box is only one line high, " +
                    "so everything after the first line is cut off. " +
                    $"Box: {boxWidth:0.##}px wide, {boxHeight:0.##}px high (one {Text.Font} line is {line:0.##}px). " +
                    $"The whole text is {whole:0.##}px wide. Safety margin setting: {margin}px. Text: {original}");
            }
            catch (Exception)
            {
            }
        }
    }
}
#endif
