# Usage Guide

## Local Scaffold Generation

1. Open the sample solution in Visual Studio.
2. Select `Tools > Generate Copilot Scaffold Prompt`.
3. Enter a target feature, for example `GPayment`.
4. Enter the existing reference feature, for example `APayment`.
5. Paste a technical requirement or choose `Import Requirement...` to import a `.txt`, `.md`, or `.docx` file.
6. Optionally enable Visual Studio build validation after generation.
7. Select `Generate`, review the proposed files and prompt, then select `Generate Locally`.
8. Review the target files and the reports created in `.generation`.

## Optional Copilot Proposal

The optional integration uses the separate `.NET 8` AI Bridge and the GitHub Copilot SDK.

1. Ensure an authorised GitHub Copilot login or token is available. Organisation users also require Copilot SDK/CLI policy access.
2. Build `CopilotPromptExtension2.AiBridge`. The current SDK supplies its matching Copilot CLI binary during build.
3. In the input dialog, enable `Request an optional Copilot proposal after local generation`.
4. Browse to the built `CopilotPromptExtension2.AiBridge.exe`.
5. Continue to preview and inspect the redacted prompt/context carefully.
6. Select the acknowledgement checkbox and select `Generate + Copilot Proposal`.
7. The extension creates scaffold files locally and sends the approved context package to Copilot through the bridge.
8. Review `.generation/copilot-proposal.md`. It is guidance only and is not written into source files automatically.
9. Review `.generation/copilot-proposal-quality-report.md` before accepting the proposal. It flags inconsistent workflow scope, prohibited mock ideas, and unsupported production-ready claims.

If `.generation/copilot-approved-context.md` is created but `copilot-proposal.md` is not, review `.generation/copilot-proposal-error.md`. The most common causes are missing authentication, organisation policy restrictions, or SDK connectivity problems.

The Bridge does not force a particular model by default. Copilot selects a model available to the authenticated account, avoiding failures when a named preview or premium model is not enabled for that user or organisation.

The Bridge also rejects an empty Copilot response instead of writing a blank proposal file. If Copilot completes without usable proposal text, the error report records that state for review.

The local preview validation blocks generation when the technical requirement is still placeholder text or names a different target feature from the selected target (for example, selecting `OPayment` while the requirement says `Create new LPayment files only`).

When the target workflow intentionally omits copied reference behavior, state that explicitly in the technical requirement, for example: `Do not generate verify or update workflows. Do not use mock data in production code.` The local scaffold preview then excludes matching `Verify*`, `Update*`/`Updater*`, and production `MockData` files instead of copying them into the proposed feature.

## Optional Target-Only Patch Preview

This stage automates the next implementation review step without allowing Copilot to change source files.

1. Enable `Request an optional target-only Copilot patch preview after local generation`.
2. Generate and review the target scaffold normally.
3. After local generation, review the second approval window. It contains the exact redacted first-batch target files, read-only reference files, and any read-only target contract files needed to prevent incompatible guesses.
4. Approve only if those selected source excerpts are suitable for external processing.
5. The bridge writes `.generation/copilot-patch-preview.md`, containing candidate replacements for a small target-only batch such as error codes, amount validation and processor files.
6. Review `.generation/copilot-patch-preview-quality-report.md`. A candidate attempting to modify an unapproved file, the reference feature, shared/configuration files, retain mock/placeholder behavior, or change a public method signature in isolation is flagged.

The patch preview is not applied to `.cs` files. In this prototype, the developer still approves and transfers accepted code changes after reviewing the candidate.

When the selected batch cannot implement a requirement without changing additional interfaces, models or callers, the Copilot request instructs it to return `Dependency Expansion Required` rather than guess new contracts.

If `.generation/copilot-patch-preview.md` contains `Dependency Expansion Required`:

1. Leave the generated target files unchanged and review why Copilot requested an additional dependency.
2. Run `Tools > Generate Copilot Scaffold Prompt` again with the same target, reference and requirement values, keeping patch preview enabled.
3. The extension reads the previous dependency request and shows a dependency approval window only for requested `.cs` files that belong to the current generated target and exist in its scaffold plan.
4. Reject any dependency that should not be changed. Reference feature, shared code, project files and configuration files cannot be approved through this step.
5. Approve the required target file, then review and approve the expanded redacted context window.
6. Review the newly generated patch preview and quality report. No candidate source is applied automatically.

For example, when amount validation requires `RPayment\ErrorHandling\ErrorHandler.cs`, that file can be explicitly approved on the second run. A request for `APayment\ErrorHandling\ErrorHandler.cs` is outside scope and is blocked.

If the patch request fails, review `.generation/copilot-patch-preview-error.md`; the locally generated scaffold remains unchanged.

## Expected Output

The generated target feature follows reference structure and naming conventions. It is a scaffold that requires developer review and target business adaptation.

The quality report identifies structural readiness and risks, but it does not certify production business correctness.
