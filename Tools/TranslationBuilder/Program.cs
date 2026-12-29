namespace ArabicSupport.TranslationBuilder
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using ArabicSupport.Translation;

    /// <summary>Command line: builds translation files.</summary>
    internal static class Program
    {
        private static int Main(string[] args) => Run(args);

        private static int Run(string[] args)
        {
            bool mirrorAllBrackets = false;
            bool readingOrderRules = false;
            var paths = new List<string>();

            foreach (string arg in args)
            {
                if (arg == "--mirror-all-brackets")
                    mirrorAllBrackets = true;
                else if (arg == "--reading-order-rules")
                    readingOrderRules = true;
                else if (arg == "-h" || arg == "--help")
                    return Usage(0);
                else
                    paths.Add(arg);
            }

            if (paths.Count != 2 || (mirrorAllBrackets && readingOrderRules))
                return Usage(2);

            string input = Path.GetFullPath(paths[0]);
            string output = Path.GetFullPath(paths[1]);

            if (!File.Exists(input) && !Directory.Exists(input))
            {
                Console.Error.WriteLine("Not a file or a folder: " + input);
                return 2;
            }

            if (string.Equals(input.TrimEnd(Path.DirectorySeparatorChar), output.TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal))
            {
                Console.Error.WriteLine("The output must not be the input.");
                return 2;
            }

            var failures = new List<string>();
            var counts = new TranslationCounts();
            TranslationInput kind = TranslationFiles.Build(input, output, failures, counts, mirrorAllBrackets, readingOrderRules);

            switch (kind)
            {
                case TranslationInput.Packs:
                    Console.WriteLine("input: a folder of packs (" + string.Join(", ", RuleKeywords.FindPacks(input)) + ")");
                    break;
                case TranslationInput.Folder:
                    Console.WriteLine("input: one folder, built with the same layout");
                    break;
                default:
                    Console.WriteLine("input: one file");
                    break;
            }

            Console.WriteLine("files changed: " + counts.Changed + " (xml " + counts.Xml + ", txt " + counts.Text + "), copied as they are: " + counts.Copied);

            if (counts.Changed == 0 && failures.Count == 0 && readingOrderRules)
                Console.WriteLine("Nothing needed processing: no rule written in drawn order was found.");
            else if (counts.Changed == 0 && failures.Count == 0)
                Console.WriteLine("Nothing needed processing: no .xml or .txt file with Arabic letters was found.");

            foreach (string failure in failures)
                Console.Error.WriteLine("not processed: " + failure);

            return failures.Count == 0 ? 0 : 1;
        }

        private static int Usage(int code)
        {
            Console.WriteLine("<input> <output> [--mirror-all-brackets | --reading-order-rules]");
            Console.WriteLine();
            Console.WriteLine("  Turns a translation written in logical order (plain Arabic letters) into the visual-order");
            Console.WriteLine("  files the game draws. <input> can be:");
            Console.WriteLine("    - a folder of packs (<pack>/Keyed, <pack>/DefInjected, <pack>/Strings, ...): the rules of all");
            Console.WriteLine("      packs are read first, then every pack is written to <output>/<pack>");
            Console.WriteLine("    - any other folder (one language folder, or only a Strings folder): written to <output>");
            Console.WriteLine("      with the same layout");
            Console.WriteLine("    - one .xml or .txt file: written to <output> (a new file name, or a folder)");
            Console.WriteLine("  Files without Arabic letters, and every other kind of file, are copied as they are.");
            Console.WriteLine("  A txt line that starts with // is a comment and stays as written.");
            Console.WriteLine();
            Console.WriteLine("  --mirror-all-brackets   mirror every bracket of a line, instead of only the brackets");
            Console.WriteLine("                          inside right-to-left runs (Unicode rule L4)");
            Console.WriteLine("  --reading-order-rules   for a mod that shapes and reorders at run time: shape and reorder");
            Console.WriteLine("                          nothing, only write the rules and strings that are in drawn order");
            Console.WriteLine("                          (\"r_ideoName->[keyDeity] [creed]\", \"{0} {1}\") in reading order");
            Console.WriteLine("                          (\"r_ideoName->[creed] [keyDeity]\", \"{1} {0}\"). Run it once on the");
            Console.WriteLine("                          drawn-order source: running it on its own output turns them around again.");
            return code;
        }
    }
}
