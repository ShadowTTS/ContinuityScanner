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
            Console.WriteLine("   CONTINUITY SCANNER - KNOWLEDGE GRAPH ENGINE   ");
            Console.WriteLine("=================================================");
            Console.ResetColor();

            string targetPath = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();

            if (!File.Exists(targetPath) && !Directory.Exists(targetPath))
            {
                Console.WriteLine($"[ERROR] Path not found: {targetPath}");
                return;
            }

            // 1. Setup Intelligence
            Console.Write("Initializing Neural Engine... ");
            ILocalIntelligence ai = new OllamaService();
            if (!await ai.IsAvailableAsync())
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("[OFFLINE] Using Mock Service (No Embeddings).");
                Console.ResetColor();
                ai = new MockIntelligenceService();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("[ONLINE]");
                Console.ResetColor();
            }

            // 2. Core Scans
            var analyzer = new RoslynAnalyzer();
            var git = new GitService();
            var ingestor = new KnowledgeIngestor(ai);
            var docScanner = new DocumentScanner(); // The "Universal Eye"

            Console.Write("Scanning Code Structure... ");
            var results = await analyzer.AnalyzeSolutionAsync(targetPath);
            Console.WriteLine($"[Done] Found {results.Metrics.Count} code files.");

            Console.Write("Scanning Documentation... ");
            var docEntities = docScanner.ScanForDocuments(targetPath);
            Console.WriteLine($"[Done] Found {docEntities.Count} documents.");

            Console.Write("Mining Git History... ");
            string repoRoot = Path.GetDirectoryName(targetPath);
            git.EnrichWithGit(results.Metrics, repoRoot);
            Console.WriteLine("[Done]");

            // 3. Logic & Patterns
            Console.Write("Running Pattern Recognition... ");
            Continuity.Core.Intelligence.PatternEngine.AnalyzePatterns(results.Metrics);
            Continuity.Core.Intelligence.CausalEngine.GenerateCausalInsights(results.Metrics);
            Console.WriteLine("[Done]");

            // --- LEVEL 1: MEMORY ACTIVATION (ROBUST) ---
            Console.WriteLine("Consulting Long-Term Memory...");
            var historyService = new HistoryService(repoRoot);
            var previousScan = await historyService.GetLastSnapshotAsync();

            // Key = Normalized Path (lowercase, forward slashes)
            var historyLookup = new Dictionary<string, (string Sha, Entity Entity)>();

            if (previousScan != null)
            {
                var entityMap = previousScan.Entities.ToDictionary(e => e.Id);
                int loaded = 0;

                foreach (var m in previousScan.Metrics)
                {
                    // RECONSTRUCT ID: FileMetric lacks SubjectId, so we recreate it
                    var generatedId = SchemaAdapter.GenerateId("file", m.Path);

                    if (entityMap.TryGetValue(generatedId, out var entity))
                    {
                        // NORMALIZE PATH: The Critical Fix
                        string normPath = m.Path.Replace("\\", "/").ToLowerInvariant();

                        if (!string.IsNullOrEmpty(m.LatestCommitSha) && !historyLookup.ContainsKey(normPath))
                        {
                            historyLookup[normPath] = (m.LatestCommitSha, entity);
                            loaded++;
                        }
                    }
                }
                Console.WriteLine($"   [Memory] Indexed {loaded} valid cache entries.");
            }
            else
            {
                Console.WriteLine("   [Memory] No previous scan found.");
            }

            // 4. KNOWLEDGE INGESTION
            var schemaData = SchemaAdapter.Convert(results, repoRoot);

            // Merge Docs + Code
            var allEntities = schemaData.Entities.Concat(docEntities).ToList();
            schemaData = schemaData with { Entities = allEntities };

            Console.WriteLine("\n--- LEVEL 4: KNOWLEDGE INGESTION ---");
            var enrichedEntities = new ConcurrentBag<Entity>();
            int processed = 0;
            int cached = 0;
            int failed = 0;

            // Use 1 thread to prevent CPU choking during heavy AI work
            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = 1 };

            await Parallel.ForEachAsync(schemaData.Entities, parallelOptions, async (entity, token) =>
            {
                // Only process items that need reading (Files & Docs)
                if (entity.Type == EntityType.File || entity.Type == EntityType.Document)
                {
                    if (entity.Location.TryGetValue("path", out string filePath) && File.Exists(filePath))
                    {
                        // NORMALIZE KEY for Lookup
                        string normKey = filePath.Replace("\\", "/").ToLowerInvariant();

                        // 1. CHECK CACHE
                        bool isCached = false;

                        // Try to find the file in our memory
                        if (historyLookup.TryGetValue(normKey, out var history))
                        {
                            // We found the file! Now check if it changed.
                            // Get current SHA (only available for Code Files currently)
                            var currentMetric = results.Metrics.FirstOrDefault(m => m.Path == filePath);
                            string currentSha = currentMetric?.LatestCommitSha ?? "";

                            // If it's a Document, we don't have SHA yet, so we re-scan (safe fallback)
                            // If it's Code, we strictly check SHA.
                            if (entity.Type == EntityType.File && history.Sha == currentSha && history.Entity.Embedding != null)
                            {
                                enrichedEntities.Add(entity with
                                {
                                    Summary = history.Entity.Summary,
                                    Embedding = history.Entity.Embedding
                                });
                                System.Threading.Interlocked.Increment(ref cached);
                                isCached = true;
                            }
                            else if (entity.Type == EntityType.File)
                            {
                                // Debug: Why did it miss?
                                // Console.Write($"[SHA Mismatch: {Path.GetFileName(filePath)}] "); 
                            }
                        }

                        // 2. CACHE MISS -> RUN AI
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
                            catch { enrichedEntities.Add(entity); failed++; }
                        }
                        return;
                    }
                }

                // Pass through non-file entities (People, Classes, etc.)
                enrichedEntities.Add(entity);
            });

            Console.WriteLine($"\n[Done] New: {processed} | Cached: {cached} | Failed: {failed}");

            // SYNC RESULTS: Ensure 'results.Entities' has the embeddings so HistoryService saves them!
            var finalEntities = enrichedEntities.ToList();
            schemaData = schemaData with { Entities = finalEntities };
            results.Entities = finalEntities;

            // SAVE MEMORY
            await historyService.SaveSnapshotAsync(results);
            Console.WriteLine("   [+] Memory Updated.");

            // ARTIFACTS
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "continuity.json"), schemaData.ToJson());
            new ReportGenerator(results.Metrics, "USD").GenerateReport(Path.Combine(Directory.GetCurrentDirectory(), "audit_report.pdf"));

            // ORACLE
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