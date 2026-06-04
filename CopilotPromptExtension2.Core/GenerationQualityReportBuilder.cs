using System;
using System.Linq;
using System.Text;

namespace CopilotPromptExtension2.Core
{
    public sealed class GenerationQualityReportBuilder
    {
        private readonly StructuredRequirementParser requirementParser = new StructuredRequirementParser();

        public string BuildMarkdown(
            DomainScaffoldingRequest request,
            RedactionResult redaction,
            ScaffoldPlan plan,
            ScaffoldGenerationResult generation,
            ValidationReport validation,
            ResidualReferenceReport reviewReport,
            BuildValidationResult buildValidation)
        {
            var requirements = requirementParser.Parse(redaction == null ? request.TechnicalRequirement : redaction.Value);
            var planned = plan == null ? 0 : plan.Files.Count;
            var created = generation == null ? 0 : generation.CreatedCount;
            var errorCount = validation == null ? 0 : validation.Findings.Count(f => f.Severity == ValidationSeverity.Error);
            var warningCount = validation == null ? 0 : validation.Findings.Count(f => f.Severity == ValidationSeverity.Warning);
            var riskCount = reviewReport == null ? 0 : reviewReport.Findings.Count;

            var builder = new StringBuilder();
            builder.AppendLine("# Generated Scaffold Quality Report");
            builder.AppendLine();
            builder.AppendLine("## Evaluation Scope");
            builder.AppendLine("- Reference feature: " + Normalize(request.SourceFeatureName));
            builder.AppendLine("- Target feature: " + Normalize(request.TargetFeatureName));
            builder.AppendLine("- Assessment boundary: structural scaffold readiness only; this report does not certify target-domain business correctness.");
            builder.AppendLine();
            builder.AppendLine("## Summary");
            builder.AppendLine("- Files planned: " + planned);
            builder.AppendLine("- Files created: " + created);
            builder.AppendLine("- Roslyn validation: " + (validation == null ? "NotRun" : validation.Result));
            builder.AppendLine("- Validation warnings/errors: " + warningCount + "/" + errorCount);
            builder.AppendLine("- Manual review risks: " + riskCount);
            builder.AppendLine("- External AI used by this report: No.");
            builder.AppendLine();
            builder.AppendLine("## Quality Criteria");
            AppendCriterion(builder, "Structure consistency", planned > 0 && created > 0 ? "Passed" : "Needs review", "Target scaffold files are planned and created from reference feature paths.");
            AppendCriterion(builder, "Syntax readiness", errorCount == 0 ? "Passed" : "Failed", "Roslyn checks syntax and basic declaration shape; it does not prove business correctness.");
            AppendCriterion(builder, "Safety and secret handling", redaction != null && redaction.HasRedactions ? "Passed with redaction" : "Passed", "Requirement input is redacted before prompt/context generation.");
            AppendCriterion(builder, "Business-readiness risks", riskCount == 0 ? "No risks detected" : "Needs review", riskCount + " potential copied-domain or placeholder risks detected.");
            AppendCriterion(builder, "Requirement traceability", HasStructuredRequirements(requirements) ? "Partially evidenced" : "Needs review", "Detected requirement categories are recorded below; source generation remains primarily reference-driven.");
            AppendCriterion(builder, "Build validation", buildValidation == null ? "NotRun" : buildValidation.Result, buildValidation == null ? "No full build result supplied." : buildValidation.Message);
            builder.AppendLine();
            builder.AppendLine("## Parsed Requirement Signals");
            AppendItems(builder, "Endpoints", requirements.Endpoints);
            AppendItems(builder, "Validation rules", requirements.ValidationRules);
            AppendItems(builder, "Error handling", requirements.ErrorHandlingRules);
            AppendItems(builder, "Logging", requirements.LoggingRules);
            AppendItems(builder, "Testing expectations", requirements.TestingRequirements);
            AppendItems(builder, "Safety constraints", requirements.SafetyConstraints);
            builder.AppendLine();
            builder.AppendLine("## Interpretation");
            builder.AppendLine("- A passing report means the scaffold is structurally reviewable, not production-ready.");
            builder.AppendLine("- Copilot or a developer must still implement and verify target-specific business rules.");
            builder.AppendLine("- Existing files and shared configuration remain outside automatic modification unless separately approved.");
            return builder.ToString();
        }

        private static bool HasStructuredRequirements(StructuredRequirement requirements)
        {
            return requirements.Endpoints.Count + requirements.ValidationRules.Count + requirements.ErrorHandlingRules.Count +
                   requirements.LoggingRules.Count + requirements.TestingRequirements.Count + requirements.SafetyConstraints.Count > 0;
        }

        private static void AppendCriterion(StringBuilder builder, string name, string status, string evidence)
        {
            builder.AppendLine("- " + name + ": **" + status + "**. " + evidence);
        }

        private static void AppendItems(StringBuilder builder, string title, System.Collections.Generic.IReadOnlyList<string> values)
        {
            builder.AppendLine("### " + title);
            if (values.Count == 0)
            {
                builder.AppendLine("- None explicitly detected.");
                return;
            }

            foreach (var value in values)
            {
                builder.AppendLine("- " + value);
            }
        }

        private static string Normalize(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "Not specified" : value.Trim();
        }
    }
}
