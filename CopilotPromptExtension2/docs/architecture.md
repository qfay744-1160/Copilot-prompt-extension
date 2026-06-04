# Copilot Prompt Extension Architecture

## Purpose

This Visual Studio extension is a safe, human-in-the-loop scaffold assistant. It analyses an existing reference feature, interprets a technical requirement document, previews and creates a parallel target-feature scaffold, and produces validation and review evidence.

It supports an optional Copilot-assisted proposal stage, but local scaffold generation remains available without external AI.

## Layered Design

### VSIX UI Layer (`CopilotPromptExtension2`, .NET Framework 4.7.2)

- Registers the Visual Studio command.
- Collects reference feature, target feature, and technical requirement input.
- Imports `.txt`, `.md`, or `.docx` requirement documents.
- Shows scaffold and redacted prompt preview.
- Requires explicit approval before invoking the optional Copilot stage.
- Optionally asks Visual Studio to build the loaded solution after generation.

### Core Functional Layer (`CopilotPromptExtension2.Core`, .NET Framework 4.7.2)

- Detects reference-domain files.
- Uses Roslyn to analyse C# source patterns and validate generated source syntax.
- Redacts sensitive requirement values.
- Extracts structured requirement signals such as endpoints, validation, logging, tests, and safety constraints.
- Plans files and skips existing targets by default.
- Generates local scaffold files and review artefacts.
- Produces a generated-code quality report that explicitly distinguishes structure from business correctness.

### Optional AI Bridge (`CopilotPromptExtension2.AiBridge`, .NET 8)

- Uses the official GitHub Copilot SDK, which requires .NET 8 or later.
- Uses the CLI binary bundled with the current SDK package so the SDK and JSON-RPC protocol versions stay compatible.
- Requires an authorised GitHub Copilot login/token; organisation policy may still restrict Copilot SDK use.
- Runs separately so that the existing VSIX/Core projects do not need a framework migration.
- Sends only redacted context explicitly approved in a preview window.
- Can request either a markdown architecture proposal or a target-only candidate patch preview.
- Supplies selected target contracts as read-only context when a candidate processor change depends on interfaces, controllers, response models, services or error handling.
- Parses a `Dependency Expansion Required` response on a later extension run and permits approval only for generated target-domain `.cs` files already known to the scaffold plan.
- Rebuilds the approved patch context after the developer explicitly approves the additional target files.
- Flags candidate code that targets an unapproved path or changes an approved file's public method signature without an approved contract update.
- Denies Copilot tool permission requests, so the bridge does not let Copilot write files or execute commands.

## Workflow

```text
Open Visual Studio Solution
  -> Run Tools > Generate Copilot Scaffold Prompt
  -> Enter/import technical requirement (.txt/.md/.docx)
  -> Extract local context and redact sensitive values
  -> Parse requirement signals and detect reference feature
  -> Build scaffold plan and structured prompt
  -> Review proposed files and context
  -> Generate locally after confirmation
  -> Validate and create reports
  -> Optional: approve and request Copilot markdown proposal through AI Bridge
  -> Optional: inspect selected redacted source context and request target-only patch preview
  -> Optional: if Copilot requests a target dependency, rerun command and approve only eligible target files
  -> Optional: request an expanded target-only patch preview
  -> Developer reviews final output
```

## Generated Artefacts

- `.generation/generation-log.json`: traceability record.
- `.generation/file-adaptation-instructions.md`: per-file implementation guidance.
- `.generation/manual-review-findings.md`: copied-domain and readiness risks.
- `.generation/generated-code-quality-report.md`: structured quality assessment.
- `.generation/copilot-approved-context.md`: written only when the developer approves optional Copilot submission.
- `.generation/copilot-proposal.md`: optional Copilot response produced by the AI Bridge.
- `.generation/copilot-patch-approved-context.md`: exact redacted editable target context approved for patch preview, including any explicitly approved dependency expansion.
- `.generation/copilot-patch-preview.md`: optional candidate target-file replacement code; never automatically applied.
- `.generation/copilot-patch-preview-quality-report.md`: target-scope, placeholder and isolated public-signature checks.
- `.generation/copilot-proposal-error.md`: failure details when a Copilot proposal cannot be produced.
- `.generation/copilot-patch-preview-error.md`: failure details when a candidate patch preview cannot be produced.

## Current Boundary

The scaffold generator is deterministic and reference-driven. The optional patch stage increases automation by returning candidate target-file replacements for review, but it does not automatically apply code or claim complete target business correctness.
