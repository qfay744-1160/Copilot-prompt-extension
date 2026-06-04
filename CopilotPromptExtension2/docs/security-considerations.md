# Security Considerations

- Local generation is the default mode and does not call an external AI service.
- Requirements may be imported from `.txt`, `.md`, or `.docx`; treat all documents as potentially sensitive.
- Sensitive-looking values are redacted before prompt/context creation.
- Files are previewed before generation and existing target files are skipped by default.
- The extension does not automatically modify project files, application configuration, Git history, or remote repositories.
- Optional Copilot use requires a developer to review and approve the redacted context in the preview window.
- The AI Bridge sends the approved context only and requests a markdown proposal; it does not apply returned content to local source files.
- Target-only patch preview uses a second approval window because it may include selected source excerpts; reference files remain read-only and candidate replacements are limited to generated target files.
- Patch preview scope rejects candidate headings not explicitly approved, including the reference feature, shared code, project files, startup configuration, or application configuration.
- Read-only target contract context may be included only after the same second approval, and isolated public method signature changes are flagged before any candidate is considered for application.
- A Copilot dependency-expansion request is never accepted automatically. On a later command run, only exact generated target-domain `.cs` paths already present in the scaffold plan can appear for developer approval; reference, shared and configuration paths are rejected.
- An expanded patch request overwrites only approved markdown context/output artefacts. It still does not write candidate code into target `.cs` files.
- The AI Bridge rejects Copilot permission requests for tool actions, including file edits and command execution.
- Copilot SDK integration requires the organisation to approve external source-context handling, authentication and licensing policies.
- Quality and validation reports support review but do not remove the need for code review, testing and security assessment.
