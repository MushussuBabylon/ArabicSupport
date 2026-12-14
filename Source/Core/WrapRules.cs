using ArabicSupport.Settings;
using UnityEngine;

namespace ArabicSupport.Core
{
    /// <summary>
    /// The wrapping options from the settings window, read when the wrapper needs
    /// them. Every option falls back to its default while the settings are not
    /// loaded yet (a label can be drawn before the mod object exists).
    ///
    /// Changing an option invalidates the processed-text cache; the settings window
    /// clears it through TextCaches.
    /// </summary>
    internal static class WrapRules
    {
        private static ArabicSupportSettings Current => ArabicSupportMod.Settings;

        /// <summary>English words and numbers inside Arabic text stay on one line together.</summary>
        public static bool KeepLatinRuns
        {
            get { var s = Current; return s == null || s.keepLatinRuns; }
        }

        /// <summary>A word wider than the whole line is cut in reading order instead of being left to the game.</summary>
        public static bool SplitWideWords
        {
            get { var s = Current; return s == null || s.splitWideWords; }
        }

        /// <summary>
        /// The width the wrapper uses for a label that is <paramref name="width"/> pixels wide.
        /// 0 means "do not wrap" (the value the patches pass for one-line labels).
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

        // Game layout arithmetic (a width computed from measured text, then clamped to the
        // label's box) can leave a box slightly narrower than its text. This much is
        // tolerated when deciding whether a whole text fits on one line.
        private const float FitSlack = 1f;

        /// <summary>
        /// The width up to which a whole text counts as fitting on one line, given the width
        /// the wrapper uses for breaking lines (<see cref="EffectiveWidth"/>).
        ///
        /// The safety margin applies to the end of a line that has to be broken; it must not
        /// decide whether a break is needed at all. The game often sizes a box exactly to its
        /// text (reward boxes, trait boxes, tabs), and with the margin subtracted such a box
        /// would look too narrow and the text would be split. The margin is therefore added
        /// back here, together with <see cref="FitSlack"/>.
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
