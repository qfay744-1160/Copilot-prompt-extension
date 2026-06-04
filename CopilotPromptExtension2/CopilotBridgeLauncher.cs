using System;
using System.Diagnostics;
using System.IO;

namespace CopilotPromptExtension2
{
    internal sealed class CopilotBridgeLauncher
    {
        public CopilotBridgeLaunchResult LaunchProposal(string bridgePath, string approvedPromptPath, string responsePath)
        {
            return Launch(
                bridgePath,
                approvedPromptPath,
                responsePath,
                "--mode proposal",
                "Copilot proposal",
                "copilot-proposal-quality-report.md",
                "copilot-proposal-error.md");
        }

        public CopilotBridgeLaunchResult LaunchPatchPreview(
            string bridgePath,
            string approvedPromptPath,
            string responsePath,
            string targetFeatureName,
            string referenceFeatureName)
        {
            var additionalArguments = "--mode patch --target-feature " + Quote(targetFeatureName) +
                                      " --reference-feature " + Quote(referenceFeatureName);
            return Launch(
                bridgePath,
                approvedPromptPath,
                responsePath,
                additionalArguments,
                "Copilot patch preview",
                "copilot-patch-preview-quality-report.md",
                "copilot-patch-preview-error.md");
        }

        private static CopilotBridgeLaunchResult Launch(
            string bridgePath,
            string approvedPromptPath,
            string responsePath,
            string additionalArguments,
            string requestLabel,
            string qualityReportName,
            string errorReportName)
        {
            if (string.IsNullOrWhiteSpace(bridgePath) || !File.Exists(bridgePath))
            {
                return new CopilotBridgeLaunchResult(false, "Copilot Bridge was not launched because the selected executable could not be found.");
            }

            try
            {
                var process = Process.Start(new ProcessStartInfo
                {
                    FileName = bridgePath,
                    Arguments = "--approved " + additionalArguments + " --prompt " + Quote(approvedPromptPath) + " --output " + Quote(responsePath),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(approvedPromptPath)
                });

                return process == null
                    ? new CopilotBridgeLaunchResult(false, "Copilot Bridge could not be started.")
                    : new CopilotBridgeLaunchResult(
                        true,
                        requestLabel + " request started. Response output: " + responsePath +
                        ". Quality review output: " +
                        Path.Combine(Path.GetDirectoryName(responsePath), qualityReportName) +
                        ". If no output appears, review " +
                        Path.Combine(Path.GetDirectoryName(responsePath), errorReportName) + ".");
            }
            catch (Exception ex)
            {
                return new CopilotBridgeLaunchResult(false, "Copilot Bridge could not be started: " + ex.Message);
            }
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", "\\\"") + "\"";
        }
    }

    internal sealed class CopilotBridgeLaunchResult
    {
        public CopilotBridgeLaunchResult(bool started, string message)
        {
            Started = started;
            Message = message;
        }

        public bool Started { get; }

        public string Message { get; }
    }
}
