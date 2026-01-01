using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Continuity.Core
{
    public class HistoryService
    {
        private readonly string _historyFolder;

        public HistoryService(string repoPath)
        {
            // Create a hidden folder inside the repo to store history
            _historyFolder = Path.Combine(repoPath, ".continuity", "history");
            if (!Directory.Exists(_historyFolder))
            {
                Directory.CreateDirectory(_historyFolder);
            }
        }

        public async Task SaveSnapshotAsync(ScanResultData data)
        {
            var filename = $"scan_{DateTime.Now:yyyyMMdd_HHmmss}.json";
            var filePath = Path.Combine(_historyFolder, filename);

            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(filePath, json);
        }

        public async Task<ScanResultData?> GetLastSnapshotAsync()
        {
            var lastFile = Directory.GetFiles(_historyFolder, "scan_*.json")
                                    .OrderByDescending(f => f) // Sort by name (date)
                                    .FirstOrDefault();

            if (lastFile == null) return null;

            try
            {
                var json = await File.ReadAllTextAsync(lastFile);
                return JsonSerializer.Deserialize<ScanResultData>(json);
            }
            catch
            {
                return null; // Corrupt file or format change
            }
        }
    }
}