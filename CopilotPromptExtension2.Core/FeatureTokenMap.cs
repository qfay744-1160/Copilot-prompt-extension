using System;
using System.Collections.Generic;
using System.Linq;

namespace CopilotPromptExtension2.Core
{
    public sealed class FeatureTokenMap
    {
        private FeatureTokenMap(IReadOnlyList<FeatureTokenReplacement> replacements)
        {
            Replacements = replacements;
        }

        public IReadOnlyList<FeatureTokenReplacement> Replacements { get; }

        public static FeatureTokenMap FromRequest(DomainScaffoldingRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return Create(request.SourceFeatureName, request.TargetFeatureName);
        }

        public static FeatureTokenMap Create(string sourceFeatureName, string targetFeatureName)
        {
            var replacements = new List<FeatureTokenReplacement>();
            Add(replacements, sourceFeatureName, targetFeatureName);

            var sourceShortName = InferShortFeatureName(sourceFeatureName);
            var targetShortName = InferShortFeatureName(targetFeatureName);
            Add(replacements, sourceShortName, targetShortName);
            Add(replacements, ToCamelCase(sourceShortName), ToCamelCase(targetShortName));
            Add(replacements, sourceShortName.ToLowerInvariant(), targetShortName.ToLowerInvariant());
            Add(replacements, ToSpacedLowerPaymentName(sourceShortName), ToSpacedLowerPaymentName(targetShortName));
            Add(replacements, "Can" + sourceShortName, "Can" + targetShortName);
            Add(replacements, "api/" + sourceShortName.ToLowerInvariant(), "api/" + targetShortName.ToLowerInvariant());

            return new FeatureTokenMap(replacements);
        }

        public string Apply(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return value;
            }

            return Replacements.Aggregate(value, (current, replacement) => current.Replace(replacement.SourceToken, replacement.TargetToken));
        }

        public IReadOnlyList<string> SourceTokens
        {
            get
            {
                return Replacements
                    .Select(replacement => replacement.SourceToken)
                    .Where(token => !string.IsNullOrWhiteSpace(token))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
        }

        private static void Add(ICollection<FeatureTokenReplacement> replacements, string sourceToken, string targetToken)
        {
            if (string.IsNullOrWhiteSpace(sourceToken) ||
                string.IsNullOrWhiteSpace(targetToken) ||
                string.Equals(sourceToken, targetToken, StringComparison.Ordinal))
            {
                return;
            }

            if (replacements.Any(existing => string.Equals(existing.SourceToken, sourceToken, StringComparison.Ordinal)))
            {
                return;
            }

            replacements.Add(new FeatureTokenReplacement(sourceToken, targetToken));
        }

        private static string InferShortFeatureName(string featureName)
        {
            if (string.IsNullOrWhiteSpace(featureName))
            {
                return string.Empty;
            }

            const string paymentSuffix = "Payment";
            if (featureName.EndsWith(paymentSuffix, StringComparison.Ordinal) &&
                featureName.Length > paymentSuffix.Length)
            {
                return featureName.Substring(0, featureName.Length - paymentSuffix.Length) + "Pay";
            }

            return featureName;
        }

        private static string ToCamelCase(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return value;
            }

            if (value.Length == 1)
            {
                return value.ToLowerInvariant();
            }

            return char.ToLowerInvariant(value[0]) + value.Substring(1);
        }

        private static string ToSpacedLowerPaymentName(string shortFeatureName)
        {
            if (string.IsNullOrWhiteSpace(shortFeatureName))
            {
                return shortFeatureName;
            }

            const string paySuffix = "Pay";
            if (shortFeatureName.EndsWith(paySuffix, StringComparison.Ordinal) &&
                shortFeatureName.Length > paySuffix.Length)
            {
                return shortFeatureName.Substring(0, shortFeatureName.Length - paySuffix.Length).ToLowerInvariant() + " pay";
            }

            return shortFeatureName.ToLowerInvariant();
        }
    }

    public sealed class FeatureTokenReplacement
    {
        public FeatureTokenReplacement(string sourceToken, string targetToken)
        {
            SourceToken = sourceToken;
            TargetToken = targetToken;
        }

        public string SourceToken { get; }

        public string TargetToken { get; }
    }
}
