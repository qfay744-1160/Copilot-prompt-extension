using CopilotPromptExtension2.Core;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class RequirementChunkerTests
    {
        [Fact]
        public void Chunk_SplitsKnownSectionsIntoNamedChunks()
        {
            var requirement = "Background\nBuild a VSIX prototype.\nObjectives\nUse Roslyn.\nTarget Outcomes\nGenerate prompts.";

            var chunks = new RequirementChunker().Chunk(requirement);

            Assert.Equal(3, chunks.Count);
            Assert.Equal("Background", chunks[0].Title);
            Assert.Equal("Objectives", chunks[1].Title);
            Assert.Equal("Target Outcomes", chunks[2].Title);
        }

        [Fact]
        public void Chunk_ReturnsPlaceholderWhenRequirementIsEmpty()
        {
            var chunks = new RequirementChunker().Chunk(" ");

            Assert.Single(chunks);
            Assert.Equal("Not specified", chunks[0].Body);
        }
    }
}
