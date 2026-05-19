using CopilotPromptExtension2.Core;
using System;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class GenerationSummaryBuilderTests
    {
        [Fact]
        public void BuildJson_IncludesActualGenerationValidationAndGitMetadata()
        {
            var request = new DomainScaffoldingRequest
            {
                SourceFeatureName = "Customer",
                TargetFeatureName = "TravelCard"
            };
            var redaction = new RedactionResult("API_KEY=***REDACTED***", true, 1);
            var plan = new ScaffoldPlan(
                new[]
                {
                    new ScaffoldFilePlan(
                        @"C:\Sample\Controllers\CustomerController.cs",
                        @"C:\Sample\Controllers\TravelCardController.cs",
                        ScaffoldAction.Create,
                        false)
                },
                false,
                "preview");
            var generation = new ScaffoldGenerationResult(
                new[]
                {
                    ScaffoldFileGenerationResult.Created(@"C:\Sample\Controllers\TravelCardController.cs")
                });
            var validation = new ValidationReport(
                "Passed",
                new[]
                {
                    ValidationFinding.Warning("No generated test file was included in the scaffold plan.")
                });
            var git = new GitContextInfo
            {
                IsAvailable = true,
                ModifiedFiles = "?? Controllers/TravelCardController.cs" + Environment.NewLine + " M .generation/generation-log.json"
            };

            var json = new GenerationSummaryBuilder().BuildJson(request, redaction, plan, generation, validation, git);

            Assert.Contains("\"filesGenerated\"", json);
            Assert.Contains("\"status\": \"Created\"", json);
            Assert.Contains("\"validationFindings\"", json);
            Assert.Contains("No generated test file", json);
            Assert.Contains("\"gitModifiedFiles\"", json);
            Assert.Contains("?? Controllers/TravelCardController.cs", json);
            Assert.Contains("\"redactionCount\": 1", json);
            Assert.DoesNotContain("API_KEY=abc123", json);
        }
    }
}
