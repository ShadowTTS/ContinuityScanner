using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Continuity.Schema;

namespace Continuity.Core
{
    public class PolyglotAnalyzer
    {
        // 1. The Rosetta Stone: Definitions for other languages
        private static readonly Dictionary<string, LanguageProfile> Languages = new()
        {
            { ".cs",   new LanguageProfile("C#", @"class\s+(\w+)", @"\s(\w+)\s*\(.*\)", @"(if|for|foreach|while|switch|catch)\s*\(") },
            { ".py",   new LanguageProfile("Python", @"class\s+(\w+)", @"def\s+(\w+)", @"\b(if|for|while|try|except)\b") },
            { ".js",   new LanguageProfile("JavaScript", @"class\s+(\w+)", @"function\s+(\w+)", @"\b(if|for|while|switch|catch)\b") },
            { ".ts",   new LanguageProfile("TypeScript", @"class\s+(\w+)", @"function\s+(\w+)", @"\b(if|for|while|switch|catch)\b") },
            { ".java", new LanguageProfile("Java", @"class\s+(\w+)", @"\s(\w+)\s*\(.*\)", @"\b(if|for|while|switch|catch)\b") },
            { ".go",   new LanguageProfile("Go", @"type\s+(\w+)\s+struct", @"func\s+(\w+)", @"\b(if|for|switch|select)\b") },
            { ".cpp",  new LanguageProfile("C++", @"class\s+(\w+)", @"\w+\s+(\w+)\s*\(.*\)", @"\b(if|for|while|switch|catch)\b") },
            { ".rs",   new LanguageProfile("Rust", @"struct\s+(\w+)", @"fn\s+(\w+)", @"\b(if|for|while|match)\b") }
        };

        public async Task<ScanResultData> AnalyzeDirectoryAsync(string rootPath)
        {
            var rawDataBag = new ConcurrentBag<FileMetric>();
            var entitiesBag = new ConcurrentBag<Entity>();

            // 2. Find ALL files that match our supported extensions
            var allFiles = Directory.EnumerateFiles(rootPath, "*.*", SearchOption.AllDirectories)
                .Where(f => Languages.ContainsKey(Path.GetExtension(f).ToLowerInvariant()))
                .ToList();

            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };

            await Parallel.ForEachAsync(allFiles, parallelOptions, async (filePath, ct) =>
            {
                // Skip bin/obj folders to avoid duplicates
                if (filePath.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                    filePath.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                    filePath.Contains($"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}"))
                    return;

                var ext = Path.GetExtension(filePath).ToLowerInvariant();
                var lang = Languages[ext];
                var content = await File.ReadAllTextAsync(filePath, ct);
                var lines = content.Split('\n');

                // 3. Universal Regex Analysis
                int complexity = Regex.Matches(content, lang.ComplexityPattern).Count;
                int methodCount = Regex.Matches(content, lang.MethodPattern).Count;
                var classes = Regex.Matches(content, lang.ClassPattern);

                // Create File Metric
                var metric = new FileMetric
                {
                    FileName = Path.GetFileName(filePath),
                    Path = filePath,
                    LinesOfCode = lines.Length,
                    Complexity = complexity, // Heuristic complexity
                    MethodCount = methodCount,
                    DependencyCount = 0, // Hard to do generic dependency linking without a full parser
                    AuthorCount = 0 // Will be filled by GitService
                };
                rawDataBag.Add(metric);

                // Create Entity: File
                var fileId = SchemaAdapter.GenerateId("file", filePath);
                entitiesBag.Add(new Entity
                {
                    Id = fileId,
                    Type = EntityType.File,
                    Name = Path.GetFileName(filePath),
                    Location = new Dictionary<string, string> { { "path", filePath } },
                    Attributes = new Dictionary<string, object> { { "language", lang.Name } }
                });

                // Create Entity: Classes (if detected)
                foreach (Match cls in classes)
                {
                    if (cls.Groups.Count > 1)
                    {
                        entitiesBag.Add(new Entity
                        {
                            Id = SchemaAdapter.GenerateId("class", $"{filePath}::{cls.Groups[1].Value}"),
                            Type = EntityType.Class,
                            Name = cls.Groups[1].Value,
                            Location = new Dictionary<string, string> { { "path", filePath } }
                        });
                    }
                }
            });

            return new ScanResultData
            {
                Metrics = rawDataBag.ToList(),
                Entities = entitiesBag.ToList(),
                Relationships = new List<Relationship>() // Relationships are harder in Regex, leaving empty for now
            };
        }

        private record LanguageProfile(string Name, string ClassPattern, string MethodPattern, string ComplexityPattern);
    }
}