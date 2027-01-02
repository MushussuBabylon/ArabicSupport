#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using ArabicSupport.Core;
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

        /// <summary>
        /// Writes log messages queued while drawing. Writing them during
        /// drawing changes the list the developer log window is reading, and
        /// the game throws "Collection was modified".
        /// </summary>
        internal static void FlushDeferredLog()
        {
            foreach (DeferredLogEntry entry in DeferredLog.Shared.Drain())
            {
                switch (entry.Kind)
                {
                    case DeferredLogKind.Warning:
                        Log.Warning(entry.Message);
                        break;
                    case DeferredLogKind.ErrorOnce:
                        Log.ErrorOnce(entry.Message, entry.ErrorOnceId);
                        break;
                    default:
                        Log.Message(entry.Message);
                        break;
                }
            }
        }

        public static void Prefix()
        {
            try
            {
                FlushDeferredLog();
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
