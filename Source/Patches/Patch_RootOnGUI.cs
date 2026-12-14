using System;
using ArabicSupport.Fonts;
using HarmonyLib;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Gives FontManager a safe moment to swap fonts: the start of every Root.OnGUI,
    /// on the main thread, before anything is drawn that frame. When no change is
    /// pending the cost is one bool check and one reference comparison.
    /// </summary>
    [HarmonyPatch(typeof(Root), "OnGUI")]
    public static class Patch_RootOnGUI
    {
#if RW17
        // RimWorld 1.7: skip this patch silently when Root.OnGUI does not exist;
        // Patch_TextStartOfOnGUI provides the same hook.
        public static bool Prepare()
        {
            try
            {
                return AccessTools.Method(typeof(Root), "OnGUI") != null;
            }
            catch (Exception)
            {
                return false;
            }
        }
#endif

        public static void Prefix()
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
