using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CopilotPromptExtension2.Core
{
    public sealed class GenerationSummaryBuilder
    {
        public string BuildJson(DomainScaffoldingRequest request, RedactionResult redaction, ScaffoldPlan scaffoldPlan, ValidationReport validationReport)
        {
            var builder = new StringBuilder();
            builder.AppendLine("{");
            builder.AppendLine("  \"timestamp\": \"" + Escape(DateTimeOffset.UtcNow.ToString("O")) + "\",");
            builder.AppendLine("  \"referenceFeature\": \"" + Escape(request == null ? null : request.SourceFeatureName) + "\",");
            builder.AppendLine("  \"targetFeature\": \"" + Escape(request == null ? null : request.TargetFeatureName) + "\",");
            builder.AppendLine("  \"sensitiveDataRemoved\": " + ((redaction != null && redaction.HasRedactions) ? "true" : "false") + ",");
            builder.AppendLine("  \"redactionCount\": " + (redaction == null ? 0 : redaction.RedactionCount) + ",");
            builder.AppendLine("  \"validationResult\": \"" + Escape(validationReport == null ? "NotRun" : validationReport.Result) + "\",");
            builder.AppendLine("  \"filesPlanned\": [");

            var files = scaffoldPlan == null ? Array.Empty<ScaffoldFilePlan>() : scaffoldPlan.Files.ToArray();
            for (var i = 0; i < files.Length; i++)
            {
                var suffix = i == files.Length - 1 ? string.Empty : ",";
                builder.AppendLine("    \"" + Escape(files[i].TargetFilePath) + "\"" + suffix);
            }

            builder.AppendLine("  ]");
            builder.AppendLine("}");
            return builder.ToString();
        }

        public string BuildJson(
            DomainScaffoldingRequest request,
            RedactionResult redaction,
            ScaffoldPlan scaffoldPlan,
            ScaffoldGenerationResult generationResult,
            ValidationReport validationReport,
            GitContextInfo gitContext)
        {
            var builder = new StringBuilder();
            builder.AppendLine("{");
            builder.AppendLine("  \"timestamp\": \"" + Escape(DateTimeOffset.UtcNow.ToString("O")) + "\",");
            builder.AppendLine("  \"referenceFeature\": \"" + Escape(request == null ? null : request.SourceFeatureName) + "\",");
            builder.AppendLine("  \"targetFeature\": \"" + Escape(request == null ? null : request.TargetFeatureName) + "\",");
            builder.AppendLine("  \"sensitiveDataRemoved\": " + ((redaction != null && redaction.HasRedactions) ? "true" : "false") + ",");
            builder.AppendLine("  \"redactionCount\": " + (redaction == null ? 0 : redaction.RedactionCount) + ",");
            builder.AppendLine("  \"validationResult\": \"" + Escape(validationReport == null ? "NotRun" : validationReport.Result) + "\",");
            AppendPlannedFiles(builder, scaffoldPlan);
            builder.AppendLine(",");
            AppendGeneratedFiles(builder, generationResult);
            builder.AppendLine(",");
            AppendValidationFindings(builder, validationReport);
            builder.AppendLine(",");
            AppendGitModifiedFiles(builder, gitContext);
            builder.AppendLine("}");
            return builder.ToString();
        }

        private static void AppendPlannedFiles(StringBuilder builder, ScaffoldPlan scaffoldPlan)
        {
            builder.AppendLine("  \"filesPlanned\": [");
            var files = scaffoldPlan == null ? Array.Empty<ScaffoldFilePlan>() : scaffoldPlan.Files.ToArray();
            for (var i = 0; i < files.Length; i++)
            {
                var suffix = i == files.Length - 1 ? string.Empty : ",";
                builder.AppendLine("    {");
                builder.AppendLine("      \"targetFile\": \"" + Escape(files[i].TargetFilePath) + "\",");
                builder.AppendLine("      \"referenceFile\": \"" + Escape(files[i].ReferenceFilePath) + "\",");
                builder.AppendLine("      \"action\": \"" + Escape(files[i].Action.ToString()) + "\",");
                builder.AppendLine("      \"exists\": " + (files[i].Exists ? "true" : "false"));
                builder.AppendLine("    }" + suffix);
            }

            builder.Append("  ]");
        }

        private static void AppendGeneratedFiles(StringBuilder builder, ScaffoldGenerationResult generationResult)
        {
            builder.AppendLine("  \"filesGenerated\": [");
            var files = generationResult == null ? Array.Empty<ScaffoldFileGenerationResult>() : generationResult.Files.ToArray();
            for (var i = 0; i < files.Length; i++)
            {
                var suffix = i == files.Length - 1 ? string.Empty : ",";
                builder.AppendLine("    {");
                builder.AppendLine("      \"file\": \"" + Escape(files[i].FilePath) + "\",");
                builder.AppendLine("      \"status\": \"" + Escape(files[i].Status.ToString()) + "\",");
                builder.AppendLine("      \"message\": \"" + Escape(files[i].Message) + "\"");
                builder.AppendLine("    }" + suffix);
            }

            builder.Append("  ]");
        }

        private static void AppendValidationFindings(StringBuilder builder, ValidationReport validationReport)
        {
            builder.AppendLine("  \"validationFindings\": [");
            var findings = validationReport == null ? Array.Empty<ValidationFinding>() : validationReport.Findings.ToArray();
            for (var i = 0; i < findings.Length; i++)
            {
                var suffix = i == findings.Length - 1 ? string.Empty : ",";
                builder.AppendLine("    {");
                builder.AppendLine("      \"severity\": \"" + Escape(findings[i].Severity.ToString()) + "\",");
                builder.AppendLine("      \"message\": \"" + Escape(findings[i].Message) + "\"");
                builder.AppendLine("    }" + suffix);
            }

            builder.Append("  ]");
        }

        private static void AppendGitModifiedFiles(StringBuilder builder, GitContextInfo gitContext)
        {
            builder.AppendLine("  \"gitModifiedFiles\": [");
            var files = SplitLines(gitContext == null || !gitContext.IsAvailable ? null : gitContext.ModifiedFiles).ToArray();
            for (var i = 0; i < files.Length; i++)
            {
                var suffix = i == files.Length - 1 ? string.Empty : ",";
                builder.AppendLine("    \"" + Escape(files[i]) + "\"" + suffix);
            }

            builder.AppendLine("  ]");
        }

        private static IEnumerable<string> SplitLines(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return Array.Empty<string>();
            }

            return value
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0);
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty)
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", "\\r")
                .Replace("\n", "\\n");
        }
    }
}
