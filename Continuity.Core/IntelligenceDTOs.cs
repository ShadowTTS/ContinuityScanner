using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Continuity.Core.Intelligence
{
    // The "Shape" of the question we ask the LLM
    public class FragilityContext
    {
        public string ComponentName { get; set; }
        public int Complexity { get; set; }
        public int DependencyCount { get; set; }
        public string PrimaryOwner { get; set; }
        public List<string> Dependencies { get; set; } = new();
        public List<string> UsedBy { get; set; } = new();
        public string SourceCode { get; set; }
    }

    // The "Shape" of the answer we demand from the LLM
    public class IntelligenceResult
    {
        [JsonPropertyName("analysis_summary")]
        public string Summary { get; set; }

        [JsonPropertyName("risk_factor")]
        public string RiskFactor { get; set; } // "Critical", "High", "Medium", "Low"

        [JsonPropertyName("bus_factor_warning")]
        public bool IsBusFactorRisk { get; set; }

        [JsonPropertyName("architectural_flaw")]
        public string IdentifiedFlaw { get; set; } // e.g. "Tight Coupling", "God Class"

        [JsonPropertyName("recommendation")]
        public string RefactoringStep { get; set; }
    }

    // Structure for Ollama's API Request
    public class OllamaRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; }

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; }

        [JsonPropertyName("stream")]
        public bool Stream { get; set; } = false;

        [JsonPropertyName("format")]
        public string Format { get; set; } = "json"; // FORCE JSON MODE
    }

    // Structure for Ollama's API Response
    public class OllamaResponse
    {
        [JsonPropertyName("response")]
        public string Response { get; set; }

        [JsonPropertyName("done")]
        public bool Done { get; set; }
    }
    // Request for the Embedding Endpoint
    public class OllamaEmbeddingRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; }

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; }
    }

    // Response from the Embedding Endpoint
    public class OllamaEmbeddingResponse
    {
        [JsonPropertyName("embedding")]
        public float[] Embedding { get; set; }
    }
}