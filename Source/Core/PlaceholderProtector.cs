namespace ArabicSupport.Core
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>Protects placeholders and tags during shaping, ordering and wrapping.</summary>
    public static class PlaceholderProtector
    {
        private static readonly Regex PlaceholderRegex = new Regex(
            @"\{+[^{}]*\}+|<.*?>|\(\*.*?\)|\(/.*?\)|->|\[.*?\]",
            RegexOptions.Compiled
        );

        /// <summary>Markers occupy U+E000-U+E3FF.</summary>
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

        /// <summary>Text with markers, plus the strings they replaced.</summary>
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

        /// <summary>Replaces every placeholder in line with a marker.</summary>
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

        /// <summary>Looks up the placeholder that marker stands for.</summary>
        public static bool TryGetPlaceholder(char marker, IList<string> placeholders, out string placeholder)
        {
            int index = marker - MarkerBase;

            if (placeholders != null && index >= 0 && index < placeholders.Count)
            {
                placeholder = placeholders[index];
                return true;
            }

            placeholder = null;
            return false;
        }

        /// <summary>Returns the length of the placeholder at this index, or 0.</summary>
        public static int PlaceholderLengthAt(string text, int index)
        {
            if (text == null || index < 0 || index >= text.Length)
                return 0;

            switch (text[index])
            {
                case '{':
                {
                    int i = index;
                    while (i < text.Length && text[i] == '{') i++;
                    while (i < text.Length && text[i] != '{' && text[i] != '}') i++;
                    if (i >= text.Length || text[i] != '}') return 0;
                    while (i < text.Length && text[i] == '}') i++;
                    return i - index;
                }

                case '<':
                    return LengthUpTo(text, index, 1, '>');

                case '[':
                    return LengthUpTo(text, index, 1, ']');

                case '(':
                    if (index + 1 < text.Length && (text[index + 1] == '*' || text[index + 1] == '/'))
                        return LengthUpTo(text, index, 2, ')');
                    return 0;

                case '-':
                    return index + 1 < text.Length && text[index + 1] == '>' ? 2 : 0;

                default:
                    return 0;
            }
        }

        /// <summary>Returns the length up to the closing character, or 0.</summary>
        private static int LengthUpTo(string text, int index, int openLength, char close)
        {
            for (int i = index + openLength; i < text.Length; i++)
            {
                if (text[i] == '\n') return 0;
                if (text[i] == close) return i - index + 1;
            }

            return 0;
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

        /// <summary>Restores placeholders for width measurement.</summary>
        public static string RestoreForMeasurement(string text, List<string> placeholders)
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

        /// <summary>The tag state at the start of a text: no tag is open.</summary>
        public static List<OpenTag> EmptyState()
        {
            return EmptyTagState;
        }

        /// <summary>Updates the list of open tags after a piece of text.</summary>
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

        /// <summary>Reopens and closes tags so a wrapped line is valid.</summary>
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
