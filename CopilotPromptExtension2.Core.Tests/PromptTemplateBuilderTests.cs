using CopilotPromptExtension2.Core;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class PromptTemplateBuilderTests
    {
        [Fact]
        public void Build_IncludesRequirementChunksRoslynSummaryAndReviewChecklist()
        {
            var request = new DomainScaffoldingRequest
            {
                TargetFeatureName = "Payments",
                SourceFeatureName = "Orders",
                TechnicalRequirement = "Objectives\nGenerate a REST API controller."
            };
            var snapshot = new ProjectContextSnapshot(@"C:\sample\Sample.sln");
            snapshot.Projects.Add(new ProjectContextInfo("Sample.Api"));

            var prompt = new PromptTemplateBuilder().Build(request, snapshot);

            Assert.Contains("Target feature: Payments", prompt);
            Assert.Contains("Reference feature: Orders", prompt);
            Assert.Contains("Technical Requirement Chunks", prompt);
            Assert.Contains("Structured Requirement Signals", prompt);
            Assert.Contains("Roslyn Pattern Summary", prompt);
            Assert.Contains("Generated Code Review Checklist", prompt);
            Assert.Contains("do not write or modify local files automatically", prompt);
        }
    }
}
