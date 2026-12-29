#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using ArabicSupport.Fonts;
    using HarmonyLib;
    using Verse;

    /// <summary>Lets FontManager swap fonts at the start of every frame.</summary>
    [HarmonyPatch(typeof(Root), "OnGUI")]
    public static class Patch_RootOnGUI
    {
#if V1_7
        /// <summary>Skips this patch when Root.OnGUI does not exist.</summary>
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
                KeyedHook.TryRun();
#if V1_7
                EngineTextHook.TryInstall();
#endif
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Font update failed: {ex}", 102783461);
            }
        }
    }
}
#endif
