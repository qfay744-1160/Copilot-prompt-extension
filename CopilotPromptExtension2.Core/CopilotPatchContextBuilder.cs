using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CopilotPromptExtension2.Core
{
    public sealed class CopilotPatchContextBuilder
    {
        private const int MaximumFilesPerPreview = 4;
        private const int MaximumSupportingContractFiles = 6;
        private readonly SensitiveDataRedactor redactor = new SensitiveDataRedactor();

        public CopilotPatchContextPackage Build(DomainScaffoldingRequest request, ScaffoldPlan scaffoldPlan)
        {
            return Build(request, scaffoldPlan, Array.Empty<string>());
        }

        public CopilotPatchContextPackage Build(
            DomainScaffoldingRequest request,
            ScaffoldPlan scaffoldPlan,
            IEnumerable<string> approvedAdditionalTargetFiles)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (scaffoldPlan == null)
            {
                throw new ArgumentNullException(nameof(scaffoldPlan));
            }

            var firstBatchFiles = SelectFirstBatch(request, scaffoldPlan).ToList();
            var additionalFiles = SelectApprovedAdditionalFiles(
                request,
                scaffoldPlan,
                firstBatchFiles,
                approvedAdditionalTargetFiles).ToList();
            var files = firstBatchFiles.Concat(additionalFiles).ToList();
            var supportingContracts = SelectSupportingContracts(request, scaffoldPlan, files).ToList();
            var markdown = new StringBuilder();
            var redactionCount = 0;
            var requirement = redactor.Redact(request.TechnicalRequirement);
            redactionCount += requirement.RedactionCount;

            markdown.AppendLine("# Approved Copilot Patch Preview Context");
            markdown.AppendLine();
            markdown.AppendLine("## Safety Boundary");
            markdown.AppendLine("- This request is for candidate replacement code in markdown only. Do not apply changes.");
            markdown.AppendLine("- Reference feature `" + request.SourceFeatureName + "` is read-only context and must never be modified.");
            markdown.AppendLine("- Only the listed `" + request.TargetFeatureName + "` target files may receive candidate replacement code.");
            markdown.AppendLine("- Do not propose changes to project files, solution files, startup/global configuration, shared code, or secrets.");
            markdown.AppendLine("- Do not introduce mock production data, `NotImplementedException`, fixed tokens, credentials, or placeholder business behavior.");
            markdown.AppendLine();
            markdown.AppendLine("## Technical Requirement");
            markdown.AppendLine(requirement.Value);
            markdown.AppendLine();
            markdown.AppendLine("## Requested Output Format");
            markdown.AppendLine("- For each approved editable file, provide a heading `### Target File: <exact target path>`.");
            markdown.AppendLine("- Under each heading, provide a complete candidate replacement in a `csharp` fenced code block.");
            markdown.AppendLine("- Explain the requirement addressed and any unresolved assumption after each file.");
            markdown.AppendLine("- Do not provide candidate code for any path not listed below.");
            markdown.AppendLine("- Preserve existing public method signatures unless every affected interface and caller is included in the editable batch.");
            markdown.AppendLine("- Do not introduce a new model type, property, or ErrorHandler method unless its defining file is included in the editable batch.");
            markdown.AppendLine("- Do not change service parameter meaning unless its interface and implementation are included in the editable batch.");
            markdown.AppendLine("- If these files are insufficient for a correct change, return `## Dependency Expansion Required` and list the additional files instead of speculative code.");
            markdown.AppendLine();
            markdown.AppendLine("## Approved Editable Batch");

            if (files.Count == 0)
            {
                markdown.AppendLine("- No eligible first-batch target files were generated.");
            }

            foreach (var file in firstBatchFiles)
            {
                markdown.AppendLine("- Editable target: `" + file.TargetFilePath + "`");
                markdown.AppendLine("  Read-only reference: `" + file.ReferenceFilePath + "`");
            }

            if (additionalFiles.Count > 0)
            {
                markdown.AppendLine();
                markdown.AppendLine("### Developer-Approved Dependency Expansion");
                foreach (var file in additionalFiles)
                {
                    markdown.AppendLine("- Editable target: `" + file.TargetFilePath + "`");
                    markdown.AppendLine("  Read-only reference: `" + file.ReferenceFilePath + "`");
                }
            }

            foreach (var file in files)
            {
                AppendFileContent(markdown, "Read-Only Reference File", file.ReferenceFilePath, ref redactionCount);
                AppendFileContent(markdown, "Editable Target Scaffold File", file.TargetFilePath, ref redactionCount);
            }

            if (supportingContracts.Count > 0)
            {
                markdown.AppendLine();
                markdown.AppendLine("## Read-Only Target Contract Context");
                markdown.AppendLine("- These target files are supplied to prevent contract guessing. They are not approved for candidate replacement in this batch.");
                foreach (var contract in supportingContracts)
                {
                    AppendFileContent(markdown, "Read-Only Target Contract File", contract.TargetFilePath, ref redactionCount);
                }
            }

            markdown.AppendLine("## Final Instruction");
            markdown.AppendLine("Generate candidate code only for the approved editable target files above. If a correct implementation requires changing a read-only contract file, request dependency expansion rather than inventing an incompatible replacement. The developer will review the candidate before any local source change.");

            return new CopilotPatchContextPackage(
                markdown.ToString(),
                files.Select(file => file.TargetFilePath).ToList(),
                additionalFiles.Select(file => file.TargetFilePath).ToList(),
                redactionCount);
        }

        private static IEnumerable<ScaffoldFilePlan> SelectFirstBatch(DomainScaffoldingRequest request, ScaffoldPlan scaffoldPlan)
        {
            var candidates = scaffoldPlan.Files
                .Where(file => File.Exists(file.TargetFilePath))
                .Where(file => IsSafeTargetFile(request, file))
                .ToList();

            var preferred = candidates
                .Where(IsFirstBatchFile)
                .Take(MaximumFilesPerPreview)
                .ToList();

            return preferred.Count > 0
                ? preferred
                : candidates.Take(MaximumFilesPerPreview);
        }

        internal static bool IsSafeTargetFile(DomainScaffoldingRequest request, ScaffoldFilePlan file)
        {
            var path = (file.TargetFilePath ?? string.Empty).Replace('/', '\\');
            var extension = Path.GetExtension(path);
            if (!string.Equals(extension, ".cs", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var fileName = Path.GetFileName(path);
            return path.IndexOf(request.TargetFeatureName ?? string.Empty, StringComparison.OrdinalIgnoreCase) >= 0 &&
                   path.IndexOf("\\Common\\", StringComparison.OrdinalIgnoreCase) < 0 &&
                   (string.IsNullOrWhiteSpace(request.SourceFeatureName) ||
                    path.IndexOf(request.SourceFeatureName, StringComparison.OrdinalIgnoreCase) < 0) &&
                   !string.Equals(fileName, "AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase) &&
                   !string.Equals(fileName, "Program.cs", StringComparison.OrdinalIgnoreCase) &&
                   !string.Equals(fileName, "Startup.cs", StringComparison.OrdinalIgnoreCase) &&
                   path.IndexOf("\\Properties\\", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static IEnumerable<ScaffoldFilePlan> SelectApprovedAdditionalFiles(
            DomainScaffoldingRequest request,
            ScaffoldPlan scaffoldPlan,
            IReadOnlyCollection<ScaffoldFilePlan> firstBatchFiles,
            IEnumerable<string> approvedAdditionalTargetFiles)
        {
            var requestedPaths = new HashSet<string>(
                approvedAdditionalTargetFiles ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);
            var firstBatchPaths = new HashSet<string>(
                firstBatchFiles.Select(file => file.TargetFilePath),
                StringComparer.OrdinalIgnoreCase);

            return scaffoldPlan.Files
                .Where(file => requestedPaths.Contains(file.TargetFilePath))
                .Where(file => !firstBatchPaths.Contains(file.TargetFilePath))
                .Where(file => File.Exists(file.TargetFilePath))
                .Where(file => IsSafeTargetFile(request, file))
                .Take(MaximumSupportingContractFiles)
                .ToList();
        }

        private static bool IsFirstBatchFile(ScaffoldFilePlan file)
        {
            var path = (file.TargetFilePath ?? string.Empty).Replace('/', '\\');
            var fileName = Path.GetFileName(path);

            return path.IndexOf("\\ErrorHandling\\", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   fileName.IndexOf("ErrorCodes", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   string.Equals(fileName, "TransactionAmountValidator.cs", StringComparison.OrdinalIgnoreCase) ||
                   path.IndexOf("\\Processors\\", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   fileName.IndexOf("Update", StringComparison.OrdinalIgnoreCase) < 0 &&
                   fileName.IndexOf("Processor", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static IEnumerable<ScaffoldFilePlan> SelectSupportingContracts(
            DomainScaffoldingRequest request,
            ScaffoldPlan scaffoldPlan,
            IReadOnlyCollection<ScaffoldFilePlan> editableFiles)
        {
            var hasProcessor = editableFiles.Any(file =>
                file.TargetFilePath.IndexOf("\\Processors\\", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!hasProcessor)
            {
                return Array.Empty<ScaffoldFilePlan>();
            }

            var editablePaths = new HashSet<string>(
                editableFiles.Select(file => file.TargetFilePath),
                StringComparer.OrdinalIgnoreCase);

            return scaffoldPlan.Files
                .Where(file => File.Exists(file.TargetFilePath))
                .Where(file => IsSafeTargetFile(request, file))
                .Where(file => !editablePaths.Contains(file.TargetFilePath))
                .Where(IsProcessorSupportingContract)
                .Take(MaximumSupportingContractFiles)
                .ToList();
        }

        private static bool IsProcessorSupportingContract(ScaffoldFilePlan file)
        {
            var path = (file.TargetFilePath ?? string.Empty).Replace('/', '\\');
            var fileName = Path.GetFileName(path);

            return path.IndexOf("\\Controllers\\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("\\Processors\\", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   fileName.StartsWith("I", StringComparison.OrdinalIgnoreCase) ||
                   path.IndexOf("\\Services\\", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   fileName.StartsWith("I", StringComparison.OrdinalIgnoreCase) &&
                   fileName.IndexOf("Service", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("\\Models\\", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   fileName.IndexOf("ProcessPaymentResponse", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("\\ErrorHandling\\", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   string.Equals(fileName, "ErrorHandler.cs", StringComparison.OrdinalIgnoreCase);
        }

        private void AppendFileContent(StringBuilder markdown, string role, string path, ref int redactionCount)
        {
            markdown.AppendLine();
            markdown.AppendLine("## " + role + ": `" + path + "`");
            if (!File.Exists(path))
            {
                markdown.AppendLine("- File unavailable.");
                return;
            }

            var content = redactor.Redact(File.ReadAllText(path));
            redactionCount += content.RedactionCount;
            markdown.AppendLine("```csharp");
            markdown.AppendLine(content.Value);
            markdown.AppendLine("```");
        }
    }

    public sealed class CopilotPatchContextPackage
    {
        public CopilotPatchContextPackage(
            string markdown,
            IReadOnlyList<string> editableTargetFiles,
            IReadOnlyList<string> additionalEditableTargetFiles,
            int redactionCount)
        {
            Markdown = markdown;
            EditableTargetFiles = editableTargetFiles;
            AdditionalEditableTargetFiles = additionalEditableTargetFiles;
            RedactionCount = redactionCount;
        }

        public string Markdown { get; }

        public IReadOnlyList<string> EditableTargetFiles { get; }

        public IReadOnlyList<string> AdditionalEditableTargetFiles { get; }

        public int RedactionCount { get; }
    }
}
