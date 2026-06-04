namespace CopilotPromptExtension2.Core
{
    public sealed class DomainScaffoldingRequest
    {
        public string TargetFeatureName { get; set; }

        public string SourceFeatureName { get; set; }

        public string TechnicalRequirement { get; set; }

        public bool RunSolutionBuildValidation { get; set; }

        public bool UseCopilotAssistance { get; set; }

        public bool RequestCopilotPatchPreview { get; set; }

        public string CopilotBridgePath { get; set; }

        public static DomainScaffoldingRequest CreateDefault()
        {
            return new DomainScaffoldingRequest
            {
                TargetFeatureName = "NewFeature",
                SourceFeatureName = "ExistingFeature",
                TechnicalRequirement = "Paste the technical requirement document here before sending this prompt to Copilot.",
                RunSolutionBuildValidation = false,
                UseCopilotAssistance = false,
                RequestCopilotPatchPreview = false
            };
        }
    }
}
