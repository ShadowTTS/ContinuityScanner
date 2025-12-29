using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Continuity.Schema
{
    // =================================================================
    // 1. TOP-LEVEL ENVELOPE
    // =================================================================
    public record ScanResult
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; init; } = "1.0.0";

        [JsonPropertyName("scan_id")]
        public string ScanId { get; init; } = Guid.NewGuid().ToString();

        [JsonPropertyName("generated_at")]
        public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;

        [JsonPropertyName("agent")]
        public AgentInfo Agent { get; init; }

        [JsonPropertyName("scope")]
        public ScopeInfo Scope { get; init; }

        [JsonPropertyName("entities")]
        public List<Entity> Entities { get; init; } = new();

        [JsonPropertyName("relationships")]
        public List<Relationship> Relationships { get; init; } = new();

        [JsonPropertyName("metrics")]
        public List<Metric> Metrics { get; init; } = new();

        [JsonPropertyName("evidence")]
        public List<Evidence> Evidence { get; init; } = new();

        public string ToJson()
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
            };
            return JsonSerializer.Serialize(this, options);
        }
    }

    public record AgentInfo(string Name, string Version, string Host, string Runtime);
    public record ScopeInfo(string RootPath, int FilesScanned, string[] Languages);

    // =================================================================
    // 2. ENTITY MODEL (The Nouns)
    // =================================================================
    public record Entity
    {
        [JsonPropertyName("id")]
        public string Id { get; init; } // e.g., "file:8fa3c1"

        [JsonPropertyName("type")]
        public EntityType Type { get; init; }

        [JsonPropertyName("name")]
        public string Name { get; init; }

        [JsonPropertyName("attributes")]
        public Dictionary<string, object> Attributes { get; init; } = new();

        [JsonPropertyName("location")]
        public Dictionary<string, string> Location { get; init; } = new();
    }

    public enum EntityType { File, Person, Class, Method, Directory, System }

    // =================================================================
    // 3. RELATIONSHIP MODEL (The Verbs)
    // =================================================================
    public record Relationship
    {
        [JsonPropertyName("id")]
        public string Id { get; init; } = Guid.NewGuid().ToString();

        [JsonPropertyName("type")]
        public RelationshipType Type { get; init; }

        [JsonPropertyName("from")]
        public string FromId { get; init; }

        [JsonPropertyName("to")]
        public string ToId { get; init; }

        [JsonPropertyName("confidence")]
        public double Confidence { get; init; } = 1.0;

        [JsonPropertyName("evidence")]
        public List<string> EvidenceIds { get; init; } = new();
    }

    public enum RelationshipType { DependsOn, AuthoredBy, Contains, Calls }

    // =================================================================
    // 4. METRIC MODEL (The Scores)
    // =================================================================
    public record Metric
    {
        [JsonPropertyName("id")]
        public string Id { get; init; } = Guid.NewGuid().ToString();

        [JsonPropertyName("subject")]
        public string SubjectId { get; init; }

        [JsonPropertyName("name")]
        public string Name { get; init; } // e.g., "complexity", "bus_factor"

        [JsonPropertyName("value")]
        public double Value { get; init; }

        [JsonPropertyName("unit")]
        public string Unit { get; init; } // "count", "score", "usd", "ratio"

        [JsonPropertyName("derived_from")]
        public List<string> DerivedFromEvidenceIds { get; init; } = new();

        [JsonPropertyName("explanation")]
        public string Explanation { get; init; }
    }

    // =================================================================
    // 5. EVIDENCE MODEL (The Proof)
    // =================================================================
    public record Evidence
    {
        [JsonPropertyName("id")]
        public string Id { get; init; } // e.g., "ev:git:abc123"

        [JsonPropertyName("type")]
        public string Type { get; init; } // "git_commit", "source_code", "roslyn_node"

        [JsonPropertyName("source")]
        public string Source { get; init; }

        [JsonPropertyName("content")]
        public string Content { get; init; }
    }
}