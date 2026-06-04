using CopilotPromptExtension2.Core;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class StructuredRequirementParserTests
    {
        [Fact]
        public void Parse_ExtractsAutomationSignalsFromRequirementText()
        {
            var requirement = "POST /api/travel-cards\nValidate customer ID is required.\nLog creation failure.\nAdd unit tests for validation failure.\nDo not modify Program.cs.";

            var result = new StructuredRequirementParser().Parse(requirement);

            Assert.Contains("POST /api/travel-cards", result.Endpoints);
            Assert.Contains(result.ValidationRules, value => value.Contains("customer ID"));
            Assert.Contains(result.LoggingRules, value => value.Contains("Log"));
            Assert.Contains(result.TestingRequirements, value => value.Contains("unit tests"));
            Assert.Contains(result.SafetyConstraints, value => value.Contains("Do not"));
        }
    }
}
