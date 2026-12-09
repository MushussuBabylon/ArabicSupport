using System;
using System.Collections.Generic;
using ArabicSupport.Core;
using ArabicSupport.Utils;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Wraps Arabic label text by pixel width before Widgets.Label draws it,
    /// and gives a one-line label enough height for the dots and tails below
    /// the baseline (see LabelRoom).
    ///
    /// This Prefix runs for EVERY label in the game, so the order of checks
    /// matters: the cheap, thread-safe rejections come first, and the
    /// main-thread check only runs for labels that really contain Arabic.
    /// There is no Finalizer: only the label string and the copy of the
    /// rectangle that Widgets.Label receives are changed, so there is nothing
    /// to restore afterwards (the caller's own Rect is a separate copy).
    /// </summary>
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

                // Text.WordWrap is off: the game wants ONE line here (buttons,
                // architect menu tabs...). Wrapping it anyway made a second
                // line that spilled over the text around it. Width 0 = no wrap.
                string processed = FullPipeline.ProcessKnownArabic(label, Text.WordWrap ? rect.width : 0f, Text.Font);
                if (processed != null)
                    label = processed;

                LabelRoom.Grow(ref rect, label);

                // A label that wrapped into lines its box has no room for is centred on the box and
                // runs over its top and bottom; at the top of a window the first line would be cut off.
                rect = LabelLayout.KeepInsideClipVertically(rect);

                if (Prefs.DevMode)
                    ReportHiddenLines(original, label, rect.width, boxHeight);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Widgets.Label failed: {ex}", 102783451);
            }
        }

        private static readonly HashSet<int> reportedHidden = new HashSet<int>();

        // Developer mode only. A label that was cut into lines although its box is one line high
        // loses every line but the first (the game cuts the rest off). When that happens, say so in
        // the log with the numbers that decided it, so the cause can be found without guessing.
        private static void ReportHiddenLines(string original, string drawn, float boxWidth, float boxHeight)
        {
            try
            {
                if (ReferenceEquals(original, drawn) || drawn.IndexOf('\n') < 0)
                    return;

                float line = Text.LineHeightOf(Text.Font);
                if (line <= 0f || boxHeight >= line * 1.5f)
                    return;

                // One report per text and font (the label is drawn again every frame).
                if (!reportedHidden.Add(original.GetHashCode() * 31 + (int)Text.Font))
                    return;

                var settings = ArabicSupport.Settings.ArabicSupportMod.Settings;
                int margin = settings != null ? settings.wrapMargin : 0;
                float whole = Text.CalcSize(original).x;

                Log.Warning(
                    "[Arabic Support] This label was wrapped into several lines, but its box is only one line high, " +
                    "so everything after the first line is cut off. " +
                    $"Box: {boxWidth:0.##}px wide, {boxHeight:0.##}px high (one {Text.Font} line is {line:0.##}px). " +
                    $"The whole text is {whole:0.##}px wide. Safety margin setting: {margin}px. Text: {original}");
            }
            catch (Exception)
            {
                // A diagnostic must never get in the way of drawing.
            }
        }
    }
}
