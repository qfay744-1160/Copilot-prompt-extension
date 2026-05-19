using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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

            var plans = referenceFeature.Files
                .Select(file => CreateFilePlan(request, file))
                .ToList();

            return new ScaffoldPlan(plans, plans.Any(plan => plan.Exists), "Scaffold preview generated. Existing files will be skipped by default.");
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
