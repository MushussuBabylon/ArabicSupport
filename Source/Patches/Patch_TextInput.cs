#if !V1_7 && !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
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

        /// <summary>Per-call state handed from the prefix to the postfix.</summary>
        public struct InputState
        {
            public bool Outer;          // this call is the outermost patched call
            public string Original;     // text as the caller passed it in (set on key events only)
            public bool Handled;        // this patch produced the final text itself
            public bool Changed;        // ... and it differs from Original
            public bool HasAnchor;      // the visual index of the edit is known
            public int Anchor;
            public bool Inserted;       // a character was inserted by Unity
            public string Raw;          // the text as the caller passed it in, when it was converted for display
            public string Converted;    // ... and what the field was given instead
        }

        private static int depth;
        private static bool loggedFirstKey;
        private static bool loggedRenormalizeFailure;
        private static bool conversionFailed;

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

            if (readOnly) return;

            Event e = Event.current;
            if (e == null || e.type != EventType.KeyDown) return;

            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.textInputFix) return;

            try
            {
                PrefixImpl(e, rect, ref text, maxLength, validator, ref state);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Text input (prefix) failed: {ex}", 102783470);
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
                Log.ErrorOnce($"[Arabic Support] Converting text for a text field failed: {ex}", 102783476);
            }
        }

        public static void Postfix(Rect rect, ref string result, InputState state)
        {
            if (state.Outer && state.Raw != null && string.Equals(result, state.Converted, StringComparison.Ordinal))
                result = state.Raw;

            if (!state.Outer || state.Original == null) return;

            try
            {
                PostfixImpl(rect, ref result, state);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Text input (postfix) failed: {ex}", 102783474);
            }
        }

        public static void Finalizer()
        {
            if (depth > 0) depth--;
        }

        private static void PostfixImpl(Rect rect, ref string result, InputState state)
        {
            if (state.Handled)
            {
                if (state.Changed) GUI.changed = true;
                return;
            }

            string original = state.Original;

            if (result == null || result == original) return;
            if (!ArabicDetector.ContainsArabic(result) && !ArabicDetector.ContainsArabic(original)) return;

            TextEditor ed = FindEditor(rect, result);

            int anchor;
            if (state.HasAnchor) anchor = state.Anchor;
            else if (ed != null && result.Length == original.Length + 1) anchor = ed.cursorIndex - 1;
            else anchor = ArabicText.CommonPrefixLength(original, result);

            bool inserted = state.Inserted || result.Length > original.Length;

            if (!ArabicText.TryRenormalize(original, result, anchor, inserted, out string fixedText, out int caret))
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

            if (ed != null)
            {
                ed.text = fixedText;
                ed.cursorIndex = caret;
                ed.selectIndex = caret;
            }
        }

        private static void PrefixImpl(Event e, Rect rect, ref string text, int maxLength, Regex validator,
            ref InputState state)
        {
            string current = text ?? string.Empty;

            state.Original = current;

            char ch = e.character;
            bool typedChar = ch >= ' ' && ch != '\u007F' && !e.command && !(e.control && !e.alt);
            bool deleteKey = !typedChar &&
                             (e.keyCode == KeyCode.Backspace || e.keyCode == KeyCode.Delete) &&
                             !e.control && !e.alt && !e.command;

            if (!typedChar && !deleteKey) return;

            TextEditor ed = FindEditor(rect, current);

            if (typedChar)
            {
                HandleTypedChar(e, ed, ref text, current, ch, maxLength, validator, ref state);
                return;
            }

            HandleDelete(e, ed, ref text, current, ref state);
        }

        private static void HandleTypedChar(Event e, TextEditor ed, ref string textArg, string text, char ch,
            int maxLength, Regex validator, ref InputState state)
        {
            if (ConvertArabicIndicDigits && IsArabicIndicDigit(ch))
            {
                ch = ToAsciiDigit(ch);
                e.character = ch;
            }

            bool arabicLetter = ArabicShaper.IsShapeableBase(ch);

            if (!arabicLetter && !ArabicDetector.ContainsArabic(text))
                return;

            if (arabicLetter && !loggedFirstKey)
            {
                loggedFirstKey = true;
                Log.Message($"[Arabic Support] Arabic key input detected (U+{(int)ch:X4}); text input handling is active.");
            }

            bool latinPrefix = arabicLetter && ed != null &&
                               ed.cursorIndex == text.Length &&
                               !ArabicDetector.ContainsArabic(text);

            if (ed != null &&
                !ed.hasSelection &&
                text.IndexOf('\n') < 0 &&
                (latinPrefix || ArabicText.IsAtLogicalEnd(text, ed.cursorIndex)) &&
                CanRender(ed, ch) &&
                TryAppend(e, ed, ref textArg, text, ch, latinPrefix, maxLength, validator, ref state))
            {
                return;
            }

            if (arabicLetter && ArabicShaper.TryGetIsolated(ch, out char isolated))
                e.character = isolated;

            state.Inserted = true;
        }

        /// <summary>Adds one character at the logical end of the text.</summary>
        private static bool TryAppend(Event e, TextEditor ed, ref string textArg, string text, char ch,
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

            if (!ArabicText.TryBuildVisual(logical + ch, out string visual, out int caret))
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

        private static void HandleDelete(Event e, TextEditor ed, ref string textArg, string text,
            ref InputState state)
        {
            if (ed == null || ed.hasSelection) return;
            if (text.IndexOf('\n') >= 0 || !ArabicDetector.ContainsArabic(text)) return;

            int caret = Math.Max(0, Math.Min(ed.cursorIndex, text.Length));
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

                if (ArabicText.TryBuildVisual(logical.Substring(0, logical.Length - 1), out string shorterVisual, out int newCaret))
                    Apply(e, ed, ref textArg, shorterVisual, newCaret, ref state);

                return;
            }

            int removeAt = backspace ? caret : caret - 1;
            if (removeAt < 0 || removeAt >= text.Length || !Bidi.IsStrongRtl(text[removeAt])) return;

            string shorter = text.Remove(removeAt, 1);

            textArg = shorter;
            ed.text = shorter;
            ed.cursorIndex = removeAt;
            ed.selectIndex = removeAt;
            e.Use();

            state.HasAnchor = true;
            state.Anchor = removeAt;
        }

        private static void Apply(Event e, TextEditor ed, ref string textArg, string visual, int caret,
            ref InputState state)
        {
            textArg = visual;

            ed.text = visual;
            ed.cursorIndex = caret;
            ed.selectIndex = caret;

            e.Use();

            state.Handled = true;
            state.Changed = true;
        }

        private static bool IsArabicIndicDigit(char c)
        {
            return (c >= '\u0660' && c <= '\u0669') || (c >= '\u06F0' && c <= '\u06F9');
        }

        private static char ToAsciiDigit(char c)
        {
            return (char)('0' + (c >= '\u06F0' ? c - '\u06F0' : c - '\u0660'));
        }

        /// <summary>True when the font can draw the character.</summary>
        private static bool CanRender(TextEditor ed, char ch)
        {
            if (ch < 128 || ArabicShaper.IsShapeableBase(ch)) return true;

            Font font = ed.style != null ? ed.style.font : null;
            return font == null || font.HasCharacter(ch);
        }

        /// <summary>Returns the text editor of the focused field.</summary>
        private static TextEditor FindEditor(Rect rect, string text)
        {
            int id = GUIUtility.keyboardControl;
            if (id == 0) return null;

            if (!(GUIUtility.QueryStateObject(typeof(TextEditor), id) is TextEditor ed)) return null;
            if (ed.text != text) return null;
            if (ed.controlID != 0 && ed.controlID != id) return null;

            Rect p = ed.position;
            if (p.width > 0f && p.height > 0f)
            {
                Vector2 c = p.center;
                if (c.x < rect.xMin - 1f || c.x > rect.xMax + 1f || c.y < rect.yMin - 1f || c.y > rect.yMax + 1f)
                    return null;
            }

            return ed;
        }
    }

    /// <summary>Applies TextInputCore to Widgets.TextField(Rect, string).</summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.TextField), new[] { typeof(Rect), typeof(string) })]
    public static class Patch_TextField
    {
        public static void Prefix(Rect rect, ref string text, out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, 0, null, false, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer() => TextInputCore.Finalizer();
    }

    /// <summary>Applies TextInputCore to Widgets.TextField(Rect, string, int, Regex).</summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.TextField), new[] { typeof(Rect), typeof(string), typeof(int), typeof(Regex) })]
    public static class Patch_TextFieldLimited
    {
        public static void Prefix(Rect rect, ref string text, int maxLength, Regex inputValidator,
            out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, maxLength, inputValidator, false, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer() => TextInputCore.Finalizer();
    }

    /// <summary>Applies TextInputCore to Widgets.TextArea(Rect, string, bool).</summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.TextArea), new[] { typeof(Rect), typeof(string), typeof(bool) })]
    public static class Patch_TextArea
    {
        public static void Prefix(Rect rect, ref string text, bool readOnly, out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, 0, null, readOnly, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer() => TextInputCore.Finalizer();
    }
}
#endif
