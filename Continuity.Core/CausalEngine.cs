using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Continuity.Core.Intelligence
{
    public static class CausalEngine
    {
        public static void GenerateCausalInsights(List<FileMetric> metrics)
        {
            foreach (var file in metrics)
            {
                // We only care about risky files
                if (file.RiskLevel == "Stable") continue;

                var sb = new StringBuilder();
                sb.Append($"Risk detected due to ");

                // 1. Causal Link: Time + Complexity (Rot)
                if (file.Complexity > 10 && file.LastModified < DateTime.Now.AddMonths(-3))
                {
                    sb.Append("accumulated complexity that has stagnated without maintenance. ");
                }
                // 2. Causal Link: Author + Volume (Silo)
                else if (file.AuthorCount == 1 && file.LinesOfCode > 200)
                {
                    sb.Append("critical logic being concentrated in a single developer (Knowledge Silo). ");
                }
                // 3. Causal Link: Dependency + Churn (Fragility)
                else if (file.DependencyCount > 8)
                {
                    sb.Append("tight coupling with other modules, making refactoring dangerous. ");
                }
                else
                {
                    sb.Append("structural density exceeding safe limits. ");
                }

                // Store this "Human Readable" explanation in the AI Analysis field
                // (This replaces the Mock AI with deterministic Logic AI)
                file.AiAnalysis = sb.ToString();

                // Recommend an action
                file.AiRemediation = RecommendAction(file);
            }
        }

        private static string RecommendAction(FileMetric file)
        {
            if (file.LinesOfCode > 500) return "Split file into smaller components (Facade Pattern).";
            if (file.DependencyCount > 10) return "Implement Dependency Injection to decouple logic.";
            if (file.AuthorCount <= 1) return "Assign a second reviewer to spread knowledge.";
            return "Refactor control flow statements.";
        }
    }
}