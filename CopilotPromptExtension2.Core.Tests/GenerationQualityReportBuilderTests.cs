using CopilotPromptExtension2.Core;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class GenerationQualityReportBuilderTests
    {
        [Fact]
        public void BuildMarkdown_StatesThatScaffoldQualityDoesNotCertifyBusinessCorrectness()
        {
            var request = new DomainScaffoldingRequest
            {
                SourceFeatureName = "APayment",
                TargetFeatureName = "TravelCard",
                TechnicalRequirement = "POST /api/travel-cards\nValidate customer ID.\nAdd unit tests."
            };
            var file = new ScaffoldFilePlan("APaymentController.cs", "TravelCardController.cs", ScaffoldAction.Create, false);
            var plan = new ScaffoldPlan(new[] { file }, false, "ok");
            var generation = new ScaffoldGenerationResult(new[] { ScaffoldFileGenerationResult.Created("TravelCardController.cs") });
            var validation = new ValidationReport("Passed", new ValidationFinding[0]);
            var review = new ResidualReferenceReport(new ResidualReferenceFinding[0]);

            var markdown = new GenerationQualityReportBuilder().BuildMarkdown(
                request,
                new RedactionResult(request.TechnicalRequirement, false, 0),
                plan,
                generation,
                validation,
                review,
                BuildValidationResult.NotRequested());

            Assert.Contains("structural scaffold readiness only", markdown);
            Assert.Contains("POST /api/travel-cards", markdown);
            Assert.Contains("Build validation: **NotRun**", markdown);
        }
    }
}
