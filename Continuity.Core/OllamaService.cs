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
        private readonly HttpClient _httpClient;

        // Chat endpoint (for analysis)
        private const string OLLAMA_GENERATE_URL = "http://localhost:11434/api/generate";
        // Embedding endpoint (for vector memory)
        private const string OLLAMA_EMBED_URL = "http://localhost:11434/api/embeddings";

        // We use the coder model for logic
        private const string MODEL_NAME = "qwen2.5-coder:7b";

        // We use a specialized lightweight model for vectors (It's faster and better for retrieval)
        // You will need to run: `ollama pull nomic-embed-text`
        private const string EMBEDDING_MODEL = "nomic-embed-text";

        public OllamaService()
        {
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(60); // Increased timeout for heavier ops
        }

        public async Task<bool> IsAvailableAsync()
        {
            try
            {
                // Simple ping to see if Ollama is up
                var response = await _httpClient.GetAsync("http://localhost:11434/");
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public async Task<IntelligenceResult> AnalyzeFragilityAsync(FragilityContext context)
        {
            // 1. Construct the System Prompt (The "Intelligence Contract")
            var systemPrompt = @"You are a Senior Software Architect. 
                    Analyze the provided JSON metadata about a C# component. 
                    Identify structural risks, specifically 'Bus Factor' (knowledge concentration) and 'Coupling'.
                    Return ONLY a valid JSON object matching this schema:
                    {
                    ""analysis_summary"": ""string"",
                    ""risk_factor"": ""Critical|High|Medium|Low"",
                    ""bus_factor_warning"": boolean,
                    ""architectural_flaw"": ""string"",
                    ""recommendation"": ""string""
                    }";

            // 2. Serialize the input data
            var inputJson = JsonSerializer.Serialize(context);
            var fullPrompt = $"{systemPrompt}\n\nMETADATA:\n{inputJson}";

            // 3. Call Ollama
            var resultJson = await QueryOllamaAsync(fullPrompt);

            // 4. Deserialization with safety checks
            try
            {
                return JsonSerializer.Deserialize<IntelligenceResult>(resultJson, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch
            {
                // Fallback if model hallucinates non-JSON format
                return new IntelligenceResult
                {
                    Summary = "Model output format error.",
                    RiskFactor = "Unknown",
                    IdentifiedFlaw = "Parsing Failure"
                };
            }
        }

        public async Task<string> ExplainMetricAsync(string metricName, double value, string context)
        {
            var prompt = $"You are a code analysis tool. Explain strictly and briefly why a {metricName} of {value} is significant for: {context}. Keep it under 2 sentences.";

            // We don't force JSON here, we want text
            var request = new
            {
                model = MODEL_NAME,
                prompt = prompt,
                stream = false
            };

            var content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(OLLAMA_GENERATE_URL, content);

            if (!response.IsSuccessStatusCode) return "AI Service Unavailable";

            var json = await response.Content.ReadAsStringAsync();
            var ollamaObj = JsonSerializer.Deserialize<OllamaResponse>(json);
            return ollamaObj?.Response?.Trim() ?? "No explanation generated.";
        }
        // The Vector Generator
        public async Task<float[]> GenerateEmbeddingAsync(string text)
        {
            // Sanitize input to avoid JSON breaks
            var cleanText = text.Replace("\n", " ").Replace("\r", " ").Trim();

            var requestPayload = new OllamaEmbeddingRequest
            {
                Model = EMBEDDING_MODEL,
                Prompt = cleanText
            };

            var jsonPayload = JsonSerializer.Serialize(requestPayload);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            try
            {
                var response = await _httpClient.PostAsync(OLLAMA_EMBED_URL, content);

                if (!response.IsSuccessStatusCode)
                {
                    // Fallback: If they don't have the embedding model, return an empty array 
                    // rather than crashing the whole scan.
                    System.Diagnostics.Debug.WriteLine($"Embedding Failed: {response.StatusCode}");
                    return new float[0];
                }

                var responseString = await response.Content.ReadAsStringAsync();
                var ollamaResponse = JsonSerializer.Deserialize<OllamaEmbeddingResponse>(responseString);

                return ollamaResponse?.Embedding ?? new float[0];
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ollama Embedding Error: {ex.Message}");
                return new float[0];
            }
        }

        // NEW: Dedicated Summarization Logic
        public async Task<string> SummarizeAsync(string content)
        {
            // We use a specific persona for this task
            var systemPrompt = "You are a Technical Writer. Summarize the BUSINESS PURPOSE of this code component in one clear sentence. Do not mention specific variable names or syntax details. Focus on what it DOES for the system.";

            var fullPrompt = $"{systemPrompt}\n\nCODE:\n{Truncate(content, 2000)}";

            var request = new
            {
                model = MODEL_NAME, // Uses Qwen Coder
                prompt = fullPrompt,
                stream = false
            };

            var jsonPayload = JsonSerializer.Serialize(request);
            var httpContent = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            try
            {
                var response = await _httpClient.PostAsync(OLLAMA_GENERATE_URL, httpContent);
                if (!response.IsSuccessStatusCode) return "Summary unavailable.";

                var responseString = await response.Content.ReadAsStringAsync();
                var ollamaResponse = JsonSerializer.Deserialize<OllamaResponse>(responseString);

                return ollamaResponse?.Response?.Trim() ?? "No summary generated.";
            }
            catch
            {
                return "Analysis failed.";
            }
        }

        private string Truncate(string input, int length)
        {
            if (string.IsNullOrEmpty(input)) return "";
            return input.Length <= length ? input : input.Substring(0, length);
        }

        private async Task<string> QueryOllamaAsync(string prompt)
        {
            var requestPayload = new OllamaRequest
            {
                Model = MODEL_NAME,
                Prompt = prompt,
                Stream = false,
                Format = "json" // Crucial: This forces Qwen to output valid JSON
            };

            var jsonPayload = JsonSerializer.Serialize(requestPayload);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            try
            {
                var response = await _httpClient.PostAsync(OLLAMA_GENERATE_URL, content);
                response.EnsureSuccessStatusCode();

                var responseString = await response.Content.ReadAsStringAsync();
                var ollamaResponse = JsonSerializer.Deserialize<OllamaResponse>(responseString);

                return ollamaResponse?.Response ?? "{}";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ollama Error: {ex.Message}");
                return "{}";
            }
        }
    }
}