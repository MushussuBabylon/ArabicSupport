using Verse;

namespace ArabicSupport.Settings
{
    /// <summary>
    /// The mod's persistent settings (saved by RimWorld's ModSettings system), together
    /// with the one-time migration of values saved by earlier settings versions.
    /// </summary>
    public class ArabicSupportSettings : ModSettings
    {
        // The font the mod starts with: the id of a file in the Fonts folder
        // (Config/fonts.json lists it as "defaultFont").
        public const string DefaultArabicFont = "Cairo-Bold";
        public const int SlotCount = 3;                   // GameFont.Tiny, Small, Medium

        // Widest margin the settings window offers (see wrapMargin).
        public const int MaxWrapMargin = 16;

        // The default font before settings version 12. Saved settings that still hold it
        // follow the current default once.
        private const string PreviousDefaultFont = "ElMessiri-Bold";

        // Settings version, incremented when saved values must be converted once on load:
        //   10  Cairo Bold became the default font; the separate English fonts were removed.
        //   11  the default font changed to El Messiri Bold.
        //   12  the default font changed back to Cairo Bold.
        //   13  the default sizes and positions are built into the mod (BaseSizeOffsets,
        //       BaseVerticalOffsets); the sliders store the change from them, so saved
        //       values are converted once and nothing moves.
        private const int CurrentSettingsVersion = 13;
        private int settingsVersion = CurrentSettingsVersion;

        // The sizes and positions the mod starts with, in pixels relative to the game's own
        // size of each GameFont (Tiny, Small, Medium). The settings window shows the change
        // from these values, so a fresh install, and "Reset font settings", read 0 everywhere.
        private static readonly int[] BaseSizeOffsets = { 0, 0, -1 };
        private static readonly int[] BaseVerticalOffsets = { -4, -1, -4 };

        public bool customFontEnabled = true;
        public string arabicFont = DefaultArabicFont;

        // Size change per GameFont, relative to the default (BaseSizeOffsets). 0 = the default.
        public int[] sizeOffsets = new int[SlotCount];

        // Vertical shift of labels in pixels per GameFont, relative to the default
        // (BaseVerticalOffsets). 0 = the default.
        public int[] verticalOffsets = new int[SlotCount];

        public bool applyToTextFields = true;
        public bool prewarmGlyphs = true;

        // Arabic typing in text boxes (names, search boxes, ...) and Arabic matching in
        // the game's quick-search boxes.
        public bool textInputFix = true;

        // Places harakat above their letter (requires a font built by this mod).
        public bool harakatPlacement = true;

        // ---- Line wrapping ----

        // Wraps Arabic labels by their pixel width. When off, the game wraps them itself,
        // which breaks lines in the wrong order for right-to-left text.
        public bool wrapByPixels = true;

        // Keeps an English phrase or a number inside Arabic text together on one line.
        public bool keepLatinRuns = true;

        // Cuts a word wider than the whole line in reading order instead of leaving it
        // to the game.
        public bool splitWideWords = true;

        // Pixels subtracted from the width the wrapper may use (for fonts whose letters
        // extend past their advance width, or boxes that clip a pixel early).
        public int wrapMargin = 0;

        // ---- Label height ----

        // Gives one-line Arabic labels room for the dots and tails below the baseline.
        public bool growLabelHeight = true;

        // Aligns right-to-left text to the right edge of its box: paragraphs of more than one
        // line and the labels of radio buttons, check boxes and tab buttons. A one-line label
        // elsewhere stays where the game put it. The check box for this option is above the
        // tabs of the settings window.
        public bool rightAlignArabic = true;

        // Mirrors the dash of a list entry and the closing colon of a heading to the side
        // where a right-to-left line has them. The game appends both at run time in
        // left-to-right order (see DisplayText.MirrorRuntimeAffixes).
        public bool mirrorRuntimeAffixes = true;

        /// <summary>The default size change of a GameFont, in pixels from the game's own size.</summary>
        public static int BaseSizeOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseSizeOffsets[slot] : 0;

        /// <summary>The default vertical nudge of a GameFont, in pixels.</summary>
        public static int BaseVerticalOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseVerticalOffsets[slot] : 0;

        // The values that are applied: the default plus the change made in the settings window.
        // Code that draws or measures text uses these two methods, never the arrays.
        public int GetSizeOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseSizeOffsets[slot] + sizeOffsets[slot] : 0;
        public int GetVerticalOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseVerticalOffsets[slot] + verticalOffsets[slot] : 0;

        // Settings saved before version 13 store absolute pixels. Subtracting the built-in
        // defaults keeps the applied values unchanged while the sliders show the change.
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

        // Resets the "Lines and punctuation" tab: line wrapping, label height, dashes and colons.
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

        /// <summary>Resets the font settings and switches to the game's own font.</summary>
        public void ResetToGameFont()
        {
            ResetFontSettings();
            customFontEnabled = false;
        }

        public override void ExposeData()
        {
            base.ExposeData();

            // Settings saved before version 10 have no version value and read as 0.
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
                    // Versions before 10: switch to the default font, because most of the
                    // fonts offered then are no longer shipped with the mod.
                    arabicFont = DefaultArabicFont;
                    customFontEnabled = true;
                }
                else if (settingsVersion == 11 && arabicFont == PreviousDefaultFont)
                {
                    // Version 11 to 12: the default changed from El Messiri Bold back to
                    // Cairo Bold. Settings that still use the old default follow it once;
                    // any other font the player chose is kept.
                    arabicFont = DefaultArabicFont;
                }

                // Versions before 13 stored absolute pixels (see ConvertToBaseOffsets).
                if (settingsVersion < 13)
                    ConvertToBaseOffsets();

                settingsVersion = CurrentSettingsVersion;
            }

            if (string.IsNullOrEmpty(arabicFont)) arabicFont = DefaultArabicFont;

            // Clamp values so that a hand-edited settings file cannot break the wrapper.
            if (wrapMargin < 0) wrapMargin = 0;
            if (wrapMargin > MaxWrapMargin) wrapMargin = MaxWrapMargin;
        }
    }
}
