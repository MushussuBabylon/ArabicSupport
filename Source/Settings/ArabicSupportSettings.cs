using Verse;

namespace ArabicSupport.Settings
{
    public class ArabicSupportSettings : ModSettings
    {
        // The font the mod starts with: the id of a file in the Fonts folder (Config/fonts.json lists it as "defaultFont").
        public const string DefaultArabicFont = "Cairo-Bold";
        public const int SlotCount = 3;                   // GameFont.Tiny, Small, Medium

        // Widest margin the settings window offers (see wrapMargin).
        public const int MaxWrapMargin = 16;

        // The default before settings version 12. Saved settings that still hold it follow the new default once.
        private const string PreviousDefaultFont = "ElMessiri-Bold";

        // Bumped when a new version needs to change saved values once.
        // 10 = V10: the default font was Cairo Bold, separate English fonts removed.
        // 11 = V11: the default font became El Messiri Bold.
        // 12 = V12: the default font became Cairo Bold again.
        // 13 = V13: the default sizes and positions moved into the mod (BaseSizeOffsets, BaseVerticalOffsets).
        //          The sliders hold the change from them, so saved values are converted once and nothing moves.
        private const int CurrentSettingsVersion = 13;
        private int settingsVersion = CurrentSettingsVersion;

        // The sizes and positions the mod starts with, in pixels relative to the game's own size of each
        // GameFont (Tiny, Small, Medium). The settings window shows the CHANGE from these, so a fresh
        // install, and "Reset font settings", read 0 everywhere.
        private static readonly int[] BaseSizeOffsets = { 0, 0, -1 };
        private static readonly int[] BaseVerticalOffsets = { -4, -1, -4 };

        public bool customFontEnabled = true;
        public string arabicFont = DefaultArabicFont;

        // Change of the size from the default (BaseSizeOffsets), per GameFont. 0 = the default.
        public int[] sizeOffsets = new int[SlotCount];

        // Change of the vertical nudge (pixels) of labels from the default (BaseVerticalOffsets), per GameFont. 0 = the default.
        public int[] verticalOffsets = new int[SlotCount];

        public bool applyToTextFields = true;
        public bool prewarmGlyphs = true;

        // Arabic typing in text boxes (names, search boxes...) and Arabic
        // matching in the game's quick-search boxes.
        public bool textInputFix = true;

        // Put harakat on top of their letter (needs a font built by this mod).
        public bool harakatPlacement = true;

        // ---- Line wrapping --------------------------------------------------

        // Wrap Arabic labels by their real pixel width. Off = the game wraps them itself
        // (which cuts lines in the wrong order for right-to-left text).
        public bool wrapByPixels = true;

        // An English phrase or a number inside Arabic text stays on one line together.
        public bool keepLatinRuns = true;

        // A word wider than the whole line is cut in reading order instead of
        // being left to the game.
        public bool splitWideWords = true;

        // Pixels taken off the width the wrapper may use (for fonts whose letters
        // reach past their advance width, or boxes that clip a pixel too early).
        public int wrapMargin = 0;

        // ---- Label height ---------------------------------------------------------

        // Give one-line Arabic labels room for the dots and tails below the baseline.
        public bool growLabelHeight = true;

        // Put right-to-left text against the right edge of its box: paragraphs of more than one
        // line, and the labels of radio buttons, check boxes and tab buttons. A label of one line
        // anywhere else is left where the game put it. On by default; the check box for it is at
        // the top of the settings window, above the tabs.
        public bool rightAlignArabic = true;

        // Put the dash of a list entry and the closing colon of a heading where a right-to-left
        // line has them. The game adds both at run time, in left-to-right order (see
        // DisplayText.MirrorRuntimeAffixes). On by default: it fixes lines that are wrong without it.
        public bool mirrorRuntimeAffixes = true;

        /// <summary>The default size change of a GameFont, in pixels from the game's own size.</summary>
        public static int BaseSizeOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseSizeOffsets[slot] : 0;

        /// <summary>The default vertical nudge of a GameFont, in pixels.</summary>
        public static int BaseVerticalOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseVerticalOffsets[slot] : 0;

        // What is really applied: the default plus the change made in the settings window.
        // (Anything that draws or measures text uses these two, never the arrays.)
        public int GetSizeOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseSizeOffsets[slot] + sizeOffsets[slot] : 0;
        public int GetVerticalOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseVerticalOffsets[slot] + verticalOffsets[slot] : 0;

        // Settings saved before V13 hold the pixels themselves. Take the new defaults off them,
        // so the same pixels are applied as before and the sliders show the change from the defaults.
        private void ConvertToBaseOffsets()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                sizeOffsets[i] -= BaseSizeOffsets[i];
                verticalOffsets[i] -= BaseVerticalOffsets[i];
            }
        }

        public void ResetFontSettings()
        {
            customFontEnabled = true;
            arabicFont = DefaultArabicFont;
            sizeOffsets = new int[SlotCount];
            verticalOffsets = new int[SlotCount];
            applyToTextFields = true;
            prewarmGlyphs = true;
        }

        // The "Lines and punctuation" tab: line wrapping, label height, dashes/colons/brackets.
        public void ResetLayoutSettings()
        {
            wrapByPixels = true;
            keepLatinRuns = true;
            splitWideWords = true;
            wrapMargin = 0;
            growLabelHeight = true;
            mirrorRuntimeAffixes = true;

            // rightAlignArabic is not reset here: its check box is above the tabs, not in this one.
        }

        public void ResetToGameFont()
        {
            ResetFontSettings();
            customFontEnabled = false;
        }

        public override void ExposeData()
        {
            base.ExposeData();

            // Settings saved before V10 have no version (reads as 0).
            Scribe_Values.Look(ref settingsVersion, "settingsVersion", 0);

            Scribe_Values.Look(ref customFontEnabled, "customFontEnabled", true);
            Scribe_Values.Look(ref arabicFont, "arabicFont", DefaultArabicFont);
            Scribe_Values.Look(ref applyToTextFields, "applyToTextFields", true);
            Scribe_Values.Look(ref prewarmGlyphs, "prewarmGlyphs", true);
            Scribe_Values.Look(ref textInputFix, "textInputFix", true);
            Scribe_Values.Look(ref harakatPlacement, "harakatPlacement", true);

            Scribe_Values.Look(ref wrapByPixels, "wrapByPixels", true);
            Scribe_Values.Look(ref keepLatinRuns, "keepLatinRuns", true);
            Scribe_Values.Look(ref splitWideWords, "splitWideWords", true);
            Scribe_Values.Look(ref wrapMargin, "wrapMargin", 0);
            Scribe_Values.Look(ref growLabelHeight, "growLabelHeight", true);
            Scribe_Values.Look(ref rightAlignArabic, "rightAlignArabic", true);
            Scribe_Values.Look(ref mirrorRuntimeAffixes, "mirrorRuntimeAffixes", true);

            if (sizeOffsets == null || sizeOffsets.Length != SlotCount) sizeOffsets = new int[SlotCount];
            if (verticalOffsets == null || verticalOffsets.Length != SlotCount) verticalOffsets = new int[SlotCount];

            for (int i = 0; i < SlotCount; i++)
            {
                Scribe_Values.Look(ref sizeOffsets[i], "sizeOffset" + i, 0);
                Scribe_Values.Look(ref verticalOffsets[i], "verticalOffset" + i, 0);
            }

            if (Scribe.mode == LoadSaveMode.LoadingVars && settingsVersion < CurrentSettingsVersion)
            {
                if (settingsVersion < 10)
                {
                    // One-time upgrade from V9 or older: switch to the default
                    // font (most V9 fonts are no longer shipped with the mod).
                    arabicFont = DefaultArabicFont;
                    customFontEnabled = true;
                }
                else if (settingsVersion == 11 && arabicFont == PreviousDefaultFont)
                {
                    // V11 -> V12: the default changed from El Messiri Bold back to Cairo Bold.
                    // Settings that still use the old default follow it once; any
                    // other font the player picked stays as it is.
                    arabicFont = DefaultArabicFont;
                }

                // V12 or older -> V13: the offsets were absolute pixels (see ConvertToBaseOffsets).
                if (settingsVersion < 13)
                    ConvertToBaseOffsets();

                settingsVersion = CurrentSettingsVersion;
            }

            if (string.IsNullOrEmpty(arabicFont)) arabicFont = DefaultArabicFont;

            // A hand-edited settings file must not be able to break the wrapper.
            if (wrapMargin < 0) wrapMargin = 0;
            if (wrapMargin > MaxWrapMargin) wrapMargin = MaxWrapMargin;
        }
    }
}
