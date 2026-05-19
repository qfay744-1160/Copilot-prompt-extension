using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CopilotPromptExtension2.Core
{
    public sealed class ScaffoldFileGenerator
    {
        public ScaffoldGenerationResult Generate(DomainScaffoldingRequest request, ScaffoldPlan plan)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            var results = new List<ScaffoldFileGenerationResult>();
            foreach (var file in plan.Files)
            {
                results.Add(GenerateFile(request, file));
            }

            return new ScaffoldGenerationResult(results);
        }

        private static ScaffoldFileGenerationResult GenerateFile(DomainScaffoldingRequest request, ScaffoldFilePlan file)
        {
            if (file.Action == ScaffoldAction.SkipExisting || File.Exists(file.TargetFilePath))
            {
                return ScaffoldFileGenerationResult.Skipped(file.TargetFilePath, "Target file already exists.");
            }

            if (!File.Exists(file.ReferenceFilePath))
            {
                return ScaffoldFileGenerationResult.Failed(file.TargetFilePath, "Reference file does not exist.");
            }

            try
            {
                var targetDirectory = Path.GetDirectoryName(file.TargetFilePath);
                if (!string.IsNullOrWhiteSpace(targetDirectory))
                {
                    Directory.CreateDirectory(targetDirectory);
                }

                var content = File.ReadAllText(file.ReferenceFilePath);
                content = FeatureTokenMap.FromRequest(request).Apply(content);
                File.WriteAllText(file.TargetFilePath, content);
                return ScaffoldFileGenerationResult.Created(file.TargetFilePath);
            }
            catch (IOException ex)
            {
                return ScaffoldFileGenerationResult.Failed(file.TargetFilePath, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return ScaffoldFileGenerationResult.Failed(file.TargetFilePath, ex.Message);
            }
        }

    }

    public sealed class ScaffoldGenerationResult
    {
        public ScaffoldGenerationResult(IReadOnlyList<ScaffoldFileGenerationResult> files)
        {
            Files = files;
        }

        public IReadOnlyList<ScaffoldFileGenerationResult> Files { get; }

        public int CreatedCount
        {
            get { return Files.Count(file => file.Status == ScaffoldFileGenerationStatus.Created); }
        }

        public int SkippedCount
        {
            get { return Files.Count(file => file.Status == ScaffoldFileGenerationStatus.Skipped); }
        }

        public int FailedCount
        {
            get { return Files.Count(file => file.Status == ScaffoldFileGenerationStatus.Failed); }
        }
    }

    public sealed class ScaffoldFileGenerationResult
    {
        private ScaffoldFileGenerationResult(string filePath, ScaffoldFileGenerationStatus status, string message)
        {
            FilePath = filePath;
            Status = status;
            Message = message;
        }

        public string FilePath { get; }

        public ScaffoldFileGenerationStatus Status { get; }

        public string Message { get; }

        public static ScaffoldFileGenerationResult Created(string filePath)
        {
            return new ScaffoldFileGenerationResult(filePath, ScaffoldFileGenerationStatus.Created, "Created.");
        }

        public static ScaffoldFileGenerationResult Skipped(string filePath, string message)
        {
            return new ScaffoldFileGenerationResult(filePath, ScaffoldFileGenerationStatus.Skipped, message);
        }

        public static ScaffoldFileGenerationResult Failed(string filePath, string message)
        {
            return new ScaffoldFileGenerationResult(filePath, ScaffoldFileGenerationStatus.Failed, message);
        }
    }

    public enum ScaffoldFileGenerationStatus
    {
        Created,
        Skipped,
        Failed
    }
}
