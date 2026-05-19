using CopilotPromptExtension2.Core;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class FileAdaptationInstructionBuilderTests
    {
        [Fact]
        public void BuildMarkdown_CreatesRoleSpecificInstructionsForGeneratedFiles()
        {
            var request = new DomainScaffoldingRequest
            {
                SourceFeatureName = "APayment",
                TargetFeatureName = "BPayment",
                TechnicalRequirement = "BPayment should validate account information and payment amount."
            };
            var plan = new ScaffoldPlan(
                new[]
                {
                    new ScaffoldFilePlan(
                        @"C:\Sample\Modules\APayment\Controllers\APaymentController.cs",
                        @"C:\Sample\Modules\BPayment\Controllers\BPaymentController.cs",
                        ScaffoldAction.Create,
                        false),
                    new ScaffoldFilePlan(
                        @"C:\Sample\Modules\APayment\Mappers\ProcessPaymentRequestMapper.cs",
                        @"C:\Sample\Modules\BPayment\Mappers\ProcessPaymentRequestMapper.cs",
                        ScaffoldAction.Create,
                        false),
                    new ScaffoldFilePlan(
                        @"C:\Sample\Modules\APayment.UnitTests\Controllers\APaymentControllerTests.cs",
                        @"C:\Sample\Modules\BPayment.UnitTests\Controllers\BPaymentControllerTests.cs",
                        ScaffoldAction.Create,
                        false)
                },
                false,
                "preview");

            var markdown = new FileAdaptationInstructionBuilder().BuildMarkdown(request, plan);

            Assert.Contains("Per-File Business Adaptation Plan", markdown);
            Assert.Contains("BPaymentController.cs", markdown);
            Assert.Contains("Update route names", markdown);
            Assert.Contains("Map target request fields", markdown);
            Assert.Contains("Rewrite test names", markdown);
            Assert.Contains("payment amount", markdown);
        }
    }
}
