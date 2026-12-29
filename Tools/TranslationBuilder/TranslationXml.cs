namespace ArabicSupport.Translation
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>Processes the text values of XML translation files.</summary>
    public static class TranslationXml
    {
        /// <summary>Matches a log rule that starts with a space.</summary>
        private static readonly Regex SpaceAfterArrow =
            JsRegex.Create(@"^[^\u0600-\u06FF\u0590-\u05FF\uFE70-\uFEFF\uFB50-\uFDFF]*?->§s");

        /// <summary>Processes every text value of an XML translation file.</summary>
        public static string ProcessXml(string xml, TranslationOptions options = null)
        {
            if (xml == null)
                throw new ArgumentNullException("xml");

            var fileOptions = new TranslationOptions
            {
                LogRules = TranslationText.DefinesLogEntries(xml),
                ArabicKeywords = options != null ? options.ArabicKeywords : null,
                MirrorAtEveryLevel = options != null && options.MirrorAtEveryLevel,
            };

            List<Leaf> leaves = FindLeaves(xml);
            if (leaves.Count == 0)
                return xml;

            var result = new StringBuilder(xml.Length + 64);
            int copied = 0;

            foreach (Leaf leaf in leaves)
            {
                string text = JsText.Trim(leaf.Text);
                string processed = TranslationText.ProcessText(text, fileOptions);
                bool keepLeadingSpace = fileOptions.LogRules && SpaceAfterArrow.IsMatch(text);
                string value = keepLeadingSpace ? JsText.TrimStart(processed) : JsText.Trim(processed);

                result.Append(xml, copied, leaf.Start - copied);
                AppendEscaped(result, value);
                copied = leaf.End;
            }

            result.Append(xml, copied, xml.Length - copied);
            return result.ToString();
        }

        /// <summary>Rewrites the rules and strings of an XML file into reading order.</summary>
        public static string ToReadingOrderRules(string xml, TranslationOptions options = null)
        {
            if (xml == null)
                throw new ArgumentNullException("xml");

            var fileOptions = new TranslationOptions
            {
                LogRules = TranslationText.DefinesLogEntries(xml),
                ArabicKeywords = options != null ? options.ArabicKeywords : null,
            };

            var result = new StringBuilder(xml.Length + 64);
            int copied = 0;

            foreach (Leaf leaf in FindLeaves(xml))
            {
                string text = JsText.Trim(leaf.Text);
                string rewritten = TranslationText.ToReadingOrderRule(text, fileOptions);
                if (string.Equals(rewritten, text, StringComparison.Ordinal))
                    rewritten = TranslationText.ToReadingOrderPhrase(text, fileOptions);

                if (string.Equals(rewritten, text, StringComparison.Ordinal))
                    continue;

                result.Append(xml, copied, leaf.Start - copied);
                AppendEscaped(result, rewritten);
                copied = leaf.End;
            }

            if (copied == 0)
                return xml;

            result.Append(xml, copied, xml.Length - copied);
            return result.ToString();
        }

        /// <summary>One XML element that holds only text.</summary>
        private sealed class Leaf
        {
            public int Start;       // first character of the element content
            public int End;         // the "<" of the end tag
            public string Text;     // decoded text (entities resolved, CDATA included, comments left out)
        }

        /// <summary>An open XML element while reading.</summary>
        private sealed class Frame
        {
            public string Name;
            public int ContentStart;
            public bool HasChildNode;     // any child at all (text, CDATA, comment, processing instruction, element)
            public bool HasElementChild;
            public StringBuilder Text = new StringBuilder();
        }

        private static FormatException Error(string message, int position)
        {
            return new FormatException("XML is not well-formed: " + message + " (at character " + position.ToString(CultureInfo.InvariantCulture) + ")");
        }

        private static bool IsXmlSpace(char c)
        {
            return c == ' ' || c == '\t' || c == '\n' || c == '\r';
        }

        private static bool IsNameStart(char c)
        {
            return char.IsLetter(c) || c == '_' || c == ':';
        }

        private static bool IsNameChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_' || c == ':' || c == '-' || c == '.' || c == '\u00B7';
        }

        private static List<Leaf> FindLeaves(string xml)
        {
            var leaves = new List<Leaf>();
            var stack = new Stack<Frame>();
            bool rootSeen = false;
            int i = 0;
            int n = xml.Length;

            if (n > 0 && xml[0] == '\uFEFF')
                i = 1;

            while (i < n)
            {
                if (xml[i] != '<')
                {
                    int end = xml.IndexOf('<', i);
                    if (end < 0)
                        end = n;

                    if (stack.Count == 0)
                    {
                        for (int k = i; k < end; k++)
                        {
                            if (!IsXmlSpace(xml[k]))
                                throw Error("text outside of the root element", k);
                        }
                    }
                    else
                    {
                        Frame top = stack.Peek();
                        top.HasChildNode = true;
                        DecodeText(xml, i, end, top.Text);
                    }

                    i = end;
                    continue;
                }

                if (string.CompareOrdinal(xml, i, "<!--", 0, 4) == 0)
                {
                    int end = xml.IndexOf("-->", i + 4, StringComparison.Ordinal);
                    if (end < 0)
                        throw Error("unterminated comment", i);

                    if (stack.Count > 0)
                        stack.Peek().HasChildNode = true;
                    i = end + 3;
                }
                else if (string.CompareOrdinal(xml, i, "<![CDATA[", 0, 9) == 0)
                {
                    int end = xml.IndexOf("]]>", i + 9, StringComparison.Ordinal);
                    if (end < 0)
                        throw Error("unterminated CDATA section", i);
                    if (stack.Count == 0)
                        throw Error("CDATA outside of the root element", i);

                    Frame top = stack.Peek();
                    top.HasChildNode = true;
                    top.Text.Append(xml, i + 9, end - (i + 9));
                    i = end + 3;
                }
                else if (string.CompareOrdinal(xml, i, "<?", 0, 2) == 0)
                {
                    int end = xml.IndexOf("?>", i + 2, StringComparison.Ordinal);
                    if (end < 0)
                        throw Error("unterminated processing instruction", i);

                    if (stack.Count > 0)
                        stack.Peek().HasChildNode = true;
                    i = end + 2;
                }
                else if (string.CompareOrdinal(xml, i, "<!", 0, 2) == 0)
                {
                    i = SkipDeclaration(xml, i);
                }
                else if (string.CompareOrdinal(xml, i, "</", 0, 2) == 0)
                {
                    int p = i + 2;
                    int nameEnd = ReadName(xml, p);
                    if (nameEnd == p)
                        throw Error("end tag without a name", i);

                    string name = xml.Substring(p, nameEnd - p);
                    while (nameEnd < n && IsXmlSpace(xml[nameEnd]))
                        nameEnd++;
                    if (nameEnd >= n || xml[nameEnd] != '>')
                        throw Error("end tag </" + name + " is not closed", i);

                    if (stack.Count == 0)
                        throw Error("unexpected end tag </" + name + ">", i);

                    Frame frame = stack.Pop();
                    if (!string.Equals(frame.Name, name, StringComparison.Ordinal))
                        throw Error("end tag </" + name + "> does not match <" + frame.Name + ">", i);

                    if (!frame.HasElementChild && frame.HasChildNode && frame.Text.Length > 0)
                        leaves.Add(new Leaf { Start = frame.ContentStart, End = i, Text = frame.Text.ToString() });

                    i = nameEnd + 1;
                }
                else
                {
                    int p = i + 1;
                    int nameEnd = ReadName(xml, p);
                    if (nameEnd == p)
                        throw Error("'<' is not followed by a name", i);

                    string name = xml.Substring(p, nameEnd - p);
                    bool selfClosing;
                    int tagEnd = ReadAttributes(xml, nameEnd, name, out selfClosing);

                    if (stack.Count == 0)
                    {
                        if (rootSeen)
                            throw Error("more than one root element", i);
                        rootSeen = true;
                    }
                    else
                    {
                        Frame parent = stack.Peek();
                        parent.HasChildNode = true;
                        parent.HasElementChild = true;
                    }

                    if (!selfClosing)
                        stack.Push(new Frame { Name = name, ContentStart = tagEnd });

                    i = tagEnd;
                }
            }

            if (stack.Count > 0)
                throw Error("<" + stack.Peek().Name + "> is not closed", n);
            if (!rootSeen)
                throw Error("no root element", 0);

            return leaves;
        }

        private static int ReadName(string xml, int p)
        {
            if (p >= xml.Length || !IsNameStart(xml[p]))
                return p;

            int q = p + 1;
            while (q < xml.Length && IsNameChar(xml[q]))
                q++;
            return q;
        }

        /// <summary>Reads the attributes of a start tag.</summary>
        private static int ReadAttributes(string xml, int p, string element, out bool selfClosing)
        {
            int n = xml.Length;
            selfClosing = false;

            while (true)
            {
                int start = p;
                while (p < n && IsXmlSpace(xml[p]))
                    p++;

                if (p >= n)
                    throw Error("start tag <" + element + " is not closed", start);

                if (xml[p] == '>')
                    return p + 1;

                if (xml[p] == '/')
                {
                    if (p + 1 >= n || xml[p + 1] != '>')
                        throw Error("'/' in the start tag <" + element + "> is not followed by '>'", p);
                    selfClosing = true;
                    return p + 2;
                }

                if (p == start)
                    throw Error("attributes of <" + element + "> must be separated by spaces", p);

                int nameEnd = ReadName(xml, p);
                if (nameEnd == p)
                    throw Error("bad attribute in <" + element + ">", p);

                p = nameEnd;
                while (p < n && IsXmlSpace(xml[p]))
                    p++;
                if (p >= n || xml[p] != '=')
                    throw Error("attribute without a value in <" + element + ">", p);

                p++;
                while (p < n && IsXmlSpace(xml[p]))
                    p++;
                if (p >= n || (xml[p] != '"' && xml[p] != '\''))
                    throw Error("attribute value without quotes in <" + element + ">", p);

                int close = xml.IndexOf(xml[p], p + 1);
                if (close < 0)
                    throw Error("unterminated attribute value in <" + element + ">", p);

                p = close + 1;
            }
        }

        /// <summary>Skips a &lt;!DOCTYPE&gt; declaration.</summary>
        private static int SkipDeclaration(string xml, int i)
        {
            int depth = 0;
            for (int p = i + 2; p < xml.Length; p++)
            {
                char c = xml[p];
                if (c == '[') depth++;
                else if (c == ']') depth--;
                else if (c == '>' && depth <= 0) return p + 1;
            }
            throw Error("unterminated declaration", i);
        }

        /// <summary>Matches an XML entity.</summary>
        private static int EntityEnd(string s, int amp, int limit)
        {
            int p = amp + 1;
            if (p < limit && s[p] == '#')
                p++;

            int wordStart = p;
            while (p < limit && ((s[p] >= 'a' && s[p] <= 'z') || (s[p] >= 'A' && s[p] <= 'Z') || (s[p] >= '0' && s[p] <= '9') || s[p] == '_'))
                p++;

            if (p == wordStart)
                return amp;

            if (p < limit && s[p] == ';')
                p++;
            return p;
        }

        /// <summary>Appends XML text with entities and line breaks resolved.</summary>
        private static void DecodeText(string s, int from, int to, StringBuilder into)
        {
            int i = from;
            while (i < to)
            {
                char c = s[i];

                if (c == '\r')
                {
                    into.Append('\n');
                    i += (i + 1 < to && s[i + 1] == '\n') ? 2 : 1;
                }
                else if (c == '&')
                {
                    int end = EntityEnd(s, i, to);
                    if (end == i)
                    {
                        into.Append('&');
                        i++;
                        continue;
                    }

                    string body = s.Substring(i + 1, end - i - 1);
                    if (body.EndsWith(";", StringComparison.Ordinal))
                        body = body.Substring(0, body.Length - 1);
                    else
                        throw Error("entity &" + body + " has no ';'", i);

                    switch (body)
                    {
                        case "lt": into.Append('<'); break;
                        case "gt": into.Append('>'); break;
                        case "amp": into.Append('&'); break;
                        case "quot": into.Append('"'); break;
                        case "apos": into.Append('\''); break;
                        default:
                            into.Append(DecodeNumericEntity(body, i));
                            break;
                    }

                    i = end;
                }
                else
                {
                    into.Append(c);
                    i++;
                }
            }
        }

        private static string DecodeNumericEntity(string body, int position)
        {
            int code;
            bool ok = false;

            if (body.Length > 2 && (body[0] == '#') && (body[1] == 'x' || body[1] == 'X'))
                ok = int.TryParse(body.Substring(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code);
            else if (body.Length > 1 && body[0] == '#')
                ok = int.TryParse(body.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out code);
            else
                code = -1;

            if (!ok || code < 0 || code > 0x10FFFF || (code >= 0xD800 && code <= 0xDFFF))
                throw Error("unknown entity &" + body + ";", position);

            return char.ConvertFromUtf32(code);
        }

        private static void AppendEscaped(StringBuilder into, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                switch (c)
                {
                    case '&': into.Append("&amp;"); break;
                    case '<': into.Append("&lt;"); break;
                    case '>': into.Append("&gt;"); break;
                    default: into.Append(c); break;
                }
            }
        }
    }
}
