#if V1_7
namespace ArabicSupport.Fonts
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Security.Cryptography;
    using System.Text;
    using ArabicSupport.Caching;
    using ArabicSupport.Core;
    using ArabicSupport.Settings;
    using ArabicSupport.Utils;
    using UnityEngine;
    using Verse;

    /// <summary>Loads the custom font and applies it to the game.</summary>
    public static class FontManager
    {
        public const string BundleExtension = ".fontbundle";

        private const string TrueTypeExtension = ".ttf";
        private const string OpenTypeExtension = ".otf";

        /// <summary>Separator used by legacy font file names.</summary>
        private const string LegacySeparator = "__";
        private const string LegacySameSuffix = "__Same";

        private const int MaxFontFileBytes = 64 * 1024 * 1024;
        private const int DriftCheckIntervalMs = 500;
        private const int MaxDriftReapplies = 3;

        /// <summary>Fallback pixel sizes of Tiny, Small and Medium text.</summary>
        private static readonly int[] DefaultSizes = { 12, 14, 21 };

        /// <summary>A font that has been loaded and registered.</summary>
        private sealed class LoadedFont
        {
            public string Id;
            public byte[] Data;
            public string Hash;
            public SfntCoverage Coverage;
        }

        /// <summary>One font file found in the Fonts folder.</summary>
        private sealed class FontFile
        {
            public string Path;
            public int Rank;       // when several files share a name, the one with the highest rank is used
        }

        /// <summary>The game's own state, captured before the first change.</summary>
        private static bool reflectionDone;
        private static Font[] gameFonts;             // Verse.Text.fonts: Tiny, Small, Medium
        private static GUIStyle[] labelStyles;       // Verse.Text.fontStyles
        private static float[] lineHeights;
        private static float[] spaceBetweenLines;
        private static int[] originalIndices;
        private static int[] originalSizes;
        private static object[] originalMaterials;
        private static float[] originalLineHeights;
        private static float[] originalSpaceBetweenLines;

        /// <summary>What this mod has applied; null means the game's own fonts are in use.</summary>
        private static int[] appliedIndices;
        private static string appliedFontId;

        private static bool pending = true;
        private static int driftReapplies;
        private static int lastDriftCheck;

        /// <summary>Loaded font files stay in memory for the session; each file is read at most once.</summary>
        private static readonly Dictionary<string, LoadedFont> loadedFonts =
            new Dictionary<string, LoadedFont>(StringComparer.OrdinalIgnoreCase);

        /// <summary>A short message describing the font in use or why the game font is used instead.</summary>
        public static string Status { get; private set; } = "Waiting for the game to start drawing...";

        /// <summary>Bumped after every apply; the settings window uses it to reset its layout.</summary>
        public static int ApplyCount { get; private set; }

        /// <summary>Applies the current settings at the start of the next frame.</summary>
        public static void RequestApply()
        {
            pending = true;
            driftReapplies = 0;
        }

        /// <summary>Called at the start of every Root.OnGUI (and Text.StartOfOnGUI).</summary>
        public static void OnGUITick()
        {
            if (pending)
            {
                string problem = WaylithFonts.Problem;
                if (problem != null)
                {
                    pending = false;
                    Status = "Custom fonts are not available: " + problem;
                    Log.Warning("[Arabic Support] " + Status + " Using the game font.");
                    HarakatMapper.Disable();
                    ApplyCount++;
                    return;
                }

                object backend = WaylithFonts.GetBackend();
                if (backend == null)
                    return;

                if (appliedIndices != null && MouseIsHeld())
                    return;

                pending = false;
                ApplyNow(backend);
                return;
            }

            if (appliedIndices != null)
                CheckForDrift();
        }

        /// <summary>True while the mouse button is held down.</summary>
        private static bool MouseIsHeld()
        {
            try
            {
                return MouseIsHeldCore();
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool MouseIsHeldCore()
        {
            return Input.GetMouseButton(0);
        }

        /// <summary>Detects that something else changed the game's fonts.</summary>
        private static void CheckForDrift()
        {
            int now = System.Environment.TickCount;
            if (unchecked(now - lastDriftCheck) < DriftCheckIntervalMs)
                return;
            lastDriftCheck = now;

            if (gameFonts == null || originalIndices == null || appliedIndices.Length != gameFonts.Length)
                return;

            bool drifted = false;
            for (int i = 0; i < gameFonts.Length; i++)
            {
                if (gameFonts[i] != null && WaylithFonts.GetIndex(gameFonts[i]) != appliedIndices[i])
                {
                    drifted = true;
                    break;
                }
            }

            if (!drifted)
                return;

            if (driftReapplies >= MaxDriftReapplies)
            {
                Log.WarningOnce("[Arabic Support] Another mod keeps replacing the UI font; custom font disabled for this session.", 102783460);
                appliedIndices = null;
                HarakatMapper.Disable();
                TextCaches.ClearAll();
                return;
            }

            driftReapplies++;

            for (int i = 0; i < gameFonts.Length; i++)
            {
                if (gameFonts[i] == null || WaylithFonts.GetIndex(gameFonts[i]) == appliedIndices[i])
                    continue;

                originalIndices[i] = WaylithFonts.GetIndex(gameFonts[i]);
                originalSizes[i] = SizeOrDefault(gameFonts[i], i);
                originalMaterials[i] = WaylithFonts.GetMaterial(gameFonts[i]);
            }

            pending = true;
        }

        private static bool EnsureReflection()
        {
            if (reflectionDone)
                return gameFonts != null;
            reflectionDone = true;

            gameFonts = TextStaticField("fonts") as Font[];
            labelStyles = TextStaticField("fontStyles") as GUIStyle[];
            lineHeights = TextStaticField("lineHeights") as float[];
            spaceBetweenLines = TextStaticField("spaceBetweenLines") as float[];

            if (gameFonts == null || gameFonts.Length == 0)
            {
                gameFonts = null;
                Log.Warning("[Arabic Support] Text.fonts not found; the custom font cannot be used on this game version.");
                return false;
            }

            if (labelStyles == null)
                Log.Warning("[Arabic Support] Text.fontStyles not found; line heights will keep the game font's values.");

            if (lineHeights == null || spaceBetweenLines == null)
                Log.Warning("[Arabic Support] Text line-height cache not found; line heights will keep the game font's values.");

            return true;
        }

        private static object TextStaticField(string name)
        {
            FieldInfo field = typeof(Text).GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return field == null ? null : field.GetValue(null);
        }

        private static int SizeOrDefault(Font font, int slot)
        {
            int size = WaylithFonts.GetSize(font);
            return size > 0 ? size : DefaultSizes[Math.Max(0, Math.Min(slot, DefaultSizes.Length - 1))];
        }

        /// <summary>Records the game's three fonts as they are, once.</summary>
        private static bool CaptureOriginals()
        {
            if (originalIndices != null)
                return true;

            int count = gameFonts.Length;
            var indices = new int[count];
            var sizes = new int[count];
            var materials = new object[count];

            for (int i = 0; i < count; i++)
            {
                if (gameFonts[i] == null)
                {
                    Status = "RimWorld's own fonts are not ready; the custom font is unavailable.";
                    return false;
                }

                indices[i] = WaylithFonts.GetIndex(gameFonts[i]);
                sizes[i] = SizeOrDefault(gameFonts[i], i);
                materials[i] = WaylithFonts.GetMaterial(gameFonts[i]);
            }

            originalIndices = indices;
            originalSizes = sizes;
            originalMaterials = materials;
            return true;
        }

        private static void CaptureOriginalMetrics()
        {
            if (originalLineHeights != null || lineHeights == null || spaceBetweenLines == null)
                return;

            originalLineHeights = (float[])lineHeights.Clone();
            originalSpaceBetweenLines = (float[])spaceBetweenLines.Clone();
        }

        /// <summary>The game's own pixel size for a GameFont slot (used by the settings window).</summary>
        public static int GameSize(int index)
        {
            if (originalSizes != null && index >= 0 && index < originalSizes.Length)
                return originalSizes[index];
            return DefaultSizes[Math.Max(0, Math.Min(index, DefaultSizes.Length - 1))];
        }

        private static void ApplyNow(object backend)
        {
            try
            {
                if (!EnsureReflection())
                {
                    Status = "Text.fonts not found - custom fonts unavailable on this game version.";
                    HarakatMapper.Disable();
                    return;
                }

                if (!CaptureOriginals())
                {
                    HarakatMapper.Disable();
                    return;
                }

                suspendDepth = 0;
                liftedBy = null;

                CaptureOriginalMetrics();

                ArabicSupportSettings settings = ArabicSupportMod.Settings;
                LoadedFont font = null;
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
                    ApplyFont(backend, font, settings);
                    Status = "Using " + Pretty(fontId) + ".";
                }

                RecomputeLineMetrics();

                bool hasHarakatGlyphs = appliedIndices != null && font != null && font.Coverage.Has(HarakatMapper.ProbeCodePoint);
                HarakatMapper.Refresh(hasHarakatGlyphs, settings != null && settings.harakatPlacement);
                TextCaches.ClearAll();
            }
            catch (Exception ex)
            {
                Status = "Failed to apply font: " + ex.Message;
                Log.Error("[Arabic Support] Failed to apply custom font: " + ex);
                try { HarakatMapper.Disable(); RestoreOriginals(); RecomputeLineMetrics(); TextCaches.ClearAll(); } catch { }
            }
            finally
            {
                ApplyCount++;
            }
        }

        private static void ApplyFont(object backend, LoadedFont font, ArabicSupportSettings settings)
        {
            int count = gameFonts.Length;
            var indices = new int[count];

            for (int i = 0; i < count; i++)
            {
                int size = Math.Max(4, originalSizes[i] + settings.GetSizeOffset(i));

                string name = "ArabicSupport/" + font.Hash + "/" + i + "/" + size;

                indices[i] = WaylithFonts.Register(backend, name, font.Data, size);
                if (indices[i] < 0)
                    throw new InvalidDataException("the game's font system rejected '" + font.Id + "'.");
            }

            for (int i = 0; i < count; i++)
            {
                WaylithFonts.SetIndex(gameFonts[i], indices[i]);
                WaylithFonts.SetMaterial(gameFonts[i], null);
            }

            appliedIndices = indices;
            appliedFontId = font.Id;
            ApplyContentOffsets(settings);
        }

        private static void RestoreOriginals()
        {
            if (appliedIndices != null && originalIndices != null && gameFonts != null)
            {
                int count = Math.Min(gameFonts.Length, Math.Min(appliedIndices.Length, originalIndices.Length));
                for (int i = 0; i < count; i++)
                {
                    if (gameFonts[i] == null)
                        continue;

                    if (WaylithFonts.GetIndex(gameFonts[i]) != appliedIndices[i])
                        continue;

                    WaylithFonts.SetIndex(gameFonts[i], originalIndices[i]);
                    WaylithFonts.SetMaterial(gameFonts[i], originalMaterials[i]);
                }
            }

            RestoreContentOffsets();
            appliedIndices = null;
            appliedFontId = null;
        }

        private static PropertyInfo contentOffsetProperty;
        private static bool contentOffsetResolved;
        private static Vector2[] originalContentOffsets;

        private static bool ResolveContentOffsets()
        {
            if (!contentOffsetResolved)
            {
                contentOffsetResolved = true;
                try
                {
                    contentOffsetProperty = typeof(GUIStyle).GetProperty("contentOffset", BindingFlags.Public | BindingFlags.Instance);
                }
                catch
                {
                    contentOffsetProperty = null;
                }
            }

            return contentOffsetProperty != null && labelStyles != null;
        }

        /// <summary>False when the game cannot move text up or down.</summary>
        public static bool SupportsVerticalOffset
        {
            get
            {
                EnsureReflection();
                return ResolveContentOffsets();
            }
        }

        private static void ApplyContentOffsets(ArabicSupportSettings settings)
        {
            appliedVertical = null;

            if (!ResolveContentOffsets())
                return;

            try
            {
                if (originalContentOffsets == null)
                {
                    originalContentOffsets = new Vector2[labelStyles.Length];
                    for (int i = 0; i < labelStyles.Length; i++)
                    {
                        originalContentOffsets[i] = labelStyles[i] == null
                            ? Vector2.zero
                            : (Vector2)contentOffsetProperty.GetValue(labelStyles[i], null);
                    }
                }

                var applied = new int[labelStyles.Length];

                for (int i = 0; i < labelStyles.Length; i++)
                {
                    if (labelStyles[i] == null)
                        continue;

                    Vector2 original = originalContentOffsets[i];
                    applied[i] = settings.GetVerticalOffset(i);
                    var shifted = new Vector2(original.x, original.y + applied[i]);
                    contentOffsetProperty.SetValue(labelStyles[i], shifted, null);
                }

                appliedVertical = applied;
            }
            catch (Exception ex)
            {
                contentOffsetProperty = null;
                Log.Warning("[Arabic Support] Could not move text up or down on this game version: " + ex.Message);
            }
        }

        private static int[] appliedVertical;   // per slot: the vertical offset currently on the label style (null = none applied)
        private static int[] liftedBy;          // per slot: the offset removed while suspended (0 = style untouched)
        private static int suspendDepth;

        /// <summary>Temporarily gives the label styles the game's own vertical offset.</summary>
        public static void SuspendVerticalOffset()
        {
            if (++suspendDepth > 1)
                return;

            try
            {
                int[] applied = appliedVertical;
                if (applied == null || originalContentOffsets == null || labelStyles == null || contentOffsetProperty == null)
                    return;

                if (liftedBy == null || liftedBy.Length != labelStyles.Length)
                    liftedBy = new int[labelStyles.Length];

                for (int i = 0; i < labelStyles.Length && i < applied.Length && i < originalContentOffsets.Length; i++)
                {
                    if (applied[i] == 0 || labelStyles[i] == null)
                        continue;

                    contentOffsetProperty.SetValue(labelStyles[i], originalContentOffsets[i], null);
                    liftedBy[i] = applied[i];
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Could not keep priority numbers in place: {ex}", 102783471);
            }
        }

        /// <summary>Ends the matching SuspendVerticalOffset and restores the configured offset.</summary>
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
                if (liftedBy == null || originalContentOffsets == null || labelStyles == null || contentOffsetProperty == null)
                    return;

                for (int i = 0; i < labelStyles.Length && i < liftedBy.Length && i < originalContentOffsets.Length; i++)
                {
                    int shift = liftedBy[i];
                    if (shift == 0)
                        continue;

                    liftedBy[i] = 0;
                    if (labelStyles[i] == null)
                        continue;

                    Vector2 original = originalContentOffsets[i];
                    contentOffsetProperty.SetValue(labelStyles[i], new Vector2(original.x, original.y + shift), null);
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Could not restore the label offset after a priority number: {ex}", 102783472);
            }
        }

        private static void RestoreContentOffsets()
        {
            appliedVertical = null;

            if (originalContentOffsets == null || labelStyles == null || contentOffsetProperty == null)
                return;

            try
            {
                for (int i = 0; i < labelStyles.Length && i < originalContentOffsets.Length; i++)
                {
                    if (labelStyles[i] != null)
                        contentOffsetProperty.SetValue(labelStyles[i], originalContentOffsets[i], null);
                }
            }
            catch
            {
            }
        }

        /// <summary>Recomputes the line heights for the active font.</summary>
        private static void RecomputeLineMetrics()
        {
            if (lineHeights == null || spaceBetweenLines == null || originalLineHeights == null)
                return;

            int n = Math.Min(lineHeights.Length, spaceBetweenLines.Length);
            n = Math.Min(n, Math.Min(originalLineHeights.Length, originalSpaceBetweenLines.Length));

            if (appliedIndices == null || labelStyles == null)
            {
                for (int i = 0; i < n; i++)
                {
                    lineHeights[i] = originalLineHeights[i];
                    spaceBetweenLines[i] = originalSpaceBetweenLines[i];
                }
                return;
            }

            var content = new GUIContent();
            bool bad = false;
            var newHeights = new float[n];
            var newGaps = new float[n];

            for (int i = 0; i < n; i++)
            {
                newHeights[i] = originalLineHeights[i];
                newGaps[i] = originalSpaceBetweenLines[i];

                if (i >= labelStyles.Length || labelStyles[i] == null)
                    continue;

                content.text = "W";
                float one = labelStyles[i].CalcHeight(content, 999f);
                content.text = "W\nW";
                float two = labelStyles[i].CalcHeight(content, 999f);
                float gap = two - one * 2f;

                float orig = originalLineHeights[i];
                if (float.IsNaN(one) || float.IsInfinity(one) || one < orig * 0.6f || one > orig * 2.5f ||
                    float.IsNaN(gap) || float.IsInfinity(gap) || Math.Abs(gap) > orig)
                {
                    bad = true;
                    break;
                }

                newHeights[i] = one;
                newGaps[i] = gap;
            }

            if (bad)
            {
                string fontName = appliedFontId ?? "The font";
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

        /// <summary>The mod's Fonts folder, or null when the mod's root directory is unknown.</summary>
        public static string FontsDirectory
        {
            get
            {
                string root = ArabicSupportMod.Instance?.Content?.RootDir;
                return string.IsNullOrEmpty(root) ? null : Path.Combine(root, "Fonts");
            }
        }

        /// <summary>Font id -&gt; font file (the id is the file name without its extension).</summary>
        private static Dictionary<string, FontFile> catalog;
        private static List<string> catalogIds;

        /// <summary>Available font ids: the default first, then sorted by family and weight.</summary>
        public static List<string> Catalog
        {
            get
            {
                if (catalog == null)
                    RefreshCatalog();
                return catalogIds;
            }
        }

        /// <summary>Rescans the Fonts folder.</summary>
        public static void RefreshCatalog()
        {
            var result = new Dictionary<string, FontFile>(StringComparer.OrdinalIgnoreCase);
            string dir = FontsDirectory;

            try
            {
                if (dir != null && Directory.Exists(dir))
                {
                    foreach (string path in Directory.GetFiles(dir))
                    {
                        string extension = Path.GetExtension(path);
                        string name = Path.GetFileNameWithoutExtension(path);
                        string id = name;
                        int rank;

                        if (extension.Equals(TrueTypeExtension, StringComparison.OrdinalIgnoreCase))
                        {
                            rank = 4;
                        }
                        else if (extension.Equals(OpenTypeExtension, StringComparison.OrdinalIgnoreCase))
                        {
                            rank = 3;
                        }
                        else if (extension.Equals(BundleExtension, StringComparison.OrdinalIgnoreCase))
                        {
                            rank = 2;

                            if (name.IndexOf(LegacySeparator, StringComparison.Ordinal) >= 0)
                            {
                                if (!name.EndsWith(LegacySameSuffix, StringComparison.OrdinalIgnoreCase))
                                    continue;
                                id = name.Substring(0, name.Length - LegacySameSuffix.Length);
                                rank = 1;
                            }
                        }
                        else
                        {
                            continue;
                        }

                        if (id.Length == 0)
                            continue;

                        FontFile existing;
                        if (result.TryGetValue(id, out existing) && existing.Rank >= rank)
                            continue;

                        result[id] = new FontFile { Path = path, Rank = rank };
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[Arabic Support] Could not list Fonts folder: " + ex.Message);
            }

            var ids = new List<string>(result.Keys);
            ids.Sort(CompareFontIds);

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

        /// <summary>Orders fonts by family (A to Z), then from light to heavy.</summary>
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

        /// <summary>Turns a font file name into a display name.</summary>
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

        /// <summary>Returns the chosen font, or a fallback when it is missing.</summary>
        private static LoadedFont ResolveFont(ArabicSupportSettings settings, out string fontId, out string error)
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
                error = "No font files (.ttf, .otf or .fontbundle) in " + dir + ". Please reinstall the mod.";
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

            LoadedFont cached;
            if (loadedFonts.TryGetValue(id, out cached))
                return cached;

            string path = catalog[id].Path;
            byte[] data = LoadFontFile(path, out error);
            if (data == null)
                return null;

            SfntCoverage coverage;
            try
            {
                coverage = SfntCoverage.Read(data);
            }
            catch (Exception ex)
            {
                error = $"'{Path.GetFileName(path)}' is not a usable font ({ex.Message}).";
                return null;
            }

            if (!coverage.Has('A') && !coverage.Has(0x0627))
            {
                error = $"Font in '{Path.GetFileName(path)}' has no usable glyphs.";
                return null;
            }

            var loaded = new LoadedFont
            {
                Id = id,
                Data = data,
                Hash = Sha256Hex(data),
                Coverage = coverage
            };

            loadedFonts[id] = loaded;
            return loaded;
        }

        /// <summary>Returns the font bytes of a .ttf, .otf or .fontbundle file.</summary>
        private static byte[] LoadFontFile(string path, out string error)
        {
            error = null;
            string fileName = Path.GetFileName(path);

            try
            {
                if (!File.Exists(path))
                {
                    error = $"'{fileName}' is missing.";
                    return null;
                }

                var info = new FileInfo(path);
                if (info.Length < 12 || info.Length > MaxFontFileBytes)
                {
                    error = $"'{fileName}' is not a usable font file.";
                    return null;
                }

                byte[] file = File.ReadAllBytes(path);
                byte[] font;

                if (path.EndsWith(BundleExtension, StringComparison.OrdinalIgnoreCase))
                {
                    string reason;
                    font = UnityFsFont.Extract(file, out reason);
                    if (font == null)
                    {
                        error = $"'{fileName}': {reason}";
                        return null;
                    }
                }
                else
                {
                    font = file;
                }

                if (!SfntFile.LooksLikeFont(font))
                {
                    error = $"'{fileName}' is not a TrueType or OpenType font.";
                    return null;
                }

                Log.Message($"[Arabic Support] Loaded font {fileName}.");
                return font;
            }
            catch (Exception ex)
            {
                error = $"Failed to load '{fileName}': {ex.Message}";
                return null;
            }
        }

        /// <summary>Lowercase hexadecimal SHA-256 of data.</summary>
        private static string Sha256Hex(byte[] data)
        {
            const string digits = "0123456789abcdef";

            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                var chars = new char[hash.Length * 2];

                for (int i = 0; i < hash.Length; i++)
                {
                    chars[2 * i] = digits[hash[i] >> 4];
                    chars[2 * i + 1] = digits[hash[i] & 15];
                }

                return new string(chars);
            }
        }
    }
}
#endif
