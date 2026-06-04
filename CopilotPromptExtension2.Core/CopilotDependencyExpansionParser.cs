using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CopilotPromptExtension2.Core
{
    public sealed class CopilotDependencyExpansionParser
    {
        public CopilotDependencyExpansionRequest Parse(
            DomainScaffoldingRequest request,
            ScaffoldPlan scaffoldPlan,
            string patchPreviewMarkdown)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (scaffoldPlan == null)
            {
                throw new ArgumentNullException(nameof(scaffoldPlan));
            }

            var markdown = patchPreviewMarkdown ?? string.Empty;
            var markerIndex = markdown.IndexOf("## Dependency Expansion Required", StringComparison.OrdinalIgnoreCase);
            if (markerIndex < 0)
            {
                return CopilotDependencyExpansionRequest.Empty();
            }

            var dependencySection = markdown.Substring(markerIndex);
            var requestedPaths = Regex.Matches(
                    dependencySection,
                    @"`(?<path>[A-Za-z]:\\[^`\r\n]+\.cs)`",
                    RegexOptions.IgnoreCase)
                .Cast<Match>()
                .Select(match => match.Groups["path"].Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var allowedFiles = new List<ScaffoldFilePlan>();
            var rejectedPaths = new List<string>();
            foreach (var path in requestedPaths)
            {
                var file = scaffoldPlan.Files.FirstOrDefault(plan =>
                    string.Equals(plan.TargetFilePath, path, StringComparison.OrdinalIgnoreCase));
                if (file != null &&
                    File.Exists(file.TargetFilePath) &&
                    CopilotPatchContextBuilder.IsSafeTargetFile(request, file))
                {
                    allowedFiles.Add(file);
                }
                else
                {
                    rejectedPaths.Add(path);
                }
            }

            return new CopilotDependencyExpansionRequest(
                true,
                allowedFiles.Select(file => file.TargetFilePath).ToList(),
                rejectedPaths);
        }
    }

    public sealed class CopilotDependencyExpansionRequest
    {
        public CopilotDependencyExpansionRequest(
            bool dependencyExpansionRequested,
            IReadOnlyList<string> approvableTargetFiles,
            IReadOnlyList<string> rejectedPaths)
        {
            DependencyExpansionRequested = dependencyExpansionRequested;
            ApprovableTargetFiles = approvableTargetFiles;
            RejectedPaths = rejectedPaths;
        }

        public bool DependencyExpansionRequested { get; }

        public IReadOnlyList<string> ApprovableTargetFiles { get; }

        public IReadOnlyList<string> RejectedPaths { get; }

        public static CopilotDependencyExpansionRequest Empty()
        {
            return new CopilotDependencyExpansionRequest(false, Array.Empty<string>(), Array.Empty<string>());
        }
    }
}
