namespace CopilotPromptExtension2.Core
{
    public sealed class BuildValidationResult
    {
        public BuildValidationResult(bool requested, string result, string message)
        {
            Requested = requested;
            Result = result;
            Message = message;
        }

        public bool Requested { get; }

        public string Result { get; }

        public string Message { get; }

        public static BuildValidationResult NotRequested()
        {
            return new BuildValidationResult(false, "NotRun", "Full solution build was not requested.");
        }
    }
}
