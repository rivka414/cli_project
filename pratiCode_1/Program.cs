using System;
using System.CommandLine;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace pratiCode_1
{
    class Program
    {
        static async Task Main(string[] args)
        {
            // --- פקודת bundle ---
            var bundleCommand = new Command("bundle", "Bundle code files into one file");

            var languageOption = new Option<string[]>("--language", "Programming languages to include (e.g., cs, js, py). Use 'all' for all files.")
            { IsRequired = true, AllowMultipleArgumentsPerToken = true };
            languageOption.AddAlias("-l");

            var outputOption = new Option<FileInfo>("--output", "The output file for the bundle") { IsRequired = true };
            outputOption.AddAlias("-o");

            var noteOption = new Option<bool>("--note", "Include source file name and relative path as comments");
            noteOption.AddAlias("-n");

            var sortOption = new Option<string>("--sort", () => "name", "Sort files by 'name' or 'type' (default: name)");
            sortOption.AddAlias("-s");

            var removeEmptyLinesOption = new Option<bool>("--remove-empty-lines", "Remove empty lines from the source files");
            removeEmptyLinesOption.AddAlias("-r");

            var authorOption = new Option<string>("--author", "Name of the bundle author (will be written at top of file)");
            authorOption.AddAlias("-a");

            bundleCommand.AddOption(languageOption);
            bundleCommand.AddOption(outputOption);
            bundleCommand.AddOption(noteOption);
            bundleCommand.AddOption(sortOption);
            bundleCommand.AddOption(removeEmptyLinesOption);
            bundleCommand.AddOption(authorOption);

            bundleCommand.SetHandler((string[] languages, FileInfo output, bool note,
                                      string sort, bool removeEmptyLines, string author) =>
            {
                BundleFiles(languages, output, note, sort, removeEmptyLines, author);
            }, languageOption, outputOption, noteOption, sortOption, removeEmptyLinesOption, authorOption);

            // --- פקודת create-rsp ---
            var createRspCommand = new Command("create-rsp", "Create a response file for bundle command");
            createRspCommand.SetHandler(() =>
            {
                CreateRspFile();
            });

            var rootCommand = new RootCommand("Bundle CLI tool");
            rootCommand.AddCommand(bundleCommand);
            rootCommand.AddCommand(createRspCommand);

            await rootCommand.InvokeAsync(args);
        }

        static void BundleFiles(string[] languages, FileInfo output, bool note,
                                string sort, bool removeEmptyLines, string author)
        {
            try
            {
                // ולידציה
                if (languages.Length == 0) { Console.WriteLine("Error: At least one language must be specified."); return; }
                if (sort != "name" && sort != "type") { Console.WriteLine("Error: Sort must be 'name' or 'type'."); return; }

                string outputPath = Path.IsPathRooted(output.FullName)
                    ? output.FullName
                    : Path.Combine(Directory.GetCurrentDirectory(), output.FullName);

                // יצירת תיקיית הפלט אם לא קיימת
                string? dir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                var files = Directory.GetFiles(Directory.GetCurrentDirectory(), "*.*", SearchOption.AllDirectories)
                                     .Where(f => !f.Contains(Path.Combine("bin", "")) &&
                                                 !f.Contains(Path.Combine("obj", "")) &&
                                                 !f.Contains(Path.Combine("Debug", "")) &&
                                                 !f.Contains(Path.Combine("Release", "")))
                                     .ToArray();

                // סינון לפי שפות
                if (!(languages.Length == 1 && languages[0].ToLower() == "all"))
                {
                    files = files.Where(f =>
                        languages.Any(lang => f.EndsWith($".{lang}", StringComparison.OrdinalIgnoreCase))
                    ).ToArray();
                }

                // מיון לפי סוג או שם
                files = sort == "type"
                    ? files.OrderBy(f => Path.GetExtension(f)).ToArray()
                    : files.OrderBy(f => Path.GetFileName(f)).ToArray();

                using var writer = new StreamWriter(outputPath, false, Encoding.UTF8);

                if (!string.IsNullOrEmpty(author))
                {
                    writer.WriteLine($"// Author: {author}");
                    writer.WriteLine();
                }

                foreach (var file in files)
                {
                    if (note)
                    {
                        string relative = GetRelativePath(Directory.GetCurrentDirectory(), file);
                        writer.WriteLine($"// ===== {relative} =====");
                    }

                    var lines = File.ReadAllLines(file);
                    if (removeEmptyLines)
                        lines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();

                    foreach (var line in lines)
                        writer.WriteLine(line);

                    writer.WriteLine();
                }

                Console.WriteLine($"Bundled {files.Length} files into {outputPath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"error: {ex.Message}");
            }
        }

        static void CreateRspFile()
        {
            string[] languages;
            while (true)
            {
                Console.WriteLine("Enter language(s) (space-separated, or 'all'):");
                string input = Console.ReadLine() ?? "";
                languages = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (languages.Length > 0) break;
                Console.WriteLine("Error: You must enter at least one language.");
            }

            string output;
            while (true)
            {
                Console.WriteLine("Enter output filename:");
                output = Console.ReadLine() ?? "";
                if (!string.IsNullOrWhiteSpace(output)) break;
                Console.WriteLine("Error: Output filename cannot be empty.");
            }

            Console.WriteLine("Include note? (true/false):");
            bool note = bool.TryParse(Console.ReadLine(), out bool n) && n;

            string sort;
            while (true)
            {
                Console.WriteLine("Sort (name/type):");
                sort = Console.ReadLine() ?? "name";
                if (sort == "name" || sort == "type") break;
                Console.WriteLine("Error: Sort must be 'name' or 'type'.");
            }

            Console.WriteLine("Remove empty lines? (true/false):");
            bool removeEmptyLines = bool.TryParse(Console.ReadLine(), out bool r) && r;

            Console.WriteLine("Author:");
            string author = Console.ReadLine() ?? "";

            string rspContent = $"bundle --language {string.Join(" ", languages)} --output \"{output}\"";
            if (note) rspContent += " --note";
            if (sort != "name") rspContent += $" --sort {sort}";
            if (removeEmptyLines) rspContent += " --remove-empty-lines";
            if (!string.IsNullOrEmpty(author)) rspContent += $" --author \"{author}\"";

            Console.WriteLine("Enter response file name (default: bundle.rsp):");
            string rspFileName = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(rspFileName)) rspFileName = "bundle.rsp";

            File.WriteAllText(rspFileName, rspContent);
            Console.WriteLine($"Response file created: {rspFileName}");
        }

        public static string GetRelativePath(string basePath, string path)
        {
            Uri baseUri = new Uri(AppendDirectorySeparatorChar(basePath));
            Uri fileUri = new Uri(path);
            return Uri.UnescapeDataString(baseUri.MakeRelativeUri(fileUri).ToString().Replace('/', Path.DirectorySeparatorChar));
        }

        private static string AppendDirectorySeparatorChar(string path)
        {
            if (!path.EndsWith(Path.DirectorySeparatorChar.ToString()))
                return path + Path.DirectorySeparatorChar;
            return path;
        }
    }
}