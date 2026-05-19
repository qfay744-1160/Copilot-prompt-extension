using CopilotPromptExtension2.Core;
using System;
using System.IO;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class ResidualReferenceScannerTests : IDisposable
    {
        private readonly string tempDirectory;

        public ResidualReferenceScannerTests()
        {
            tempDirectory = Path.Combine(Path.GetTempPath(), "CopilotPromptExtension2.ResidualTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
        }

        [Fact]
        public void Scan_FindsReferenceDomainResidueInGeneratedFiles()
        {
            var file = Path.Combine(tempDirectory, "CPaymentProcessor.cs");
            File.WriteAllText(file,
@"namespace CPayment
{
    public sealed class CPaymentProcessor
    {
        private const string Capability = ""CanAPay"";
        private APaySessionData _aPayData;
    }
}");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan("APaymentProcessor.cs", file, ScaffoldAction.Create, false) },
                false,
                "preview");

            var report = new ResidualReferenceScanner().Scan(
                new DomainScaffoldingRequest
                {
                    SourceFeatureName = "APayment",
                    TargetFeatureName = "CPayment"
                },
                plan);

            Assert.Contains(report.Findings, finding => finding.Token == "CanAPay");
            Assert.Contains(report.Findings, finding => finding.Token == "APay");
            Assert.Contains(report.Findings, finding => finding.LineNumber == 6 && finding.Token == "APay");
        }

        [Fact]
        public void BuildMarkdown_ListsManualReviewRecommendations()
        {
            var report = new ResidualReferenceReport(
                new[]
                {
                    new ResidualReferenceFinding("CPaymentProcessor.cs", 10, "APay", "ReferenceDomainResidue", "Review it.")
                });

            var markdown = new ResidualReferenceScanner().BuildMarkdown(report);

            Assert.Contains("Manual Review Findings", markdown);
            Assert.Contains("Line 10", markdown);
            Assert.Contains("Review it.", markdown);
        }

        [Fact]
        public void Scan_FindsScaffoldReadinessRisks()
        {
            var file = Path.Combine(tempDirectory, "EPayService.cs");
            File.WriteAllText(file,
@"namespace EPayment.Services
{
    public sealed class EPayService
    {
        public void Save()
        {
            var name = ""Test Merchant Store"";
            var code = ""00"";
            throw new NotImplementedException();
        }
    }
}");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan("APayService.cs", file, ScaffoldAction.Create, false) },
                false,
                "preview");

            var report = new ResidualReferenceScanner().Scan(
                new DomainScaffoldingRequest
                {
                    SourceFeatureName = "APayment",
                    TargetFeatureName = "EPayment"
                },
                plan);

            Assert.Contains(report.Findings, finding => finding.Category == "HardcodedBusinessData");
            Assert.Contains(report.Findings, finding => finding.Category == "IncompleteImplementation");
        }

        [Fact]
        public void Scan_DoesNotReportTestMocksAsProductionRisk()
        {
            var testDirectory = Path.Combine(tempDirectory, "CPayment.UnitTests", "Controllers");
            Directory.CreateDirectory(testDirectory);
            var file = Path.Combine(testDirectory, "CPaymentControllerTests.cs");
            File.WriteAllText(file,
@"using Moq;

namespace CPayment.UnitTests.Controllers
{
    public sealed class CPaymentControllerTests
    {
        private Mock<object> _processorMock;
    }
}");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan("APaymentControllerTests.cs", file, ScaffoldAction.Create, false) },
                false,
                "preview");

            var report = new ResidualReferenceScanner().Scan(
                new DomainScaffoldingRequest
                {
                    SourceFeatureName = "APayment",
                    TargetFeatureName = "CPayment"
                },
                plan);

            Assert.DoesNotContain(report.Findings, finding => finding.Category == "MockDependency");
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
