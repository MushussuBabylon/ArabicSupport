#if !TEXT_ONLY
namespace ArabicSupport.Settings
{
    using System.Collections.Generic;
    using ArabicSupport.Caching;
    using ArabicSupport.Fonts;
    using ArabicSupport.TextInput;
    using UnityEngine;
    using Verse;

    /// <summary>Entry point of the mod: loads the settings and draws the settings window.</summary>
    public class ArabicSupportMod : Mod
    {
        /// <summary>The running mod instance (used to find the mod's folder).</summary>
        public static ArabicSupportMod Instance { get; private set; }

        /// <summary>The loaded settings.</summary>
        public static ArabicSupportSettings Settings { get; private set; }

        private static readonly string[] SlotLabels = { "Tiny", "Small", "Medium" };
        private static readonly string[] SlotKeys =
        {
            "ArabicSupport_FontSize_Tiny", "ArabicSupport_FontSize_Small", "ArabicSupport_FontSize_Medium"
        };
        private static readonly GameFont[] SlotFonts = { GameFont.Tiny, GameFont.Small, GameFont.Medium };

        /// <summary>Preview text, already shaped and in visual order.</summary>
        private const string ArabicSample =
            "\u0661\u0662\u0663 \uFEAA\uFEDF\uFEAD\uFEED \uFEE2\uFEF3\uFEAD \uFEF2\uFED3 " +
            "\uFEF2\uFE91\uFEAE\uFECC\uFEDF\uFE8D \uFEC2\uFEA8\uFEDF\uFE8D \uFE94\uFEE8\uFEF3\uFE8E\uFECC\uFEE4\uFEDF " +
            "\uFEF2\uFE92\uFEF3\uFEAE\uFEA0\uFE97 \uFEBA\uFEE7 \uFE8D\uFEAC\uFEEB";

        /// <summary>Preview text with harakat, already shaped and in visual order.</summary>
        private const string HarakatSample =
            "\u064B\uFE8D\uFEAA\uFE9F \u0651\u064C\uFEF1\uFEEE\uFED7 \u064F\uFEDE\u064F\uFE9F\u0651\u064E\uFEAE\uFEDF\uFE8D " +
            "!\u064B\uFEFC\uFEF3\uFEB0\uFE9F \u064B\uFE8D\uFEAE\uFEDC\uFEB7 \u060C\u064B\uFE8E\uFED8\uFEA3";

        private const string LatinSample = "The quick brown fox jumps over the lazy dog 0123456789";

        /// <summary>Preview paragraph that shows line wrapping and an English name.</summary>
        private const string ParagraphSample =
            ".\uFEEA\uFE8B\uFE8E\uFED7\uFEAA\uFEBB\uFE83 \uFECA\uFEE3 \uFEE1\uFE8E\uFECC\uFEC4\uFEDF\uFE8D " +
            "\uFEDD\uFEED\uFE8E\uFEE8\uFE97\uFEED \uFEDD\uFEB0\uFEE8\uFEE4\uFEDF\uFE8D \uFEF0\uFEDF\uFE87 " +
            "\uFEA9\uFE8E\uFECB \uFEE2\uFE9B \u060C\uFE80\uFE8D\uFEAE\uFEA4\uFEBC\uFEDF\uFE8D \uFEF2\uFED3 " +
            "\uFEAE\uFEF4\uFE92\uFEDC\uFEDF\uFE8D \uFEE1\uFEEE\uFEA0\uFEEC\uFEDF\uFE8D \uFEE6\uFEE3 \uFE93\uFEAE\uFEE4\uFECC\uFE98\uFEB4\uFEE4\uFEDF\uFE8D " +
            "Randall Elliott \uFEAC\uFED8\uFEE7\uFE83";

        /// <summary>The three tabs of the settings window: Font, Layout and Typing.</summary>
        private enum Tab { Font, Layout, Typing }

        private const int TabCount = 3;

        private Tab tab = Tab.Font;
        private readonly Vector2[] scrolls = new Vector2[TabCount];
        private readonly float[] contentHeights = { 900f, 900f, 900f };
        private string typingTest = "";
        private int seenApplyCount = -1;
        private bool catalogRefreshed;

        /// <summary>Width of the preview box (not saved).</summary>
        private int previewWidth = 260;

        public ArabicSupportMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<ArabicSupportSettings>();
            DisplayText.MirrorAffixesEnabled = Settings.mirrorRuntimeAffixes;
            FontManager.RequestApply();
        }

        public override string SettingsCategory() => UiText.Get("ArabicSupport_SettingsCategory", "Arabic Support");

        public override void WriteSettings()
        {
            base.WriteSettings();
            catalogRefreshed = false;
            DisplayText.MirrorAffixesEnabled = Settings.mirrorRuntimeAffixes;
            TextCaches.ClearProcessed();
            FontManager.RequestApply();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            ArabicSupportSettings s = Settings;
            GameFont previousFont = Text.Font;
            bool scrollOpen = false;
            bool listOpen = false;
            var list = new Listing_Standard();

            Tab shown = tab;
            int index = (int)shown;

            try
            {
                if (!catalogRefreshed)
                {
                    FontManager.RefreshCatalog();
                    catalogRefreshed = true;
                }

                if (seenApplyCount != FontManager.ApplyCount)
                {
                    seenApplyCount = FontManager.ApplyCount;
                    for (int i = 0; i < TabCount; i++)
                    {
                        contentHeights[i] = Mathf.Max(contentHeights[i], inRect.height + 400f);
                        scrolls[i].y = Mathf.Min(scrolls[i].y, Mathf.Max(0f, contentHeights[i] - inRect.height));
                    }
                }

                string before = Snapshot(s);
                string wrapBefore = WrapSnapshot(s);
                bool affixesBefore = s.mirrorRuntimeAffixes;

                Text.Font = GameFont.Small;
                Rect resetRect = new Rect(inRect.x, inRect.y, Mathf.Min(260f, inRect.width), 30f);
                if (Widgets.ButtonText(resetRect, UiText.Get("ArabicSupport_ResetToGameFont", "Use the game font (reset)")))
                    s.ResetToGameFont();

                float alignWidth = Mathf.Min(380f, inRect.width - resetRect.width - 16f);
                if (alignWidth >= 160f)
                {
                    Rect alignRect = new Rect(inRect.xMax - alignWidth, inRect.y, alignWidth, 30f);
                    string alignLabel = UiText.Get("ArabicSupport_RightAlignArabic", "Right-align Arabic text");
                    string alignTip = UiText.Get("ArabicSupport_RightAlignArabic_Tip",
                        "Puts Arabic paragraphs (text of more than one line) against the right edge of their box, and the " +
                        "labels of radio buttons, check boxes and tab buttons against the box they belong to. A label of " +
                        "one line anywhere else stays where the game puts it. The game's windows were drawn for text that " +
                        "starts on the left, so turn this off if a window looks wrong.");

                    Widgets.CheckboxLabeled(alignRect, alignLabel, ref s.rightAlignArabic);
                    TooltipHandler.TipRegion(alignRect, alignTip);
                }

                const float tabBarHeight = 32f;
                float top = inRect.y + 36f + tabBarHeight;
                Rect menu = new Rect(inRect.x, top, inRect.width, Mathf.Max(60f, inRect.yMax - top));
                Widgets.DrawMenuSection(menu);
                DrawTabBar(menu);

                Rect scrollRect = new Rect(menu.x + 6f, menu.y + 6f, menu.width - 12f, menu.height - 12f);
                Rect view = new Rect(0f, 0f, scrollRect.width - 20f, Mathf.Max(contentHeights[index], 100f));
                Widgets.BeginScrollView(scrollRect, ref scrolls[index], view);
                scrollOpen = true;

                list.maxOneColumn = true;
                list.Begin(view);
                listOpen = true;

                DrawTab(list, s, shown);

                if (Snapshot(s) != before)
                    FontManager.RequestApply();

                if (WrapSnapshot(s) != wrapBefore)
                    TextCaches.ClearProcessed();

                if (s.mirrorRuntimeAffixes != affixesBefore)
                {
                    DisplayText.MirrorAffixesEnabled = s.mirrorRuntimeAffixes;
                    TextCaches.ClearAll();
                }
            }
            catch (System.Exception ex)
            {
                Log.ErrorOnce("[Arabic Support] Settings window failed: " + ex, 102783462);
            }
            finally
            {
                Text.Font = previousFont;
                if (listOpen)
                {
                    list.End();
                    contentHeights[index] = Mathf.Max(list.CurHeight + 20f, 100f);
                }
                if (scrollOpen)
                    Widgets.EndScrollView();
            }
        }

        private void DrawTabBar(Rect menu)
        {
            var tabs = new List<TabRecord>
            {
                MakeTab(Tab.Font, UiText.Get("ArabicSupport_Tab_FontSize", "Font and size")),
                MakeTab(Tab.Layout, UiText.Get("ArabicSupport_Tab_Layout", "Lines and punctuation")),
                MakeTab(Tab.Typing, UiText.Get("ArabicSupport_Tab_TypingTools", "Typing, preview and tools"))
            };

            TabDrawer.DrawTabs(menu, tabs);
        }

        private TabRecord MakeTab(Tab id, string label)
        {
            return new TabRecord(label, () => tab = id, tab == id);
        }

        private void DrawTab(Listing_Standard list, ArabicSupportSettings s, Tab shown)
        {
            switch (shown)
            {
                case Tab.Font: DrawFontTab(list, s); break;
                case Tab.Layout: DrawLayoutTab(list, s); break;
                case Tab.Typing: DrawTypingTab(list, s); break;
            }
        }

        private void DrawFontTab(Listing_Standard list, ArabicSupportSettings s)
        {
            Header(list, UiText.Get("ArabicSupport_Header_CustomFont", "Custom font"));

            list.CheckboxLabeled(UiText.Get("ArabicSupport_UseCustomFont", "Use a custom font"), ref s.customFontEnabled,
                UiText.Get("ArabicSupport_UseCustomFont_Tip", "Replace RimWorld's UI font with the font chosen below."));

            if (!s.customFontEnabled)
                return;

            var catalog = FontManager.Catalog;

            if (catalog.Count == 0)
            {
                Note(list, UiText.Get("ArabicSupport_NoFontsFoundIn",
                    "No fonts found in {0}. Please reinstall the mod.",
                    FontManager.FontsDirectory ?? "<mod>/Fonts"));
            }
            else
            {
                if (list.ButtonTextLabeled(UiText.Get("ArabicSupport_Font", "Font"), FontLabel(s.arabicFont)))
                    Find.WindowStack.Add(new FloatMenu(FontMenu(s)));

#if V1_7
                Note(list, UiText.Get("ArabicSupport_FontsFolderHelp_V1_7",
                    "Fonts live in: {0}. To add another font, copy its .fontbundle, .ttf or .otf file into that folder " +
                    "(more fonts are in the FontLibrary folder on the mod's GitHub page).",
                    FontManager.FontsDirectory ?? "<mod>/Fonts"));
#else
                Note(list, UiText.Get("ArabicSupport_FontsFolderHelp_Unity",
                    "Fonts live in: {0}. To add another font, copy its .fontbundle file into that folder " +
                    "(more fonts are in the FontLibrary folder on the mod's GitHub page).",
                    FontManager.FontsDirectory ?? "<mod>/Fonts"));
#endif
            }

#if !V1_7
            list.CheckboxLabeled(UiText.Get("ArabicSupport_ApplyToTextFields", "Also use it in text fields"), ref s.applyToTextFields,
                UiText.Get("ArabicSupport_ApplyToTextFields_Tip", "Use the custom font for typing boxes (search fields, renaming, etc.) too."));
#endif

            list.CheckboxLabeled(UiText.Get("ArabicSupport_HarakatPlacement", "Place harakat on their letter"), ref s.harakatPlacement,
                UiText.Get("ArabicSupport_HarakatPlacement_Tip",
                    "Draws fatha, tanween, shadda... on top of the letter they belong to " +
                    "(for example tanween on a final alef). Works with fonts made for this mod."));

#if !V1_7
            list.CheckboxLabeled(UiText.Get("ArabicSupport_PrewarmGlyphs", "Prepare letters in advance (smoother)"), ref s.prewarmGlyphs,
                UiText.Get("ArabicSupport_PrewarmGlyphs_Tip",
                    "Draws all Arabic and English letters once when the font is applied, so the game " +
                    "doesn't stutter the first time a new letter appears."));
#endif

            list.Gap(12f);
            DrawSizeSection(list, s);
        }

        private void DrawSizeSection(Listing_Standard list, ArabicSupportSettings s)
        {
            Header(list, UiText.Get("ArabicSupport_Header_SizePosition", "Size and position"));

            bool verticalShift = true;
#if V1_7
            verticalShift = FontManager.SupportsVerticalOffset;
#endif

            for (int i = 0; i < ArabicSupportSettings.SlotCount; i++)
            {
                string slotName = UiText.Raw(SlotKeys[i], SlotLabels[i]);
                int defaultSize = FontManager.GameSize(i) + ArabicSupportSettings.BaseSizeOffset(i);
                Note(list, UiText.Get("ArabicSupport_SizeLine", "{0}: {1}px  (default: {2}px, change {3})",
                    slotName, defaultSize + s.sizeOffsets[i], defaultSize, Signed(s.sizeOffsets[i])));
                s.sizeOffsets[i] = Mathf.RoundToInt(list.Slider(s.sizeOffsets[i], -6f, 12f));

                if (verticalShift)
                {
                    Note(list, UiText.Get("ArabicSupport_VerticalShiftLine", "{0} vertical shift: {1}px",
                        slotName, Signed(s.verticalOffsets[i])));
                    s.verticalOffsets[i] = Mathf.RoundToInt(list.Slider(s.verticalOffsets[i], -8f, 8f));
                }
            }

            if (list.ButtonText(UiText.Get("ArabicSupport_ResetFontSettings", "Reset font settings")))
                s.ResetFontSettings();
        }

        private void DrawLayoutTab(Listing_Standard list, ArabicSupportSettings s)
        {
            Header(list, UiText.Get("ArabicSupport_Header_Wrapping", "Line wrapping"));

            list.CheckboxLabeled(UiText.Get("ArabicSupport_WrapByPixels", "Wrap Arabic text by its real width"), ref s.wrapByPixels,
                UiText.Get("ArabicSupport_WrapByPixels_Tip",
                    "Breaks Arabic lines by measuring the real width of the text, so the line you read first comes first. " +
                    "Turn this off to let the game wrap Arabic text by itself."));

            if (s.wrapByPixels)
            {
                list.CheckboxLabeled(UiText.Get("ArabicSupport_KeepLatinRuns", "Keep English words together"), ref s.keepLatinRuns,
                    UiText.Get("ArabicSupport_KeepLatinRuns_Tip",
                        "A name or phrase in English, such as a colonist's name, never splits across two lines. " +
                        "Numbers next to it stay with it."));

                list.CheckboxLabeled(UiText.Get("ArabicSupport_SplitWideWords", "Cut words wider than the line"), ref s.splitWideWords,
                    UiText.Get("ArabicSupport_SplitWideWords_Tip",
                        "When a single word is wider than its whole box, cut it in reading order. " +
                        "Without this option the game cuts it from the wrong side."));

                Note(list, UiText.Get("ArabicSupport_WrapMarginLine", "Safety margin at the end of a line: {0}px", s.wrapMargin));
                s.wrapMargin = Mathf.RoundToInt(list.Slider(s.wrapMargin, 0f, ArabicSupportSettings.MaxWrapMargin));
                Note(list, UiText.Get("ArabicSupport_WrapMargin_Help",
                    "Lines break this many pixels earlier. Raise it if the last letter of a line is cut off."));
            }

            list.Gap(6f);

            list.CheckboxLabeled(UiText.Get("ArabicSupport_GrowLabelHeight", "Leave room for dots and tails"), ref s.growLabelHeight,
                UiText.Get("ArabicSupport_GrowLabelHeight_Tip",
                    "Makes a one-line label a few pixels taller when it needs it, so the dots under a final yeh " +
                    "and the tails of reh, waw and qaf are not cut off."));

            list.CheckboxLabeled(UiText.Get("ArabicSupport_MirrorAffixes", "Mirror dashes, colons and brackets added by the game"), ref s.mirrorRuntimeAffixes,
                UiText.Get("ArabicSupport_MirrorAffixes_Tip",
                    "The game builds some lines while it runs, such as the starting items of a scenario, headings that end in a colon, " +
                    "\"name: value\" lines and \"name (extra)\" lines. This moves the dash to the right end of an Arabic line, puts the value " +
                    "at the left end with the colon beside the name, and moves a bracket group to the left end, where they belong in a " +
                    "right-to-left line. Turn it off if a line looks wrong."));

            if (list.ButtonText(UiText.Get("ArabicSupport_ResetLayoutSettings", "Reset these options")))
                s.ResetLayoutSettings();
        }

        private void DrawTypingTab(Listing_Standard list, ArabicSupportSettings s)
        {
            Header(list, UiText.Get("ArabicSupport_Header_Typing", "Typing"));
            DrawTypingSection(list, s);

            list.Gap(12f);
            Header(list, UiText.Get("ArabicSupport_Header_Translation", "Translation"));
            list.CheckboxLabeled(UiText.Get("ArabicSupport_RulesInReadingOrder", "Rules of a raw translation in reading order"), ref s.rulesInReadingOrder,
                UiText.Get("ArabicSupport_RulesInReadingOrder_Tip",
                    "For a translation that is not shaped or reordered yet: puts the rules and strings written in drawn order " +
                    "(\"[keyDeity] [creed]\", \"{0} {1}\") into reading order when the game loads them, so that generated names, phrases and labels " +
                    "read like the built translation. Does nothing for a built translation. " +
                    "Turn it off for a raw translation whose rules are already written in reading order. " +
                    "Takes effect after a restart."));

            list.Gap(12f);
            Header(list, UiText.Get("ArabicSupport_Header_Preview", "Preview"));
            DrawPreviewSection(list);

            list.Gap(12f);
            Header(list, UiText.Get("ArabicSupport_Header_Tools", "Tools"));
            DrawToolsSection(list);
        }

        private void DrawTypingSection(Listing_Standard list, ArabicSupportSettings s)
        {
            list.CheckboxLabeled(UiText.Get("ArabicSupport_TextInputFix", "Arabic typing in text boxes"), ref s.textInputFix,
                UiText.Get("ArabicSupport_TextInputFix_Tip",
                    "Lets you type Arabic in names, search boxes and other text boxes: letters are joined " +
                    "and ordered like the translation. Search boxes also find Arabic words while you type."));

            Note(list, UiText.Get("ArabicSupport_TypingTest", "Try typing here:"));
            typingTest = Widgets.TextField(list.GetRect(Text.LineHeightOf(GameFont.Small) + 8f), typingTest ?? "");
        }

        private void DrawPreviewSection(Listing_Standard list)
        {
            Note(list, FontManager.Status);

            GameFont previous = Text.Font;
            for (int i = 0; i < SlotFonts.Length; i++)
            {
                Text.Font = SlotFonts[i];
                LabelLine(list, ArabicSample);
                LabelLine(list, HarakatSample);
                LabelLine(list, LatinSample);
            }
            Text.Font = previous;

            list.Gap(6f);
            float maxBox = Mathf.Max(140f, list.ColumnWidth - 8f);
            previewWidth = Mathf.Clamp(previewWidth, 120, Mathf.RoundToInt(maxBox));
            Note(list, UiText.Get("ArabicSupport_PreviewWidthLine", "Preview box width: {0}px", previewWidth));
            previewWidth = Mathf.RoundToInt(list.Slider(previewWidth, 120f, maxBox));

            GameFont keep = Text.Font;
            Text.Font = GameFont.Small;

            const float pad = 6f;
            float textHeight = Text.CalcHeight(ParagraphSample, previewWidth - 2f * pad);
            Rect row = list.GetRect(textHeight + 2f * pad);
            Rect box = new Rect(row.xMax - previewWidth, row.y, previewWidth, row.height);
            Widgets.DrawBox(box);
            Widgets.Label(new Rect(box.x + pad, box.y + pad, box.width - 2f * pad, box.height - 2f * pad), ParagraphSample);

            Text.Font = keep;
        }

        private void DrawToolsSection(Listing_Standard list)
        {
            Note(list, UiText.Get("ArabicSupport_ClearCaches_Help",
                "Forgets every wrapped and measured text; the game rebuilds them as it draws. " +
                "Use it if some text still looks wrong after you changed an option."));

            if (list.ButtonText(UiText.Get("ArabicSupport_ClearCaches", "Clear text caches")))
                TextCaches.ClearAll();
        }

        /// <summary>Returns the display name of a font.</summary>
        private static string FontLabel(string id)
        {
            string label = FontManager.Pretty(id);
            return string.Equals(id, ArabicSupportSettings.DefaultArabicFont, System.StringComparison.OrdinalIgnoreCase)
                ? UiText.Get("ArabicSupport_FontDefault", "{0} (default)", label)
                : label;
        }

        private static List<FloatMenuOption> FontMenu(ArabicSupportSettings s)
        {
            var options = new List<FloatMenuOption>();
            foreach (string font in FontManager.Catalog)
            {
                string id = font;
                options.Add(new FloatMenuOption(FontLabel(id), () =>
                {
                    s.arabicFont = id;
                    FontManager.RequestApply();
                }));
            }
            if (options.Count == 0)
                options.Add(new FloatMenuOption(UiText.Get("ArabicSupport_NoFontsFound", "No fonts found"), null));
            return options;
        }

        /// <summary>Returns a string that changes when a font option changes.</summary>
        private static string Snapshot(ArabicSupportSettings s)
        {
            return string.Concat(
                s.customFontEnabled ? "1" : "0", s.applyToTextFields ? "1" : "0",
                s.prewarmGlyphs ? "1" : "0", s.harakatPlacement ? "1" : "0",
                "|",
                s.arabicFont, "|",
                string.Join(",", s.sizeOffsets), "|", string.Join(",", s.verticalOffsets));
        }

        /// <summary>The options that change what the wrapper produces.</summary>
        private static string WrapSnapshot(ArabicSupportSettings s)
        {
            return string.Concat(
                s.wrapByPixels ? "1" : "0", s.keepLatinRuns ? "1" : "0", s.splitWideWords ? "1" : "0",
                "|", s.wrapMargin);
        }

        private static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        /// <summary>Draws one label line through this mod's wrapping.</summary>
        private static void LabelLine(Listing_Standard list, string text)
        {
            float h = Text.CalcHeight(text, list.ColumnWidth);
            Widgets.Label(list.GetRect(h), text);
            list.Gap(2f);
        }

        /// <summary>A line of explanatory text in the small font.</summary>
        private static void Note(Listing_Standard list, string text)
        {
            GameFont previous = Text.Font;
            Text.Font = GameFont.Small;
            LabelLine(list, text);
            Text.Font = previous;
        }

        /// <summary>A section heading in the medium font, followed by a separator line.</summary>
        private static void Header(Listing_Standard list, string text)
        {
            GameFont previous = Text.Font;
            Text.Font = GameFont.Medium;
            LabelLine(list, text);
            Text.Font = previous;
            list.GapLine(6f);
        }
    }
}
#endif
