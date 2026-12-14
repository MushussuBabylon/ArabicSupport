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
    /// Processes Arabic label text (shaping, ordering, pixel-width wrapping) before
    /// Widgets.Label draws it, and gives the label enough height for the dots and
    /// tails below the baseline (see LabelRoom).
    ///
    /// The prefix runs for every label in the game, so the cheap thread-safe
    /// rejections come first and the main-thread check applies only to labels that
    /// contain Arabic. No finalizer is needed: only the label string and the
    /// callee's copy of the rectangle change, and the caller's own Rect is a
    /// separate copy.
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

                // With Text.WordWrap off the game expects a single line (buttons, architect
                // tabs, ...), so wrapping anyway would add a line that overlaps its
                // surroundings. A width of 0 means "do not wrap".
                string processed = FullPipeline.ProcessKnownArabic(label, Text.WordWrap ? rect.width : 0f, Text.Font);
                if (processed != null)
                    label = processed;

                LabelRoom.Grow(ref rect, label);

                // A label wrapped into more lines than its box can hold is centred on the box and
                // overflows at both ends; at the top of a window the first line would be clipped.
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

        // Developer mode only. A label wrapped into several lines inside a one-line-high box shows
        // only its first line. This logs the box and text measurements behind that decision so the
        // cause can be diagnosed.
        private static void ReportHiddenLines(string original, string drawn, float boxWidth, float boxHeight)
        {
            try
            {
                if (ReferenceEquals(original, drawn) || drawn.IndexOf('\n') < 0)
                    return;

                float line = Text.LineHeightOf(Text.Font);
                if (line <= 0f || boxHeight >= line * 1.5f)
                    return;

                // One report per text and font (the label is drawn every frame).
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
                // A diagnostic must never interfere with drawing.
            }
        }
    }
}
