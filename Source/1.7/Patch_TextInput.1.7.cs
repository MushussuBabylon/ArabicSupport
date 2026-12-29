#if V1_7
namespace ArabicSupport.Patches
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Text.RegularExpressions;
    using ArabicSupport.Caching;
    using ArabicSupport.Settings;
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using UnityEngine;
    using Verse;

    /// <summary>Makes typing Arabic work in the game's text fields.</summary>
    public static class TextInputCore
    {
        /// <summary>Converts Arabic-Indic digits to 0-9.</summary>
        private const bool ConvertArabicIndicDigits = true;

        private const int MaxFailures = 3;

        /// <summary>Per-call state handed from the prefix to the postfix.</summary>
        public struct InputState
        {
            public bool Outer;          // this call is the outermost patched call
            public string Original;     // text as the caller passed it in (set on key events only)
            public bool Handled;        // this patch produced the final text itself
            public bool Changed;        // ... and it differs from Original
            public bool HasAnchor;      // the visual index of the edit is known
            public int Anchor;
            public bool Inserted;       // a character was inserted by the game
            public int MaxLength;       // limit of the field (0 = none)
            public string Raw;          // the text as the caller passed it in, when it was converted for display
            public string Converted;    // ... and what the field was given instead

            /// <summary>The character typed, used when no editor object was found.</summary>
            public char Typed;
            public char Pending;        // the letter or digit to add at the logical end (0 = none)
            public char Substituted;    // what the game received instead (the isolated form), or the same character
            public bool PendingBackspace;
        }

        private static int depth;
        private static bool loggedFirstKey;
        private static bool loggedRenormalizeFailure;
        private static bool disabled;
        private static bool conversionFailed;
        private static bool editorBroken;
        private static bool editorByGetState;
        private static int failures;
        private static readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>True when the text field method can be patched.</summary>
        public static bool CanPatch(string label, MethodBase method, string[] parameterNames)
        {
            string problem = null;
            if (method == null)
            {
                problem = "was not found in this game version";
            }
            else
            {
                ParameterInfo[] parameters = method.GetParameters();
                for (int i = 0; i < parameterNames.Length; i++)
                {
                    if (i >= parameters.Length || parameters[i].Name != parameterNames[i])
                    {
                        problem = "has different parameter names in this game version";
                        break;
                    }
                }
            }

            if (problem == null) return true;

            if (warned.Add(label))
                Log.Warning("[Arabic Support] " + label + " " + problem + ": Arabic typing is not available for it.");
            return false;
        }

        public static void Prefix(Rect rect, ref string text, int maxLength, Regex validator, bool readOnly,
            out InputState state)
        {
            state = default(InputState);
            state.Outer = depth == 0;
            depth++;

            if (!state.Outer) return;

            string raw = text;
            ConvertReadingOrderText(ref text);
            if (!ReferenceEquals(raw, text))
            {
                state.Raw = raw;
                state.Converted = text;
            }

            if (readOnly || disabled) return;

            try
            {
                PrefixGate(rect, ref text, maxLength, validator, ref state);
            }
            catch (Exception ex)
            {
                Fail("prefix", ex);
            }
        }

        /// <summary>Converts Arabic the game put into a field in reading order.</summary>
        private static void ConvertReadingOrderText(ref string text)
        {
            if (conversionFailed || string.IsNullOrEmpty(text) || !ArabicDetector.ContainsArabic(text)) return;

            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.textInputFix) return;

            if (!UnityData.IsInMainThread) return;

            try
            {
                text = FieldTextCache.Get(text);
            }
            catch (Exception ex)
            {
                conversionFailed = true;
                Log.ErrorOnce("[Arabic Support] Converting text for a text field failed: " + ex, 102783476);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PrefixGate(Rect rect, ref string text, int maxLength, Regex validator,
            ref InputState state)
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.KeyDown) return;

            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.textInputFix) return;

            state.MaxLength = maxLength;
            PrefixImpl(e, rect, ref text, maxLength, validator, ref state);
        }

        public static void Postfix(Rect rect, ref string result, InputState state)
        {
            if (state.Outer && state.Raw != null && string.Equals(result, state.Converted, StringComparison.Ordinal))
                result = state.Raw;

            if (!state.Outer || state.Original == null || disabled) return;

            try
            {
                PostfixImpl(rect, ref result, state);
            }
            catch (Exception ex)
            {
                Fail("postfix", ex);
            }
        }

        public static void Finalizer()
        {
            if (depth > 0) depth--;
        }

        private static void Fail(string where, Exception ex)
        {
            failures++;
            Log.ErrorOnce("[Arabic Support] Text input (" + where + ") failed: " + ex, 102783470 + (where == "prefix" ? 0 : 4));

            if (failures >= MaxFailures && !disabled)
            {
                disabled = true;
                Log.Warning("[Arabic Support] Text input handling failed " + failures + " times and is switched off for this session. " +
                            "The game's own text fields keep working. Please report the first error above.");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PostfixImpl(Rect rect, ref string result, InputState state)
        {
            if (state.Handled)
            {
                if (state.Changed) MarkChanged();
                return;
            }

            string original = state.Original;

            if (result == null || result == original) return;
            if (!ArabicDetector.ContainsArabic(result) && !ArabicDetector.ContainsArabic(original)) return;

            object ed = FindEditor(rect, result);
            int editorCaret = 0;
            bool editorSelection = false;
            bool hasEditor = ed != null && ReadEditor(ed, out editorCaret, out editorSelection);

            if (state.Pending != '\0' || state.PendingBackspace)
            {
                string completed;
                int completedCaret;
                if (TryComplete(original, result, state, out completed, out completedCaret))
                {
                    if (hasEditor) WriteEditor(ed, completed, completedCaret);
                    result = completed;
                    return;
                }
            }

            int anchor;
            if (state.HasAnchor) anchor = state.Anchor;
            else if (hasEditor && result.Length == original.Length + 1) anchor = editorCaret - 1;
            else anchor = ArabicText.CommonPrefixLength(original, result);

            bool inserted = state.Inserted || result.Length > original.Length;

            string fixedText;
            int caret;
            if (!ArabicText.TryRenormalize(original, result, anchor, inserted, out fixedText, out caret))
            {
                if (!loggedRenormalizeFailure)
                {
                    loggedRenormalizeFailure = true;
                    Log.Warning("[Arabic Support] Text input: could not safely re-shape an edit " +
                                "(unusual mix of Arabic, digits and Latin). The text was left as typed.");
                }
                return;
            }

            result = fixedText;
            if (hasEditor) WriteEditor(ed, fixedText, caret);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PrefixImpl(Event e, Rect rect, ref string text, int maxLength, Regex validator,
            ref InputState state)
        {
            string current = text ?? string.Empty;

            state.Original = current;

            bool command, control, alt;
            ReadModifiers(e, out command, out control, out alt);

            char ch = e.character;
            bool typedChar = ch >= ' ' && ch != (char)127 && !command && !(control && !alt);
            bool deleteKey = !typedChar &&
                             (e.keyCode == KeyCode.Backspace || e.keyCode == KeyCode.Delete) &&
                             !control && !alt && !command;

            if (!typedChar && !deleteKey) return;

            object ed = FindEditor(rect, current);
            int caret = 0;
            bool selection = false;
            if (ed != null && !ReadEditor(ed, out caret, out selection)) ed = null;

            if (ed == null)
            {
                HandleWithoutEditor(e, current, ch, typedChar, ref state);
                return;
            }

            if (typedChar)
            {
                HandleTypedChar(e, ed, caret, selection, ref text, current, ch, maxLength, validator, ref state);
                return;
            }

            HandleDelete(e, ed, caret, selection, ref text, current, ref state);
        }

        private static void HandleWithoutEditor(Event e, string text, char ch, bool typedChar, ref InputState state)
        {
            bool textHasArabic = ArabicDetector.ContainsArabic(text);

            if (!typedChar)
            {
                if (e.keyCode == KeyCode.Backspace && textHasArabic && text.IndexOf('\n') < 0)
                    state.PendingBackspace = true;
                return;
            }

            state.Typed = ch;

            if (ConvertArabicIndicDigits && IsArabicIndicDigit(ch))
            {
                ch = ToAsciiDigit(ch);
                SetCharacter(e, ch);
            }

            bool arabicLetter = ArabicShaper.IsShapeableBase(ch);

            if (!arabicLetter && !textHasArabic)
                return;

            if (arabicLetter) LogFirstArabicKey(ch);

            state.Pending = ch;
            state.Substituted = ch;

            char isolated;
            if (arabicLetter && ArabicShaper.TryGetIsolated(ch, out isolated))
            {
                SetCharacter(e, isolated);
                state.Substituted = isolated;
            }

            state.Inserted = true;
        }

        /// <summary>Fixes the field text after the game has added or removed a character.</summary>
        private static bool TryComplete(string original, string result, InputState state,
            out string completed, out int caret)
        {
            completed = null;
            caret = 0;

            if (original.IndexOf('\n') >= 0 || result.IndexOf('\n') >= 0) return false;

            bool originalHasArabic = ArabicDetector.ContainsArabic(original);

            if (state.Pending != '\0')
            {
                if (!IsSingleInsertion(original, result, state)) return false;

                string logical;
                if (!originalHasArabic)
                {
                    logical = original;
                }
                else
                {
                    if (!ArabicText.IsOrderConsistent(original)) return false;
                    logical = ArabicText.ToLogical(original);
                }

                string visual;
                int visualCaret;
                if (!ArabicText.TryBuildVisual(logical + state.Pending, out visual, out visualCaret)) return false;
                if (state.MaxLength > 0 && visual.Length > state.MaxLength) return false;

                completed = visual;
                caret = visualCaret;
                return true;
            }

            if (!originalHasArabic || !IsSingleDeletion(original, result)) return false;
            if (!ArabicText.IsOrderConsistent(original)) return false;

            string all = ArabicText.ToLogical(original);
            if (all.Length == 0) return false;

            string shorter;
            int shorterCaret;
            if (!ArabicText.TryBuildVisual(all.Substring(0, all.Length - 1), out shorter, out shorterCaret)) return false;

            completed = shorter;
            caret = shorterCaret;
            return true;
        }

        /// <summary>True when exactly one expected character was added.</summary>
        private static bool IsSingleInsertion(string original, string result, InputState state)
        {
            if (result.Length != original.Length + 1) return false;

            for (int k = 0; k <= original.Length; k++)
            {
                char c = result[k];
                if ((c == state.Substituted || c == state.Pending || c == state.Typed) &&
                    string.CompareOrdinal(result, k + 1, original, k, original.Length - k) == 0)
                    return true;

                if (k < original.Length && result[k] != original[k]) break;
            }

            return false;
        }

        /// <summary>True when result is original with exactly one character removed.</summary>
        private static bool IsSingleDeletion(string original, string result)
        {
            if (result.Length != original.Length - 1) return false;

            for (int k = 0; k < original.Length; k++)
            {
                if (string.CompareOrdinal(original, k + 1, result, k, result.Length - k) == 0)
                    return true;

                if (k < result.Length && original[k] != result[k]) break;
            }

            return false;
        }

        private static void HandleTypedChar(Event e, object ed, int caret, bool selection, ref string textArg,
            string text, char ch, int maxLength, Regex validator, ref InputState state)
        {
            if (ConvertArabicIndicDigits && IsArabicIndicDigit(ch))
            {
                ch = ToAsciiDigit(ch);
                SetCharacter(e, ch);
            }

            bool arabicLetter = ArabicShaper.IsShapeableBase(ch);

            if (!arabicLetter && !ArabicDetector.ContainsArabic(text))
                return;

            if (arabicLetter) LogFirstArabicKey(ch);

            bool latinPrefix = arabicLetter &&
                               caret == text.Length &&
                               !ArabicDetector.ContainsArabic(text);

            if (!selection &&
                text.IndexOf('\n') < 0 &&
                (latinPrefix || ArabicText.IsAtLogicalEnd(text, caret)) &&
                CanRender(ed, ch) &&
                TryAppend(e, ed, ref textArg, text, ch, latinPrefix, maxLength, validator, ref state))
            {
                return;
            }

            char isolated;
            if (arabicLetter && ArabicShaper.TryGetIsolated(ch, out isolated))
                SetCharacter(e, isolated);

            state.Inserted = true;
        }

        /// <summary>Adds one character at the logical end of the text.</summary>
        private static bool TryAppend(Event e, object ed, ref string textArg, string text, char ch,
            bool textIsLogical, int maxLength, Regex validator, ref InputState state)
        {
            string logical;
            if (textIsLogical)
            {
                logical = text;
            }
            else
            {
                if (!ArabicText.IsOrderConsistent(text)) return false;
                logical = ArabicText.ToLogical(text);
            }

            string visual;
            int caret;
            if (!ArabicText.TryBuildVisual(logical + ch, out visual, out caret))
                return false;

            if ((maxLength > 0 && visual.Length > maxLength) ||
                (validator != null && !validator.IsMatch(visual)))
            {
                e.Use();
                state.Handled = true;
                return true;
            }

            Apply(e, ed, ref textArg, visual, caret, ref state);
            return true;
        }

        private static void HandleDelete(Event e, object ed, int caret, bool selection, ref string textArg,
            string text, ref InputState state)
        {
            if (selection) return;
            if (text.IndexOf('\n') >= 0 || !ArabicDetector.ContainsArabic(text)) return;

            caret = Math.Max(0, Math.Min(caret, text.Length));
            bool backspace = e.keyCode == KeyCode.Backspace;

            if (ArabicText.IsAtLogicalEnd(text, caret))
            {
                if (!ArabicText.IsOrderConsistent(text)) return;

                if (!backspace)
                {
                    e.Use();
                    state.Handled = true;
                    return;
                }

                string logical = ArabicText.ToLogical(text);
                if (logical.Length == 0)
                {
                    e.Use();
                    state.Handled = true;
                    return;
                }

                string shorterVisual;
                int newCaret;
                if (ArabicText.TryBuildVisual(logical.Substring(0, logical.Length - 1), out shorterVisual, out newCaret))
                    Apply(e, ed, ref textArg, shorterVisual, newCaret, ref state);

                return;
            }

            int removeAt = backspace ? caret : caret - 1;
            if (removeAt < 0 || removeAt >= text.Length || !Bidi.IsStrongRtl(text[removeAt])) return;

            string shorter = text.Remove(removeAt, 1);

            textArg = shorter;
            WriteEditor(ed, shorter, removeAt);
            e.Use();

            state.HasAnchor = true;
            state.Anchor = removeAt;
        }

        private static void Apply(Event e, object ed, ref string textArg, string visual, int caret,
            ref InputState state)
        {
            textArg = visual;
            WriteEditor(ed, visual, caret);

            e.Use();

            state.Handled = true;
            state.Changed = true;
        }

        private static void LogFirstArabicKey(char ch)
        {
            if (loggedFirstKey) return;

            loggedFirstKey = true;
            Log.Message("[Arabic Support] Arabic key input detected (U+" + ((int)ch).ToString("X4") + "); text input handling is active.");
        }

        private static bool IsArabicIndicDigit(char c)
        {
            return (c >= (char)0x0660 && c <= (char)0x0669) || (c >= (char)0x06F0 && c <= (char)0x06F9);
        }

        private static char ToAsciiDigit(char c)
        {
            return (char)('0' + (c >= (char)0x06F0 ? c - 0x06F0 : c - 0x0660));
        }

        /// <summary>True when the font can draw the character.</summary>
        private static bool CanRender(object ed, char ch)
        {
            if (ed == null || ch < 128 || ArabicShaper.IsShapeableBase(ch)) return true;

            try
            {
                return EditorAccess.CanRender(ed, ch);
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>Changes the character of the key event, if the engine allows it.</summary>
        private static void SetCharacter(Event e, char c)
        {
            try
            {
                EventAccess.SetCharacter(e, c);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>The Ctrl, Alt and Command state of the key event.</summary>
        private static void ReadModifiers(Event e, out bool command, out bool control, out bool alt)
        {
            command = false;
            control = false;
            alt = false;

            try
            {
                EventAccess.ReadModifiers(e, out command, out control, out alt);
            }
            catch (Exception)
            {
                command = false;
                control = false;
                alt = false;
            }
        }

        /// <summary>Tells the game that a field changed.</summary>
        private static void MarkChanged()
        {
            try
            {
                EventAccess.MarkChanged();
            }
            catch (Exception)
            {
            }
        }

        /// <summary>Returns the text editor of the focused field.</summary>
        private static object FindEditor(Rect rect, string text)
        {
            if (editorBroken) return null;

            try
            {
                return EditorAccess.Find(rect, text, editorByGetState);
            }
            catch (MissingMemberException)
            {
                if (!editorByGetState)
                {
                    editorByGetState = true;
                    return FindEditor(rect, text);
                }

                editorBroken = true;
                return null;
            }
            catch (Exception)
            {
                editorBroken = true;
                return null;
            }
        }

        private static bool ReadEditor(object ed, out int caret, out bool selection)
        {
            caret = 0;
            selection = false;
            try
            {
                EditorAccess.Read(ed, out caret, out selection);
                return true;
            }
            catch (Exception)
            {
                editorBroken = true;
                return false;
            }
        }

        private static void WriteEditor(object ed, string text, int caret)
        {
            if (ed == null) return;

            try
            {
                EditorAccess.Write(ed, text, caret);
            }
            catch (Exception)
            {
                editorBroken = true;
            }
        }
    }

    /// <summary>Optional members of the key event.</summary>
    internal static class EventAccess
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetCharacter(Event e, char c)
        {
            e.character = c;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ReadModifiers(Event e, out bool command, out bool control, out bool alt)
        {
            command = e.command;
            control = e.control;
            alt = e.alt;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void MarkChanged()
        {
            GUI.changed = true;
        }
    }

    /// <summary>The only code that touches Unity's text editor.</summary>
    internal static class EditorAccess
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static object Find(Rect rect, string text, bool create)
        {
            int id = GUIUtility.keyboardControl;
            if (id == 0) return null;

            TextEditor ed = (create ? GetState(id) : QueryState(id)) as TextEditor;
            if (ed == null) return null;
            if (ed.text != text) return null;

            bool samePlace;
            try
            {
                samePlace = PlacementMatches(ed, rect, id);
            }
            catch (Exception)
            {
                samePlace = true;
            }

            return samePlace ? ed : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static object QueryState(int id)
        {
            return GUIUtility.QueryStateObject(typeof(TextEditor), id);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static object GetState(int id)
        {
            return GUIUtility.GetStateObject(typeof(TextEditor), id);
        }

        /// <summary>True when the editor is in the same place as the field.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PlacementMatches(TextEditor ed, Rect rect, int id)
        {
            if (ed.controlID != 0 && ed.controlID != id) return false;

            Rect p = ed.position;
            if (p.width > 0f && p.height > 0f)
            {
                Vector2 c = p.center;
                if (c.x < rect.xMin - 1f || c.x > rect.xMax + 1f || c.y < rect.yMin - 1f || c.y > rect.yMax + 1f)
                    return false;
            }

            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Read(object editor, out int caret, out bool selection)
        {
            TextEditor ed = (TextEditor)editor;
            caret = ed.cursorIndex;
            selection = ed.hasSelection;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Write(object editor, string text, int caret)
        {
            TextEditor ed = (TextEditor)editor;
            ed.text = text;
            ed.cursorIndex = caret;
            ed.selectIndex = caret;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool CanRender(object editor, char ch)
        {
            TextEditor ed = (TextEditor)editor;
            Font font = ed.style != null ? ed.style.font : null;
            return font == null || font.HasCharacter(ch);
        }
    }

    /// <summary>Applies TextInputCore to Widgets.TextField(Rect, string).</summary>
    [HarmonyPatch]
    public static class Patch_TextField
    {
        private static readonly Type[] Signature = { typeof(Rect), typeof(string) };

        public static MethodBase TargetMethod() => AccessTools.Method(typeof(Widgets), "TextField", Signature);

        public static bool Prepare() =>
            TextInputCore.CanPatch("Widgets.TextField(Rect, string)", TargetMethod(), new[] { "rect", "text" });

        public static void Prefix(Rect rect, ref string text, out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, 0, null, false, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer() => TextInputCore.Finalizer();
    }

    /// <summary>Applies TextInputCore to Widgets.TextField(Rect, string, int, Regex).</summary>
    [HarmonyPatch]
    public static class Patch_TextFieldLimited
    {
        private static readonly Type[] Signature = { typeof(Rect), typeof(string), typeof(int), typeof(Regex) };

        public static MethodBase TargetMethod() => AccessTools.Method(typeof(Widgets), "TextField", Signature);

        public static bool Prepare() =>
            TextInputCore.CanPatch("Widgets.TextField(Rect, string, int, Regex)", TargetMethod(),
                new[] { "rect", "text", "maxLength", "inputValidator" });

        public static void Prefix(Rect rect, ref string text, int maxLength, Regex inputValidator,
            out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, maxLength, inputValidator, false, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer() => TextInputCore.Finalizer();
    }

    /// <summary>Applies TextInputCore to Widgets.TextArea(Rect, string, bool).</summary>
    [HarmonyPatch]
    public static class Patch_TextArea
    {
        private static readonly Type[] Signature = { typeof(Rect), typeof(string), typeof(bool) };

        public static MethodBase TargetMethod() => AccessTools.Method(typeof(Widgets), "TextArea", Signature);

        public static bool Prepare() =>
            TextInputCore.CanPatch("Widgets.TextArea(Rect, string, bool)", TargetMethod(), new[] { "rect", "text", "readOnly" });

        public static void Prefix(Rect rect, ref string text, bool readOnly, out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, 0, null, readOnly, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer() => TextInputCore.Finalizer();
    }
}
#endif
