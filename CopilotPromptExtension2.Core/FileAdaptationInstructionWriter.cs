using System;
using System.IO;

namespace CopilotPromptExtension2.Core
{
    public sealed class FileAdaptationInstructionWriter
    {
        public string Write(string solutionPath, string markdown)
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

            var reportPath = Path.Combine(generationDirectory, "file-adaptation-instructions.md");
            File.WriteAllText(reportPath, markdown ?? string.Empty);
            return reportPath;
        }
    }
}
