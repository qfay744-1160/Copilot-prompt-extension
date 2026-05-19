using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CopilotPromptExtension2.Core
{
    public sealed class SensitiveDataRedactor
    {
        private static readonly Regex[] SecretPatterns =
        {
            new Regex(@"(?im)\b(api[_-]?key|access[_-]?token|secret|password|pwd|connectionstring)\s*[:=]\s*[""']?[^""'\r\n]+", RegexOptions.Compiled),
            new Regex(@"(?im)\b(AccountKey|SharedAccessKey|ClientSecret)=([^;\r\n]+)", RegexOptions.Compiled),
            new Regex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?-----END [A-Z ]*PRIVATE KEY-----", RegexOptions.Compiled),
            new Regex(@"(?i)\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b", RegexOptions.Compiled)
        };

        public RedactionResult Redact(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return new RedactionResult(string.Empty, false, 0);
            }

            var redacted = value;
            var count = 0;

            foreach (var pattern in SecretPatterns)
            {
                redacted = pattern.Replace(redacted, match =>
                {
                    count++;
                    return BuildReplacement(match.Value);
                });
            }

            return new RedactionResult(redacted, count > 0, count);
        }

        private static string BuildReplacement(string match)
        {
            var separatorIndex = match.IndexOf('=');
            if (separatorIndex < 0)
            {
                separatorIndex = match.IndexOf(':');
            }

            if (separatorIndex > 0)
            {
                return match.Substring(0, separatorIndex + 1) + "***REDACTED***";
            }

            return "***REDACTED***";
        }
    }

    public sealed class RedactionResult
    {
        public RedactionResult(string value, bool hasRedactions, int redactionCount)
        {
            Value = value;
            HasRedactions = hasRedactions;
            RedactionCount = redactionCount;
        }

        public string Value { get; }

        public bool HasRedactions { get; }

        public int RedactionCount { get; }
    }
}
