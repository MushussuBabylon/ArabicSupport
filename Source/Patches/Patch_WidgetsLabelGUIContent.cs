#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using ArabicSupport.Core;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using UnityEngine;
    using Verse;

    /// <summary>Same as Patch_WidgetsLabel, for labels given as GUIContent.</summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.Label), new[] { typeof(Rect), typeof(GUIContent) })]
    [HarmonyPriority(Priority.Last)]
    public static class Patch_WidgetsLabelGUIContent
    {
        /// <summary>Processes the label text before it is drawn.</summary>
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
                string processed = FullPipeline.ProcessKnownArabic(originalText, Text.WordWrap ? rect.width : 0f, Text.Font);

                if (processed != null && processed != originalText)
                {
                    __state = originalText;
                    content.text = processed;
                }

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
#endif
