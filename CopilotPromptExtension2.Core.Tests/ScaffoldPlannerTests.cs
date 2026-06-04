using CopilotPromptExtension2.Core;
using System;
using System.IO;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class ScaffoldPlannerTests : IDisposable
    {
        private readonly string tempDirectory;

        public ScaffoldPlannerTests()
        {
            tempDirectory = Path.Combine(Path.GetTempPath(), "CopilotPromptExtension2.PlannerTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
        }

        [Fact]
        public void CreatePlan_ReplacesFeatureAndShortNameInTargetPath()
        {
            var referencePath = Path.Combine(tempDirectory, "Modules", "APayment", "Services", "APayService.cs");
            var referenceFeature = new ReferenceFeatureMatch(
                "APayment",
                new[] { new ReferenceFeatureFile("APayment", "APayService.cs", referencePath) },
                false,
                "Found");

            var plan = new ScaffoldPlanner().CreatePlan(
                new DomainScaffoldingRequest { SourceFeatureName = "APayment", TargetFeatureName = "DPayment" },
                referenceFeature);

            Assert.Single(plan.Files);
            Assert.EndsWith(Path.Combine("Modules", "DPayment", "Services", "DPayService.cs"), plan.Files[0].TargetFilePath);
        }

        [Fact]
        public void CreatePlan_ExcludesExplicitlyUnwantedWorkflowsAndProductionMockData()
        {
            var referenceFeature = new ReferenceFeatureMatch(
                "APayment",
                new[]
                {
                    CreateReference("Models", "VerifyPaymentRequest.cs"),
                    CreateReference("Processors", "APaymentUpdateProcessor.cs"),
                    CreateReference("Services", "APayService.cs"),
                    CreateReference("MockData", "MockDataHelper.cs")
                },
                false,
                "Found");
            var request = new DomainScaffoldingRequest
            {
                SourceFeatureName = "APayment",
                TargetFeatureName = "OPayment",
                TechnicalRequirement =
                    "Create OPayment files only.\n" +
                    "Do not generate verify or update workflows.\n" +
                    "Do not use mock data in production code."
            };

            var plan = new ScaffoldPlanner().CreatePlan(request, referenceFeature);

            Assert.Single(plan.Files);
            Assert.Contains("OPayService.cs", plan.Files[0].TargetFilePath);
            Assert.Contains("excluded by explicit technical requirement", plan.Message);
        }

        private ReferenceFeatureFile CreateReference(string folder, string fileName)
        {
            var path = Path.Combine(tempDirectory, "Modules", "APayment", folder, fileName);
            return new ReferenceFeatureFile("APayment", fileName, path);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, true);
            }
        }
    }
}
