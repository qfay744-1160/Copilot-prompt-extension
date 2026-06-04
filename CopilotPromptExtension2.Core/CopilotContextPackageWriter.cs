using System;
using System.IO;

namespace CopilotPromptExtension2.Core
{
    public sealed class CopilotContextPackageWriter
    {
        public string WriteApprovedPrompt(string solutionPath, string prompt)
        {
            if (string.IsNullOrWhiteSpace(solutionPath))
            {
                throw new ArgumentException("Solution path is required.", nameof(solutionPath));
            }

            var generationDirectory = Path.Combine(Path.GetDirectoryName(solutionPath), ".generation");
            Directory.CreateDirectory(generationDirectory);
            var path = Path.Combine(generationDirectory, "copilot-approved-context.md");
            File.WriteAllText(path, prompt ?? string.Empty);
            return path;
        }
    }
}
