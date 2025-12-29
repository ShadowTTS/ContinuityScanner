using System.Linq;
using System.Text;
using Continuity.Schema;

namespace Continuity.Core
{
    public static class AiContextBuilder
    {
        public static string BuildForensicPrompt(FileMetric file, ScanResult context)
        {
            var sb = new StringBuilder();

            // --- HEADER ---
            sb.AppendLine("🔴 SYSTEM ROLE: You are a Senior Software Architect and Technical Debt Auditor.");
            sb.AppendLine("Your goal is to analyze the provided forensic data and explain WHY this specific file causes financial risk.");
            sb.AppendLine("Do not speak in generalities. Use the provided metrics, git history, and graph connections.\n");

            // --- 1. THE SUSPECT (File Details) ---
            sb.AppendLine($"## 📂 SUBJECT: {file.FileName}");
            sb.AppendLine($"- **Path:** `{file.Path}`");
            sb.AppendLine($"- **Complexity Score:** {file.Complexity} (Limit: 30)");
            sb.AppendLine($"- **Maintenance Debt:** {file.EstimatedDebtCost:C0}");
            sb.AppendLine($"- **Risk Level:** {file.RiskLevel}");
            sb.AppendLine($"- **Primary Owner:** {file.PrimaryOwner}");
            sb.AppendLine($"- **Last Modified:** {file.LastModified}");
            sb.AppendLine();

            // --- 2. THE GRAPH CONTEXT (Relationships) ---
            // Find the Entity ID for this file to look up relationships
            var fileEntity = context.Entities.FirstOrDefault(e => e.Name == file.FileName && e.Type == EntityType.File);

            if (fileEntity != null)
            {
                sb.AppendLine("## 🕸️ STRUCTURAL IMPACT (Graph)");

                // What classes are inside?
                var contains = context.Relationships
                    .Where(r => r.FromId == fileEntity.Id && r.Type == RelationshipType.Contains)
                    .Select(r => context.Entities.FirstOrDefault(e => e.Id == r.ToId)?.Name)
                    .Where(n => n != null);

                sb.AppendLine($"**Contains:** {string.Join(", ", contains)}");
                sb.AppendLine($"**Dependencies:** This file relies on {file.DependencyCount} other components.");

                if (file.IsBusFactorCrisis)
                {
                    sb.AppendLine("⚠️ **BUS FACTOR ALERT:** This complex file is dominated by a single author. If they leave, knowledge is lost.");
                }
            }
            sb.AppendLine();

            // --- 3. THE CODE (Raw Evidence) ---
            sb.AppendLine("## 📄 SOURCE CODE SNAPSHOT");
            sb.AppendLine("```csharp");

            if (System.IO.File.Exists(file.Path))
            {
                // Truncate if too huge to fit in context window
                var code = System.IO.File.ReadAllText(file.Path);
                if (code.Length > 5000)
                    sb.AppendLine(code.Substring(0, 5000) + "\n... [TRUNCATED FOR BREVITY] ...");
                else
                    sb.AppendLine(code);
            }
            else
            {
                sb.AppendLine("// [File not found on disk]");
            }
            sb.AppendLine("```");

            // --- 4. THE INSTRUCTION ---
            sb.AppendLine("\n## 📝 AUDIT TASK");
            sb.AppendLine("1. **Explain the Debt:** Why is the estimated cost high? Point to specific lines or patterns.");
            sb.AppendLine("2. **Bus Factor Risk:** Analyze the author concentration.");
            sb.AppendLine("3. **Refactoring Plan:** Provide 3 specific steps to reduce the complexity.");

            return sb.ToString();
        }
    }
}