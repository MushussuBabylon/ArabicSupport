using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ArabicSupport.Caching;
using ArabicSupport.Utils;
using ArabicSupport.Core;
using ArabicSupport.Settings;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace ArabicSupport.Fonts
{
    /// <summary>
    /// Replaces RimWorld's UI font with one of the fonts in the mod's Fonts folder.
    ///
    /// Every "&lt;Name&gt;.fontbundle" file in Fonts/ is one font (built by Tools/build_fonts.py
    /// from FontSources/). The font's own Latin letters are used for English text. Additional
    /// .fontbundle files (for example from the FontLibrary folder of the repository) can be
    /// placed in Fonts/ and appear in the settings automatically.
    ///
    /// Legacy file names are also accepted: "&lt;Name&gt;__Same.fontbundle" is listed as
    /// "&lt;Name&gt;", while legacy pair files with a separate English font
    /// ("&lt;Name&gt;__Roboto" and similar) are ignored.
    ///
    /// RimWorld draws all IMGUI text through the GUIStyle arrays on Verse.Text (fontStyles,
    /// textFieldStyles, textAreaStyles, textAreaReadOnlyStyles), one style per GameFont.
    /// Changing the font on those styles in place changes it everywhere, including
    /// Text.CalcSize and Text.CalcHeight, so the mod's wrapping measures with the new font.
    /// Text's private line-height cache is recomputed after each change.
    ///
    /// Changes are applied from Root.OnGUI (Patch_RootOnGUI) on the main thread, and only at
    /// the start of a frame (the Layout event), so that the layout and repaint passes of a
    /// window never see two different fonts.
    /// </summary>
    public static class FontManager
    {
        private struct OriginalStyle
        {
            public Font Font;
            public int FontSize;       // the raw value stored on the style (may be 0)
            public int EffectiveSize;  // the size in pixels that a raw value of 0 stands for
            public Vector2 ContentOffset;
        }

        private static readonly string[] StyleFieldNames =
        {
            "fontStyles", "textFieldStyles", "textAreaStyles", "textAreaReadOnlyStyles"
        };

        // Fallback sizes, used only when neither the style nor its font reports one.
        private static readonly int[] DefaultSizes = { 11, 14, 20 };

        public const string BundleExtension = ".fontbundle";

        // Legacy file names: "<Name>__Same.fontbundle" is accepted and
        // "<Name>__<EnglishFont>.fontbundle" is ignored.
        private const string LegacySeparator = "__";
        private const string LegacySameSuffix = "__Same";

        private static GUIStyle[][] styleGroups;
        private static OriginalStyle[][] originals;
        private static float[] lineHeights;
        private static float[] spaceBetweenLines;
        private static float[] originalLineHeights;
        private static float[] originalSpaceBetweenLines;
        private static bool reflectionDone;

        // Fonts and their bundles stay loaded for the session; each font is loaded at most once.
        private static readonly Dictionary<string, Font> loadedFonts = new Dictionary<string, Font>();
        private static readonly List<AssetBundle> loadedBundles = new List<AssetBundle>();

        private static bool pending = true;
        private static Font appliedFont;
        private static int driftReapplies;
        private const int MaxDriftReapplies = 3;

        /// <summary>A short message describing the font in use or why the game font is used instead.</summary>
        public static string Status { get; private set; } = "";
        /// <summary>True while a custom font is applied to the game's styles.</summary>
        public static bool IsCustomFontActive => appliedFont != null;

        /// <summary>The font currently applied, or null when the game font is in use.</summary>
        public static Font AppliedFont => appliedFont;

        /// <summary>Bumped after every apply; the settings window uses it to reset its layout.</summary>
        public static int ApplyCount { get; private set; }

        /// <summary>Asks for the current settings to be applied at the next safe moment (the start of a frame).</summary>
        public static void RequestApply()
        {
            pending = true;
            driftReapplies = 0;
        }

        /// <summary>Called at the start of every Root.OnGUI.</summary>
        public static void OnGUITick()
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.Layout)
                return;

            if (pending)
            {
                // Do not rebuild fonts every frame while a slider is being dragged.
                if (Input.GetMouseButton(0) && appliedFont != null)
                    return;

                pending = false;
                ApplyNow();
                return;
            }

            // Something (a language reload, another mod) replaced the font on the styles.
            // Capture what is there now as the new "original" and apply again, but give
            // up after a few attempts so that two font mods cannot fight every frame.
            if (appliedFont != null && styleGroups != null && styleGroups[0] != null &&
                styleGroups[0].Length > 1 && styleGroups[0][1] != null &&
                styleGroups[0][1].font != appliedFont)
            {
                if (driftReapplies >= MaxDriftReapplies)
                {
                    Log.WarningOnce("[Arabic Support] Another mod keeps replacing the UI font; custom font disabled for this session.", 102783460);
                    appliedFont = null;
                    ClearTextCaches();
                    return;
                }

                driftReapplies++;
                originals = null;
                appliedFont = null;
                ApplyNow();
            }
        }

        // ---- Access to the game's text styles ----

        private static void EnsureReflection()
        {
            if (reflectionDone)
                return;
            reflectionDone = true;

            styleGroups = new GUIStyle[StyleFieldNames.Length][];
            for (int g = 0; g < StyleFieldNames.Length; g++)
            {
                styleGroups[g] = AccessTools.Field(typeof(Text), StyleFieldNames[g])?.GetValue(null) as GUIStyle[];
                if (styleGroups[g] == null)
                    Log.Warning($"[Arabic Support] Text.{StyleFieldNames[g]} not found; that style group won't use the custom font.");
            }

            lineHeights = AccessTools.Field(typeof(Text), "lineHeights")?.GetValue(null) as float[];
            spaceBetweenLines = AccessTools.Field(typeof(Text), "spaceBetweenLines")?.GetValue(null) as float[];

            if (lineHeights == null || spaceBetweenLines == null)
                Log.Warning("[Arabic Support] Text line-height cache not found; line heights will keep the game font's values.");
        }

        private static void CaptureOriginalMetrics()
        {
            if (originalLineHeights != null || lineHeights == null || spaceBetweenLines == null)
                return;

            originalLineHeights = (float[])lineHeights.Clone();
            originalSpaceBetweenLines = (float[])spaceBetweenLines.Clone();
        }

        private static void CaptureOriginals()
        {
            if (originals != null)
                return;

            originals = new OriginalStyle[styleGroups.Length][];

            for (int g = 0; g < styleGroups.Length; g++)
            {
                GUIStyle[] group = styleGroups[g];
                if (group == null)
                    continue;

                originals[g] = new OriginalStyle[group.Length];

                for (int i = 0; i < group.Length; i++)
                {
                    GUIStyle s = group[i];
                    if (s == null)
                        continue;

                    int effective = s.fontSize > 0
                        ? s.fontSize
                        : (s.font != null && s.font.fontSize > 0 ? s.font.fontSize : DefaultSizes[Mathf.Clamp(i, 0, DefaultSizes.Length - 1)]);

                    originals[g][i] = new OriginalStyle
                    {
                        Font = s.font,
                        FontSize = s.fontSize,
                        EffectiveSize = effective,
                        ContentOffset = s.contentOffset
                    };
                }
            }
        }

        /// <summary>The game's own pixel size for a GameFont slot (used by the settings window).</summary>
        public static int GameSize(int index)
        {
            if (originals != null && originals[0] != null && index < originals[0].Length)
                return originals[0][index].EffectiveSize;
            return DefaultSizes[Mathf.Clamp(index, 0, DefaultSizes.Length - 1)];
        }

        private static void ApplyNow()
        {
            try
            {
                EnsureReflection();
                if (styleGroups[0] == null)
                {
                    Status = "Text.fontStyles not found - custom fonts unavailable on this game version.";
                    return;
                }

                // Every apply writes all offsets afresh, so nothing stays suspended across one.
                suspendDepth = 0;
                liftedBy = null;

                CaptureOriginals();
                CaptureOriginalMetrics();

                ArabicSupportSettings settings = ArabicSupportMod.Settings;
                Font font = null;
                string fontId = null;

                if (settings != null && settings.customFontEnabled)
                {
                    font = ResolveFont(settings, out fontId, out string error);
                    if (font == null)
                    {
                        Status = error;
                        Log.Warning("[Arabic Support] " + error + " Using the game font.");
                    }
                }

                if (font == null)
                {
                    RestoreOriginals();
                    if (settings == null || !settings.customFontEnabled)
                        Status = "Using the game font.";
                }
                else
                {
                    ApplyFont(font, settings);
                    Status = "Using " + Pretty(fontId) + ".";
                }

                RecomputeLineMetrics();

                if (appliedFont != null && settings.prewarmGlyphs)
                    Prewarm();

                HarakatMapper.Refresh(appliedFont, settings != null && settings.harakatPlacement);
                ClearTextCaches();
            }
            catch (Exception ex)
            {
                Status = "Failed to apply font: " + ex.Message;
                Log.Error("[Arabic Support] Failed to apply custom font: " + ex);
                try { HarakatMapper.Disable(); RestoreOriginals(); RecomputeLineMetrics(); ClearTextCaches(); } catch { }
            }
            finally
            {
                ApplyCount++;
            }
        }

        private static void ApplyFont(Font font, ArabicSupportSettings settings)
        {
            // The vertical offsets that end up on the label styles (see SuspendVerticalOffset).
            appliedVertical = new int[ArabicSupportSettings.SlotCount];

            for (int g = 0; g < styleGroups.Length; g++)
            {
                GUIStyle[] group = styleGroups[g];
                if (group == null || originals[g] == null)
                    continue;

                bool isLabelGroup = g == 0;
                bool use = isLabelGroup || settings.applyToTextFields;

                for (int i = 0; i < group.Length; i++)
                {
                    GUIStyle s = group[i];
                    if (s == null)
                        continue;

                    OriginalStyle o = originals[g][i];

                    if (!use)
                    {
                        s.font = o.Font;
                        s.fontSize = o.FontSize;
                        s.contentOffset = o.ContentOffset;
                        continue;
                    }

                    s.font = font;
                    s.fontSize = Mathf.Max(4, o.EffectiveSize + settings.GetSizeOffset(i));

                    // The vertical nudge applies to plain labels only: offsetting text fields
                    // would misplace the caret relative to the text.
                    s.contentOffset = isLabelGroup
                        ? o.ContentOffset + new Vector2(0f, settings.GetVerticalOffset(i))
                        : o.ContentOffset;

                    if (isLabelGroup && i < appliedVertical.Length)
                        appliedVertical[i] = settings.GetVerticalOffset(i);
                }
            }

            appliedFont = font;
        }

        private static void RestoreOriginals()
        {
            if (originals != null)
            {
                for (int g = 0; g < styleGroups.Length; g++)
                {
                    GUIStyle[] group = styleGroups[g];
                    if (group == null || originals[g] == null)
                        continue;

                    for (int i = 0; i < group.Length; i++)
                    {
                        if (group[i] == null)
                            continue;
                        group[i].font = originals[g][i].Font;
                        group[i].fontSize = originals[g][i].FontSize;
                        group[i].contentOffset = originals[g][i].ContentOffset;
                    }
                }
            }

            appliedFont = null;
            appliedVertical = null;
        }

        // ---- Labels that must not follow the vertical-offset sliders ----
        //
        // The sliders shift all label text of one size up or down (the content offset
        // of that size's label style), which is intended for words. The priority numbers
        // of the Work tab are drawn with the same styles and would move with the words.
        // Patch_WorkPriorityNumbers calls SuspendVerticalOffset right before such a number
        // is drawn and ResumeVerticalOffset right after; in between, the label styles have
        // the game's own offset again. Calls may nest (a cell that draws a box).

        private static int[] appliedVertical;   // per slot: the vertical offset currently on the label style (null = custom font off)
        private static int[] liftedBy;          // per slot: the offset removed while suspended (0 = style untouched)
        private static int suspendDepth;

        /// <summary>Temporarily gives the label styles the game's own vertical offset. Calls may nest.</summary>
        public static void SuspendVerticalOffset()
        {
            if (++suspendDepth > 1)
                return;

            try
            {
                int[] applied = appliedVertical;
                if (applied == null || originals == null || styleGroups == null)
                    return;

                GUIStyle[] labels = styleGroups[0];
                OriginalStyle[] original = originals[0];
                if (labels == null || original == null)
                    return;

                if (liftedBy == null || liftedBy.Length != labels.Length)
                    liftedBy = new int[labels.Length];

                for (int i = 0; i < labels.Length && i < original.Length; i++)
                {
                    int shift = i < applied.Length ? applied[i] : 0;
                    if (shift == 0 || labels[i] == null)
                        continue;

                    labels[i].contentOffset = original[i].ContentOffset;
                    liftedBy[i] = shift;
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Could not keep priority numbers in place: {ex}", 102783471);
            }
        }

        /// <summary>Ends the matching <see cref="SuspendVerticalOffset"/> and restores the configured offset.</summary>
        public static void ResumeVerticalOffset()
        {
            if (suspendDepth <= 0)
            {
                suspendDepth = 0;
                return;
            }

            if (--suspendDepth > 0)
                return;

            try
            {
                if (liftedBy == null || originals == null || styleGroups == null)
                    return;

                GUIStyle[] labels = styleGroups[0];
                OriginalStyle[] original = originals[0];
                if (labels == null || original == null)
                    return;

                for (int i = 0; i < labels.Length && i < original.Length && i < liftedBy.Length; i++)
                {
                    int shift = liftedBy[i];
                    if (shift == 0)
                        continue;

                    liftedBy[i] = 0;
                    if (labels[i] != null)
                        labels[i].contentOffset = original[i].ContentOffset + new Vector2(0f, shift);
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Could not restore the label offset after a priority number: {ex}", 102783472);
            }
        }

        // Rasterizes the common glyphs once, up front, instead of one by one during play
        // (each new glyph can make Unity rebuild the font texture, a visible hitch on slow
        // devices). Covers every size the custom font is used at, for labels and text fields,
        // including the base Arabic letters typed into text boxes.
        private static string prewarmText;

        private static void Prewarm()
        {
            try
            {
                if (prewarmText == null)
                {
                    var sb = new StringBuilder(400);
                    for (char c = ' '; c <= '~'; c++) sb.Append(c);
                    for (char c = '\u0621'; c <= '\u064A'; c++) sb.Append(c);
                    for (char c = '\u0660'; c <= '\u0669'; c++) sb.Append(c);
                    sb.Append('\u060C').Append('\u061B').Append('\u061F');
                    for (char c = '\uFE80'; c <= '\uFEFC'; c++) sb.Append(c);
                    prewarmText = sb.ToString();
                }

                var sizes = new HashSet<int>();
                for (int g = 0; g < styleGroups.Length; g++)
                {
                    GUIStyle[] group = styleGroups[g];
                    if (group == null)
                        continue;
                    for (int i = 0; i < group.Length; i++)
                        if (group[i] != null && group[i].font == appliedFont)
                            sizes.Add(group[i].fontSize);
                }

                foreach (int size in sizes)
                    appliedFont.RequestCharactersInTexture(prewarmText, size, FontStyle.Normal);
            }
            catch (Exception ex)
            {
                Log.Warning("[Arabic Support] Glyph prewarm failed: " + ex.Message);
            }
        }

        // Recomputes the line metrics with the same measurement as Verse.Text's static
        // constructor; with the game font active the original values are restored instead.
        // Every new value is sanity-checked, because a font that reports a zero or absurd
        // line height would otherwise collapse every row in the UI.
        private static void RecomputeLineMetrics()
        {
            if (lineHeights == null || spaceBetweenLines == null || originalLineHeights == null)
                return;

            int n = Mathf.Min(lineHeights.Length, spaceBetweenLines.Length);

            if (appliedFont == null)
            {
                for (int i = 0; i < n; i++)
                {
                    lineHeights[i] = originalLineHeights[i];
                    spaceBetweenLines[i] = originalSpaceBetweenLines[i];
                }
                return;
            }

            GUIStyle[] labels = styleGroups[0];
            var content = new GUIContent();
            bool bad = false;
            var newHeights = new float[n];
            var newGaps = new float[n];

            for (int i = 0; i < n; i++)
            {
                newHeights[i] = originalLineHeights[i];
                newGaps[i] = originalSpaceBetweenLines[i];

                if (i >= labels.Length || labels[i] == null)
                    continue;

                content.text = "W";
                float one = labels[i].CalcHeight(content, 999f);
                content.text = "W\nW";
                float two = labels[i].CalcHeight(content, 999f);
                float gap = two - one * 2f;

                float orig = originalLineHeights[i];
                if (float.IsNaN(one) || float.IsInfinity(one) || one < orig * 0.6f || one > orig * 2.5f ||
                    float.IsNaN(gap) || float.IsInfinity(gap) || Mathf.Abs(gap) > orig)
                {
                    bad = true;
                    break;
                }

                newHeights[i] = one;
                newGaps[i] = gap;
            }

            if (bad)
            {
                string fontName = appliedFont.name;
                RestoreOriginals();
                for (int i = 0; i < n; i++)
                {
                    lineHeights[i] = originalLineHeights[i];
                    spaceBetweenLines[i] = originalSpaceBetweenLines[i];
                }
                Status = $"'{fontName}' reports broken line heights and can't be used. Using the game font.";
                Log.Warning("[Arabic Support] " + Status);
                return;
            }

            for (int i = 0; i < n; i++)
            {
                lineHeights[i] = newHeights[i];
                spaceBetweenLines[i] = newGaps[i];
            }
        }

        private static void ClearTextCaches()
        {
            ProcessedTextCache.Clear();
            TextMeasurer.ClearCache();
            LineWrapper.ClearCache();

            // The game remembers label sizes measured with the old font too.
            GameTextCaches.Reset();
        }

        // ---- Font catalog ----

        /// <summary>The mod's Fonts folder, or null when the mod folder is unknown.</summary>
        public static string FontsDirectory
        {
            get
            {
                string root = ArabicSupportMod.Instance?.Content?.RootDir;
                return string.IsNullOrEmpty(root) ? null : Path.Combine(root, "Fonts");
            }
        }

        // Font id -> bundle file path.
        private static Dictionary<string, string> catalog;
        private static List<string> catalogIds;

        /// <summary>Available font ids: the default font first, then sorted by family and from light to heavy.</summary>
        public static List<string> Catalog
        {
            get
            {
                if (catalog == null)
                    RefreshCatalog();
                return catalogIds;
            }
        }

        /// <summary>True when a font with this id is available.</summary>
        public static bool HasFont(string id)
        {
            if (catalog == null)
                RefreshCatalog();
            return id != null && catalog.ContainsKey(id);
        }

        /// <summary>Rescans the Fonts folder and rebuilds the list of available fonts.</summary>
        public static void RefreshCatalog()
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string dir = FontsDirectory;

            try
            {
                if (dir != null && Directory.Exists(dir))
                {
                    foreach (string path in Directory.GetFiles(dir, "*" + BundleExtension))
                    {
                        string name = Path.GetFileNameWithoutExtension(path);
                        string id = name;

                        if (name.IndexOf(LegacySeparator, StringComparison.Ordinal) >= 0)
                        {
                            // Legacy name: keep "<Name>__Same" and skip separate-English pairs.
                            if (!name.EndsWith(LegacySameSuffix, StringComparison.OrdinalIgnoreCase))
                                continue;
                            id = name.Substring(0, name.Length - LegacySameSuffix.Length);
                            if (id.Length == 0 || result.ContainsKey(id))
                                continue; // a plain "<Name>.fontbundle" takes precedence
                        }

                        if (id.Length > 0)
                            result[id] = path;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[Arabic Support] Could not list Fonts folder: " + ex.Message);
            }

            var ids = new List<string>(result.Keys);
            ids.Sort(CompareFontIds);

            // The default font leads the list, so it is also the first entry of the font menu.
            int defaultIndex = ids.FindIndex(x => string.Equals(x, ArabicSupportSettings.DefaultArabicFont, StringComparison.OrdinalIgnoreCase));
            if (defaultIndex > 0)
            {
                string defaultId = ids[defaultIndex];
                ids.RemoveAt(defaultIndex);
                ids.Insert(0, defaultId);
            }

            catalog = result;
            catalogIds = ids;
        }

        // Families A to Z and, within a family, light to heavy: "Cairo-Medium" < "Cairo-Bold" < "Tajawal-Bold", ...
        private static int CompareFontIds(string a, string b)
        {
            SplitId(a, out string famA, out string styleA);
            SplitId(b, out string famB, out string styleB);

            int c = string.Compare(famA, famB, StringComparison.OrdinalIgnoreCase);
            if (c != 0)
                return c;

            c = WeightRank(styleA).CompareTo(WeightRank(styleB));
            return c != 0 ? c : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static void SplitId(string id, out string family, out string style)
        {
            int dash = id.LastIndexOf('-');
            if (dash <= 0)
            {
                family = id;
                style = "";
                return;
            }
            family = id.Substring(0, dash);
            style = id.Substring(dash + 1);
        }

        private static int WeightRank(string style)
        {
            switch (style.ToLowerInvariant())
            {
                case "thin": return 100;
                case "extralight": return 200;
                case "light": return 300;
                case "":
                case "regular": return 400;
                case "medium": return 500;
                case "semibold": return 600;
                case "bold": return 700;
                case "extrabold": return 800;
                case "black": return 900;
                default: return 1000;
            }
        }

        /// <summary>"IBMSansArabic-SemiBold" -> "IBM Sans Arabic SemiBold".</summary>
        public static string Pretty(string id)
        {
            if (string.IsNullOrEmpty(id))
                return "";

            var sb = new StringBuilder(id.Length + 8);
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (c == '-' || c == '_')
                {
                    sb.Append(' ');
                    continue;
                }
                if (i > 0 && char.IsUpper(c) && sb.Length > 0 && sb[sb.Length - 1] != ' ' &&
                    (char.IsLower(id[i - 1]) || (i + 1 < id.Length && char.IsLower(id[i + 1]) && char.IsUpper(id[i - 1]))))
                    sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString().Replace("Semi Bold", "SemiBold").Replace("Extra Bold", "ExtraBold")
                                .Replace("Extra Light", "ExtraLight");
        }

        // ---- Loading ----

        private static Font ResolveFont(ArabicSupportSettings settings, out string fontId, out string error)
        {
            error = null;
            fontId = null;

            string dir = FontsDirectory;
            if (dir == null)
            {
                error = "Mod folder not found.";
                return null;
            }

            List<string> ids = Catalog;
            if (ids.Count == 0)
            {
                error = "No .fontbundle files in " + dir + ". Please reinstall the mod.";
                return null;
            }

            string id = settings.arabicFont;
            if (!catalog.ContainsKey(id))
            {
                string fallback = catalog.ContainsKey(ArabicSupportSettings.DefaultArabicFont)
                    ? ArabicSupportSettings.DefaultArabicFont
                    : ids[0];
                Log.Message($"[Arabic Support] Font '{id}' not found, using '{fallback}'.");
                id = settings.arabicFont = fallback;
            }

            fontId = id;
            if (loadedFonts.TryGetValue(id, out Font cached) && cached != null)
                return cached;

            string bundlePath = catalog[id];
            Font font = LoadFontFromBundle(bundlePath, out error);
            if (font == null)
                return null;

            if (!LooksValid(font))
            {
                error = $"Font in '{Path.GetFileName(bundlePath)}' has no usable glyphs.";
                return null;
            }

            font.name = id;
            loadedFonts[id] = font;
            return font;
        }

        private static Font LoadFontFromBundle(string bundlePath, out string error)
        {
            error = null;
            AssetBundle bundle = null;

            try
            {
                if (!File.Exists(bundlePath))
                {
                    error = $"'{Path.GetFileName(bundlePath)}' is missing.";
                    return null;
                }

                bundle = AssetBundle.LoadFromFile(bundlePath);
                if (bundle == null)
                {
                    error = $"Unity could not open '{Path.GetFileName(bundlePath)}'.";
                    return null;
                }

                // Kept loaded for the session because the Font object lives in the bundle.
                loadedBundles.Add(bundle);

                Font[] fonts = bundle.LoadAllAssets<Font>();
                foreach (Font f in fonts)
                {
                    if (f != null && f.dynamic)
                    {
                        Log.Message($"[Arabic Support] Loaded font {Path.GetFileName(bundlePath)}.");
                        return f;
                    }
                }

                error = $"'{Path.GetFileName(bundlePath)}' contains no dynamic font.";
                return null;
            }
            catch (Exception ex)
            {
                error = $"Failed to load '{Path.GetFileName(bundlePath)}': {ex.Message}";
                return null;
            }
        }

        private static bool LooksValid(Font font)
        {
            if (font == null)
                return false;

            try
            {
                if (font.HasCharacter('A') || font.HasCharacter('\u0627'))
                    return true;

                font.RequestCharactersInTexture("A\u0627", 16);
                return font.GetCharacterInfo('A', out _, 16) || font.GetCharacterInfo('\u0627', out _, 16);
            }
            catch
            {
                return false;
            }
        }
    }
}
