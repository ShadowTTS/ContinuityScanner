using System;
using System.Collections.Generic;

namespace Continuity.Core.Intelligence
{
    public static class PatternEngine
    {
        public static void AnalyzePatterns(List<FileMetric> metrics)
        {
            foreach (var file in metrics)
            {
                // PATTERN 1: The God Object
                // A single file doing too much work.
                if (file.LinesOfCode > 400 && file.MethodCount > 20)
                {
                    file.ArchitecturalPatterns.Add("⚫ Singularity");
                }

                // PATTERN 2: The Tangle
                // A file that depends on too many other things.
                if (file.DependencyCount > 10)
                {
                    file.ArchitecturalPatterns.Add("🕸️ Highly Coupled");
                }

                // PATTERN 3: The Dangerous Monolith
                // High complexity + Single Author (Bus Factor Risk)
                if (file.Complexity > 15 && file.AuthorCount <= 1)
                {
                    file.ArchitecturalPatterns.Add("👤 Knowledge Silo");
                }

                // PATTERN 4: The Stable Core
                // Complex but hasn't changed in a long time (safe, but scary)
                // (We simulate 'days since modified' logic here for now)
                if (file.Complexity > 10 && file.LastModified < DateTime.Now.AddMonths(-6))
                {
                    file.ArchitecturalPatterns.Add("🏛️ Legacy Core");
                }
            }
        }
    }
}