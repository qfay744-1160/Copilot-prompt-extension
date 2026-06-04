using GitHub.Copilot.SDK;
using System.Text;
using System.Text.RegularExpressions;

var options = CommandLineOptions.Parse(args);
return await RunAsync(options);

static async Task<int> RunAsync(CommandLineOptions options)
{
    try
    {
        ValidateOptions(options);
        var approvedPrompt = await File.ReadAllTextAsync(options.PromptPath);
        var isPatchPreview = string.Equals(options.Mode, "patch", StringComparison.OrdinalIgnoreCase);
        var streamedContent = string.Empty;
        var sessionError = string.Empty;
        var observedEvents = new List<string>();

        await using var client = new CopilotClient();
        await client.StartAsync();
        var sessionConfig = new SessionConfig
        {
            Streaming = true,
            SystemMessage = new SystemMessageConfig
            {
                Mode = SystemMessageMode.Append,
                Content = isPatchPreview
                    ? "You are producing a reviewable candidate code preview. The approved context is the complete information available. Do not inspect files, call tools, edit local files, write, delete, or execute anything. Return markdown containing complete candidate replacement code only for the explicitly approved editable target files. Never provide replacement code for read-only reference or contract files, or shared/configuration files. Preserve existing public signatures and referenced contracts unless their defining files are explicitly editable in this batch. If the approved batch is insufficient, return a Dependency Expansion Required section instead of speculative code. State unresolved assumptions. Do not claim the code is production-ready or validated."
                    : "You are producing a reviewable code adaptation proposal. The user-approved prompt text is the complete information available for this request. Do not attempt to inspect files, call tools, read, edit, write, delete, or execute anything. Do not say you will begin analysis later. Directly return a self-contained markdown proposal based only on the supplied context; state assumptions when context is insufficient. Do not claim code is production-ready or validated. Reconcile the proposed file list with the stated business scope and clearly exclude copied workflows that are not required."
            },
            OnPermissionRequest = (request, invocation) =>
                Task.FromResult(new PermissionRequestResult { Kind = PermissionRequestResultKind.Rejected })
        };
        if (!string.IsNullOrWhiteSpace(options.Model))
        {
            sessionConfig.Model = options.Model;
        }

        await using var session = await client.CreateSessionAsync(sessionConfig);

        using var subscription = session.On(evt =>
        {
            observedEvents.Add(evt.GetType().Name);
            if (evt is AssistantMessageDeltaEvent delta)
            {
                streamedContent += delta.Data.DeltaContent ?? string.Empty;
            }
            else if (evt is SessionErrorEvent error)
            {
                sessionError = error.Data.Message ?? string.Empty;
            }
        });

        var finalMessage = await session.SendAndWaitAsync(new MessageOptions
        {
            Prompt = approvedPrompt + Environment.NewLine +
                     Environment.NewLine +
                     (isPatchPreview
                         ? "Using only the approved context above, immediately return candidate replacement code in the required target-file format. Do not propose modifications outside the listed editable targets, and do not apply local changes."
                         : "Using only the approved context above, immediately return a per-file implementation proposal and validation checklist. Do not inspect local files, request additional access, announce that you will start analysis, or modify local files. If the requirement lacks enough business detail, explicitly list the missing details and provide a limited scaffold-review proposal.")
        }, TimeSpan.FromMinutes(2));

        var response = finalMessage?.Data.Content ?? streamedContent;
        if (string.IsNullOrWhiteSpace(response))
        {
            var events = await session.GetMessagesAsync();
            response = events.OfType<AssistantMessageEvent>()
                .Select(message => message.Data.Content)
                .LastOrDefault(content => !string.IsNullOrWhiteSpace(content)) ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(response))
        {
            var eventSummary = observedEvents.Count == 0
                ? "none"
                : string.Join(", ", observedEvents.Distinct());
            var errorDetail = string.IsNullOrWhiteSpace(sessionError)
                ? string.Empty
                : " Session error: " + sessionError;
            throw new InvalidOperationException(
                "Copilot completed the proposal request without returning any assistant text. " +
                "Observed events: " + eventSummary + "." + errorDetail +
                " Retry the request or review authentication and organisation policy settings.");
        }

        if (!IsSubstantiveProposal(response))
        {
            throw new InvalidOperationException(
                "Copilot returned an incomplete acknowledgement instead of a substantive proposal. " +
                "Provide a real technical requirement and retry; the Bridge will not accept a response that only announces future analysis.");
        }

        EnsureOutputDirectory(options.OutputPath);
        await File.WriteAllTextAsync(options.OutputPath, response);
        var qualityReportPath = GetQualityPath(options.OutputPath, isPatchPreview);
        var qualityReport = isPatchPreview
            ? BuildPatchPreviewQualityReport(approvedPrompt, response, options.TargetFeatureName, options.ReferenceFeatureName)
            : BuildProposalQualityReport(approvedPrompt, response);
        await File.WriteAllTextAsync(qualityReportPath, qualityReport);
        DeleteExistingErrorReport(options.OutputPath);
        Console.WriteLine((isPatchPreview ? "Copilot patch preview" : "Copilot proposal") + " saved to: " + options.OutputPath);
        Console.WriteLine("Copilot quality report saved to: " + qualityReportPath);
        return 0;
    }
    catch (Exception ex)
    {
        var errorPath = GetErrorPath(options.OutputPath);
        if (!string.IsNullOrWhiteSpace(errorPath))
        {
            EnsureOutputDirectory(errorPath);
            await File.WriteAllTextAsync(
                errorPath,
                "# Copilot " + (string.Equals(options.Mode, "patch", StringComparison.OrdinalIgnoreCase) ? "Patch Preview" : "Proposal") + " Error" + Environment.NewLine + Environment.NewLine +
                "- Status: Failed" + Environment.NewLine +
                "- Message: " + ex.Message + Environment.NewLine + Environment.NewLine +
                "The local scaffold and reports remain available. No AI-generated code was applied automatically." + Environment.NewLine);
        }

        Console.Error.WriteLine(ex.Message);
        return 2;
    }
}

static void ValidateOptions(CommandLineOptions options)
{
    if (!options.IsApproved)
    {
        throw new InvalidOperationException("No external AI request was made. The --approved flag is required after developer review.");
    }

    if (string.IsNullOrWhiteSpace(options.PromptPath) || !File.Exists(options.PromptPath))
    {
        throw new InvalidOperationException("Approved prompt file was not found.");
    }

    if (string.IsNullOrWhiteSpace(options.OutputPath))
    {
        throw new InvalidOperationException("A proposal output file path is required.");
    }

    if (string.Equals(options.Mode, "patch", StringComparison.OrdinalIgnoreCase) &&
        (string.IsNullOrWhiteSpace(options.TargetFeatureName) || string.IsNullOrWhiteSpace(options.ReferenceFeatureName)))
    {
        throw new InvalidOperationException("Patch preview requires target and read-only reference feature names.");
    }
}

static void EnsureOutputDirectory(string path)
{
    var directory = Path.GetDirectoryName(Path.GetFullPath(path));
    if (!string.IsNullOrWhiteSpace(directory))
    {
        Directory.CreateDirectory(directory);
    }
}

static string GetErrorPath(string outputPath)
{
    if (string.IsNullOrWhiteSpace(outputPath))
    {
        return string.Empty;
    }

    var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
    var fileName = Path.GetFileNameWithoutExtension(outputPath) + "-error.md";
    return string.IsNullOrWhiteSpace(directory) ? string.Empty : Path.Combine(directory, fileName);
}

static string GetQualityPath(string outputPath, bool isPatchPreview)
{
    var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
    return Path.Combine(
        directory ?? string.Empty,
        isPatchPreview ? "copilot-patch-preview-quality-report.md" : "copilot-proposal-quality-report.md");
}

static void DeleteExistingErrorReport(string outputPath)
{
    var errorPath = GetErrorPath(outputPath);
    if (!string.IsNullOrWhiteSpace(errorPath) && File.Exists(errorPath))
    {
        File.Delete(errorPath);
    }
}

static bool IsSubstantiveProposal(string response)
{
    if (string.IsNullOrWhiteSpace(response) || response.Trim().Length < 160)
    {
        return false;
    }

    var acknowledgementOnlySignals = new[]
    {
        "let me start by examining",
        "i'll analyze",
        "i will analyze",
        "let me examine",
        "let me inspect"
    };
    var normalized = response.ToLowerInvariant();
    return !acknowledgementOnlySignals.Any(signal => normalized.Contains(signal)) ||
           normalized.Contains("##") ||
           normalized.Contains("validation checklist") ||
           normalized.Contains("missing requirement");
}

static string BuildProposalQualityReport(string approvedPrompt, string response)
{
    var findings = new List<string>();
    var context = (approvedPrompt ?? string.Empty).ToLowerInvariant();
    var proposal = (response ?? string.Empty).ToLowerInvariant();

    if (proposal.Contains("production-ready") || proposal.Contains("ready for generation"))
    {
        findings.Add("The proposal claims production readiness or generation readiness, but the AI stage has not compiled or tested target business code.");
    }

    var proposesMockProductionImplementation =
        proposal.Contains("in-memory") ||
        proposal.Contains("in memory") ||
        proposal.Contains("copy mockdatahelper") ||
        proposal.Contains("retain mockdatahelper") ||
        proposal.Contains("include mockdatahelper");
    if (context.Contains("do not use mock data in production code") &&
        proposesMockProductionImplementation)
    {
        findings.Add("The requirement prohibits mock production data, but the proposal retains mock or in-memory production implementation ideas.");
    }

    var scopeExcludesUpdateOrVerify =
        proposal.Contains("no updateprocessor") ||
        proposal.Contains("no update processor") ||
        proposal.Contains("verify payment flow") && proposal.Contains("excluded") ||
        proposal.Contains("not needed") && (proposal.Contains("updater") || proposal.Contains("verification"));
    if (scopeExcludesUpdateOrVerify &&
        (proposal.Contains("updatepaymentrequest.cs") ||
         proposal.Contains("verifypaymentrequest.cs") ||
         proposal.Contains("verifypaymentresponse.cs") ||
         proposal.Contains("updateprocessor")))
    {
        findings.Add("The proposal states that update/verify workflows are out of scope but still lists corresponding files for creation or retention.");
    }

    if (context.Contains("create new lpayment files only") && context.Contains("target feature: opayment"))
    {
        findings.Add("The approved context contains a target-name conflict: OPayment is selected, but a safety constraint names LPayment.");
    }

    var unverifiedTechnologies = new List<string>();
    foreach (var technology in new[] { "autofac", "moq", "nunit" })
    {
        if (proposal.Contains(technology) && !context.Contains(technology))
        {
            unverifiedTechnologies.Add(technology);
        }
    }

    if (unverifiedTechnologies.Count > 0)
    {
        findings.Add(
            "The proposal assumes implementation libraries not evidenced in the approved context: " +
            string.Join(", ", unverifiedTechnologies) +
            ". Confirm them in the source solution before implementing.");
    }

    var status = findings.Count == 0 ? "Pass for developer review" : "Needs Review";
    var builder = new StringBuilder();
    builder.AppendLine("# Copilot Proposal Quality Report");
    builder.AppendLine();
    builder.AppendLine("## Scope");
    builder.AppendLine("- This assessment checks proposal consistency and safety signals only.");
    builder.AppendLine("- It does not certify compiled, tested, or production-ready business code.");
    builder.AppendLine();
    builder.AppendLine("## Result");
    builder.AppendLine("- Status: " + status);
    builder.AppendLine("- Findings: " + findings.Count);
    builder.AppendLine();
    builder.AppendLine("## Findings");
    if (findings.Count == 0)
    {
        builder.AppendLine("- No rule-based proposal conflicts detected. Developer review is still required.");
    }
    else
    {
        foreach (var finding in findings)
        {
            builder.AppendLine("- " + finding);
        }
    }

    builder.AppendLine();
    builder.AppendLine("## Required Review");
    builder.AppendLine("- Check every proposed file against the technical requirement before applying changes.");
    builder.AppendLine("- Confirm generated code compiles and required tests pass.");
    builder.AppendLine("- Reject mock, placeholder, secret-bearing, or unsupported production behavior.");
    return builder.ToString();
}

static string BuildPatchPreviewQualityReport(string approvedContext, string response, string targetFeatureName, string referenceFeatureName)
{
    var findings = new List<string>();
    var approvedContextText = approvedContext ?? string.Empty;
    var contextLower = approvedContextText.ToLowerInvariant();
    var normalized = response ?? string.Empty;
    var lower = normalized.ToLowerInvariant();
    var dependencyExpansionRequested = lower.Contains("## dependency expansion required");
    var target = (targetFeatureName ?? string.Empty).ToLowerInvariant();
    var reference = (referenceFeatureName ?? string.Empty).ToLowerInvariant();
    var targetFileHeadings = normalized
        .Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
        .Where(line => line.TrimStart().StartsWith("### Target File:", StringComparison.OrdinalIgnoreCase))
        .ToList();
    var approvedPaths = ExtractApprovedEditablePaths(approvedContextText);
    var existingTargetContent = ExtractCodeSections(approvedContextText, "## Editable Target Scaffold File:");
    var candidateContent = ExtractCodeSections(normalized, "### Target File:");

    if (dependencyExpansionRequested && targetFileHeadings.Count > 0)
    {
        findings.Add("The response requests dependency expansion but also supplies candidate replacements. Do not apply partial code until the requested dependency files are approved and a new candidate preview is generated.");
    }

    if (targetFileHeadings.Count == 0 && !dependencyExpansionRequested)
    {
        findings.Add("The response did not use the required `### Target File:` format, so its editable scope cannot be automatically reviewed.");
    }

    foreach (var heading in targetFileHeadings)
    {
        var headingLower = heading.ToLowerInvariant();
        var candidatePath = ExtractHeadingPath(heading);
        if (!string.IsNullOrWhiteSpace(candidatePath) &&
            !approvedPaths.Contains(candidatePath))
        {
            findings.Add("Rejected scope: candidate replacement code targets a file not approved in this batch: " + candidatePath);
        }

        if (!string.IsNullOrWhiteSpace(reference) && headingLower.Contains(reference))
        {
            findings.Add("Rejected scope: candidate replacement code targets the read-only reference feature in heading: " + heading.Trim());
        }

        if (!string.IsNullOrWhiteSpace(target) && !headingLower.Contains(target))
        {
            findings.Add("Rejected scope: candidate replacement code is outside the approved target feature in heading: " + heading.Trim());
        }

        if (headingLower.Contains(".csproj") ||
            headingLower.Contains("startup.cs") ||
            headingLower.Contains("program.cs") ||
            headingLower.Contains("appsettings") ||
            headingLower.Contains("\\common\\"))
        {
            findings.Add("Rejected scope: candidate replacement code targets protected configuration or shared code in heading: " + heading.Trim());
        }
    }

    foreach (var candidate in candidateContent)
    {
        if (!existingTargetContent.TryGetValue(candidate.Key, out var original))
        {
            continue;
        }

        foreach (var signatureChange in DetectPublicMethodSignatureChanges(original, candidate.Value))
        {
            findings.Add(
                "Contract conflict: candidate file `" + candidate.Key +
                "` changes public method signature `" + signatureChange +
                "` without an approved dependent-contract update.");
        }
    }

    var isProcessOnlyRequirement =
        contextLower.Contains("process-only") ||
        contextLower.Contains("process only") ||
        contextLower.Contains("do not generate verify") ||
        contextLower.Contains("do not include verify");
    if (isProcessOnlyRequirement &&
        (lower.Contains("verifypaymentasync") ||
         lower.Contains("verifypaymentrequest") ||
         lower.Contains("verifypaymentresponse") ||
         lower.Contains("updatepayment") ||
         lower.Contains("updateprocessor")))
    {
        findings.Add("Workflow conflict: the approved requirement is process-only, but the candidate retains or proposes verify/update workflow code.");
    }

    if (lower.Contains("\"tbd\"") ||
        lower.Contains("placeholder") && lower.Contains("account"))
    {
        findings.Add("Placeholder risk: the candidate uses an unresolved account/context placeholder instead of an approved target-domain source of payment data.");
    }

    foreach (var errorHandlerConflict in DetectUnapprovedErrorHandlerMembers(
                 approvedContextText,
                 candidateContent,
                 approvedPaths))
    {
        findings.Add(errorHandlerConflict);
    }

    if (lower.Contains("notimplementedexception"))
    {
        findings.Add("Candidate code contains `NotImplementedException`, which is not acceptable for the proposed implementation batch.");
    }

    if (lower.Contains("mockdatahelper.") ||
        lower.Contains("using " + target + ".mockdata") ||
        lower.Contains("token-abc") ||
        lower.Contains("mocktoken"))
    {
        findings.Add("Candidate code appears to retain mock or fixed-token production behavior.");
    }

    var status = findings.Count > 0
        ? "Needs Review"
        : dependencyExpansionRequested
            ? "Dependency Expansion Requested"
            : "Pass for side-by-side review";
    var builder = new StringBuilder();
    builder.AppendLine("# Copilot Patch Preview Quality Report");
    builder.AppendLine();
    builder.AppendLine("## Scope");
    builder.AppendLine("- This assessment checks returned candidate-file scope, workflow constraints, unresolved placeholders and selected target-contract risks.");
    builder.AppendLine("- No candidate code has been applied to local source files.");
    builder.AppendLine();
    builder.AppendLine("## Result");
    builder.AppendLine("- Status: " + status);
    builder.AppendLine("- Target feature: " + targetFeatureName);
    builder.AppendLine("- Read-only reference feature: " + referenceFeatureName);
    builder.AppendLine("- Candidate target headings detected: " + targetFileHeadings.Count);
    builder.AppendLine("- Approved editable target files: " + approvedPaths.Count);
    builder.AppendLine("- Dependency expansion requested: " + (dependencyExpansionRequested ? "Yes" : "No"));
    builder.AppendLine("- Findings: " + findings.Count);
    builder.AppendLine();
    builder.AppendLine("## Findings");
    if (dependencyExpansionRequested && findings.Count == 0)
    {
        builder.AppendLine("- Copilot requested additional target-domain dependencies instead of proposing unsupported code. Review and approve only required target files before retrying.");
    }
    else if (findings.Count == 0)
    {
        builder.AppendLine("- No target-boundary, placeholder, or isolated public-signature risk was detected. Compare the candidate code with the target scaffold before any application.");
    }
    else
    {
        foreach (var finding in findings)
        {
            builder.AppendLine("- " + finding);
        }
    }

    builder.AppendLine();
    builder.AppendLine("## Required Review");
    builder.AppendLine("- Confirm only target feature files are proposed.");
    builder.AppendLine("- Confirm business rules match the approved requirement and the reference layer responsibilities.");
    builder.AppendLine("- If a candidate requires interface, model, controller, service or error-contract changes, expand the approved batch before requesting replacement code.");
    builder.AppendLine("- Dependency expansion approval remains limited to generated target-domain files already present in the scaffold plan.");
    builder.AppendLine("- Apply changes manually or through a future reviewed apply step only after approval.");
    return builder.ToString();
}

static IEnumerable<string> DetectUnapprovedErrorHandlerMembers(
    string approvedContext,
    Dictionary<string, string> candidateContent,
    HashSet<string> approvedPaths)
{
    var errorHandlerPath = ExtractCodeSections(approvedContext, "## Read-Only Target Contract File:")
        .Keys
        .FirstOrDefault(path => path.EndsWith("\\ErrorHandling\\ErrorHandler.cs", StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(errorHandlerPath) ||
        approvedPaths.Contains(errorHandlerPath))
    {
        yield break;
    }

    var readOnlySections = ExtractCodeSections(approvedContext, "## Read-Only Target Contract File:");
    if (!readOnlySections.TryGetValue(errorHandlerPath, out var errorHandlerCode))
    {
        yield break;
    }

    var availableMembers = Regex.Matches(
            errorHandlerCode,
            @"\b(?:public|internal)\s+static\s+[\w<>\[\],?.]+\s+(?<name>\w+)\s*\(")
        .Cast<Match>()
        .Select(match => match.Groups["name"].Value)
        .ToHashSet(StringComparer.Ordinal);
    var calledMembers = candidateContent.Values
        .SelectMany(code => Regex.Matches(code, @"\bErrorHandler\.(?<name>\w+)\s*\(").Cast<Match>())
        .Select(match => match.Groups["name"].Value)
        .Distinct(StringComparer.Ordinal);

    foreach (var member in calledMembers.Where(member => !availableMembers.Contains(member)))
    {
        yield return "Contract conflict: candidate code calls `ErrorHandler." + member +
                     "(...)`, but `ErrorHandler.cs` is read-only in this batch and does not declare that method.";
    }
}

static HashSet<string> ExtractApprovedEditablePaths(string approvedContext)
{
    return new HashSet<string>(
        (approvedContext ?? string.Empty)
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
            .Where(line => line.TrimStart().StartsWith("- Editable target:", StringComparison.OrdinalIgnoreCase))
            .Select(ExtractHeadingPath)
            .Where(path => !string.IsNullOrWhiteSpace(path)),
        StringComparer.OrdinalIgnoreCase);
}

static Dictionary<string, string> ExtractCodeSections(string markdown, string headingPrefix)
{
    var pattern = Regex.Escape(headingPrefix) + @"\s*`(?<path>[^`]+)`\s*```csharp\s*(?<code>.*?)```";
    return Regex.Matches(markdown ?? string.Empty, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline)
        .Cast<Match>()
        .ToDictionary(
            match => match.Groups["path"].Value,
            match => match.Groups["code"].Value,
            StringComparer.OrdinalIgnoreCase);
}

static string ExtractHeadingPath(string heading)
{
    var match = Regex.Match(heading ?? string.Empty, @"`(?<path>[^`]+)`");
    return match.Success ? match.Groups["path"].Value : string.Empty;
}

static IEnumerable<string> DetectPublicMethodSignatureChanges(string originalCode, string candidateCode)
{
    var originalSignatures = ExtractPublicMethodSignatures(originalCode);
    var candidateSignatures = ExtractPublicMethodSignatures(candidateCode);
    foreach (var method in candidateSignatures)
    {
        if (originalSignatures.TryGetValue(method.Key, out var originalSignature) &&
            !string.Equals(originalSignature, method.Value, StringComparison.Ordinal))
        {
            yield return originalSignature + " -> " + method.Value;
        }
    }
}

static Dictionary<string, string> ExtractPublicMethodSignatures(string code)
{
    var methodPattern = @"\bpublic\s+(?:async\s+)?(?<return>[\w<>\[\],?.]+)\s+(?<name>\w+)\s*\((?<parameters>[^)]*)\)";
    return Regex.Matches(code ?? string.Empty, methodPattern)
        .Cast<Match>()
        .GroupBy(match => match.Groups["name"].Value, StringComparer.Ordinal)
        .ToDictionary(
            group => group.Key,
            group => Regex.Replace(group.First().Value, @"\s+", " ").Trim(),
            StringComparer.Ordinal);
}

internal sealed class CommandLineOptions
{
    public bool IsApproved { get; private set; }

    public string PromptPath { get; private set; } = string.Empty;

    public string OutputPath { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public string Mode { get; private set; } = "proposal";

    public string TargetFeatureName { get; private set; } = string.Empty;

    public string ReferenceFeatureName { get; private set; } = string.Empty;

    public static CommandLineOptions Parse(string[] arguments)
    {
        var options = new CommandLineOptions();
        for (var i = 0; i < arguments.Length; i++)
        {
            switch (arguments[i])
            {
                case "--approved":
                    options.IsApproved = true;
                    break;
                case "--prompt" when i + 1 < arguments.Length:
                    options.PromptPath = arguments[++i];
                    break;
                case "--output" when i + 1 < arguments.Length:
                    options.OutputPath = arguments[++i];
                    break;
                case "--model" when i + 1 < arguments.Length:
                    options.Model = arguments[++i];
                    break;
                case "--mode" when i + 1 < arguments.Length:
                    options.Mode = arguments[++i];
                    break;
                case "--target-feature" when i + 1 < arguments.Length:
                    options.TargetFeatureName = arguments[++i];
                    break;
                case "--reference-feature" when i + 1 < arguments.Length:
                    options.ReferenceFeatureName = arguments[++i];
                    break;
            }
        }

        return options;
    }
}
