using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Continuity.Core.Intelligence;

namespace Continuity.Core
{
    public class OllamaService : ILocalIntelligence
    {
        private const string OLLAMA_BASE_URL = "http://localhost:11434";
        private const string MODEL_NAME = "qwen2.5-coder:7b";

        private readonly HttpClient _httpClient;

        public OllamaService()
        {
            _httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        }

        public async Task<bool> IsAvailableAsync()
        {
            try { return (await _httpClient.GetAsync($"{OLLAMA_BASE_URL}/api/tags")).IsSuccessStatusCode; }
            catch { return false; }
        }

        // [FIX] Implemented missing interface member
        public async Task<string> ExplainMetricAsync(string metricName, double value, string context)
        {
            var prompt = $"As a software architect, explain in 1 sentence why a '{metricName}' of {value} is significant for {context}.";

            // Re-use simple generation logic
            try
            {
                var payload = new { model = MODEL_NAME, prompt = prompt, stream = false };
                var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync($"{OLLAMA_BASE_URL}/api/generate", content);

                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    return doc.RootElement.GetProperty("response").GetString().Trim();
                }
            }
            catch { }
            return "Analysis unavailable.";
        }

        public async Task<IntelligenceResult> AnalyzeFragilityAsync(FragilityContext context)
        {
            var prompt = $@"
You are a Senior Software Architect. Explain this code to a Junior Developer.

FILE CONTEXT:
- Name: {context.ComponentName}
- Complexity: {context.Complexity} (Lower is better)

SOURCE CODE: 
{context.SourceCode}

INSTRUCTIONS:
1. ANALYSIS: Summarize the BUSINESS LOGIC of this file. What does it actually DO?
2. FLAW: Identify the biggest design flaw (e.g. 'God Class', 'Hardcoded values', 'Complex Logic').
3. REFACTOR: Give one concrete refactoring step.

Respond in JSON only:
{{
  ""analysis_summary"": ""..."",
  ""architectural_flaw"": ""..."",
  ""recommendation"": ""...""
}}";

            try
            {
                var payload = new
                {
                    model = MODEL_NAME,
                    prompt = prompt,
                    stream = false,
                    format = "json"
                };

                var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync($"{OLLAMA_BASE_URL}/api/generate", content);

                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    var responseText = doc.RootElement.GetProperty("response").GetString();

                    try
                    {
                        return JsonSerializer.Deserialize<IntelligenceResult>(responseText);
                    }
                    catch
                    {
                        return new IntelligenceResult
                        {
                            Summary = responseText,
                            IdentifiedFlaw = "Parsing Error",
                            RefactoringStep = "Check logs."
                        };
                    }
                }
            }
            catch { }

            return new IntelligenceResult { Summary = "AI Connection Failed", IdentifiedFlaw = "Error", RefactoringStep = "Ensure Ollama is running." };
        }

        // Interface compliance placeholders
        public Task<float[]> GenerateEmbeddingAsync(string text) => Task.FromResult(Array.Empty<float>());
        public Task<string> SummarizeAsync(string content) => Task.FromResult("");
    }
}