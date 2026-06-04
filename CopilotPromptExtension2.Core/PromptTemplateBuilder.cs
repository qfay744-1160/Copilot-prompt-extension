using System;
using System.Linq;
using System.Text;

namespace CopilotPromptExtension2.Core
{
    public sealed class PromptTemplateBuilder
    {
        private readonly RequirementChunker requirementChunker;
        private readonly SourcePatternAnalyzer sourcePatternAnalyzer;
        private readonly ScaffoldReviewPolicy reviewPolicy;
        private readonly SensitiveDataRedactor sensitiveDataRedactor;
        private readonly ReferenceFeatureDetector referenceFeatureDetector;
        private readonly ScaffoldPlanner scaffoldPlanner;
        private readonly GenerationValidator generationValidator;
        private readonly GenerationSummaryBuilder generationSummaryBuilder;
        private readonly FileAdaptationInstructionBuilder fileAdaptationInstructionBuilder;
        private readonly StructuredRequirementParser structuredRequirementParser;

        public PromptTemplateBuilder()
            : this(
                new RequirementChunker(),
                new SourcePatternAnalyzer(),
                new ScaffoldReviewPolicy(),
                new SensitiveDataRedactor(),
                new ReferenceFeatureDetector(),
                new ScaffoldPlanner(),
                new GenerationValidator(),
                new GenerationSummaryBuilder(),
                new FileAdaptationInstructionBuilder(),
                new StructuredRequirementParser())
        {
        }

        public PromptTemplateBuilder(
            RequirementChunker requirementChunker,
            SourcePatternAnalyzer sourcePatternAnalyzer,
            ScaffoldReviewPolicy reviewPolicy,
            SensitiveDataRedactor sensitiveDataRedactor,
            ReferenceFeatureDetector referenceFeatureDetector,
            ScaffoldPlanner scaffoldPlanner,
            GenerationValidator generationValidator,
            GenerationSummaryBuilder generationSummaryBuilder,
            FileAdaptationInstructionBuilder fileAdaptationInstructionBuilder,
            StructuredRequirementParser structuredRequirementParser)
        {
            this.requirementChunker = requirementChunker ?? throw new ArgumentNullException(nameof(requirementChunker));
            this.sourcePatternAnalyzer = sourcePatternAnalyzer ?? throw new ArgumentNullException(nameof(sourcePatternAnalyzer));
            this.reviewPolicy = reviewPolicy ?? throw new ArgumentNullException(nameof(reviewPolicy));
            this.sensitiveDataRedactor = sensitiveDataRedactor ?? throw new ArgumentNullException(nameof(sensitiveDataRedactor));
            this.referenceFeatureDetector = referenceFeatureDetector ?? throw new ArgumentNullException(nameof(referenceFeatureDetector));
            this.scaffoldPlanner = scaffoldPlanner ?? throw new ArgumentNullException(nameof(scaffoldPlanner));
            this.generationValidator = generationValidator ?? throw new ArgumentNullException(nameof(generationValidator));
            this.generationSummaryBuilder = generationSummaryBuilder ?? throw new ArgumentNullException(nameof(generationSummaryBuilder));
            this.fileAdaptationInstructionBuilder = fileAdaptationInstructionBuilder ?? throw new ArgumentNullException(nameof(fileAdaptationInstructionBuilder));
            this.structuredRequirementParser = structuredRequirementParser ?? throw new ArgumentNullException(nameof(structuredRequirementParser));
        }

        public string Build(DomainScaffoldingRequest request, ProjectContextSnapshot snapshot)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var redaction = sensitiveDataRedactor.Redact(request.TechnicalRequirement);
            var requirementChunks = requirementChunker.Chunk(redaction.Value);
            var structuredRequirement = structuredRequirementParser.Parse(redaction.Value);
            var sourcePatterns = sourcePatternAnalyzer.Analyze(snapshot);
            var referenceFeature = referenceFeatureDetector.Detect(snapshot, request.SourceFeatureName);
            var scaffoldPlan = scaffoldPlanner.CreatePlan(request, referenceFeature);
            var validationReport = generationValidator.ValidatePromptPreview(request, redaction, referenceFeature, scaffoldPlan);
            var summaryJson = generationSummaryBuilder.BuildJson(request, redaction, scaffoldPlan, validationReport);

            var prompt = new StringBuilder();
            prompt.AppendLine("# Copilot Domain Scaffold Prompt");
            prompt.AppendLine();
            prompt.AppendLine("## Safety Contract");
            prompt.AppendLine("- Human-in-the-loop: do not create, overwrite, commit, push, pull, merge, or delete files without explicit developer confirmation.");
            prompt.AppendLine("- Do not send this prompt or source context to external services without explicit developer review and approval.");
            prompt.AppendLine("- Use the scaffold preview as a proposal; skip existing files by default.");
            prompt.AppendLine("- Do not modify Program.cs, Startup.cs, appsettings.json, project files, or global configuration unless the developer explicitly approves.");
            prompt.AppendLine("- Sensitive values have been redacted before prompt generation.");
            prompt.AppendLine();
            prompt.AppendLine("## Goal");
            prompt.AppendLine("Generate a production-ready feature scaffold using an existing domain as the reference implementation.");
            prompt.AppendLine();
            prompt.AppendLine("## Feature Mapping");
            prompt.AppendLine("- Target feature: " + Normalize(request.TargetFeatureName));
            prompt.AppendLine("- Reference feature: " + Normalize(request.SourceFeatureName));
            prompt.AppendLine();
            prompt.AppendLine("## Technical Requirement Chunks");

            foreach (var chunk in requirementChunks)
            {
                prompt.AppendLine("### Chunk " + chunk.Index + ": " + Normalize(chunk.Title));
                prompt.AppendLine(chunk.Body);
                prompt.AppendLine();
            }

            AppendStructuredRequirement(prompt, structuredRequirement);
            AppendReferenceFeature(prompt, referenceFeature);
            AppendScaffoldPreview(prompt, scaffoldPlan);
            AppendFileAdaptationPlan(prompt, fileAdaptationInstructionBuilder.BuildMarkdown(request, scaffoldPlan));

            prompt.AppendLine("## Engineering Standards");
            prompt.AppendLine("- Follow the existing project structure and naming conventions.");
            prompt.AppendLine("- Apply SOLID principles and keep responsibilities separated.");
            prompt.AppendLine("- Prefer async/await for I/O-bound work and avoid blocking calls.");
            prompt.AppendLine("- Reuse internal logging, validation, mapping, requestor, and error-handling patterns already present in the solution.");
            prompt.AppendLine("- Generate controllers, models, mappers, requestors, service interfaces, implementations, and unit tests when the reference feature contains equivalent artifacts.");
            prompt.AppendLine("- Keep public contracts explicit and avoid leaking transport models into domain logic.");
            prompt.AppendLine("- Include meaningful unit tests for success, validation failure, dependency failure, and mapping behavior.");
            prompt.AppendLine();
            prompt.AppendLine("## Current Solution Context");
            prompt.AppendLine("- Solution: " + snapshot.SolutionPath);

            foreach (var project in snapshot.Projects.OrderBy(p => p.Name))
            {
                prompt.AppendLine("- Project: " + project.Name);

                foreach (var item in project.Items.Take(120))
                {
                    prompt.AppendLine("  " + new string(' ', item.Depth * 2) + "- " + item.Name + " [" + item.Kind + "]");
                }

                if (project.Items.Count > 120)
                {
                    prompt.AppendLine("  - ... " + (project.Items.Count - 120).ToString() + " additional items omitted for prompt size.");
                }
            }

            AppendSourcePatterns(prompt, sourcePatterns);
            AppendValidationReport(prompt, validationReport);
            AppendReviewChecklist(prompt, reviewPolicy.BuildChecklist(sourcePatterns));
            AppendGitContext(prompt, snapshot.GitContext);
            AppendSummary(prompt, summaryJson);

            prompt.AppendLine();
            prompt.AppendLine("## Output Required");
            prompt.AppendLine("1. Summarise the reference-domain patterns you found.");
            prompt.AppendLine("2. Propose the target-domain file list before generating code.");
            prompt.AppendLine("3. Generate code in small, reviewable chunks aligned to the requirement chunks.");
            prompt.AppendLine("4. List modified files and explain how each file maps to the requirement.");
            prompt.AppendLine("5. Call out assumptions, missing requirement details, security concerns, and review findings.");
            prompt.AppendLine("6. Return proposals only; do not write or modify local files automatically.");

            return prompt.ToString();
        }

        private static void AppendStructuredRequirement(StringBuilder prompt, StructuredRequirement requirement)
        {
            prompt.AppendLine("## Structured Requirement Signals");
            prompt.AppendLine("- These signals are extracted locally from the technical requirement and should be confirmed by the developer.");
            AppendList(prompt, "Feature behaviours", requirement.FeatureBehaviours);
            AppendList(prompt, "Endpoints", requirement.Endpoints);
            AppendList(prompt, "Validation rules", requirement.ValidationRules);
            AppendList(prompt, "Error handling rules", requirement.ErrorHandlingRules);
            AppendList(prompt, "Logging rules", requirement.LoggingRules);
            AppendList(prompt, "Testing requirements", requirement.TestingRequirements);
            AppendList(prompt, "Safety constraints", requirement.SafetyConstraints);
            prompt.AppendLine();
        }

        private static void AppendReferenceFeature(StringBuilder prompt, ReferenceFeatureMatch referenceFeature)
        {
            prompt.AppendLine();
            prompt.AppendLine("## Reference Feature Files");
            prompt.AppendLine("- Status: " + referenceFeature.Message);
            if (referenceFeature.RequiresManualSelection)
            {
                prompt.AppendLine("- Action required: ask the developer to manually select reference files before scaffolding.");
            }

            foreach (var file in referenceFeature.Files.Take(40))
            {
                prompt.AppendLine("- " + file.FilePath);
            }
        }

        private static void AppendScaffoldPreview(StringBuilder prompt, ScaffoldPlan scaffoldPlan)
        {
            prompt.AppendLine();
            prompt.AppendLine("## Scaffold Preview");
            prompt.AppendLine("- Policy: create new files only; skip existing files by default.");
            prompt.AppendLine("- Status: " + scaffoldPlan.Message);

            foreach (var file in scaffoldPlan.Files.Take(40))
            {
                prompt.AppendLine("- " + file.Action + ": " + file.TargetFilePath + " (from " + file.ReferenceFilePath + ")");
            }
        }

        private static void AppendFileAdaptationPlan(StringBuilder prompt, string markdown)
        {
            prompt.AppendLine();
            prompt.AppendLine("## Per-File Business Adaptation Plan");
            prompt.AppendLine("Use this plan after scaffold creation to convert copied reference structure into target-domain behavior.");
            prompt.AppendLine();

            foreach (var line in markdown.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).Skip(1).Take(120))
            {
                prompt.AppendLine(line);
            }

            prompt.AppendLine("- Full plan is written to .generation/file-adaptation-instructions.md after confirmed generation.");
        }

        private static void AppendSourcePatterns(StringBuilder prompt, SourcePatternSummary patterns)
        {
            prompt.AppendLine();
            prompt.AppendLine("## Roslyn Pattern Summary");
            AppendList(prompt, "Controllers", patterns.Controllers);
            AppendList(prompt, "Models and contracts", patterns.Models);
            AppendList(prompt, "Mappers", patterns.Mappers);
            AppendList(prompt, "Requestors", patterns.Requestors);
            AppendList(prompt, "Tests", patterns.Tests);
            AppendList(prompt, "Async methods", patterns.AsyncMethods.Take(20).ToArray());
            AppendList(prompt, "Constructor dependencies", patterns.ConstructorDependencies.Take(20).ToArray());
            AppendList(prompt, "Base types and interfaces", patterns.BaseTypes.Take(20).ToArray());
            AppendList(prompt, "Analyzer diagnostics", patterns.Diagnostics.Take(10).ToArray());
        }

        private static void AppendReviewChecklist(StringBuilder prompt, System.Collections.Generic.IReadOnlyList<string> checklist)
        {
            prompt.AppendLine();
            prompt.AppendLine("## Generated Code Review Checklist");
            foreach (var item in checklist)
            {
                prompt.AppendLine("- " + item);
            }
        }

        private static void AppendValidationReport(StringBuilder prompt, ValidationReport validationReport)
        {
            prompt.AppendLine();
            prompt.AppendLine("## Preview Validation");
            prompt.AppendLine("- Result: " + validationReport.Result);

            if (validationReport.Findings.Count == 0)
            {
                prompt.AppendLine("- No validation findings.");
                return;
            }

            foreach (var finding in validationReport.Findings)
            {
                prompt.AppendLine("- " + finding.Severity + ": " + finding.Message);
            }
        }

        private static void AppendGitContext(StringBuilder prompt, GitContextInfo gitContext)
        {
            prompt.AppendLine();
            prompt.AppendLine("## Git Context");

            if (gitContext == null || !gitContext.IsAvailable)
            {
                prompt.AppendLine("- Git context unavailable: " + Normalize(gitContext == null ? null : gitContext.Error));
                return;
            }

            prompt.AppendLine("### Modified Files");
            prompt.AppendLine(string.IsNullOrWhiteSpace(gitContext.ModifiedFiles) ? "No modified files reported by git status." : gitContext.ModifiedFiles);
            prompt.AppendLine();
            prompt.AppendLine("### Recent History");
            prompt.AppendLine(string.IsNullOrWhiteSpace(gitContext.RecentHistory) ? "No recent commits reported by git log." : gitContext.RecentHistory);
        }

        private static void AppendList(StringBuilder prompt, string title, System.Collections.Generic.IEnumerable<string> values)
        {
            prompt.AppendLine("### " + title);
            var count = 0;
            foreach (var value in values)
            {
                prompt.AppendLine("- " + value);
                count++;
            }

            if (count == 0)
            {
                prompt.AppendLine("- None detected.");
            }
        }

        private static void AppendSummary(StringBuilder prompt, string summaryJson)
        {
            prompt.AppendLine();
            prompt.AppendLine("## Generation Summary Preview");
            prompt.AppendLine("```json");
            prompt.AppendLine(summaryJson.Trim());
            prompt.AppendLine("```");
        }

        private static string Normalize(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "Not specified" : value.Trim();
        }
    }
}
