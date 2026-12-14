using System;
using ArabicSupport.Core;
using ArabicSupport.Utils;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Widgets.Label(Rect, GUIContent) counterpart of Patch_WidgetsLabel, with the
    /// same order of checks: cheap thread-safe rejections first, main-thread check
    /// only for Arabic text. The finalizer restores the original text afterwards,
    /// because a GUIContent may be shared and must not keep the wrapped version.
    /// </summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.Label), new[] { typeof(Rect), typeof(GUIContent) })]
    [HarmonyPriority(Priority.Last)]
    public static class Patch_WidgetsLabelGUIContent
    {
        // __state holds the original text when it was replaced, otherwise null.
        public static void Prefix(ref Rect rect, GUIContent content, out string __state)
        {
            __state = null;

            if (content == null || rect.width <= 0f)
                return;

            string originalText = content.text;

            if (string.IsNullOrEmpty(originalText) || !ArabicDetector.ContainsArabic(originalText))
                return;

            if (!UnityData.IsInMainThread) return;

            try
            {
                // With Text.WordWrap off the game expects one line (see Patch_WidgetsLabel).
                string processed = FullPipeline.ProcessKnownArabic(originalText, Text.WordWrap ? rect.width : 0f, Text.Font);

                if (processed != null && processed != originalText)
                {
                    __state = originalText;
                    content.text = processed;
                }

                // Room for the dots and tails below the baseline (see LabelRoom).
                LabelRoom.Grow(ref rect, content.text);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Widgets.Label(GUIContent) failed: {ex}", 102783452);
            }
        }

        [HarmonyPriority(Priority.Last)]
        public static Exception Finalizer(Exception __exception, GUIContent content, string __state)
        {
            if (__state != null && content != null)
                content.text = __state;

            return __exception;
        }
    }
}
