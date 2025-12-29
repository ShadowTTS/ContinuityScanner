using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Continuity.Core;

namespace Continuity.Schema
{
    public static class SchemaAdapter
    {
        public static string GenerateId(string type, string key)
        {
            using var sha = SHA256.Create();
            var normalizedKey = key.Replace("\\", "/").ToLowerInvariant();
            var bytes = Encoding.UTF8.GetBytes(normalizedKey);
            var hash = System.Convert.ToHexString(sha.ComputeHash(bytes)).Substring(0, 12).ToLower();
            return $"{type}:{hash}";
        }

        // UPDATED: Now accepts the full ScanResultData package
        public static ScanResult Convert(ScanResultData data, string rootPath)
        {
            var entities = new List<Entity>();
            var relationships = new List<Relationship>();
            var metrics = new List<Metric>();
            var evidence = new List<Evidence>();

            // 1. ADD DEEP GRAPH DATA (From RoslynAnalyzer)
            // Add the classes and methods we just found
            entities.AddRange(data.Entities);
            relationships.AddRange(data.Relationships);

            // 2. PROCESS FILES (Standard Metric Loop)
            foreach (var file in data.Metrics)
            {
                // Create File Entity
                string relativePath = System.IO.Path.GetRelativePath(rootPath, file.Path);
                var fileId = GenerateId("file", file.Path);

                // Add Git Evidence
                if (!string.IsNullOrEmpty(file.LatestCommitSha))
                {
                    var evId = $"ev:git:{file.LatestCommitSha.Substring(0, 8)}";
                    evidence.Add(new Evidence
                    {
                        Id = evId,
                        Type = "git_commit",
                        Source = "git",
                        Content = $"Last modified by {file.PrimaryOwner} on {file.LastModified}"
                    });
                }

                // Add File Entity
                entities.Add(new Entity
                {
                    Id = fileId,
                    Type = EntityType.File,
                    Name = file.FileName,
                    Attributes = new Dictionary<string, object>
                    {
                        { "lines", file.LinesOfCode },
                        { "language", "C#" },
                        { "last_modified", file.LastModified }
                    },
                    Location = new Dictionary<string, string> { { "path", file.Path } }
                });

                // Create Metrics (Complexity)
                metrics.Add(new Metric
                {
                    SubjectId = fileId,
                    Name = "cyclomatic_complexity",
                    Value = file.Complexity,
                    Unit = "score",
                    Explanation = file.GetRiskReason()
                });

                // Create Metrics (Debt)
                metrics.Add(new Metric
                {
                    SubjectId = fileId,
                    Name = "estimated_debt",
                    Value = (double)file.EstimatedDebtCost,
                    Unit = "usd",
                    Explanation = "Calculated based on risk score * maintenance factor"
                });

                // Person Entity Logic (Author)
                if (!string.IsNullOrEmpty(file.PrimaryOwner) && file.PrimaryOwner != "Unknown")
                {
                    var personId = GenerateId("person", file.PrimaryOwner);

                    if (!entities.Any(e => e.Id == personId))
                    {
                        entities.Add(new Entity
                        {
                            Id = personId,
                            Type = EntityType.Person,
                            Name = file.PrimaryOwner,
                            Attributes = new Dictionary<string, object> { { "email", file.PrimaryOwner } }
                        });
                    }

                    relationships.Add(new Relationship
                    {
                        Type = RelationshipType.AuthoredBy,
                        FromId = fileId,
                        ToId = personId
                    });
                }
            }

            return new ScanResult
            {
                Agent = new AgentInfo("ContinuityScanner", "2.0", Environment.MachineName, ".NET 9"),
                Scope = new ScopeInfo(rootPath, data.Metrics.Count, new[] { "C#" }),
                Entities = entities, // Now contains Files + Classes + Methods + People
                Relationships = relationships, // Now contains AuthoredBy + Contains
                Metrics = metrics,
                Evidence = evidence
            };
        }
    }
}