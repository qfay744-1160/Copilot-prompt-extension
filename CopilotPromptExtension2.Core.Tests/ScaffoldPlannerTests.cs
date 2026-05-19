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

        public void Dispose()
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, true);
            }
        }
    }
}
