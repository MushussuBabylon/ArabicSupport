using System;
using ArabicSupport.Core;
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
    /// Which labels move is decided by how many lines they take (see
    /// LabelLayout.ShouldRightAlign). A paragraph fills the rectangle it was given,
    /// so putting it against the right edge is safe. A label of one line is often
    /// drawn in a rectangle far wider than its text, next to an icon, a box or a
    /// neighbouring label, and the game relies on left-aligned text only using the
    /// first part of it: moved to the far end it lands under the neighbour, outside
    /// its tile, or off screen. Single lines therefore stay where the game put them.
    /// Radio buttons, check boxes and tab buttons are the exception: their geometry
    /// is handled here (LabelLayout, Patch_WidgetLabelFrames), so their labels are
    /// aligned too. The pass is on by default; the check box for it is at the top of the
    /// settings window (Options > Mod settings > Arabic Support), above the tabs.
    ///
    /// Moving the anchor alone is not enough where the game's rectangle was laid
    /// out for text that starts on the left: a checkbox or radio button covers the
    /// right end of its label, and a button that indents its label leaves the
    /// rectangle sticking out of the button. LabelLayout gives the label the room
    /// the widget really has. The rectangle is changed on the copy the label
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

            // The cheap rejections first: this runs for every label in the game.
            TextAnchor flipped = Flip(__state);
            if (flipped == __state)
                return;

            // The labels at the two ends of a slider keep their anchors (LabelLayout).
            if (LabelLayout.KeepsAnchors)
                return;

            if (!ArabicDetector.ContainsArabic(label) || !UnityData.IsInMainThread)
                return;

            try
            {
                if (!DisplayText.IsRightToLeft(label))
                    return;

                // How many lines the label will take is only needed outside the handled widgets.
                int lines = LabelLayout.IsHandledWidget ? 1 : LineCount(label, rect.width);

                if (!LabelLayout.ShouldRightAlign(lines, rect.width, settings.rightAlignArabic))
                    return;

                Text.Anchor = flipped;

                // A right-aligned label has to stay inside the room its widget leaves
                // for it: clear of a checkbox or radio button, inside a button that
                // moved the label in by a margin (see LabelLayout) ...
                rect = LabelLayout.Fit(rect);

                // ... and inside the scroll view or group it is drawn in, which cuts
                // off whatever sticks out of it.
                rect = LabelLayout.KeepInsideClip(rect);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Label alignment failed: {ex}", 102783481);
            }
        }

        // The number of lines the label is drawn in: wrapped at the width Widgets.Label will use
        // (the cached result, so the work is not done twice), or as it stands when the game wants
        // one line (Text.WordWrap off).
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
