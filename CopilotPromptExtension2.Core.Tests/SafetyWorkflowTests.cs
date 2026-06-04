using CopilotPromptExtension2.Core;
using System;
using System.IO;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class SafetyWorkflowTests : IDisposable
    {
        private readonly string tempDirectory;

        public SafetyWorkflowTests()
        {
            tempDirectory = Path.Combine(Path.GetTempPath(), "CopilotPromptExtension2.SafetyTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
        }

        [Fact]
        public void Redact_ReplacesSensitiveRequirementValues()
        {
            var result = new SensitiveDataRedactor().Redact("API_KEY=abc123\npassword: test@example.com");

            Assert.True(result.HasRedactions);
            Assert.Contains("***REDACTED***", result.Value);
            Assert.DoesNotContain("abc123", result.Value);
            Assert.DoesNotContain("test@example.com", result.Value);
        }

        [Fact]
        public void Detect_FindsReferenceFeatureFilesAndIgnoresGeneratedFiles()
        {
            var controller = CreateFile("Controllers", "CustomerController.cs");
            var generated = CreateFile("Controllers", "Customer.generated.cs");
            var snapshot = CreateSnapshot(controller, generated);

            var match = new ReferenceFeatureDetector().Detect(snapshot, "Customer");

            Assert.False(match.RequiresManualSelection);
            Assert.Single(match.Files);
            Assert.Equal("CustomerController.cs", match.Files[0].Name);
        }

        [Fact]
        public void CreatePlan_SkipsExistingTargetFilesByDefault()
        {
            var reference = CreateFile("Controllers", "CustomerController.cs");
            var target = Path.Combine(tempDirectory, "Controllers", "TravelCardController.cs");
            File.WriteAllText(target, "already exists");
            var match = new ReferenceFeatureDetector().Detect(CreateSnapshot(reference), "Customer");

            var plan = new ScaffoldPlanner().CreatePlan(
                new DomainScaffoldingRequest
                {
                    SourceFeatureName = "Customer",
                    TargetFeatureName = "TravelCard"
                },
                match);

            Assert.True(plan.HasConflicts);
            Assert.Equal(ScaffoldAction.SkipExisting, plan.Files[0].Action);
        }

        [Fact]
        public void ValidatePromptPreview_WarnsWhenScaffoldHasConflicts()
        {
            var file = new ScaffoldFilePlan("CustomerController.cs", "TravelCardController.cs", ScaffoldAction.SkipExisting, true);
            var plan = new ScaffoldPlan(new[] { file }, true, "conflict");

            var report = new GenerationValidator().ValidatePromptPreview(
                new RedactionResult("safe", false, 0),
                new ReferenceFeatureMatch("Customer", new[] { new ReferenceFeatureFile("Api", "CustomerController.cs", "CustomerController.cs") }, false, "ok"),
                plan);

            Assert.Equal("Passed", report.Result);
            Assert.Contains(report.Findings, finding => finding.Message.Contains("already exist"));
        }

        [Fact]
        public void ValidatePromptPreview_FailsWhenRequirementNamesDifferentTargetFeature()
        {
            var request = new DomainScaffoldingRequest
            {
                SourceFeatureName = "APayment",
                TargetFeatureName = "OPayment",
                TechnicalRequirement = "Create a new OPayment feature.\nCreate new LPayment files only."
            };

            var report = new GenerationValidator().ValidatePromptPreview(
                request,
                new RedactionResult(request.TechnicalRequirement, false, 0),
                new ReferenceFeatureMatch("APayment", new ReferenceFeatureFile[0], false, "ok"),
                new ScaffoldPlan(new ScaffoldFilePlan[0], false, "none"));

            Assert.Equal("Failed", report.Result);
            Assert.Contains(report.Findings, finding => finding.Message.Contains("LPayment") && finding.Message.Contains("OPayment"));
        }

        [Fact]
        public void ValidatePromptPreview_FailsWhenRequirementPlaceholderWasNotReplaced()
        {
            var request = new DomainScaffoldingRequest
            {
                SourceFeatureName = "APayment",
                TargetFeatureName = "OPayment",
                TechnicalRequirement = "Paste the technical requirement document or feature summary here."
            };

            var report = new GenerationValidator().ValidatePromptPreview(
                request,
                new RedactionResult(request.TechnicalRequirement, false, 0),
                new ReferenceFeatureMatch("APayment", new ReferenceFeatureFile[0], false, "ok"),
                new ScaffoldPlan(new ScaffoldFilePlan[0], false, "none"));

            Assert.Equal("Failed", report.Result);
            Assert.Contains(report.Findings, finding => finding.Message.Contains("real technical requirement"));
        }

        [Fact]
        public void ValidatePromptPreview_AllowsProcessAndVerifyMethodNamesInProcessOnlyRequirement()
        {
            var request = new DomainScaffoldingRequest
            {
                SourceFeatureName = "APayment",
                TargetFeatureName = "YPayment",
                TechnicalRequirement =
                    "Create a new YPayment feature based on APayment.\n" +
                    "YPayment is process-only.\n" +
                    "- Do not retain VerifyPayment as the target business workflow.\n" +
                    "- The amount validation must be connected to ProcessPayment.\n" +
                    "- Generate or adapt tests for the ProcessPayment workflow only.\n" +
                    "- Do not create tests whose primary behavior is VerifyPayment for this process-only target feature.\n" +
                    "- Create or propose changes only for YPayment target files."
            };

            var report = new GenerationValidator().ValidatePromptPreview(
                request,
                new RedactionResult(request.TechnicalRequirement, false, 0),
                new ReferenceFeatureMatch("APayment", new ReferenceFeatureFile[0], false, "ok"),
                new ScaffoldPlan(new ScaffoldFilePlan[0], false, "none"));

            Assert.Equal("Passed", report.Result);
            Assert.DoesNotContain(report.Findings, finding => finding.Severity == ValidationSeverity.Error);
        }

        private ProjectContextSnapshot CreateSnapshot(params string[] filePaths)
        {
            var snapshot = new ProjectContextSnapshot(Path.Combine(tempDirectory, "Sample.sln"));
            var project = new ProjectContextInfo("Sample.Api");
            foreach (var filePath in filePaths)
            {
                project.Items.Add(new ProjectItemContextInfo(Path.GetFileName(filePath), "File", 0, filePath));
            }

            snapshot.Projects.Add(project);
            return snapshot;
        }

        private string CreateFile(string folderName, string fileName)
        {
            var folder = Path.Combine(tempDirectory, folderName);
            Directory.CreateDirectory(folder);
            var filePath = Path.Combine(folder, fileName);
            File.WriteAllText(filePath, "public sealed class " + Path.GetFileNameWithoutExtension(fileName).Replace(".", string.Empty) + " { }");
            return filePath;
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
