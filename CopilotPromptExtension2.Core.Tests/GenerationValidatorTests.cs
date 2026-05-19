using CopilotPromptExtension2.Core;
using System;
using System.IO;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class GenerationValidatorTests : IDisposable
    {
        private readonly string tempDirectory;

        public GenerationValidatorTests()
        {
            tempDirectory = Path.Combine(Path.GetTempPath(), "CopilotPromptExtension2.ValidatorTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
        }

        [Fact]
        public void ValidateGeneratedFiles_FailsWhenExpectedFileIsMissing()
        {
            var missingFile = Path.Combine(tempDirectory, "TravelCardController.cs");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan("CustomerController.cs", missingFile, ScaffoldAction.Create, false) },
                false,
                "preview");

            var report = new GenerationValidator().ValidateGeneratedFiles(plan);

            Assert.Equal("Failed", report.Result);
            Assert.Contains(report.Findings, finding => finding.Severity == ValidationSeverity.Error && finding.Message.Contains("missing"));
        }

        [Fact]
        public void ValidateGeneratedFiles_WarnsForControllerWithoutAsyncMethodAndMissingTest()
        {
            var controller = Path.Combine(tempDirectory, "TravelCardController.cs");
            File.WriteAllText(controller,
@"namespace Demo.Controllers
{
    public sealed class TravelCardController
    {
        public string Get()
        {
            return ""ok"";
        }
    }
}");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan("CustomerController.cs", controller, ScaffoldAction.Create, false) },
                false,
                "preview");

            var report = new GenerationValidator().ValidateGeneratedFiles(
                new DomainScaffoldingRequest { TargetFeatureName = "TravelCard" },
                plan);

            Assert.Equal("Passed", report.Result);
            Assert.Contains(report.Findings, finding => finding.Message.Contains("async"));
            Assert.Contains(report.Findings, finding => finding.Message.Contains("test file"));
        }

        [Fact]
        public void ValidateGeneratedFiles_FailsWhenGeneratedFileContainsSensitiveValue()
        {
            var model = Path.Combine(tempDirectory, "TravelCard.cs");
            File.WriteAllText(model,
@"namespace Demo.Models
{
    public sealed class TravelCard
    {
        private const string ApiKey = ""API_KEY=abc123"";
    }
}");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan("Customer.cs", model, ScaffoldAction.Create, false) },
                false,
                "preview");

            var report = new GenerationValidator().ValidateGeneratedFiles(
                new DomainScaffoldingRequest { TargetFeatureName = "TravelCard" },
                plan);

            Assert.Equal("Failed", report.Result);
            Assert.Contains(report.Findings, finding => finding.Message.Contains("Sensitive-looking"));
        }

        [Fact]
        public void ValidateGeneratedFiles_PassesCleanControllerAndTestShape()
        {
            var controller = Path.Combine(tempDirectory, "Controllers", "TravelCardController.cs");
            var test = Path.Combine(tempDirectory, "Tests", "TravelCardControllerTests.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(controller));
            Directory.CreateDirectory(Path.GetDirectoryName(test));
            File.WriteAllText(controller,
@"using System.Threading.Tasks;
namespace Demo.Controllers
{
    public sealed class TravelCardController
    {
        public Task<string> GetAsync()
        {
            return Task.FromResult(""TravelCard"");
        }
    }
}");
            File.WriteAllText(test,
@"namespace Demo.Tests
{
    public sealed class TravelCardControllerTests
    {
    }
}");
            var plan = new ScaffoldPlan(
                new[]
                {
                    new ScaffoldFilePlan("CustomerController.cs", controller, ScaffoldAction.Create, false),
                    new ScaffoldFilePlan("CustomerControllerTests.cs", test, ScaffoldAction.Create, false)
                },
                false,
                "preview");

            var report = new GenerationValidator().ValidateGeneratedFiles(
                new DomainScaffoldingRequest { TargetFeatureName = "TravelCard" },
                plan);

            Assert.Equal("Passed", report.Result);
            Assert.DoesNotContain(report.Findings, finding => finding.Severity == ValidationSeverity.Error);
        }

        [Fact]
        public void ValidateGeneratedFiles_DoesNotWarnForEnumDeclarations()
        {
            var enumFile = Path.Combine(tempDirectory, "PaymentStatus.cs");
            File.WriteAllText(enumFile,
@"namespace Demo.Models
{
    public enum PaymentStatus
    {
        Pending,
        Complete
    }
}");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan("PaymentStatus.cs", enumFile, ScaffoldAction.Create, false) },
                false,
                "preview");

            var report = new GenerationValidator().ValidateGeneratedFiles(plan);

            Assert.DoesNotContain(report.Findings, finding => finding.Message.Contains("No type declaration"));
        }

        [Fact]
        public void ValidateGeneratedFiles_DoesNotWarnForAssemblyInfoShape()
        {
            var assemblyInfo = Path.Combine(tempDirectory, "Properties", "AssemblyInfo.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(assemblyInfo));
            File.WriteAllText(assemblyInfo,
@"using System.Reflection;
[assembly: AssemblyTitle(""Demo"")]
");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan("AssemblyInfo.cs", assemblyInfo, ScaffoldAction.Create, false) },
                false,
                "preview");

            var report = new GenerationValidator().ValidateGeneratedFiles(
                new DomainScaffoldingRequest { TargetFeatureName = "TravelCard" },
                plan);

            Assert.DoesNotContain(report.Findings, finding => finding.Message.Contains("target feature name"));
            Assert.DoesNotContain(report.Findings, finding => finding.Message.Contains("No type declaration"));
            Assert.DoesNotContain(report.Findings, finding => finding.Message.Contains("does not declare a namespace"));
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
