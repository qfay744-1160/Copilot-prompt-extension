using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CopilotPromptExtension2.Core
{
    public sealed class ResidualReferenceScanner
    {
        public ResidualReferenceReport Scan(DomainScaffoldingRequest request, ScaffoldPlan scaffoldPlan)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var findings = new List<ResidualReferenceFinding>();
            var sourceTokens = FeatureTokenMap.FromRequest(request).SourceTokens;
            var files = scaffoldPlan == null ? Array.Empty<ScaffoldFilePlan>() : scaffoldPlan.Files.ToArray();

            foreach (var file in files.Where(file => file.Action == ScaffoldAction.Create && File.Exists(file.TargetFilePath)))
            {
                ScanFile(file.TargetFilePath, sourceTokens, findings);
            }

            return new ResidualReferenceReport(findings);
        }

        public string BuildMarkdown(ResidualReferenceReport report)
        {
            var builder = new StringBuilder();
            builder.AppendLine("# Manual Review Findings");
            builder.AppendLine();
            builder.AppendLine("These findings identify possible reference-domain residue and scaffold-readiness risks left in generated files.");
            builder.AppendLine("Review them before treating the scaffold as target-domain business code.");
            builder.AppendLine();

            if (report == null || report.Findings.Count == 0)
            {
                builder.AppendLine("- No residual reference-domain tokens or scaffold-readiness risks were detected in generated files.");
                return builder.ToString();
            }

            foreach (var group in report.Findings.GroupBy(finding => finding.FilePath).OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
            {
                builder.AppendLine("## " + group.Key);
                foreach (var finding in group.OrderBy(finding => finding.LineNumber))
                {
                    builder.AppendLine("- Line " + finding.LineNumber + ": `" + finding.Token + "` (" + finding.Category + ") - " + finding.Recommendation);
                }

                builder.AppendLine();
            }

            return builder.ToString();
        }

        private static void ScanFile(string filePath, IEnumerable<string> sourceTokens, ICollection<ResidualReferenceFinding> findings)
        {
            var lines = File.ReadAllLines(filePath);
            for (var i = 0; i < lines.Length; i++)
            {
                foreach (var token in sourceTokens.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrWhiteSpace(token) ||
                        lines[i].IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    findings.Add(new ResidualReferenceFinding(
                        filePath,
                        i + 1,
                        token,
                        Classify(token, filePath),
                        BuildRecommendation(token, filePath)));
                }

                AddReadinessFindings(filePath, i + 1, lines[i], findings);
            }
        }

        private static void AddReadinessFindings(string filePath, int lineNumber, string line, ICollection<ResidualReferenceFinding> findings)
        {
            var isTestFile = IsTestFile(filePath);

            if (Contains(line, "NotImplementedException"))
            {
                findings.Add(new ResidualReferenceFinding(
                    filePath,
                    lineNumber,
                    "NotImplementedException",
                    "IncompleteImplementation",
                    "Replace copied placeholder behavior with target-domain implementation before treating this file as usable code."));
            }

            if (!isTestFile &&
                (Contains(line, "MockDataHelper") || Contains(line, "Mock") || (lineNumber == 1 && PathIncludes(filePath, "MockData"))))
            {
                findings.Add(new ResidualReferenceFinding(
                    filePath,
                    lineNumber,
                    "Mock",
                    "MockDependency",
                    "Confirm whether mock data is acceptable for the demo. Replace with real target-domain dependencies for production code."));
            }

            if (!isTestFile &&
                (Contains(line, "\"Test ") || Contains(line, "\"GBP\"") || Contains(line, "\"00\"") || Contains(line, "Fee = 10") || Contains(line, "100.00m")))
            {
                findings.Add(new ResidualReferenceFinding(
                    filePath,
                    lineNumber,
                    "HardcodedValue",
                    "HardcodedBusinessData",
                    "Review copied constants, sample values, currency, fees, and success codes against the target feature requirement."));
            }
        }

        private static bool Contains(string value, string token)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                   value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool PathIncludes(string filePath, string token)
        {
            return !string.IsNullOrWhiteSpace(filePath) &&
                   filePath.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsTestFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return false;
            }

            return PathIncludes(filePath, ".UnitTests") ||
                   PathIncludes(filePath, "\\Tests\\") ||
                   Path.GetFileName(filePath).IndexOf("Test", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string Classify(string token, string filePath)
        {
            if (Path.GetFileName(filePath).IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "FileNameOrTypeName";
            }

            if (token.IndexOf("Can", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "BusinessFlag";
            }

            return "ReferenceDomainResidue";
        }

        private static string BuildRecommendation(string token, string filePath)
        {
            if (Path.GetFileName(filePath).IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Rename the file/type when this is target-domain code; keep only if the token is an approved shared contract.";
            }

            if (token.IndexOf("Can", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Confirm whether this capability flag still applies to the target feature or introduce a target-specific flag.";
            }

            return "Confirm whether this is shared platform terminology. If not, replace it with target-domain naming and behavior.";
        }
    }

    public sealed class ResidualReferenceReport
    {
        public ResidualReferenceReport(IReadOnlyList<ResidualReferenceFinding> findings)
        {
            Findings = findings;
        }

        public IReadOnlyList<ResidualReferenceFinding> Findings { get; }
    }

    public sealed class ResidualReferenceFinding
    {
        public ResidualReferenceFinding(string filePath, int lineNumber, string token, string category, string recommendation)
        {
            FilePath = filePath;
            LineNumber = lineNumber;
            Token = token;
            Category = category;
            Recommendation = recommendation;
        }

        public string FilePath { get; }

        public int LineNumber { get; }

        public string Token { get; }

        public string Category { get; }

        public string Recommendation { get; }
    }
}
