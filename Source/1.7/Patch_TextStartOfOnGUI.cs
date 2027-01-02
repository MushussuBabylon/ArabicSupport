#if V1_7
namespace ArabicSupport.Patches
{
    using System;
    using System.Reflection;
    using ArabicSupport.Fonts;
    using HarmonyLib;
    using Verse;

    /// <summary>Second hook that lets FontManager swap fonts.</summary>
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
                return null;
            }
        }

        public static void Postfix()
        {
            try
            {
                Patch_RootOnGUI.FlushDeferredLog();
                FontManager.OnGUITick();
                KeyedHook.TryRun();
                EngineTextHook.TryInstall();
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Font update failed: {ex}", 102783461);
            }
        }
    }
}
#endif
