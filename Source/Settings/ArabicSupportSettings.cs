#if !TEXT_ONLY
namespace ArabicSupport.Settings
{
    using Verse;

    /// <summary>The saved mod settings, including upgrading old saved values.</summary>
    public class ArabicSupportSettings : ModSettings
    {
        /// <summary>Id of the font the mod starts with.</summary>
        public const string DefaultArabicFont = "Cairo-Bold";
        public const int SlotCount = 3;                   // GameFont.Tiny, Small, Medium

        /// <summary>Widest margin the settings window offers (see wrapMargin).</summary>
        public const int MaxWrapMargin = 16;

        /// <summary>The default font before settings version 12.</summary>
        private const string PreviousDefaultFont = "ElMessiri-Bold";

        /// <summary>Settings version; raise it when saved values must be converted once on load.</summary>
        private const int CurrentSettingsVersion = 13;
        private int settingsVersion = CurrentSettingsVersion;

        /// <summary>Default font size offsets for Tiny, Small and Medium text.</summary>
        private static readonly int[] BaseSizeOffsets = { 0, 0, -1 };
        private static readonly int[] BaseVerticalOffsets = { -4, -1, -4 };

        public bool customFontEnabled = true;
        public string arabicFont = DefaultArabicFont;

        /// <summary>Size change per GameFont, relative to the default (BaseSizeOffsets). 0 = the default.</summary>
        public int[] sizeOffsets = new int[SlotCount];

        /// <summary>Vertical label shift per font size, relative to the default.</summary>
        public int[] verticalOffsets = new int[SlotCount];

        public bool applyToTextFields = true;
        public bool prewarmGlyphs = true;

        /// <summary>Turns on Arabic typing and Arabic quick search.</summary>
        public bool textInputFix = true;

        /// <summary>Puts rules of a raw translation into reading order when they load.</summary>
        public bool rulesInReadingOrder = true;

        /// <summary>Places harakat above their letter (requires a font built by this mod).</summary>
        public bool harakatPlacement = true;

        /// <summary>Wraps Arabic labels by their pixel width.</summary>
        public bool wrapByPixels = true;

        /// <summary>Keeps an English phrase or a number inside Arabic text together on one line.</summary>
        public bool keepLatinRuns = true;

        /// <summary>Cuts a word that is wider than the whole line.</summary>
        public bool splitWideWords = true;

        /// <summary>Pixels taken off the width used for line wrapping.</summary>
        public int wrapMargin = 0;

        /// <summary>Gives one-line Arabic labels room for the dots and tails below the baseline.</summary>
        public bool growLabelHeight = true;

        /// <summary>Aligns right-to-left text to the right edge of its box.</summary>
        public bool rightAlignArabic = true;

        /// <summary>Moves list dashes and heading colons to the right-to-left side.</summary>
        public bool mirrorRuntimeAffixes = true;

        /// <summary>The default size change of a GameFont, in pixels from the game's own size.</summary>
        public static int BaseSizeOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseSizeOffsets[slot] : 0;

        /// <summary>Returns the size offset that is applied.</summary>
        public int GetSizeOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseSizeOffsets[slot] + sizeOffsets[slot] : 0;
        public int GetVerticalOffset(int slot) => slot >= 0 && slot < SlotCount ? BaseVerticalOffsets[slot] + verticalOffsets[slot] : 0;

        /// <summary>Converts offsets saved before version 13.</summary>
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

        /// <summary>Resets the "Lines and punctuation" tab: line wrapping, label height, dashes and colons.</summary>
        public void ResetLayoutSettings()
        {
            wrapByPixels = true;
            keepLatinRuns = true;
            splitWideWords = true;
            wrapMargin = 0;
            growLabelHeight = true;
            mirrorRuntimeAffixes = true;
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

            Scribe_Values.Look(ref settingsVersion, "settingsVersion", 0);

            Scribe_Values.Look(ref customFontEnabled, "customFontEnabled", true);
            Scribe_Values.Look(ref arabicFont, "arabicFont", DefaultArabicFont);
            Scribe_Values.Look(ref applyToTextFields, "applyToTextFields", true);
            Scribe_Values.Look(ref prewarmGlyphs, "prewarmGlyphs", true);
            Scribe_Values.Look(ref textInputFix, "textInputFix", true);
            Scribe_Values.Look(ref rulesInReadingOrder, "rulesInReadingOrder", true);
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
                    arabicFont = DefaultArabicFont;
                    customFontEnabled = true;
                }
                else if (settingsVersion == 11 && arabicFont == PreviousDefaultFont)
                {
                    arabicFont = DefaultArabicFont;
                }

                if (settingsVersion < 13)
                    ConvertToBaseOffsets();

                settingsVersion = CurrentSettingsVersion;
            }

            if (string.IsNullOrEmpty(arabicFont)) arabicFont = DefaultArabicFont;

            if (wrapMargin < 0) wrapMargin = 0;
            if (wrapMargin > MaxWrapMargin) wrapMargin = MaxWrapMargin;
        }
    }
}
#endif
