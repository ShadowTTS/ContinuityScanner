using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Collections.Concurrent;
using Continuity.Core;
using Continuity.Core.Intelligence;
using Continuity.Schema;

namespace Continuity.CLI
{
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("=================================================");
            Console.WriteLine("   CONTINUITY SCANNER - POLYGLOT ENGINE [v2.0]   ");
            Console.WriteLine("=================================================");
            Console.ResetColor();

            // --- 1. SMART PATH DETECTION (The Fix) ---
            string targetPath = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();

            // If we are running inside the bin folder (Debug mode), walk up to the source!
            if (targetPath.Contains(Path.Combine("bin", "Debug")) || targetPath.Contains(Path.Combine("bin", "Release")))
            {
                Console.WriteLine($"[Info] Detected binary folder execution. Searching for project root...");
                var dir = new DirectoryInfo(targetPath);
                // Walk up until we find a .sln, .git, or hit the drive root
                while (dir != null && !dir.GetFiles("*.sln").Any() && !dir.GetDirectories(".git").Any())
                {
                    dir = dir.Parent;
                }
                if (dir != null)
                {
                    targetPath = dir.FullName;
                    Console.WriteLine($"[Info] Auto-detected Source Root: {targetPath}");
                }
            }

            if (!File.Exists(targetPath) && !Directory.Exists(targetPath))
            {
                Console.WriteLine($"[ERROR] Path not found: {targetPath}");
                return;
            }

            // 2. Setup Intelligence
            Console.Write("Initializing Neural Engine... ");
            ILocalIntelligence ai = new OllamaService();
            if (!await ai.IsAvailableAsync())
            {
                Console.WriteLine("[OFFLINE] Using Mock Service.");
                ai = new MockIntelligenceService();
            }
            else
            {
                Console.WriteLine("[ONLINE]");
            }

            // 3. Universal Scans
            // SWAPPED: RoslynAnalyzer (C# Only) -> PolyglotAnalyzer (Any Language)
            var analyzer = new PolyglotAnalyzer();
            var git = new GitService();
            var ingestor = new KnowledgeIngestor(ai);
            var docScanner = new DocumentScanner();

            Console.Write("Scanning Project Structure (Polyglot Mode)... ");
            var results = await analyzer.AnalyzeDirectoryAsync(targetPath);
            Console.WriteLine($"[Done] Found {results.Metrics.Count} source files.");

            Console.Write("Scanning Documentation... ");
            var docEntities = docScanner.ScanForDocuments(targetPath);
            Console.WriteLine($"[Done] Found {docEntities.Count} documents.");

            Console.Write("Mining Git History... ");
            string repoRoot = Path.GetDirectoryName(targetPath) ?? targetPath;
            // If scanning a folder, the folder itself is the root
            if (Directory.Exists(targetPath)) repoRoot = targetPath;

            git.EnrichWithGit(results.Metrics, repoRoot);
            Console.WriteLine("[Done]");

            // 4. Logic & Patterns
            Console.Write("Running Pattern Recognition... ");
            Continuity.Core.Intelligence.PatternEngine.AnalyzePatterns(results.Metrics);
            Continuity.Core.Intelligence.CausalEngine.GenerateCausalInsights(results.Metrics);
            Console.WriteLine("[Done]");

            // --- LEVEL 1: MEMORY ACTIVATION ---
            Console.WriteLine("Consulting Long-Term Memory...");
            var historyService = new HistoryService(repoRoot);
            var previousScan = await historyService.GetLastSnapshotAsync();
            var historyLookup = new Dictionary<string, (string Sha, Entity Entity)>();

            if (previousScan != null)
            {
                var entityMap = previousScan.Entities.ToDictionary(e => e.Id);
                foreach (var m in previousScan.Metrics)
                {
                    var generatedId = SchemaAdapter.GenerateId("file", m.Path);
                    if (entityMap.TryGetValue(generatedId, out var entity))
                    {
                        string normPath = m.Path.Replace("\\", "/").ToLowerInvariant();
                        if (!string.IsNullOrEmpty(m.LatestCommitSha) && !historyLookup.ContainsKey(normPath))
                        {
                            historyLookup[normPath] = (m.LatestCommitSha, entity);
                        }
                    }
                }
                Console.WriteLine($"   [Memory] Indexed {historyLookup.Count} cached entries.");
            }

            // 5. KNOWLEDGE INGESTION
            var schemaData = SchemaAdapter.Convert(results, repoRoot);
            var allEntities = schemaData.Entities.Concat(docEntities).ToList();
            schemaData = schemaData with { Entities = allEntities };

            Console.WriteLine("\n--- LEVEL 4: KNOWLEDGE INGESTION ---");
            var enrichedEntities = new ConcurrentBag<Entity>();
            int processed = 0;
            int cached = 0;

            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = 1 };

            await Parallel.ForEachAsync(schemaData.Entities, parallelOptions, async (entity, token) =>
            {
                if (entity.Type == EntityType.File || entity.Type == EntityType.Document)
                {
                    if (entity.Location.TryGetValue("path", out string filePath) && File.Exists(filePath))
                    {
                        string normKey = filePath.Replace("\\", "/").ToLowerInvariant();
                        bool isCached = false;
                        var currentMetric = results.Metrics.FirstOrDefault(m => m.Path == filePath);
                        string currentSha = currentMetric?.LatestCommitSha ?? "";

                        if (historyLookup.TryGetValue(normKey, out var history))
                        {
                            // If code: match SHA. If doc: assume match (or implement doc hash later)
                            if ((entity.Type == EntityType.File && history.Sha == currentSha) || entity.Type == EntityType.Document)
                            {
                                if (history.Entity.Embedding != null)
                                {
                                    enrichedEntities.Add(entity with { Summary = history.Entity.Summary, Embedding = history.Entity.Embedding });
                                    System.Threading.Interlocked.Increment(ref cached);
                                    isCached = true;
                                }
                            }
                        }

                        if (!isCached)
                        {
                            System.Threading.Interlocked.Increment(ref processed);
                            string label = entity.Type == EntityType.Document ? "DOC " : "CODE";
                            Console.Write($"\r[AI] Ingesting {label}: {Path.GetFileName(filePath).PadRight(30)}");

                            try
                            {
                                string content = await DocumentScanner.ReadDocumentContentAsync(filePath);
                                if (!string.IsNullOrWhiteSpace(content))
                                {
                                    var enriched = await ingestor.CreateEnrichedEntityAsync(entity, content);
                                    enrichedEntities.Add(enriched);
                                }
                                else enrichedEntities.Add(entity);
                            }
                            catch { enrichedEntities.Add(entity); }
                        }
                        return;
                    }
                }
                enrichedEntities.Add(entity);
            });

            Console.WriteLine($"\n[Done] New: {processed} | Cached: {cached}");

            // SYNC RESULTS & PDF BRIDGE
            var finalEntities = enrichedEntities.ToList();
            schemaData = schemaData with { Entities = finalEntities };
            results.Entities = finalEntities;

            // [BRIDGE] Inject AI Summaries into Metrics for the PDF
            foreach (var metric in results.Metrics)
            {
                var entity = finalEntities.FirstOrDefault(e => e.Location.ContainsKey("path") && e.Location["path"] == metric.Path);
                if (entity != null && !string.IsNullOrEmpty(entity.Summary))
                {
                    metric.AiAnalysis = entity.Summary;
                    metric.AiRemediation = "See Knowledge Graph for details.";
                }
            }

            await historyService.SaveSnapshotAsync(results);

            // Artifacts
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "continuity.json"), schemaData.ToJson());
            new ReportGenerator(results.Metrics, "USD").GenerateReport(Path.Combine(Directory.GetCurrentDirectory(), "audit_report.pdf"));

            // Oracle
            Console.WriteLine("\n=== ORACLE ONLINE ===");
            var oracle = new Oracle(ai, schemaData);
            while (true)
            {
                Console.Write("\nAsk > ");
                string q = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(q) || q == "exit") break;
                Console.WriteLine(await oracle.AskAsync(q));
            }
        }
    }
}