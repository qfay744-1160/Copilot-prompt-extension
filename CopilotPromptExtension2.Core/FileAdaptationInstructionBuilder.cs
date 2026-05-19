using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CopilotPromptExtension2.Core
{
    public sealed class FileAdaptationInstructionBuilder
    {
        private readonly RequirementChunker requirementChunker;
        private readonly SensitiveDataRedactor sensitiveDataRedactor;

        public FileAdaptationInstructionBuilder()
            : this(new RequirementChunker(), new SensitiveDataRedactor())
        {
        }

        public FileAdaptationInstructionBuilder(RequirementChunker requirementChunker, SensitiveDataRedactor sensitiveDataRedactor)
        {
            this.requirementChunker = requirementChunker ?? throw new ArgumentNullException(nameof(requirementChunker));
            this.sensitiveDataRedactor = sensitiveDataRedactor ?? throw new ArgumentNullException(nameof(sensitiveDataRedactor));
        }

        public string BuildMarkdown(DomainScaffoldingRequest request, ScaffoldPlan scaffoldPlan)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var redaction = sensitiveDataRedactor.Redact(request.TechnicalRequirement);
            var requirementChunks = requirementChunker.Chunk(redaction.Value);
            var files = scaffoldPlan == null ? Array.Empty<ScaffoldFilePlan>() : scaffoldPlan.Files.ToArray();

            var builder = new StringBuilder();
            builder.AppendLine("# Per-File Business Adaptation Plan");
            builder.AppendLine();
            builder.AppendLine("## Scope");
            builder.AppendLine("- Reference feature: " + Normalize(request.SourceFeatureName));
            builder.AppendLine("- Target feature: " + Normalize(request.TargetFeatureName));
            builder.AppendLine("- Purpose: convert the generated scaffold from structural copy into target-domain business logic.");
            builder.AppendLine("- Safety: review each file manually; do not modify project files or global configuration unless explicitly approved.");
            builder.AppendLine();
            builder.AppendLine("## Requirement Context");

            foreach (var chunk in requirementChunks)
            {
                builder.AppendLine("### Chunk " + chunk.Index + ": " + Normalize(chunk.Title));
                builder.AppendLine(chunk.Body);
                builder.AppendLine();
            }

            builder.AppendLine("## File Instructions");
            if (files.Length == 0)
            {
                builder.AppendLine("- No files were proposed. Select reference files first, then regenerate the plan.");
                return builder.ToString();
            }

            foreach (var file in files.Take(80))
            {
                builder.AppendLine("### " + NormalizePath(file.TargetFilePath));
                builder.AppendLine("- Reference file: " + NormalizePath(file.ReferenceFilePath));
                builder.AppendLine("- Planned action: " + file.Action);
                foreach (var instruction in BuildInstructionsForFile(request, file))
                {
                    builder.AppendLine("- " + instruction);
                }

                builder.AppendLine();
            }

            if (files.Length > 80)
            {
                builder.AppendLine("- " + (files.Length - 80).ToString() + " additional files omitted for prompt size.");
            }

            return builder.ToString();
        }

        private static IEnumerable<string> BuildInstructionsForFile(DomainScaffoldingRequest request, ScaffoldFilePlan file)
        {
            var path = file.TargetFilePath ?? string.Empty;
            var name = Path.GetFileName(path) ?? string.Empty;
            var normalized = path.Replace('/', '\\');
            var instructions = new List<string>
            {
                "Replace remaining reference-domain terms, constants, comments, routes, test data, and examples with target-domain equivalents.",
                "Keep the reference architecture and dependency boundaries, but update behavior to match the technical requirement chunks.",
                "Remove copied behavior that only applies to " + Normalize(request.SourceFeatureName) + " and record any unresolved assumptions."
            };

            if (Contains(normalized, "\\Tests\\") || Contains(normalized, ".UnitTests\\") || Contains(name, "Test"))
            {
                instructions.Add("Rewrite test names, arrange data, mocks, expected responses, and assertions for the target feature behavior.");
                instructions.Add("Cover success, validation failure, dependency failure, mapping behavior, and error handling.");
            }
            else if (Contains(normalized, "\\Controllers\\") || Contains(name, "Controller"))
            {
                instructions.Add("Update route names, action names, request/response contracts, validation flow, logging, and HTTP status handling for " + Normalize(request.TargetFeatureName) + ".");
                instructions.Add("Keep actions asynchronous when dependencies perform I/O.");
            }
            else if (Contains(normalized, "\\Mappers\\") || Contains(name, "Mapper"))
            {
                instructions.Add("Map target request fields to target operation/domain models; do not leave copied source-field mappings unless they still apply.");
                instructions.Add("Add null/validation-safe mapping behavior consistent with the reference mapper tests.");
            }
            else if (Contains(normalized, "\\Processors\\") || Contains(name, "Processor"))
            {
                instructions.Add("Rewrite orchestration steps for the target business workflow, including dependency calls, failure handling, and response state transitions.");
                instructions.Add("Preserve dependency injection style and async boundaries from the reference processor.");
            }
            else if (Contains(normalized, "\\Services\\") || Contains(name, "Service") || Contains(name, "Updater"))
            {
                instructions.Add("Adapt external/internal service calls, update logic, status handling, and retry/error behavior to the target feature.");
                instructions.Add("Check for source-specific prefixes such as APay and rename them when they represent business semantics, not shared library names.");
            }
            else if (Contains(normalized, "\\Managers\\") || Contains(name, "Manager"))
            {
                instructions.Add("Update domain coordination, validation rules, and exception handling to reflect the target feature requirements.");
            }
            else if (Contains(normalized, "\\Dal\\") || Contains(name, "Dal"))
            {
                instructions.Add("Update persistence model names, lookup keys, query assumptions, and repository contracts for the target domain.");
            }
            else if (Contains(normalized, "\\Models\\") || Contains(name, "Request") || Contains(name, "Response"))
            {
                instructions.Add("Replace copied fields with target request/response fields from the requirement; keep only shared fields that still make business sense.");
                instructions.Add("Update enums, state names, default values, and serialization contracts for the target domain.");
            }
            else if (Contains(normalized, "\\ErrorHandling\\") || Contains(name, "Error"))
            {
                instructions.Add("Create target-specific error codes/messages and map validation/dependency failures to the existing error-handling style.");
            }
            else if (Contains(name, "DependencyModule") || Contains(name, "ApplicationStarter"))
            {
                instructions.Add("Review DI registrations and startup hooks for the target feature; do not apply project/global registration changes without approval.");
            }

            return instructions;
        }

        private static bool Contains(string value, string token)
        {
            return value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string Normalize(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "Not specified" : value.Trim();
        }

        private static string NormalizePath(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "Not specified" : value;
        }
    }
}
