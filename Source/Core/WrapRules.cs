using ArabicSupport.Settings;
using UnityEngine;

namespace ArabicSupport.Core
{
    /// <summary>
    /// The wrapping choices from the settings window, read at the moment the
    /// wrapper needs them. Everything falls back to the defaults while the
    /// settings are not loaded yet (a label can be drawn before the mod object
    /// exists), so a missing settings object never changes how text is wrapped.
    ///
    /// Changing any of these invalidates the processed-text cache; the settings
    /// window does that through TextCaches.ClearAll().
    /// </summary>
    internal static class WrapRules
    {
        private static ArabicSupportSettings Current => ArabicSupportMod.Settings;

        /// <summary>English words and numbers inside Arabic text stay on one line together.</summary>
        public static bool KeepLatinRuns
        {
            get { var s = Current; return s == null || s.keepLatinRuns; }
        }

        /// <summary>A word wider than the whole line is cut, in reading order, instead of being left to the game.</summary>
        public static bool SplitWideWords
        {
            get { var s = Current; return s == null || s.splitWideWords; }
        }

        /// <summary>
        /// The width the wrapper really uses for a label that is <paramref name="width"/> pixels wide.
        /// 0 means "do not wrap" (the same value the patches already pass for one-line labels).
        /// </summary>
        public static float EffectiveWidth(float width)
        {
            if (width <= 0f)
                return 0f;

            var s = Current;
            if (s == null)
                return width;

            if (!s.wrapByPixels)
                return 0f;

            if (s.wrapMargin > 0)
                width = Mathf.Max(1f, width - s.wrapMargin);

            return width;
        }

        // Layout arithmetic in the game (a width worked out from a measured text, then cut
        // back down to the label's own box) can leave a box a hair narrower than the text it was
        // made for. This much is forgiven when asking whether a whole text fits on one line.
        private const float FitSlack = 1f;

        /// <summary>
        /// The width up to which a whole text counts as fitting on ONE line, given the width the
        /// wrapper uses for breaking lines (<see cref="EffectiveWidth"/>).
        ///
        /// The safety margin is meant for the end of a line that has to be broken. It must not
        /// decide whether a line has to be broken at all: the game often sizes a box exactly to its
        /// text (reward and trait boxes, tabs), and with the margin taken off, such a box looked too
        /// narrow, the one-line text was split in two, and the box showed only the first line.
        /// So the margin is given back here, plus <see cref="FitSlack"/>.
        /// </summary>
        public static float FitWidth(float effectiveWidth)
        {
            if (effectiveWidth <= 0f)
                return 0f;

            var s = Current;
            int margin = s != null && s.wrapByPixels ? s.wrapMargin : 0;

            return effectiveWidth + margin + FitSlack;
        }
    }
}
