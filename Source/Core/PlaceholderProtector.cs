using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ArabicSupport.Core
{
    /// <summary>
    /// Protects placeholders and rich-text tags from being split by shaping, reordering
    /// and word wrapping.
    ///
    /// Each placeholder (a {0} token, a tag such as a color tag, a [bracketed] or
    /// (*...) marker, "->") is replaced by one private-use character from U+E000 on
    /// and restored after wrapping. Tags are protected individually rather than as a
    /// whole span, because a formatted span can itself wrap across several lines; the
    /// open-tag state is therefore tracked per line and re-applied where a line starts
    /// and ends (see AdvanceTagState and WrapLineWithTagState).
    /// </summary>
    public static class PlaceholderProtector
    {
        private static readonly Regex PlaceholderRegex = new Regex(
            @"\{+[^{}]*\}+|<.*?>|\(\*.*?\)|\(/.*?\)|->|\[.*?\]",
            RegexOptions.Compiled
        );

        // Markers occupy U+E000-U+E3FF. U+E400-U+EE6F is reserved for the pre-placed
        // harakat glyphs of the mod's fonts (see HarakatMapper).
        private const char MarkerBase = '\uE000';
        private const char MarkerEnd = '\uE3FF';

        private const int MaxMarkerCount =
            MarkerEnd - MarkerBase + 1;

        private static readonly char[] TriggerChars =
        {
            '<', '{', '(', '['
        };

        private static readonly List<string> EmptyPlaceholders =
            new List<string>(0);

        private static readonly List<OpenTag> EmptyTagState =
            new List<OpenTag>(0);

        /// <summary>Text with its placeholders replaced by markers, plus the replaced strings in marker order.</summary>
        public struct ProtectedText
        {
            public string Text;
            public List<string> Placeholders;
        }

        /// <summary>A rich-text tag that has been opened and not yet closed.</summary>
        public struct OpenTag
        {
            public string Name;
            public string OpenText;
        }

        /// <summary>
        /// Replaces every placeholder in <paramref name="line"/> with a marker. Text that
        /// contains none is returned as is. Placeholders beyond the marker range stay in place.
        /// </summary>
        public static ProtectedText Protect(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return new ProtectedText
                {
                    Text = line ?? string.Empty,
                    Placeholders = EmptyPlaceholders
                };
            }

            bool mayContainPlaceholder =
                line.IndexOfAny(TriggerChars) != -1 ||
                line.IndexOf("->", StringComparison.Ordinal) != -1;

            if (!mayContainPlaceholder)
            {
                return new ProtectedText
                {
                    Text = line,
                    Placeholders = EmptyPlaceholders
                };
            }

            var placeholders = new List<string>();
            int markerIndex = 0;

            string protectedLine = PlaceholderRegex.Replace(
                line,
                match =>
                {
                    if (markerIndex >= MaxMarkerCount)
                        return match.Value;

                    placeholders.Add(match.Value);
                    char marker = (char)(MarkerBase + markerIndex);
                    markerIndex++;
                    return marker.ToString();
                }
            );

            return new ProtectedText
            {
                Text = protectedLine,
                Placeholders = placeholders
            };
        }

        /// <summary>Replaces every marker with the placeholder it stands for.</summary>
        public static string Restore(string text, List<string> placeholders)
        {
            if (string.IsNullOrEmpty(text))
                return text ?? string.Empty;

            if (placeholders == null || placeholders.Count == 0)
                return text;

            int maxMarkerExclusive = MarkerBase + placeholders.Count;
            bool hasMarker = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= MarkerBase && c < maxMarkerExclusive)
                {
                    hasMarker = true;
                    break;
                }
            }

            if (!hasMarker)
                return text;

            var sb = new StringBuilder(text.Length);

            foreach (char c in text)
            {
                if (c >= MarkerBase && c < maxMarkerExclusive)
                    sb.Append(placeholders[c - MarkerBase]);
                else
                    sb.Append(c);
            }

            return sb.ToString();
        }

        /// <summary>
        /// Restores placeholders for width measurement. Rich-text tags are dropped
        /// because they have no visible width.
        /// </summary>
        public static string RestoreForMeasurement(string text, List<string> placeholders)
        {
            if (string.IsNullOrEmpty(text))
                return text ?? string.Empty;

            if (placeholders == null || placeholders.Count == 0)
                return text;

            int maxMarkerExclusive = MarkerBase + placeholders.Count;

            // Most words contain no marker, so skip the rebuild for them.
            bool hasMarker = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= MarkerBase && c < maxMarkerExclusive)
                {
                    hasMarker = true;
                    break;
                }
            }

            if (!hasMarker)
                return text;

            var sb = new StringBuilder(text.Length);

            foreach (char c in text)
            {
                int index = c - MarkerBase;

                if (index < 0 || index >= placeholders.Count)
                {
                    sb.Append(c);
                    continue;
                }

                string original = placeholders[index];

                if (!IsTag(original))
                    sb.Append(original);
            }

            return sb.ToString();
        }

        public static bool IsTag(string token)
        {
            return token != null && token.Length > 1 && token[0] == '<';
        }

        public static bool IsClosingTag(string token)
        {
            return token != null && token.Length > 2 && token[0] == '<' && token[1] == '/';
        }

        public static string GetTagName(string token, bool closing)
        {
            if (string.IsNullOrEmpty(token))
                return string.Empty;

            int i = closing ? 2 : 1;
            int start = i;

            while (i < token.Length && char.IsLetterOrDigit(token[i]))
                i++;

            return i > start ? token.Substring(start, i - start) : string.Empty;
        }

        /// <summary>The tag state at the start of a text: no tag is open. Shared instance; do not modify.</summary>
        public static List<OpenTag> EmptyState()
        {
            return EmptyTagState;
        }

        /// <summary>
        /// Returns the open-tag stack after <paramref name="protectedChunk"/>: opening
        /// tags are pushed and closing tags pop the matching entry. The input stack is
        /// never modified; it is returned itself when the chunk changes nothing.
        /// </summary>
        public static List<OpenTag> AdvanceTagState(
            List<OpenTag> stack,
            string protectedChunk,
            List<string> placeholders)
        {
            if (stack == null)
                stack = EmptyTagState;

            if (string.IsNullOrEmpty(protectedChunk) || placeholders == null || placeholders.Count == 0)
                return stack;

            List<OpenTag> next = null;

            foreach (char c in protectedChunk)
            {
                int index = c - MarkerBase;
                if (index < 0 || index >= placeholders.Count)
                    continue;

                string original = placeholders[index];
                if (!IsTag(original))
                    continue;

                if (next == null)
                    next = new List<OpenTag>(stack);

                if (IsClosingTag(original))
                {
                    string name = GetTagName(original, true);

                    for (int i = next.Count - 1; i >= 0; i--)
                    {
                        if (next[i].Name == name)
                        {
                            next.RemoveAt(i);
                            break;
                        }
                    }
                }
                else
                {
                    string name = GetTagName(original, false);

                    if (!string.IsNullOrEmpty(name))
                    {
                        next.Add(new OpenTag { Name = name, OpenText = original });
                    }
                }
            }

            return next ?? stack;
        }

        /// <summary>
        /// Makes one wrapped line a well-formed rich-text fragment: re-opens the tags that
        /// were open when the line starts and closes those still open when it ends.
        /// </summary>
        public static string WrapLineWithTagState(
            string restoredLine,
            List<OpenTag> entering,
            List<OpenTag> exiting)
        {
            entering = entering ?? EmptyTagState;
            exiting = exiting ?? EmptyTagState;

            if (entering.Count == 0 && exiting.Count == 0)
                return restoredLine;

            var sb = new StringBuilder((restoredLine?.Length ?? 0) + 64);

            for (int i = 0; i < entering.Count; i++)
                sb.Append(entering[i].OpenText);

            sb.Append(restoredLine);

            for (int i = exiting.Count - 1; i >= 0; i--)
            {
                sb.Append("</");
                sb.Append(exiting[i].Name);
                sb.Append('>');
            }

            return sb.ToString();
        }
    }
}
