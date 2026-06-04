using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace CopilotPromptExtension2.Core
{
    public sealed class RequirementDocumentReader
    {
        public string Read(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("Requirement document path is required.", nameof(filePath));
            }

            var extension = Path.GetExtension(filePath);
            if (string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, ".md", StringComparison.OrdinalIgnoreCase))
            {
                return File.ReadAllText(filePath);
            }

            if (string.Equals(extension, ".docx", StringComparison.OrdinalIgnoreCase))
            {
                return ReadDocx(filePath);
            }

            throw new NotSupportedException("Supported requirement documents are .txt, .md, and .docx files.");
        }

        private static string ReadDocx(string filePath)
        {
            using (var package = ZipFile.OpenRead(filePath))
            {
                var entry = package.GetEntry("word/document.xml");
                if (entry == null)
                {
                    throw new InvalidDataException("The Word document does not contain word/document.xml.");
                }

                using (var stream = entry.Open())
                {
                    var document = XDocument.Load(stream);
                    XNamespace word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
                    var paragraphs = document
                        .Descendants(word + "p")
                        .Select(paragraph => string.Concat(paragraph.Descendants(word + "t").Select(text => text.Value)))
                        .Where(text => !string.IsNullOrWhiteSpace(text));

                    return string.Join(Environment.NewLine, paragraphs);
                }
            }
        }
    }
}
