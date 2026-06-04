using CopilotPromptExtension2.Core;
using System;
using System.IO;
using System.IO.Compression;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class RequirementDocumentReaderTests : IDisposable
    {
        private readonly string tempDirectory = Path.Combine(Path.GetTempPath(), "CopilotPromptExtension2.DocxTests", Guid.NewGuid().ToString("N"));

        public RequirementDocumentReaderTests()
        {
            Directory.CreateDirectory(tempDirectory);
        }

        [Fact]
        public void Read_ExtractsParagraphTextFromDocx()
        {
            var path = Path.Combine(tempDirectory, "requirement.docx");
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("word/document.xml");
                using (var writer = new StreamWriter(entry.Open()))
                {
                    writer.Write("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>Create TravelCard</w:t></w:r></w:p><w:p><w:r><w:t>Validate customer ID</w:t></w:r></w:p></w:body></w:document>");
                }
            }

            var content = new RequirementDocumentReader().Read(path);

            Assert.Contains("Create TravelCard", content);
            Assert.Contains("Validate customer ID", content);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, true);
            }
        }
    }
}
