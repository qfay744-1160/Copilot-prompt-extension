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
