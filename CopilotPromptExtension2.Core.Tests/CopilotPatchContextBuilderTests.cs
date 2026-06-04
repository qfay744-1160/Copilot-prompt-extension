using CopilotPromptExtension2.Core;
using System;
using System.IO;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class CopilotPatchContextBuilderTests : IDisposable
    {
        private readonly string tempDirectory;

        public CopilotPatchContextBuilderTests()
        {
            tempDirectory = Path.Combine(Path.GetTempPath(), "CopilotPromptExtension2.PatchContextTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
        }

        [Fact]
        public void Build_SelectsFirstBatchAndMarksReferenceReadOnly()
        {
            var validator = CreatePlan("Helpers", "TransactionAmountValidator.cs", "secret=abc123");
            var processor = CreatePlan("Processors", "APaymentProcessor.cs", "class APaymentProcessor { }");
            var controller = CreatePlan("Controllers", "APaymentController.cs", "class APaymentController { }");
            var plan = new ScaffoldPlan(new[] { validator, processor, controller }, false, "preview");

            var package = new CopilotPatchContextBuilder().Build(
                new DomainScaffoldingRequest
                {
                    SourceFeatureName = "APayment",
                    TargetFeatureName = "PPayment",
                    TechnicalRequirement = "Create PPayment. Do not use mock data in production code."
                },
                plan);

            Assert.Equal(2, package.EditableTargetFiles.Count);
            Assert.Contains("Reference feature `APayment` is read-only", package.Markdown);
            Assert.Contains("TransactionAmountValidator.cs", package.Markdown);
            Assert.Contains("PPaymentProcessor.cs", package.Markdown);
            Assert.Contains("Read-Only Target Contract Context", package.Markdown);
            Assert.Contains("PPaymentController.cs", package.Markdown);
            Assert.DoesNotContain("- Editable target: `" + controller.TargetFilePath + "`", package.Markdown);
            Assert.Contains("Dependency Expansion Required", package.Markdown);
            Assert.Contains("***REDACTED***", package.Markdown);
            Assert.Equal(2, package.RedactionCount);
        }

        [Fact]
        public void Build_AddsOnlyApprovedSafeDependencyExpansionFiles()
        {
            var validator = CreatePlan("Helpers", "TransactionAmountValidator.cs", "class TransactionAmountValidator { }");
            var errorHandler = CreatePlan("ErrorHandling", "ErrorHandler.cs", "class ErrorHandler { }");
            var plan = new ScaffoldPlan(new[] { validator, errorHandler }, false, "preview");

            var package = new CopilotPatchContextBuilder().Build(
                new DomainScaffoldingRequest
                {
                    SourceFeatureName = "APayment",
                    TargetFeatureName = "PPayment",
                    TechnicalRequirement = "Create PPayment."
                },
                plan,
                new[] { errorHandler.TargetFilePath, @"C:\Shared\Startup.cs" });

            Assert.Contains(errorHandler.TargetFilePath, package.AdditionalEditableTargetFiles);
            Assert.Contains("Developer-Approved Dependency Expansion", package.Markdown);
            Assert.DoesNotContain(@"C:\Shared\Startup.cs", package.Markdown);
        }

        [Fact]
        public void Build_RejectsReferenceFeatureFileFromEditableTargets()
        {
            var referencePath = Path.Combine(tempDirectory, "Modules", "APayment", "Processors", "APaymentProcessor.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(referencePath));
            File.WriteAllText(referencePath, "class APaymentProcessor { }");
            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan(referencePath, referencePath, ScaffoldAction.Create, false) },
                false,
                "invalid plan");

            var package = new CopilotPatchContextBuilder().Build(
                new DomainScaffoldingRequest
                {
                    SourceFeatureName = "APayment",
                    TargetFeatureName = "PPayment",
                    TechnicalRequirement = "Create PPayment."
                },
                plan);

            Assert.Empty(package.EditableTargetFiles);
            Assert.Contains("No eligible first-batch target files", package.Markdown);
        }

        private ScaffoldFilePlan CreatePlan(string folder, string fileName, string content)
        {
            var referencePath = Path.Combine(tempDirectory, "Modules", "APayment", folder, fileName);
            var targetPath = referencePath.Replace("APayment", "PPayment").Replace("APay", "PPay");
            Directory.CreateDirectory(Path.GetDirectoryName(referencePath));
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
            File.WriteAllText(referencePath, content);
            File.WriteAllText(targetPath, content.Replace("APayment", "PPayment").Replace("APay", "PPay"));
            return new ScaffoldFilePlan(referencePath, targetPath, ScaffoldAction.Create, false);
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
