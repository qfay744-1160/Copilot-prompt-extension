using System;
using System.Collections.Generic;
using System.Linq;

namespace CopilotPromptExtension2.Core
{
    public sealed class RequirementChunker
    {
        private const int DefaultMaxChunkLength = 900;

        public IReadOnlyList<RequirementChunk> Chunk(string technicalRequirement, int maxChunkLength = DefaultMaxChunkLength)
        {
            if (string.IsNullOrWhiteSpace(technicalRequirement))
            {
                return new[] { new RequirementChunk(1, "Requirement", "Not specified") };
            }

            var normalizedLines = technicalRequirement
                .Replace("\r\n", "\n")
                .Split('\n')
                .Select(line => line.Trim())
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();

            var chunks = new List<RequirementChunk>();
            var currentTitle = "Requirement";
            var currentBody = new List<string>();

            foreach (var line in normalizedLines)
            {
                if (LooksLikeHeading(line) && currentBody.Count > 0)
                {
                    AddChunk(chunks, currentTitle, string.Join(Environment.NewLine, currentBody), maxChunkLength);
                    currentBody.Clear();
                    currentTitle = TrimHeading(line);
                    continue;
                }

                if (LooksLikeHeading(line))
                {
                    currentTitle = TrimHeading(line);
                    continue;
                }

                currentBody.Add(line);
            }

            AddChunk(chunks, currentTitle, string.Join(Environment.NewLine, currentBody), maxChunkLength);
            return chunks.Count == 0 ? new[] { new RequirementChunk(1, "Requirement", "Not specified") } : chunks;
        }

        private static void AddChunk(ICollection<RequirementChunk> chunks, string title, string body, int maxChunkLength)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return;
            }

            var remaining = body.Trim();
            while (remaining.Length > maxChunkLength)
            {
                var splitAt = remaining.LastIndexOf('\n', Math.Min(maxChunkLength, remaining.Length - 1));
                if (splitAt < maxChunkLength / 2)
                {
                    splitAt = maxChunkLength;
                }

                chunks.Add(new RequirementChunk(chunks.Count + 1, title, remaining.Substring(0, splitAt).Trim()));
                remaining = remaining.Substring(splitAt).Trim();
            }

            if (remaining.Length > 0)
            {
                chunks.Add(new RequirementChunk(chunks.Count + 1, title, remaining));
            }
        }

        private static bool LooksLikeHeading(string line)
        {
            return line.EndsWith(":", StringComparison.Ordinal) ||
                   line.StartsWith("#", StringComparison.Ordinal) ||
                   line.Equals("Background", StringComparison.OrdinalIgnoreCase) ||
                   line.Equals("Objectives", StringComparison.OrdinalIgnoreCase) ||
                   line.Equals("Target Outcomes", StringComparison.OrdinalIgnoreCase);
        }

        private static string TrimHeading(string line)
        {
            return line.Trim().TrimStart('#').Trim().TrimEnd(':').Trim();
        }
    }

    public sealed class RequirementChunk
    {
        public RequirementChunk(int index, string title, string body)
        {
            Index = index;
            Title = title;
            Body = body;
        }

        public int Index { get; }

        public string Title { get; }

        public string Body { get; }
    }
}
