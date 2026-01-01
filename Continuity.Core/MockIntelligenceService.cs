using System.Threading.Tasks;
using System.Collections.Generic;
using Continuity.Core.Intelligence;

namespace Continuity.Core
{
    public class MockIntelligenceService : ILocalIntelligence
    {
        public async Task<bool> IsAvailableAsync() => true;

        public async Task<IntelligenceResult> AnalyzeFragilityAsync(FragilityContext context)
        {
            await Task.Delay(500); // Simulate thought
            return new IntelligenceResult
            {
                Summary = "Mock Analysis: High coupling detected.",
                RiskFactor = "Medium",
                IsBusFactorRisk = false,
                IdentifiedFlaw = "Spaghetti Code",
                RefactoringStep = "Extract interface."
            };
        }

        public async Task<string> ExplainMetricAsync(string metricName, double value, string context)
        {
            return $"Mock Explanation: {metricName} is high.";
        }

        public async Task<float[]> GenerateEmbeddingAsync(string text)
        {
            // Return a dummy zero-vector
            return new float[768];
        }

        public async Task<string> SummarizeAsync(string content)
        {
            return "Mock Summary: This component handles business logic.";
        }
    }
}