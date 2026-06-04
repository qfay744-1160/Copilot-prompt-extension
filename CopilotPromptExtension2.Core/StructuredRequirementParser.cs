using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CopilotPromptExtension2.Core
{
    public sealed class StructuredRequirementParser
    {
        private static readonly Regex EndpointPattern = new Regex(
            @"\b(GET|POST|PUT|PATCH|DELETE)\s+(/[^\s,;]+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public StructuredRequirement Parse(string technicalRequirement)
        {
            var lines = NormalizeLines(technicalRequirement);
            return new StructuredRequirement(
                ExtractMatchingLines(lines, "purpose", "support", "feature should", "objective"),
                ExtractEndpoints(lines),
                ExtractMatchingLines(lines, "validate", "validation", "required", "must"),
                ExtractMatchingLines(lines, "error", "failure", "exception"),
                ExtractMatchingLines(lines, "log", "logging", "audit"),
                ExtractMatchingLines(lines, "test", "unit test", "coverage"),
                ExtractMatchingLines(lines, "do not", "must not", "skip", "security", "sensitive"));
        }

        private static IReadOnlyList<string> NormalizeLines(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return Array.Empty<string>();
            }

            return value.Replace("\r\n", "\n")
                .Split('\n')
                .Select(line => line.Trim().TrimStart('-', '*').Trim())
                .Where(line => line.Length > 0)
                .ToArray();
        }

        private static IReadOnlyList<string> ExtractMatchingLines(IEnumerable<string> lines, params string[] tokens)
        {
            return lines.Where(line => tokens.Any(token => line.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(12)
                .ToArray();
        }

        private static IReadOnlyList<string> ExtractEndpoints(IEnumerable<string> lines)
        {
            var endpoints = new List<string>();
            foreach (var line in lines)
            {
                foreach (Match match in EndpointPattern.Matches(line))
                {
                    endpoints.Add(match.Groups[1].Value.ToUpperInvariant() + " " + match.Groups[2].Value);
                }
            }

            return endpoints.Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToArray();
        }
    }

    public sealed class StructuredRequirement
    {
        public StructuredRequirement(
            IReadOnlyList<string> featureBehaviours,
            IReadOnlyList<string> endpoints,
            IReadOnlyList<string> validationRules,
            IReadOnlyList<string> errorHandlingRules,
            IReadOnlyList<string> loggingRules,
            IReadOnlyList<string> testingRequirements,
            IReadOnlyList<string> safetyConstraints)
        {
            FeatureBehaviours = featureBehaviours;
            Endpoints = endpoints;
            ValidationRules = validationRules;
            ErrorHandlingRules = errorHandlingRules;
            LoggingRules = loggingRules;
            TestingRequirements = testingRequirements;
            SafetyConstraints = safetyConstraints;
        }

        public IReadOnlyList<string> FeatureBehaviours { get; }

        public IReadOnlyList<string> Endpoints { get; }

        public IReadOnlyList<string> ValidationRules { get; }

        public IReadOnlyList<string> ErrorHandlingRules { get; }

        public IReadOnlyList<string> LoggingRules { get; }

        public IReadOnlyList<string> TestingRequirements { get; }

        public IReadOnlyList<string> SafetyConstraints { get; }
    }
}
