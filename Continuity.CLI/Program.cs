using System;
using System.IO;
using System.Threading.Tasks;
using Continuity.Core;
using Continuity.Core.Intelligence;

namespace Continuity.CLI
{
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("=================================================");
            Console.WriteLine("   CONTINUITY SCANNER - HEADLESS AUDIT ENGINE    ");
            Console.WriteLine("=================================================");
            Console.ResetColor();

            // 1. Parse Arguments (Simple version)
            string targetPath = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();

            if (!File.Exists(targetPath) && !Directory.Exists(targetPath))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[ERROR] Path not found: {targetPath}");
                return;
            }

            Console.WriteLine($"Target: {targetPath}");
            Console.WriteLine("Initializing Neural & Static Engines...");

            // 2. Setup Services
            // Note: In CLI, we might force the Mock service to avoid download requirements, 
            // or use the real OllamaService if available.
            ILocalIntelligence ai = new MockIntelligenceService();

            // 3. Run Scan
            var analyzer = new RoslynAnalyzer();
            var git = new GitService();

            Console.Write("Scanning Code Structure... ");
            var results = await analyzer.AnalyzeSolutionAsync(targetPath);
            Console.WriteLine($"[Done] Found {results.Metrics.Count} files.");

            Console.Write("Mining Git History... ");
            string repoRoot = Path.GetDirectoryName(targetPath); // Assumption for simple files
            git.EnrichWithGit(results.Metrics, repoRoot);
            Console.WriteLine("[Done]");

            // 4. Run Intelligence (Optional Batch)
            Console.WriteLine("Running Forensic Analysis on Critical Files...");
            foreach (var file in results.Metrics)
            {
                if (file.RiskLevel == "Critical")
                {
                    Console.Write($"  > Analyzing {file.FileName}... ");
                    var context = new FragilityContext
                    {
                        ComponentName = file.FileName,
                        Complexity = file.Complexity,
                        DependencyCount = file.DependencyCount,
                        PrimaryOwner = file.PrimaryOwner
                    };
                    var analysis = await ai.AnalyzeFragilityAsync(context);
                    file.AiAnalysis = analysis.Summary;
                    file.AiRemediation = analysis.RefactoringStep;
                    Console.WriteLine(" [Risk Assessed]");
                }
            }

            // 5. Generate Artifacts
            Console.WriteLine("\nGenerating Artifacts...");

            // JSON Truth Contract
            string jsonPath = Path.Combine(Directory.GetCurrentDirectory(), "continuity.json");
            var schema = Continuity.Schema.SchemaAdapter.Convert(results, repoRoot);
            File.WriteAllText(jsonPath, schema.ToJson());
            Console.WriteLine($"  + JSON: {jsonPath}");

            // PDF Report
            string pdfPath = Path.Combine(Directory.GetCurrentDirectory(), "audit_report.pdf");
            var reporter = new ReportGenerator(results.Metrics, "USD");
            reporter.GenerateReport(pdfPath);
            Console.WriteLine($"  + PDF:  {pdfPath}");

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\nAudit Complete. Exiting with Code 0.");
            Console.ResetColor();
        }
    }
}