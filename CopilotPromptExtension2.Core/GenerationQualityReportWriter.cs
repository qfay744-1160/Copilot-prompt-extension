using System;
using System.IO;

namespace CopilotPromptExtension2.Core
{
    public sealed class GenerationQualityReportWriter
    {
        public string Write(string solutionPath, string markdown)
        {
            if (string.IsNullOrWhiteSpace(solutionPath))
            {
                throw new ArgumentException("Solution path is required.", nameof(solutionPath));
            }

            var generationDirectory = Path.Combine(Path.GetDirectoryName(solutionPath), ".generation");
            Directory.CreateDirectory(generationDirectory);
            var reportPath = Path.Combine(generationDirectory, "generated-code-quality-report.md");
            File.WriteAllText(reportPath, markdown ?? string.Empty);
            return reportPath;
        }
    }
}
