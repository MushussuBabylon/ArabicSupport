#if V1_7
namespace ArabicSupport.Patches
{
    using System;
    using System.Reflection;
    using ArabicSupport.Core;
    using ArabicSupport.Fonts;
    using ArabicSupport.Settings;
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using UnityEngine;
    using Verse;

    /// <summary>Last resort for Arabic that reaches the engine without passing through the mod.</summary>
    internal static class EngineTextHook
    {
        /// <summary>Positions of the DrawText parameters.</summary>
        private const int RectIndex = 0;
        private const int TextIndex = 1;
        private const int AnchorIndex = 5;
        private const int WordWrapIndex = 6;

        /// <summary>Frames to wait for the backend before giving up (about a minute).</summary>
        private const int MaxFramesToWait = 3600;

        private static bool installed;
        private static bool gaveUp;
        private static bool failed;
        private static bool reportedFirst;
        private static int frames;

        /// <summary>How many wrapped texts are logged in developer mode.</summary>
        private const int MaxWrapReports = 6;
        private static int wrapReports;

        /// <summary>Installs the hook once the backend exists.</summary>
        public static void TryInstall()
        {
            if (installed || gaveUp)
                return;

            if (++frames > MaxFramesToWait)
            {
                GiveUp("the engine's GUI backend did not appear");
                return;
            }

            object backend = WaylithFonts.GetBackend();
            if (backend == null)
            {
                if (WaylithFonts.Problem != null)
                    GiveUp(WaylithFonts.Problem);
                return;
            }

            try
            {
                MethodInfo target = FindDrawText(backend.GetType());
                string problem = Check(target);
                if (problem != null)
                {
                    GiveUp(problem);
                    return;
                }

                var prefix = new HarmonyMethod(typeof(EngineTextHook).GetMethod(nameof(Prefix), BindingFlags.Public | BindingFlags.Static));
                new Harmony(HarmonyInit.HarmonyId + ".engine").Patch(target, prefix: prefix);

                installed = true;
                Log.Message("[Arabic Support] Text that reaches the engine unprocessed is now handled (" +
                            target.DeclaringType.FullName + ".DrawText).");
            }
            catch (Exception ex)
            {
                GiveUp(ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void GiveUp(string reason)
        {
            gaveUp = true;
            Log.Warning("[Arabic Support] The catch-all for unprocessed text is not available: " + reason +
                        ". Text drawn by routes other than Widgets.Label may show as separate letters.");
        }

        /// <summary>Finds the engine's DrawText method.</summary>
        private static MethodInfo FindDrawText(Type backendType)
        {
            foreach (Type contract in backendType.GetInterfaces())
            {
                if (contract.Name != "IGuiBackend")
                    continue;

                InterfaceMapping map = backendType.GetInterfaceMap(contract);
                for (int i = 0; i < map.InterfaceMethods.Length; i++)
                {
                    if (map.InterfaceMethods[i].Name == "DrawText")
                        return map.TargetMethods[i];
                }
            }

            return AccessTools.Method(backendType, "DrawText");
        }

        /// <summary>Null when the method has the parameters the prefix reads, otherwise what is different.</summary>
        private static string Check(MethodBase method)
        {
            if (method == null)
                return "the backend has no DrawText method";

            ParameterInfo[] parameters = method.GetParameters();
            if (parameters.Length <= WordWrapIndex)
                return "DrawText has " + parameters.Length + " parameters, fewer than expected";

            if (parameters[RectIndex].ParameterType != typeof(Rect) ||
                parameters[TextIndex].ParameterType != typeof(string) ||
                parameters[AnchorIndex].ParameterType != typeof(TextAnchor) ||
                parameters[WordWrapIndex].ParameterType != typeof(bool))
            {
                return "DrawText has other parameter types than expected";
            }

            return null;
        }

        /// <summary>The prefix on DrawText: (rect, text, ..., anchor, wordWrap, ...).</summary>
        public static void Prefix(Rect __0, ref string __1, ref TextAnchor __5, ref bool __6)
        {
            if (failed || string.IsNullOrEmpty(__1))
                return;

            if (!ArabicDetector.ContainsArabic(__1) || !HasUnjoinedLetter(__1))
                return;

            if (!UnityData.IsInMainThread)
                return;

            try
            {
                string processed = Process(__1, __0.width, __6, ref __5);
                if (processed == null)
                    return;

                // Never report our own log lines, and queue the reports:
                // writing to the log while drawing changes the list the
                // developer log window is reading.
                bool reportable = __1.IndexOf("[Arabic Support]", StringComparison.Ordinal) < 0;

                if (reportable && !reportedFirst)
                {
                    reportedFirst = true;
                    DeferredLog.Shared.EnqueueMessage("[Arabic Support] The engine hook processed text that had not been drawn through the mod: " +
                                (__1.Length > 60 ? __1.Substring(0, 60) + "..." : __1));
                }

                if (reportable && __6 && Prefs.DevMode && wrapReports < MaxWrapReports)
                {
                    wrapReports++;
                    DeferredLog.Shared.EnqueueMessage("[Arabic Support] The engine hook broke a text at width " + __0.width.ToString("0.#") +
                                " into " + LabelLayout.CountLines(processed) + " lines: " +
                                (__1.Length > 40 ? __1.Substring(0, 40) + "..." : __1));
                }

                __1 = processed;
                __6 = false;
            }
            catch (Exception ex)
            {
                failed = true;
                DeferredLog.Shared.EnqueueErrorOnce("[Arabic Support] Processing text in the engine hook failed: " + ex, 102783477);
            }
        }

        /// <summary>True when the text still has an unshaped Arabic letter.</summary>
        internal static bool HasUnjoinedLetter(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (ArabicShaper.IsShapeableBase(text[i]))
                    return true;
            }

            return false;
        }

        /// <summary>Returns the text and anchor to draw with.</summary>
        internal static string Process(string text, float width, bool wordWrap, ref TextAnchor anchor)
        {
            string processed = FullPipeline.ProcessKnownArabic(text, wordWrap ? width : 0f, Text.Font);
            if (processed == null)
                return null;

            anchor = AlignedAnchor(text, processed, width, wordWrap, anchor);
            return processed;
        }

        /// <summary>Right-aligns a wrapped right-to-left paragraph.</summary>
        private static TextAnchor AlignedAnchor(string original, string processed, float width, bool wordWrap, TextAnchor anchor)
        {
            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (!wordWrap || settings == null || !settings.rightAlignArabic)
                return anchor;

            TextAnchor flipped = Patch_LabelAlignment.Flip(anchor);
            if (flipped == anchor || LabelLayout.KeepsAnchors)
                return anchor;

            if (!DisplayText.IsRightToLeft(original))
                return anchor;

            int lines = LabelLayout.CountLines(processed);
            return LabelLayout.ShouldRightAlign(lines, width, settings.rightAlignArabic) ? flipped : anchor;
        }
    }
}
#endif
