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
        private const string OLLAMA_URL = "http://localhost:11434/api/generate";

        // We default to the qwen coder model as discussed
        private const string MODEL_NAME = "qwen2.5-coder:7b";

        public OllamaService()
        {
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(30); // Local inference can take a moment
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
            var response = await _httpClient.PostAsync(OLLAMA_URL, content);

            if (!response.IsSuccessStatusCode) return "AI Service Unavailable";

            var json = await response.Content.ReadAsStringAsync();
            var ollamaObj = JsonSerializer.Deserialize<OllamaResponse>(json);
            return ollamaObj?.Response?.Trim() ?? "No explanation generated.";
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
                var response = await _httpClient.PostAsync(OLLAMA_URL, content);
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