using System;
using System.Threading.Tasks;
using Continuity.Schema;

namespace Continuity.Core
{
    public class KnowledgeIngestor
    {
        private readonly ILocalIntelligence _ai;

        public KnowledgeIngestor(ILocalIntelligence ai)
        {
            _ai = ai;
        }

        /// <summary>
        /// Transforms a raw code entity into a Knowledge Entity by injecting
        /// Semantic Meaning (Summary) and Vector Coordinates (Embedding).
        /// </summary>
        public async Task<Entity> CreateEnrichedEntityAsync(Entity original, string rawContent)
        {
            // 1. Semantic Extraction (The "Meaning")
            // This calls the dedicated summarizer we just built.
            var summary = await _ai.SummarizeAsync(rawContent);

            // 2. Vectorization (The "Coordinate")
            // This embeds the MEANING, not the raw code.
            // (Searching for "billing" matches the summary "Handles credit card processing")
            var embedding = await _ai.GenerateEmbeddingAsync(summary);

            // 3. Return the "Upgraded" Entity
            return original with
            {
                Summary = summary,
                Embedding = embedding
            };
        }
    }
}