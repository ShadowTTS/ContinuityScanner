using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Continuity.Schema;

namespace Continuity.Core
{
    public static class GraphExporter
    {
        public static void ExportToCypher(ScanResult scanData, string outputPath)
        {
            var sb = new StringBuilder();

            sb.AppendLine("// CONTINUITY SCANNER - FORENSIC GRAPH EXPORT");
            sb.AppendLine($"// Generated: {System.DateTime.Now}");
            sb.AppendLine("// Run this script in Neo4j Browser to visualize the 'Blast Radius'\n");

            // 1. Create Constraints (Optimization)
            sb.AppendLine("CREATE CONSTRAINT IF NOT EXISTS FOR (n:File) REQUIRE n.id IS UNIQUE;");
            sb.AppendLine("CREATE CONSTRAINT IF NOT EXISTS FOR (n:Class) REQUIRE n.id IS UNIQUE;");
            sb.AppendLine("CREATE CONSTRAINT IF NOT EXISTS FOR (n:Method) REQUIRE n.id IS UNIQUE;");
            sb.AppendLine("CREATE CONSTRAINT IF NOT EXISTS FOR (n:Person) REQUIRE n.id IS UNIQUE;");
            sb.AppendLine();

            // 2. Create Entities (Nodes) with RISK METADATA
            foreach (var entity in scanData.Entities)
            {
                // We try to find the matching metric for this entity to enrich the graph
                var matchingMetric = scanData.Metrics
                    .FirstOrDefault(m => m.SubjectId == entity.Id && m.Name == "estimated_debt");

                string props = FormatProperties(entity, matchingMetric);
                string label = entity.Type.ToString();

                // If it's a file, we can add extra labels for styling (e.g. :File:Critical)
                if (entity.Type == EntityType.File && entity.Attributes.ContainsKey("risk_level"))
                {
                    string risk = entity.Attributes["risk_level"].ToString();
                    if (risk == "Critical" || risk == "High") label += $":{risk}";
                }

                sb.AppendLine($"MERGE (n:{label} {{id: '{entity.Id}'}}) SET n += {props}");
            }

            sb.AppendLine();

            // 3. Create Relationships (Edges)
            foreach (var rel in scanData.Relationships)
            {
                sb.AppendLine($"MATCH (a {{id: '{rel.FromId}'}}), (b {{id: '{rel.ToId}'}})");
                sb.AppendLine($"MERGE (a)-[:{rel.Type.ToString().ToUpper()}]->(b);");
            }

            File.WriteAllText(outputPath, sb.ToString());
        }

        private static string FormatProperties(Entity entity, Metric debtMetric)
        {
            var props = new List<string>
            {
                $"name: \"{Escape(entity.Name)}\""
            };

            // Add formatted Debt Cost if available
            if (debtMetric != null)
            {
                props.Add($"debt_cost: {debtMetric.Value}");
            }

            foreach (var attr in entity.Attributes)
            {
                if (attr.Value is string s)
                    props.Add($"{attr.Key}: \"{Escape(s)}\"");
                else if (attr.Value is bool b)
                    props.Add($"{attr.Key}: {b.ToString().ToLower()}"); // Neo4j uses lowercase booleans
                else
                    props.Add($"{attr.Key}: {attr.Value}");
            }

            foreach (var loc in entity.Location)
            {
                props.Add($"{loc.Key}: \"{Escape(loc.Value)}\"");
            }

            return "{" + string.Join(", ", props) + "}";
        }

        private static string Escape(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            return input.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}