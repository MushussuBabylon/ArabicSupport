#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using ArabicSupport.Settings;
    using UnityEngine;
    using Verse;

    /// <summary>Makes a label's box tall enough for Arabic dots, tails and lines.</summary>
    internal static class LabelRoom
    {
        /// <summary>Extra space added, as a fraction of one line.</summary>
        private const float Margin = 0.12f;

        private static bool broken;

        public static void Grow(ref Rect rect, string drawnText)
        {
            if (broken)
                return;

            var settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.growLabelHeight)
                return;

            try
            {
                GrowCore(ref rect, drawnText);
            }
            catch (Exception ex)
            {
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

            if (lines > 1 && extra > line * 1.05f)
                return;

            switch (Text.Anchor)
            {
                case TextAnchor.UpperLeft:
                case TextAnchor.UpperCenter:
                case TextAnchor.UpperRight:
                    rect.height += extra;
                    break;

                case TextAnchor.LowerLeft:
                case TextAnchor.LowerCenter:
                case TextAnchor.LowerRight:
                    rect.y -= extra;
                    rect.height += extra;
                    break;

                default:
                    rect.y -= extra * 0.5f;
                    rect.height += extra;
                    break;
            }
        }
    }
}
#endif
