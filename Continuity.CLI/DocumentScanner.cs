using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Continuity.Schema;
using UglyToad.PdfPig;

namespace Continuity.Core
{
    public class DocumentScanner
    {
        // Knowledge Artifacts we want to read
        private static readonly string[] _supportedExtensions = { ".md", ".txt", ".pdf", ".json", ".xml" };

        public List<Entity> ScanForDocuments(string rootPath)
        {
            var entities = new List<Entity>();

            // 1. Find all relevant files (ignoring bin/obj)
            var files = Directory.EnumerateFiles(rootPath, "*.*", SearchOption.AllDirectories)
                                 .Where(f => _supportedExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));

            foreach (var filePath in files)
            {
                if (filePath.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                    filePath.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                    continue;

                string fileName = Path.GetFileName(filePath);
                string ext = Path.GetExtension(filePath).ToLowerInvariant();

                // 2. Create the Entity (Type = Document)
                entities.Add(new Entity
                {
                    Id = SchemaAdapter.GenerateId("doc", filePath),
                    Type = EntityType.Document,
                    Name = fileName,
                    Location = new Dictionary<string, string> { { "path", filePath } },
                    Attributes = new Dictionary<string, object>
                    {
                        { "extension", ext },
                        { "is_binary", ext == ".pdf" }
                    }
                });
            }
            return entities;
        }

        // Universal Reader: Handles Text and PDFs transparently
        public static async Task<string> ReadDocumentContentAsync(string filePath)
        {
            try
            {
                if (Path.GetExtension(filePath).ToLowerInvariant() == ".pdf")
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var pdf = PdfDocument.Open(filePath);
                            return string.Join(" ", pdf.GetPages().Select(p => p.Text));
                        }
                        catch { return ""; }
                    });
                }
                return await File.ReadAllTextAsync(filePath);
            }
            catch { return ""; }
        }
    }
}