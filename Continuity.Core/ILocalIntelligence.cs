using System.Threading.Tasks;
using Continuity.Core.Intelligence;

namespace Continuity.Core
{
    public interface ILocalIntelligence
    {
        /// <summary>
        /// Checks if the local model server is running and the model is loaded.
        /// </summary>
        Task<bool> IsAvailableAsync();

        /// <summary>
        /// Asks the model to diagnose a specific component based on structural metadata.
        /// </summary>
        Task<IntelligenceResult> AnalyzeFragilityAsync(FragilityContext context);

        /// <summary>
        /// Asks "Why?" - Generates a human-readable explanation for a specific metric.
        /// </summary>
        Task<string> ExplainMetricAsync(string metricName, double value, string context);
    }
}