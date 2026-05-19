using System;
using System.IO;

namespace CopilotPromptExtension2.Core
{
    public sealed class GenerationSummaryWriter
    {
        public string Write(string solutionPath, string summaryJson)
        {
            if (string.IsNullOrWhiteSpace(solutionPath))
            {
                throw new ArgumentException("Solution path is required.", nameof(solutionPath));
            }

            var solutionDirectory = Path.GetDirectoryName(solutionPath);
            if (string.IsNullOrWhiteSpace(solutionDirectory))
            {
                throw new ArgumentException("Solution directory is required.", nameof(solutionPath));
            }

            var generationDirectory = Path.Combine(solutionDirectory, ".generation");
            Directory.CreateDirectory(generationDirectory);

            var reportPath = Path.Combine(generationDirectory, "generation-log.json");
            File.WriteAllText(reportPath, summaryJson ?? "{}");
            return reportPath;
        }
    }
}
