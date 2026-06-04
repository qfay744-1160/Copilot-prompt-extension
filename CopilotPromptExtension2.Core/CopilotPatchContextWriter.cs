using System;
using System.IO;

namespace CopilotPromptExtension2.Core
{
    public sealed class CopilotPatchContextWriter
    {
        public string WriteApprovedContext(string solutionPath, CopilotPatchContextPackage package)
        {
            if (string.IsNullOrWhiteSpace(solutionPath))
            {
                throw new ArgumentException("Solution path is required.", nameof(solutionPath));
            }

            if (package == null)
            {
                throw new ArgumentNullException(nameof(package));
            }

            var generationDirectory = Path.Combine(Path.GetDirectoryName(solutionPath), ".generation");
            Directory.CreateDirectory(generationDirectory);
            var path = Path.Combine(generationDirectory, "copilot-patch-approved-context.md");
            File.WriteAllText(path, package.Markdown ?? string.Empty);
            return path;
        }
    }
}
