#if !TEXT_ONLY
namespace ArabicSupport.Core
{
    using ArabicSupport.Settings;
    using UnityEngine;

    /// <summary>The wrapping options from the settings window, read when the wrapper needs them.</summary>
    internal static class WrapRules
    {
        private static ArabicSupportSettings Current => ArabicSupportMod.Settings;

        /// <summary>English words and numbers inside Arabic text stay on one line together.</summary>
        public static bool KeepLatinRuns
        {
            get { var s = Current; return s == null || s.keepLatinRuns; }
        }

        /// <summary>Cuts words that are wider than the whole line.</summary>
        public static bool SplitWideWords
        {
            get { var s = Current; return s == null || s.splitWideWords; }
        }

        /// <summary>The width used for wrapping a label (0 = do not wrap).</summary>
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

        /// <summary>Extra pixels allowed before a text counts as too wide.</summary>
        private const float FitSlack = 1f;

        /// <summary>The widest a text can be and still stay on one line.</summary>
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
#endif
