using CopilotPromptExtension2.Core;
using System;
using System.IO;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class CopilotDependencyExpansionParserTests : IDisposable
    {
        private readonly string tempDirectory;

        public CopilotDependencyExpansionParserTests()
        {
            tempDirectory = Path.Combine(Path.GetTempPath(), "CopilotPromptExtension2.DependencyExpansionTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
        }

        [Fact]
        public void Parse_AllowsOnlyKnownTargetDomainFileRequests()
        {
            var targetPath = Path.Combine(tempDirectory, "Modules", "RPayment", "ErrorHandling", "ErrorHandler.cs");
            var referencePath = Path.Combine(tempDirectory, "Modules", "APayment", "ErrorHandling", "ErrorHandler.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
            Directory.CreateDirectory(Path.GetDirectoryName(referencePath));
            File.WriteAllText(targetPath, "class ErrorHandler { }");
            File.WriteAllText(referencePath, "class ErrorHandler { }");

            var plan = new ScaffoldPlan(
                new[] { new ScaffoldFilePlan(referencePath, targetPath, ScaffoldAction.SkipExisting, true) },
                true,
                "preview");
            var request = new DomainScaffoldingRequest
            {
                SourceFeatureName = "APayment",
                TargetFeatureName = "RPayment",
                TechnicalRequirement = "Create RPayment."
            };
            var markdown = "## Dependency Expansion Required\r\n" +
                           "### Required: `" + targetPath + "`\r\n" +
                           "### Required: `C:\\Users\\86198\\Downloads\\Solution Part1\\Modules\\APayment\\ErrorHandling\\ErrorHandler.cs`\r\n";

            var result = new CopilotDependencyExpansionParser().Parse(request, plan, markdown);

            Assert.True(result.DependencyExpansionRequested);
            Assert.Single(result.ApprovableTargetFiles);
            Assert.Equal(targetPath, result.ApprovableTargetFiles[0]);
            Assert.Single(result.RejectedPaths);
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
