namespace ArabicSupport.Translation
{
    using System.Text.RegularExpressions;

    /// <summary>Regular expressions that behave like JavaScript's.</summary>
    internal static class JsRegex
    {
        private const string WhitespaceChars = @"\t\n\v\f\r \u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000\uFEFF";
        private const string LineTerminators = @"\n\r\u2028\u2029";

        /// <summary>Expands the §s, §S, §w and §. shorthands of a pattern.</summary>
        public static string Source(string pattern)
        {
            return pattern
                .Replace("§s", "[" + WhitespaceChars + "]")
                .Replace("§S", "[^" + WhitespaceChars + "]")
                .Replace("§w", WhitespaceChars)
                .Replace("§.", "[^" + LineTerminators + "]");
        }

        public static Regex Create(string pattern, RegexOptions extra = RegexOptions.None)
        {
            return new Regex(Source(pattern), RegexOptions.CultureInvariant | extra);
        }
    }

    /// <summary>String helpers that behave like JavaScript's.</summary>
    internal static class JsText
    {
        /// <summary>True for the characters JavaScript's trim() removes.</summary>
        public static bool IsWhiteSpace(char c)
        {
            switch (c)
            {
                case '\t':
                case '\n':
                case '\v':
                case '\f':
                case '\r':
                case ' ':
                case '\u00A0':
                case '\u1680':
                case '\u2028':
                case '\u2029':
                case '\u202F':
                case '\u205F':
                case '\u3000':
                case '\uFEFF':
                    return true;
                default:
                    return c >= '\u2000' && c <= '\u200A';
            }
        }

        public static string Trim(string s)
        {
            if (string.IsNullOrEmpty(s))
                return s;

            int start = 0;
            int end = s.Length;

            while (start < end && IsWhiteSpace(s[start]))
                start++;

            while (end > start && IsWhiteSpace(s[end - 1]))
                end--;

            return start == 0 && end == s.Length ? s : s.Substring(start, end - start);
        }

        public static string TrimStart(string s)
        {
            if (string.IsNullOrEmpty(s))
                return s;

            int start = 0;

            while (start < s.Length && IsWhiteSpace(s[start]))
                start++;

            return start == 0 ? s : s.Substring(start);
        }

        /// <summary>Ordinal StartsWith (string.StartsWith(string) is culture-sensitive).</summary>
        public static bool StartsWith(string s, string prefix)
        {
            return s.StartsWith(prefix, System.StringComparison.Ordinal);
        }

        private static readonly Regex XmlComment =
            new Regex(@"<!--.*?-->", RegexOptions.CultureInvariant | RegexOptions.Singleline);

        public static string RemoveXmlComments(string xml)
        {
            return string.IsNullOrEmpty(xml) ? xml : XmlComment.Replace(xml, "");
        }
    }
}
