using System;
using ArabicSupport.Settings;
using UnityEngine;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Grows an Arabic label's rectangle so the dots and tails below the baseline are
    /// not clipped, and so a label that wrapped one line too far keeps that line.
    ///
    /// The game clips a label's text at the bottom edge of its rectangle, and many
    /// rectangles were sized for the game's own font, so a title can be a few pixels
    /// shorter than one line of an Arabic font. The two dots under a final ي are the
    /// first to be cut off, followed by the tails of ر و ق and similar letters.
    ///
    /// The text does not move: it is anchored to the top, middle or bottom of the
    /// rectangle and the rectangle grows only away from that anchor. The caller's
    /// own rectangle is untouched; the change is made on the copy passed to the label.
    /// </summary>
    internal static class LabelRoom
    {
        // The rectangle is grown to fit the lines of the active font plus this fraction
        // of one line, which absorbs the rounding of the font's line box.
        private const float Margin = 0.12f;

        private static bool broken;

        public static void Grow(ref Rect rect, string drawnText)
        {
            if (broken)
                return;

            // The "Leave room for dots and tails" option of the settings window.
            var settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.growLabelHeight)
                return;

            try
            {
                GrowCore(ref rect, drawnText);
            }
            catch (Exception ex)
            {
                // Disabled after the first failure: labels are drawn many times per
                // frame, and the game works without this adjustment.
                broken = true;
                Log.Warning("[Arabic Support] Label height adjustment turned off: " + ex.Message);
            }
        }

        private static void GrowCore(ref Rect rect, string drawnText)
        {
            if (string.IsNullOrEmpty(drawnText))
                return;

            float line = Text.LineHeightOf(Text.Font);
            if (line <= 0f || rect.height < line * 0.5f)
                return;

            int lines = LabelLayout.CountLines(drawnText);
            float extra = lines * line + Mathf.Ceil(line * Margin) - rect.height;
            if (extra <= 0f)
                return;

            // Several lines: a label that is only one line short (a long caption wrapped in a box
            // made for one line) gets the missing line instead of being clipped. A label that is
            // more than one line short was sized to be clipped on purpose and is left alone.
            if (lines > 1 && extra > line * 1.05f)
                return;

            switch (Text.Anchor)
            {
                case TextAnchor.UpperLeft:
                case TextAnchor.UpperCenter:
                case TextAnchor.UpperRight:
                    rect.height += extra;           // text hangs from the top: grow downwards
                    break;

                case TextAnchor.LowerLeft:
                case TextAnchor.LowerCenter:
                case TextAnchor.LowerRight:
                    rect.y -= extra;                // text sits on the bottom: grow upwards
                    rect.height += extra;
                    break;

                default:
                    rect.y -= extra * 0.5f;         // centred: grow both ways
                    rect.height += extra;
                    break;
            }
        }
    }
}
