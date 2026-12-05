using System;
using ArabicSupport.Settings;
using ArabicSupport.TextInput;
using ArabicSupport.Utils;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Puts right-to-left text against the right edge of its own rectangle.
    ///
    /// This is a layout pass, not a text setting: the characters are already
    /// correct by the time a label is drawn, but a label the game anchors to
    /// the left still starts at the left edge, which reads wrong for Arabic.
    /// The anchor is flipped only for the duration of the draw and restored in
    /// a finalizer, so nothing outside the label changes and a label that
    /// throws cannot leave the game with a flipped anchor.
    ///
    /// Off by default: RimWorld's windows are laid out for left-to-right text,
    /// and right-aligning every label changes where text sits in them. Turn it
    /// on in Options > Mod settings > Arabic Support > Layout.
    ///
    /// Moving the anchor alone is not enough where the game's rectangle was laid
    /// out for text that starts on the left: a checkbox or radio button covers the
    /// right end of its label, and a button that indents its label leaves the
    /// rectangle sticking out of the button. LabelLayout gives the label the room
    /// the widget really has; the widgets announce themselves in
    /// Patch_WidgetLabelFrames. The rectangle is changed on the copy the label
    /// receives; the caller keeps its own.
    /// </summary>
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

            if (!ArabicDetector.ContainsArabic(label) || !UnityData.IsInMainThread)
                return;

            try
            {
                if (DisplayText.IsRightToLeft(label))
                {
                    TextAnchor flipped = Flip(__state);

                    if (flipped != __state)
                    {
                        Text.Anchor = flipped;

                        // A right-aligned label has to stay inside the room its widget leaves
                        // for it: clear of a checkbox or radio button, inside a button that
                        // moved the label in by a margin (see LabelLayout).
                        rect = LabelLayout.Fit(rect);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Label alignment failed: {ex}", 102783481);
            }
        }

        public static Exception Finalizer(Exception __exception, TextAnchor __state)
        {
            Text.Anchor = __state;
            return __exception;
        }

        private static TextAnchor Flip(TextAnchor anchor)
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
