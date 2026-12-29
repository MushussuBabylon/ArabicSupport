namespace ArabicSupport.TextInput
{
    using System.Text;
    using ArabicSupport.Core;

    /// <summary>The form in which a text field holds Arabic.</summary>
    public static class FieldText
    {
        /// <summary>True when the text holds Arabic in reading order.</summary>
        public static bool IsReadingOrder(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            TextWorld world = DisplayText.Classify(text);

            if (world == TextWorld.Logical)
                return true;

            return world == TextWorld.Mixed && DisplayText.Classify(DisplayText.ToReadingOrder(text)) == TextWorld.Logical;
        }

        /// <summary>Converts reading-order Arabic into the form a text field holds.</summary>
        public static bool TryConvert(string text, out string visual, out int caret)
        {
            visual = text;
            caret = 0;

            if (!IsReadingOrder(text))
                return false;

            string reading = DisplayText.ToReadingOrder(text);

            if (reading.IndexOf('\n') < 0)
            {
                if (!TryConvertLine(reading, out string single, out int singleCaret))
                    return false;

                visual = single;
                caret = singleCaret;
                return visual != text;
            }

            string[] lines = reading.Split('\n');
            var result = new StringBuilder(reading.Length);

            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                    result.Append('\n');

                string line = lines[i];

                if (DisplayText.Classify(line) != TextWorld.Logical)
                {
                    result.Append(line);
                    continue;
                }

                if (!TryConvertLine(line, out string converted, out _))
                {
                    visual = text;
                    return false;
                }

                result.Append(converted);
            }

            visual = result.ToString();
            caret = visual.Length;
            return visual != text;
        }

        /// <summary>One line of reading-order text.</summary>
        private static bool TryConvertLine(string line, out string visual, out int caret)
        {
            visual = line;
            caret = 0;

            PlaceholderProtector.ProtectedText protectedLine = PlaceholderProtector.Protect(line);

            if (protectedLine.Placeholders == null || protectedLine.Placeholders.Count == 0)
                return ArabicText.TryBuildVisual(line, out visual, out caret);

            string normalized = DisplayText.Normalize(protectedLine.Text, out _, protectedLine.Placeholders);
            visual = PlaceholderProtector.Restore(normalized, protectedLine.Placeholders);
            caret = visual.Length;
            return true;
        }
    }
}
