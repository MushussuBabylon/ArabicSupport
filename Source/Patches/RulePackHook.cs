#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using ArabicSupport.Core;
    using ArabicSupport.Settings;
    using HarmonyLib;
    using Verse;

    /// <summary>Runs RulePackOrder before the game reads a rule pack.</summary>
    internal static class RulePackHook
    {
        private const BindingFlags Declared =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>How often a pack that could not be classified yet is looked at again.</summary>
        private const int MaxUndecidedLooks = 8;

        /// <summary>State of one rule pack.</summary>
        private sealed class PackState
        {
            public string[] Snapshot;
            public bool Done;
            public int UndecidedLooks;
        }

        private static readonly ConditionalWeakTable<object, PackState> States = new ConditionalWeakTable<object, PackState>();

        private static FieldInfo ruleStrings;
        private static bool failed;
        private static bool reported;

        /// <summary>Patches the rule pack class.</summary>
        public static void Install(Harmony harmony)
        {
            try
            {
                Type pack = FindRulePack();
                if (pack == null)
                {
                    Warn("the game has no RulePack class");
                    return;
                }

                ruleStrings = FindRuleStrings(pack);
                if (ruleStrings == null)
                {
                    Warn(pack.FullName + " has no list of rule strings");
                    return;
                }

                List<MethodInfo> targets = FindTargets(pack);
                if (targets.Count == 0)
                {
                    Warn(pack.FullName + " has no method that hands out its rules");
                    return;
                }

                var prefix = new HarmonyMethod(typeof(RulePackHook).GetMethod(nameof(Prefix), BindingFlags.Public | BindingFlags.Static));
                var names = new List<string>();

                foreach (MethodInfo target in targets)
                {
                    harmony.Patch(target, prefix: prefix);
                    names.Add(target.Name);
                }

                Log.Message("[Arabic Support] Rule packs of a raw translation are written in reading order (" +
                            pack.FullName + ": " + string.Join(", ", names.ToArray()) + ").");
            }
            catch (Exception ex)
            {
                Warn(ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void Warn(string reason)
        {
            Log.Warning("[Arabic Support] Rules written in drawn order are not put into reading order: " + reason +
                        ". A raw translation may join the pieces of such a rule in the wrong order.");
        }

        private static Type FindRulePack()
        {
            Type type = AccessTools.TypeByName("Verse.RulePack");
            if (type != null)
                return type;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (Type candidate in types)
                {
                    if (candidate != null && candidate.Name == "RulePack" && candidate.IsClass)
                        return candidate;
                }
            }

            return null;
        }

        /// <summary>The list of rule strings: "rulesStrings", or the only list of strings the class has.</summary>
        private static FieldInfo FindRuleStrings(Type pack)
        {
            FieldInfo named = pack.GetField("rulesStrings", Declared);
            if (named != null && named.FieldType == typeof(List<string>))
                return named;

            FieldInfo only = null;
            foreach (FieldInfo field in pack.GetFields(Declared))
            {
                if (field.FieldType != typeof(List<string>))
                    continue;

                if (only != null)
                    return null;

                only = field;
            }

            return only;
        }

        /// <summary>The methods without parameters that return the rules (a list of Rule) or prepare them.</summary>
        private static List<MethodInfo> FindTargets(Type pack)
        {
            var targets = new List<MethodInfo>();

            foreach (MethodInfo method in pack.GetMethods(Declared))
            {
                if (method.IsAbstract || method.ContainsGenericParameters || method.GetParameters().Length != 0)
                    continue;

                bool hands = IsRuleCollection(method.ReturnType);
                bool prepares = method.ReturnType == typeof(void) &&
                                (method.Name == "Init" || method.Name == "ResolveReferences" || method.Name == "PostLoad");

                if (hands || prepares)
                    targets.Add(method);
            }

            return targets;
        }

        private static bool IsRuleCollection(Type type)
        {
            if (!type.IsGenericType)
                return false;

            Type[] arguments = type.GetGenericArguments();
            return arguments.Length == 1 && arguments[0].Name == "Rule";
        }

        /// <summary>The prefix on the methods of the rule pack.</summary>
        public static void Prefix(object __instance)
        {
            if (failed || __instance == null)
                return;

            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.rulesInReadingOrder)
                return;

            try
            {
                // Before this pack is counted: a reload may not have been noticed yet.
                KeyedHook.CheckForLanguageReload();
                Rewrite(__instance);
            }
            catch (Exception ex)
            {
                failed = true;
                Log.ErrorOnce("[Arabic Support] Putting the rules of a rule pack into reading order failed: " + ex, 102783478);
            }
        }

        private static void Rewrite(object pack)
        {
            var strings = ruleStrings.GetValue(pack) as List<string>;
            if (strings == null || strings.Count == 0)
                return;

            PackState state = States.GetOrCreateValue(pack);
            if (state.Done && Unchanged(state.Snapshot, strings))
                return;

            int changed = RulePackOrder.Rewrite(strings, out bool decided);

            if (decided || ++state.UndecidedLooks > MaxUndecidedLooks)
            {
                state.Snapshot = strings.ToArray();
                state.Done = true;
            }

            if (changed == 0)
                return;

            if (!reported)
            {
                reported = true;
                Log.Message("[Arabic Support] The first rule pack of a raw translation was written in reading order (" +
                            changed + (changed == 1 ? " rule)." : " rules)."));
            }
        }

        private static bool Unchanged(string[] snapshot, List<string> strings)
        {
            if (snapshot == null || snapshot.Length != strings.Count)
                return false;

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!ReferenceEquals(snapshot[i], strings[i]))
                    return false;
            }

            return true;
        }
    }
}
#endif
