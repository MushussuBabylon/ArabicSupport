namespace ArabicSupport.TextInput
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using ArabicSupport.Core;

    /// <summary>Shapes and reorders text that has rich-text tags.</summary>
    internal static class TaggedReorder
    {
        /// <summary>One tag pair of the string: the markers that stand for its two halves.</summary>
        private sealed class Span
        {
            public string Name;
            public string OpenText;
            public char OpenMarker;
            public char CloseMarker;
        }

        private static readonly Span[] NoSpans = new Span[0];

        /// <summary>Shapes and reorders a paragraph and puts its tags back.</summary>
        public static bool TryNormalize(string text, int paragraphLevel, IList<string> placeholders, out string visual)
        {
            visual = null;

            if (string.IsNullOrEmpty(text) || placeholders == null || placeholders.Count == 0)
                return false;

            if (!HasTag(text, placeholders))
                return false;

            var plain = new StringBuilder(text.Length);
            var spansOfChar = new List<Span[]>(text.Length);
            var open = new List<Span>();
            Span[] current = NoSpans;
            int pairs = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (PlaceholderProtector.TryGetPlaceholder(c, placeholders, out string token) &&
                    TryReadTag(token, out string name, out bool closing))
                {
                    if (!closing)
                    {
                        open.Add(new Span { Name = name, OpenText = token, OpenMarker = c });
                        pairs++;
                    }
                    else
                    {
                        int index = open.Count - 1;
                        while (index >= 0 && !string.Equals(open[index].Name, name, StringComparison.Ordinal))
                            index--;

                        if (index < 0)
                            return false;

                        open[index].CloseMarker = c;
                        open.RemoveAt(index);
                    }

                    current = open.Count == 0 ? NoSpans : open.ToArray();
                    continue;
                }

                plain.Append(c);
                spansOfChar.Add(current);
            }

            if (pairs == 0 || open.Count != 0)
                return false;

            string shaped = ArabicShaper.Shape(plain.ToString(), out int[] logicalToShaped);
            string reordered = UnicodeBidi.Reorder(shaped, paragraphLevel, out int[] order, true);

            var spansOfShaped = new Span[shaped.Length][];
            for (int i = logicalToShaped.Length - 1; i >= 0; i--)
                spansOfShaped[logicalToShaped[i]] = spansOfChar[i];

            var sb = new StringBuilder(reordered.Length + 8 * pairs);
            Span[] written = NoSpans;

            for (int k = 0; k < reordered.Length; k++)
            {
                Span[] wanted = spansOfShaped[order[k]] ?? NoSpans;
                int shared = SharedCount(written, wanted);

                for (int j = written.Length - 1; j >= shared; j--)
                    sb.Append(written[j].CloseMarker);

                for (int j = shared; j < wanted.Length; j++)
                    sb.Append(wanted[j].OpenMarker);

                sb.Append(reordered[k]);
                written = wanted;
            }

            for (int j = written.Length - 1; j >= 0; j--)
                sb.Append(written[j].CloseMarker);

            visual = sb.ToString();
            return true;
        }

        /// <summary>True when the text holds at least one opening tag that has a partner.</summary>
        private static bool HasTag(string text, IList<string> placeholders)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (PlaceholderProtector.TryGetPlaceholder(text[i], placeholders, out string token) &&
                    TryReadTag(token, out _, out bool closing) && !closing)
                    return true;
            }

            return false;
        }

        /// <summary>Reads a placeholder as a tag that has a partner: "&lt;name ...&gt;" or "&lt;/name&gt;".</summary>
        private static bool TryReadTag(string token, out string name, out bool closing)
        {
            name = null;
            closing = false;

            if (token == null || token.Length < 3 || token[0] != '<' || token[token.Length - 1] != '>')
                return false;

            if (token[token.Length - 2] == '/' && token[1] != '/')
                return false;

            closing = token[1] == '/';
            name = PlaceholderProtector.GetTagName(token, closing);

            return name.Length > 0;
        }

        /// <summary>How many tags at the start of both lists are the same tag.</summary>
        private static int SharedCount(Span[] a, Span[] b)
        {
            if (ReferenceEquals(a, b))
                return a.Length;

            int n = Math.Min(a.Length, b.Length);
            int i = 0;

            while (i < n && string.Equals(a[i].OpenText, b[i].OpenText, StringComparison.Ordinal))
                i++;

            return i;
        }
    }
}
