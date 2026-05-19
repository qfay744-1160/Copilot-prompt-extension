using System.Collections.Generic;

namespace CopilotPromptExtension2.Core
{
    public sealed class ScaffoldReviewPolicy
    {
        public IReadOnlyList<string> BuildChecklist(SourcePatternSummary sourcePatterns)
        {
            var checklist = new List<string>
            {
                "Verify generated files follow the reference folder and naming conventions.",
                "Verify public APIs use async/await for I/O-bound operations and do not block on Task.Result or Wait().",
                "Verify controllers, services, requestors, mappers, and models keep separate responsibilities.",
                "Verify internal logging, validation, and error-handling conventions are reused.",
                "Verify generated unit tests cover success, validation failure, dependency failure, and mapping behavior.",
                "Verify no secrets, credentials, or environment-specific values are copied into prompts or generated code."
            };

            if (sourcePatterns != null && sourcePatterns.ConstructorDependencies.Count > 0)
            {
                checklist.Add("Verify dependency injection registrations match constructor dependencies found in the reference domain.");
            }

            return checklist;
        }
    }
}
