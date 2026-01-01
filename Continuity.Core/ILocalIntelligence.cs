using System.Threading.Tasks;
using Continuity.Core.Intelligence;

namespace Continuity.Core
{
    public interface ILocalIntelligence
    {
        /// <summary>
        /// Checks if the local model server is running.
        /// </summary>
        Task<bool> IsAvailableAsync();

        /// <summary>
        /// Asks the model to diagnose a specific component.
        /// </summary>
        Task<IntelligenceResult> AnalyzeFragilityAsync(FragilityContext context);

        /// <summary>
        /// Asks "Why?" - Generates a human-readable explanation.
        /// </summary>
        Task<string> ExplainMetricAsync(string metricName, double value, string context);

        /// <summary>
        /// Converts text into a vector embedding for semantic search.
        /// </summary>
        /// <param name="text">The summary or content to embed.</param>
        /// <returns>A float array representing the semantic meaning.</returns>
        Task<float[]> GenerateEmbeddingAsync(string text);

        // Dedicated summarizer for the knowledge graph
        Task<string> SummarizeAsync(string content);
    }
}