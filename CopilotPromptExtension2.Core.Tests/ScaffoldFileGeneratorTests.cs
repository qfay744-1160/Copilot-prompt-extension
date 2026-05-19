using CopilotPromptExtension2.Core;
using System;
using System.IO;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class ScaffoldFileGeneratorTests : IDisposable
    {
        private readonly string tempDirectory;

        public ScaffoldFileGeneratorTests()
        {
            tempDirectory = Path.Combine(Path.GetTempPath(), "CopilotPromptExtension2.GeneratorTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
        }

        [Fact]
        public void Generate_CreatesNewFilesWithFeatureTokenReplaced()
        {
            var referenceFile = Path.Combine(tempDirectory, "CustomerController.cs");
            var targetFile = Path.Combine(tempDirectory, "TravelCardController.cs");
            File.WriteAllText(referenceFile, "public sealed class CustomerController { }");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan(referenceFile, targetFile, ScaffoldAction.Create, false) },
                false,
                "preview");

            var result = new ScaffoldFileGenerator().Generate(
                new DomainScaffoldingRequest { SourceFeatureName = "Customer", TargetFeatureName = "TravelCard" },
                plan);

            Assert.Equal(1, result.CreatedCount);
            Assert.Equal("public sealed class TravelCardController { }", File.ReadAllText(targetFile));
        }

        [Fact]
        public void Generate_ReplacesPaymentShortNameAliases()
        {
            var referenceFile = Path.Combine(tempDirectory, "APayService.cs");
            var targetFile = Path.Combine(tempDirectory, "DPayService.cs");
            File.WriteAllText(referenceFile, "public sealed class APayService { private const string Route = \"api/apay\"; private bool CanAPay; }");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan(referenceFile, targetFile, ScaffoldAction.Create, false) },
                false,
                "preview");

            var result = new ScaffoldFileGenerator().Generate(
                new DomainScaffoldingRequest { SourceFeatureName = "APayment", TargetFeatureName = "DPayment" },
                plan);

            Assert.Equal(1, result.CreatedCount);
            Assert.Equal("public sealed class DPayService { private const string Route = \"api/dpay\"; private bool CanDPay; }", File.ReadAllText(targetFile));
        }

        [Fact]
        public void Generate_SkipsExistingFiles()
        {
            var referenceFile = Path.Combine(tempDirectory, "CustomerController.cs");
            var targetFile = Path.Combine(tempDirectory, "TravelCardController.cs");
            File.WriteAllText(referenceFile, "public sealed class CustomerController { }");
            File.WriteAllText(targetFile, "keep me");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan(referenceFile, targetFile, ScaffoldAction.SkipExisting, true) },
                true,
                "preview");

            var result = new ScaffoldFileGenerator().Generate(
                new DomainScaffoldingRequest { SourceFeatureName = "Customer", TargetFeatureName = "TravelCard" },
                plan);

            Assert.Equal(1, result.SkippedCount);
            Assert.Equal("keep me", File.ReadAllText(targetFile));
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
