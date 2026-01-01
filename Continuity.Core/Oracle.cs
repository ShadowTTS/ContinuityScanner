using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Continuity.Schema;

namespace Continuity.Core
{
    public class Oracle
    {
        private readonly ILocalIntelligence _ai;
        private readonly List<Entity> _knowledgeBase;

        public Oracle(ILocalIntelligence ai, ScanResult knowledge)
        {
            _ai = ai;
            // Only keep entities that actually have embeddings
            _knowledgeBase = knowledge.Entities
                                      .Where(e => e.Embedding != null && e.Embedding.Length > 0)
                                      .ToList();
        }

        public async Task<string> AskAsync(string question)
        {
            // 1. Embed the User's Question
            // "Where is the billing logic?" -> [0.01, -0.5, ...]
            float[] queryVector = await _ai.GenerateEmbeddingAsync(question);
            if (queryVector.Length == 0) return "I cannot understand that query (Embedding failed).";

            // 2. Vector Search (Cosine Similarity)
            // We compare the question vector against EVERY file vector in memory.
            // For < 10,000 files, this is instant (ms) even without a Vector DB.
            var relevantDocs = _knowledgeBase
                .Select(e => new { Entity = e, Score = CosineSimilarity(queryVector, e.Embedding) })
                .OrderByDescending(x => x.Score)
                .Take(3) // Get top 3 most relevant files
                .ToList();

            if (!relevantDocs.Any()) return "I couldn't find any relevant code.";

            // 3. RAG (Retrieval-Augmented Generation)
            // We feed the "found" info back to the LLM to synthesize an answer.
            var sb = new StringBuilder();
            sb.AppendLine("You are an expert Software Architect. Answer the user's question based ONLY on the provided context context below.");
            sb.AppendLine($"QUESTION: {question}\n");
            sb.AppendLine("CONTEXT FOUND IN CODEBASE:");

            foreach (var hit in relevantDocs)
            {
                sb.AppendLine($"--- FILE: {hit.Entity.Name} (Relevance: {hit.Score:P1}) ---");
                sb.AppendLine($"SUMMARY: {hit.Entity.Summary}");
                // If we had the raw content cached, we'd add snippets here too.
                // For now, the summary + metadata is usually enough for high-level questions.
                sb.AppendLine();
            }

            // 4. Final Synthesis
            return await _ai.SummarizeAsync(sb.ToString()); // Reusing the "Summarize" method as a generic "Completion" call
        }

        // The Math: Calculates the angle between two multi-dimensional vectors
        private static float CosineSimilarity(float[] vecA, float[] vecB)
        {
            if (vecA.Length != vecB.Length) return 0f;

            float dotProduct = 0f;
            float normA = 0f;
            float normB = 0f;

            for (int i = 0; i < vecA.Length; i++)
            {
                dotProduct += vecA[i] * vecB[i];
                normA += vecA[i] * vecA[i];
                normB += vecB[i] * vecB[i];
            }

            if (normA == 0 || normB == 0) return 0f;
            return dotProduct / ((float)Math.Sqrt(normA) * (float)Math.Sqrt(normB));
        }
    }
}