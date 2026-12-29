namespace ArabicSupport.Translation
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;

    /// <summary>What a run did: the files it rewrote, by kind, and the files it copied unchanged.</summary>
    public sealed class TranslationCounts
    {
        public int Xml;
        public int Text;
        public int Copied;

        public int Changed
        {
            get { return Xml + Text; }
        }
    }

    /// <summary>The kind of input TranslationFiles.Build found.</summary>
    public enum TranslationInput
    {
        /// <summary>A folder of packs: every sub folder with a Keyed/ or DefInjected/ folder is one pack.</summary>
        Packs,

        /// <summary>A folder of files with no packs inside.</summary>
        Folder,

        /// <summary>A single file.</summary>
        File,
    }

    /// <summary>Processes translation files and folders.</summary>
    public static class TranslationFiles
    {
        /// <summary>Returns the processed content of a file, or null if unchanged.</summary>
        public static string ProcessFile(string path, string content, TranslationOptions options = null)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".xml" && ext != ".txt")
                return null;

            ISet<string> keywords = options != null ? options.ArabicKeywords : null;

            if (options != null && options.ReadingOrderRules)
            {
                if (ext != ".xml")
                    return null;

                string rewritten = TranslationXml.ToReadingOrderRules(content, options);
                return string.Equals(rewritten, content, StringComparison.Ordinal) ? null : rewritten;
            }

            if (!TranslationText.HasRtl(content) &&
                !(ext == ".xml" && keywords != null && TranslationText.DefinesNameRules(content, keywords)))
            {
                return null;
            }

            if (ext == ".xml")
                return TranslationXml.ProcessXml(content, options);

            return TranslationText.IsWordInfoFile(path)
                ? TranslationText.ProcessWordInfoText(content, options)
                : TranslationText.ProcessText(content, ForWordList(options));
        }

        /// <summary>Builds input into output and says which kind of input it was.</summary>
        public static TranslationInput Build(string input, string output, ICollection<string> failures, TranslationCounts counts, bool mirrorAtEveryLevel = false, bool readingOrderRules = false)
        {
            if (File.Exists(input))
            {
                var options = new TranslationOptions { MirrorAtEveryLevel = mirrorAtEveryLevel, ReadingOrderRules = readingOrderRules };
                string target = Directory.Exists(output) ? Path.Combine(output, Path.GetFileName(input)) : output;
                ProcessOne(input, Path.GetFileName(input), target, options, failures, counts);
                return TranslationInput.File;
            }

            if (RuleKeywords.FindPacks(input).Count > 0)
            {
                ProcessPacks(input, output, failures, counts, mirrorAtEveryLevel, readingOrderRules);
                return TranslationInput.Packs;
            }

            var folderOptions = new TranslationOptions
            {
                ArabicKeywords = RuleKeywords.Collect(new[] { input }),
                MirrorAtEveryLevel = mirrorAtEveryLevel,
                ReadingOrderRules = readingOrderRules,
            };

            ProcessTree(input, output, "", folderOptions, failures, counts);
            return TranslationInput.Folder;
        }

        /// <summary>Processes every pack of a translation folder.</summary>
        public static int ProcessPacks(string packsDir, string outDir, ICollection<string> failures, bool mirrorAtEveryLevel = false)
        {
            var counts = new TranslationCounts();
            ProcessPacks(packsDir, outDir, failures, counts, mirrorAtEveryLevel);
            return counts.Changed;
        }

        /// <summary>Processes every pack of a translation folder.</summary>
        public static void ProcessPacks(string packsDir, string outDir, ICollection<string> failures, TranslationCounts counts, bool mirrorAtEveryLevel = false, bool readingOrderRules = false)
        {
            var options = new TranslationOptions
            {
                ArabicKeywords = RuleKeywords.Collect(packsDir),
                MirrorAtEveryLevel = mirrorAtEveryLevel,
                ReadingOrderRules = readingOrderRules,
            };

            foreach (string pack in RuleKeywords.FindPacks(packsDir))
                ProcessTree(Path.Combine(packsDir, pack), Path.Combine(outDir, pack), pack, options, failures, counts);
        }

        /// <summary>The options for a word list: the same ones, plus "// comment" lines stay as written.</summary>
        private static TranslationOptions ForWordList(TranslationOptions options)
        {
            return new TranslationOptions
            {
                LogRules = options != null && options.LogRules,
                ArabicKeywords = options != null ? options.ArabicKeywords : null,
                MirrorAtEveryLevel = options != null && options.MirrorAtEveryLevel,
                KeepCommentLines = true,
            };
        }

        /// <summary>Writes every file of sourceDir to targetDir with the same layout.</summary>
        private static void ProcessTree(string sourceDir, string targetDir, string label, TranslationOptions options, ICollection<string> failures, TranslationCounts counts)
        {
            string[] files = Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);

            foreach (string file in files)
            {
                string relative = file.Substring(sourceDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string shown = label.Length > 0 ? label + "/" + relative : relative;
                ProcessOne(file, shown, Path.Combine(targetDir, relative), options, failures, counts);
            }
        }

        /// <summary>Writes one processed file, or copies it when unchanged.</summary>
        private static void ProcessOne(string file, string shown, string target, TranslationOptions options, ICollection<string> failures, TranslationCounts counts)
        {
            string directory = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string processed = null;
            string ext = Path.GetExtension(file).ToLowerInvariant();

            if (ext == ".xml" || ext == ".txt")
            {
                try
                {
                    processed = ProcessFile(file, new UTF8Encoding(false).GetString(File.ReadAllBytes(file)), options);
                }
                catch (FormatException e)
                {
                    if (failures != null)
                        failures.Add(shown + ": " + e.Message);
                }
            }

            if (processed == null)
            {
                File.Copy(file, target, true);
                counts.Copied++;
                return;
            }

            File.WriteAllText(target, processed, new UTF8Encoding(false));

            if (ext == ".xml")
                counts.Xml++;
            else
                counts.Text++;
        }
    }
}
