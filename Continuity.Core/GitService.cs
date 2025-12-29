using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Continuity.Core
{
    public class GitService
    {
        private class FileGitStats
        {
            public HashSet<string> Authors { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, int> AuthorCommitCounts { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            public DateTime LastModified { get; set; } = DateTime.MinValue;
            public string LatestCommitSha { get; set; } = string.Empty;
        }

        public void EnrichWithGit(List<FileMetric> metrics, string solutionDir)
        {
            var gitRoot = FindGitRoot(solutionDir);
            if (string.IsNullOrEmpty(gitRoot)) return;

            var metricMap = new Dictionary<string, FileMetric>(StringComparer.OrdinalIgnoreCase);

            foreach (var m in metrics)
            {
                var relative = Path.GetRelativePath(gitRoot, m.Path).Replace("\\", "/");
                metricMap[relative] = m;
            }

            // FIX 1: Added "|%H" to the format string so we get the SHA hash. 
            // The parser expects 5 parts, previously we only gave it 4.
            var psi = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = "log --name-only --format=\"%nGIT_COMMIT|%aN|%aE|%aI|%H\"",
                WorkingDirectory = gitRoot,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8
            };

            var statsMap = new Dictionary<string, FileGitStats>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using var proc = Process.Start(psi);
                using var reader = proc.StandardOutput;

                string currentAuthorName = "Unknown"; // Default to avoid nulls
                string currentAuthorEmail = "unknown@example.com";
                DateTime currentDate = DateTime.MinValue;
                string currentSha = string.Empty;

                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    if (line.StartsWith("GIT_COMMIT|"))
                    {
                        var parts = line.Split('|');
                        // Now this check will pass because we added %H
                        if (parts.Length >= 5)
                        {
                            currentAuthorName = parts[1];
                            currentAuthorEmail = parts[2];
                            DateTime.TryParse(parts[3], out currentDate);
                            currentSha = parts[4];
                        }
                        continue;
                    }

                    string filePath = line.Trim();

                    if (metricMap.TryGetValue(filePath, out var metric))
                    {
                        if (!statsMap.TryGetValue(filePath, out var stats))
                        {
                            stats = new FileGitStats();
                            statsMap[filePath] = stats;
                        }

                        // Add to unique authors list
                        stats.Authors.Add(currentAuthorName);

                        // FIX 2: Increment the scoreboard!
                        // This was missing, so the "Primary Owner" was never calculated.
                        if (!stats.AuthorCommitCounts.ContainsKey(currentAuthorName))
                        {
                            stats.AuthorCommitCounts[currentAuthorName] = 0;
                        }
                        stats.AuthorCommitCounts[currentAuthorName]++;

                        if (stats.LastModified == DateTime.MinValue)
                        {
                            stats.LastModified = currentDate;
                            stats.LatestCommitSha = currentSha;
                        }
                    }
                }

                proc.WaitForExit();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GIT ERROR: {ex.Message}");
                return;
            }

            foreach (var kvp in statsMap)
            {
                if (metricMap.TryGetValue(kvp.Key, out var metric))
                {
                    metric.AuthorCount = kvp.Value.Authors.Count;
                    metric.LastModified = kvp.Value.LastModified;
                    metric.LatestCommitSha = kvp.Value.LatestCommitSha;

                    // Now this dictionary actually has data
                    var topAuthor = kvp.Value.AuthorCommitCounts
                        .OrderByDescending(x => x.Value)
                        .FirstOrDefault();

                    metric.PrimaryOwner = string.IsNullOrEmpty(topAuthor.Key) ? "Unknown" : topAuthor.Key;
                }
            }
        }

        private string FindGitRoot(string path)
        {
            var dir = new DirectoryInfo(path);
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, ".git")))
                    return dir.FullName;
                dir = dir.Parent;
            }
            return null;
        }
    }
}