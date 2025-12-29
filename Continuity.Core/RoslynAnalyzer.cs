using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using Continuity.Schema;
using Continuity.Core;

namespace Continuity.Core
{
    // DTO to carry both UI data and Graph data
    public class ScanResultData
    {
        public List<FileMetric> Metrics { get; set; } = new();
        public List<Entity> Entities { get; set; } = new();
        public List<Relationship> Relationships { get; set; } = new();
    }

    public class RoslynAnalyzer
    {
        private static readonly string[] IgnoredSuffixes =
        {
            ".g.cs", ".g.i.cs", ".designer.cs", "AssemblyInfo.cs", "Reference.cs"
        };

        // Internal DTO to hold data in RAM during parallel execution
        private class RawFiledata
        {
            public FileMetric Metric { get; set; }
            public List<Entity> ExtractedEntities { get; set; }
            public List<Relationship> ExtractedRelationships { get; set; }
            public HashSet<string> UsedIdentifiers { get; set; }
            public string DeclaredClass { get; set; }
        }

        public async Task<ScanResultData> AnalyzeSolutionAsync(string solutionPath)
        {
            // If the user provided a directory, search for a .sln file recursively up the tree
            if (Directory.Exists(solutionPath))
            {
                string? currentDir = solutionPath;
                string? foundSln = null;

                // Keep checking parent directories until we hit the root of the drive
                while (currentDir != null)
                {
                    var slnFiles = Directory.GetFiles(currentDir, "*.sln");
                    if (slnFiles.Length > 0)
                    {
                        foundSln = slnFiles[0];
                        break;
                    }
                    // Move up one level
                    currentDir = Directory.GetParent(currentDir)?.FullName;
                }

                if (foundSln == null)
                {
                    throw new FileNotFoundException($"Could not find a .sln file in {solutionPath} or any of its parents.");
                }

                // Update solutionPath to the file we found
                solutionPath = foundSln;
            }

            // Now proceed with reading the file
            var content = await File.ReadAllTextAsync(solutionPath);

            var projectPaths = new List<string>();
            var solutionDir = Path.GetDirectoryName(solutionPath);

            // STEP 1: Fast Project Discovery (Existing logic)
            if (solutionPath.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase))
            {
                var doc = XDocument.Load(solutionPath);
                projectPaths = doc.Descendants("Project")
                                  .Select(p => p.Attribute("Path")?.Value)
                                  .Where(p => !string.IsNullOrEmpty(p))
                                  .Select(rel => Path.GetFullPath(Path.Combine(solutionDir, rel)))
                                  .ToList();
            }
            else
            {
                var matches = Regex.Matches(content, "Project\\(\"{.*?}\"\\) = \".*?\", \"(.*?\\.csproj)\"");
                foreach (Match match in matches)
                {
                    var relPath = match.Groups[1].Value;
                    var fullPath = Path.GetFullPath(Path.Combine(solutionDir, relPath));
                    projectPaths.Add(fullPath);
                }
            }

            // STEP 2: Gather Files
            var filesToScan = new ConcurrentBag<string>();
            Parallel.ForEach(projectPaths, projPath =>
            {
                if (!File.Exists(projPath)) return;
                if (Path.GetFileNameWithoutExtension(projPath).Contains("Test", StringComparison.OrdinalIgnoreCase)) return;

                var projDir = Path.GetDirectoryName(projPath);
                var csFiles = Directory.EnumerateFiles(projDir, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !IsIgnored(f));

                foreach (var f in csFiles) filesToScan.Add(f);
            });

            // STEP 3: Deep Extraction (Parallel Tokenization)
            var rawDataBag = new ConcurrentBag<RawFiledata>();
            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };

            await Parallel.ForEachAsync(filesToScan, parallelOptions, async (filePath, ct) =>
            {
                try
                {
                    var code = await File.ReadAllTextAsync(filePath, ct);
                    var tree = CSharpSyntaxTree.ParseText(code);
                    var root = await tree.GetRootAsync(ct);

                    // --- INCISION 3 & 4 START: Granular Extraction ---
                    var localEntities = new List<Entity>();
                    var localRelationships = new List<Relationship>();

                    // 1. Create File Entity
                    var fileId = SchemaAdapter.GenerateId("file", filePath);

                    // (We don't add the File Entity here because SchemaAdapter usually handles the main file list, 
                    // but to be safe and graph-complete, let's allow SchemaAdapter to merge it later or handle it here. 
                    // For now, we focus on the CONTENTS of the file.)

                    // 2. Extract Classes
                    var classes = root.DescendantNodes().OfType<ClassDeclarationSyntax>();

                    foreach (var cls in classes)
                    {
                        var className = cls.Identifier.Text;
                        var classId = SchemaAdapter.GenerateId("class", $"{filePath}::{className}");

                        // Entity: Class
                        localEntities.Add(new Entity
                        {
                            Id = classId,
                            Type = EntityType.Class,
                            Name = className,
                            Location = new Dictionary<string, string> { { "file", Path.GetFileName(filePath) } }
                        });

                        // Relationship: File -> Contains -> Class
                        localRelationships.Add(new Relationship
                        {
                            Type = RelationshipType.Contains,
                            FromId = fileId,
                            ToId = classId
                        });

                        // 3. Extract Methods inside this Class
                        var methods = cls.Members.OfType<MethodDeclarationSyntax>();
                        foreach (var method in methods)
                        {
                            var methodName = method.Identifier.Text;
                            var methodId = SchemaAdapter.GenerateId("method", $"{filePath}::{className}::{methodName}");

                            // Calculate Method Complexity
                            int methodComplexity = method.DescendantNodes().Count(n =>
                                n is IfStatementSyntax || n is SwitchStatementSyntax || n is ForStatementSyntax ||
                                n is ForEachStatementSyntax || n is WhileStatementSyntax || n is CatchClauseSyntax);

                            // Entity: Method
                            localEntities.Add(new Entity
                            {
                                Id = methodId,
                                Type = EntityType.Method,
                                Name = methodName,
                                Attributes = new Dictionary<string, object>
                                {
                                    { "complexity", methodComplexity },
                                    { "return_type", method.ReturnType.ToString() }
                                }
                            });

                            // Relationship: Class -> Contains -> Method
                            localRelationships.Add(new Relationship
                            {
                                Type = RelationshipType.Contains,
                                FromId = classId,
                                ToId = methodId
                            });
                        }
                    }
                    // --- INCISION END ---

                    // Existing Metric Calculation
                    var complexity = root.DescendantNodes().OfType<StatementSyntax>()
                        .Count(s => s is IfStatementSyntax || s is SwitchStatementSyntax ||
                                    s is ForStatementSyntax || s is ForEachStatementSyntax ||
                                    s is WhileStatementSyntax || s is CatchClauseSyntax);

                    var declaredClass = root.DescendantNodes()
                        .OfType<ClassDeclarationSyntax>()
                        .FirstOrDefault()?.Identifier.Text;

                    var usedIdentifiers = root.DescendantNodes()
                        .OfType<IdentifierNameSyntax>()
                        .Select(id => id.Identifier.Text)
                        .Distinct()
                        .ToHashSet();

                    rawDataBag.Add(new RawFiledata
                    {
                        Metric = new FileMetric
                        {
                            FileName = Path.GetFileName(filePath),
                            Path = filePath,
                            Complexity = complexity,
                            MethodCount = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Count(),
                            LinesOfCode = code.Split('\n').Length,
                            InboundDependencies = new List<string>()
                        },
                        ExtractedEntities = localEntities,
                        ExtractedRelationships = localRelationships,
                        UsedIdentifiers = usedIdentifiers,
                        DeclaredClass = declaredClass
                    });
                }
                catch { }
            });

            // STEP 4: Safe Mapping & Dependency Calculation (Existing Logic)
            var allData = rawDataBag.ToList();
            var classLookup = allData
                .Where(x => !string.IsNullOrEmpty(x.DeclaredClass))
                .GroupBy(x => x.DeclaredClass)
                .ToDictionary(g => g.Key, g => g.First().Metric.FileName);

            Parallel.ForEach(allData, parallelOptions, item =>
            {
                foreach (var identifier in item.UsedIdentifiers)
                {
                    if (classLookup.TryGetValue(identifier, out string definedInFile))
                    {
                        if (definedInFile != item.Metric.FileName)
                        {
                            if (!item.Metric.InboundDependencies.Contains(definedInFile))
                                item.Metric.InboundDependencies.Add(definedInFile);
                        }
                    }
                }
                item.Metric.DependencyCount = item.Metric.InboundDependencies.Count;
            });

            // STEP 5: Return Combined Data
            return new ScanResultData
            {
                Metrics = allData.Select(x => x.Metric).ToList(),
                Entities = allData.SelectMany(x => x.ExtractedEntities).ToList(),
                Relationships = allData.SelectMany(x => x.ExtractedRelationships).ToList()
            };
        }

        private bool IsIgnored(string path)
        {
            if (string.IsNullOrEmpty(path)) return true;
            if (IgnoredSuffixes.Any(suffix => path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))) return true;
            if (path.Contains("\\obj\\") || path.Contains("\\bin\\") || path.Contains("/obj/") || path.Contains("/bin/")) return true;
            return false;
        }
    }
}