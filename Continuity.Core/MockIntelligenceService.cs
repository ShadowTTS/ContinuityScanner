using System.Threading.Tasks;
using System.Collections.Generic;
using Continuity.Core.Intelligence;

namespace Continuity.Core
{
    public class MockIntelligenceService : ILocalIntelligence
    {
        // Simulate a successful connection instantly
        public async Task<bool> IsAvailableAsync()
        {
            return true;
        }

        public async Task<IntelligenceResult> AnalyzeFragilityAsync(FragilityContext context)
        {
            // FAKE THINKING TIME
            await Task.Delay(2000);

            // RETURN FAKE DATA so you can test the UI
            return new IntelligenceResult
            {
                Summary = "This is a SIMULATED analysis provided by the Mock Service to save mobile data. The system detected high complexity in the target file.",
                RiskFactor = "High",
                IsBusFactorRisk = true, // Force the alert to show so you can see it
                IdentifiedFlaw = "God Class Pattern",
                RefactoringStep = "Extract the data validation logic into a separate 'Validator' class to reduce cyclomatic complexity."
            };
        }

        public async Task<string> ExplainMetricAsync(string metricName, double value, string context)
        {
            await Task.Delay(1000);
            return $"Simulated explanation: A {metricName} of {value} is considered high.";
        }
    }
}