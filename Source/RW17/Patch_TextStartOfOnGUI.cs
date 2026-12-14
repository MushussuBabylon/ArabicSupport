using System;
using System.Reflection;
using ArabicSupport.Fonts;
using HarmonyLib;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// RimWorld 1.7 build only. A second hook, next to Patch_RootOnGUI, that gives
    /// FontManager a chance to swap fonts: the end of Text.StartOfOnGUI, where the
    /// engine's GUI backend is ready.
    ///
    /// Either hook is sufficient. FontManager.OnGUITick returns immediately when
    /// nothing is pending, so running from both is free, and a hook whose target
    /// does not exist in the installed game version is skipped silently (Prepare).
    /// </summary>
    [HarmonyPatch]
    public static class Patch_TextStartOfOnGUI
    {
        public static bool Prepare()
        {
            return TargetMethod() != null;
        }

        public static MethodBase TargetMethod()
        {
            try
            {
                return AccessTools.Method(typeof(Text), "StartOfOnGUI");
            }
            catch (Exception)
            {
                return null;                       // missing or ambiguous: skip this hook
            }
        }

        public static void Postfix()
        {
            try
            {
                FontManager.OnGUITick();
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Font update failed: {ex}", 102783461);
            }
        }
    }
}
