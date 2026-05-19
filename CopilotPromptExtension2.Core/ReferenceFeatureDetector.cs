using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CopilotPromptExtension2.Core
{
    public sealed class ReferenceFeatureDetector
    {
        private static readonly string[] ExcludedDirectoryTokens =
        {
            "\\bin\\",
            "\\obj\\",
            "\\.git\\",
            "\\.vs\\",
            "\\node_modules\\",
            "\\packages\\",
            "\\dist\\",
            "\\coverage\\"
        };

        private static readonly string[] ExcludedFileSuffixes =
        {
            ".Designer.cs",
            ".g.cs",
            ".generated.cs"
        };

        public ReferenceFeatureMatch Detect(ProjectContextSnapshot snapshot, string sourceFeatureName)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (string.IsNullOrWhiteSpace(sourceFeatureName))
            {
                return new ReferenceFeatureMatch(sourceFeatureName, Array.Empty<ReferenceFeatureFile>(), true, "Reference feature is not specified.");
            }

            var files = snapshot.Projects
                .SelectMany(project => project.Items.Select(item => new { Project = project, Item = item }))
                .Where(value => IsEligibleSourceFile(value.Item.FilePath))
                .Where(value => ContainsFeatureToken(value.Item.Name, value.Item.FilePath, sourceFeatureName))
                .Select(value => new ReferenceFeatureFile(value.Project.Name, value.Item.Name, value.Item.FilePath))
                .OrderBy(value => value.FilePath, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var requiresManualSelection = files.Count == 0;
            var message = requiresManualSelection
                ? "No clear reference files were detected. Ask the developer to manually select reference files."
                : files.Count + " reference files detected.";

            return new ReferenceFeatureMatch(sourceFeatureName, files, requiresManualSelection, message);
        }

        internal static bool IsEligibleSourceFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return false;
            }

            var normalized = filePath.Replace('/', '\\');
            if (ExcludedDirectoryTokens.Any(token => normalized.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return false;
            }

            if (ExcludedFileSuffixes.Any(suffix => normalized.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            return normalized.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsFeatureToken(string name, string filePath, string sourceFeatureName)
        {
            return Contains(name, sourceFeatureName) || Contains(filePath, sourceFeatureName);
        }

        private static bool Contains(string value, string token)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                   value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    public sealed class ReferenceFeatureMatch
    {
        public ReferenceFeatureMatch(string featureName, IReadOnlyList<ReferenceFeatureFile> files, bool requiresManualSelection, string message)
        {
            FeatureName = featureName;
            Files = files;
            RequiresManualSelection = requiresManualSelection;
            Message = message;
        }

        public string FeatureName { get; }

        public IReadOnlyList<ReferenceFeatureFile> Files { get; }

        public bool RequiresManualSelection { get; }

        public string Message { get; }
    }

    public sealed class ReferenceFeatureFile
    {
        public ReferenceFeatureFile(string projectName, string name, string filePath)
        {
            ProjectName = projectName;
            Name = name;
            FilePath = filePath;
        }

        public string ProjectName { get; }

        public string Name { get; }

        public string FilePath { get; }
    }
}
