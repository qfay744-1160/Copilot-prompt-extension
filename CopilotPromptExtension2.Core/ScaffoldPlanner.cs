using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CopilotPromptExtension2.Core
{
    public sealed class ScaffoldPlanner
    {
        public ScaffoldPlan CreatePlan(DomainScaffoldingRequest request, ReferenceFeatureMatch referenceFeature)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (referenceFeature == null || referenceFeature.Files.Count == 0)
            {
                return new ScaffoldPlan(Array.Empty<ScaffoldFilePlan>(), true, "No scaffold files can be proposed until reference files are selected.");
            }

            var excludedCount = referenceFeature.Files.Count(file => ShouldExcludeFile(request, file.FilePath));
            var plans = referenceFeature.Files
                .Where(file => !ShouldExcludeFile(request, file.FilePath))
                .Select(file => CreateFilePlan(request, file))
                .ToList();

            var message = "Scaffold preview generated. Existing files will be skipped by default.";
            if (excludedCount > 0)
            {
                message += " " + excludedCount + " reference file(s) excluded by explicit technical requirement constraints.";
            }

            return new ScaffoldPlan(plans, plans.Any(plan => plan.Exists), message);
        }

        private static bool ShouldExcludeFile(DomainScaffoldingRequest request, string sourcePath)
        {
            var requirement = request.TechnicalRequirement ?? string.Empty;
            var normalizedPath = (sourcePath ?? string.Empty).Replace('/', '\\');

            if (IsExplicitlyExcluded(requirement, "verify") &&
                normalizedPath.IndexOf("Verify", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (IsExplicitlyExcluded(requirement, "update") &&
                (normalizedPath.IndexOf("Update", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 normalizedPath.IndexOf("Updater", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }

            if (requirement.IndexOf("do not use mock data in production", StringComparison.OrdinalIgnoreCase) >= 0 &&
                normalizedPath.IndexOf("\\MockData\\", StringComparison.OrdinalIgnoreCase) >= 0 &&
                normalizedPath.IndexOf(".UnitTests\\", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return true;
            }

            return false;
        }

        private static bool IsExplicitlyExcluded(string requirement, string workflow)
        {
            return Regex.IsMatch(
                requirement ?? string.Empty,
                @"\b(do not|don't|exclude|without|no)\b[^\r\n.]*\b" + Regex.Escape(workflow) + @"\w*\b",
                RegexOptions.IgnoreCase);
        }

        private static ScaffoldFilePlan CreateFilePlan(DomainScaffoldingRequest request, ReferenceFeatureFile referenceFile)
        {
            var targetPath = FeatureTokenMap.FromRequest(request).Apply(referenceFile.FilePath);
            var exists = File.Exists(targetPath);
            var action = exists ? ScaffoldAction.SkipExisting : ScaffoldAction.Create;
            return new ScaffoldFilePlan(referenceFile.FilePath, targetPath, action, exists);
        }
    }

    public sealed class ScaffoldPlan
    {
        public ScaffoldPlan(IReadOnlyList<ScaffoldFilePlan> files, bool hasConflicts, string message)
        {
            Files = files;
            HasConflicts = hasConflicts;
            Message = message;
        }

        public IReadOnlyList<ScaffoldFilePlan> Files { get; }

        public bool HasConflicts { get; }

        public string Message { get; }
    }

    public sealed class ScaffoldFilePlan
    {
        public ScaffoldFilePlan(string referenceFilePath, string targetFilePath, ScaffoldAction action, bool exists)
        {
            ReferenceFilePath = referenceFilePath;
            TargetFilePath = targetFilePath;
            Action = action;
            Exists = exists;
        }

        public string ReferenceFilePath { get; }

        public string TargetFilePath { get; }

        public ScaffoldAction Action { get; }

        public bool Exists { get; }
    }

    public enum ScaffoldAction
    {
        Create,
        SkipExisting
    }
}
