using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CopilotPromptExtension2.Core
{
    public sealed class GenerationValidator
    {
        public ValidationReport ValidatePromptPreview(RedactionResult redaction, ReferenceFeatureMatch referenceFeature, ScaffoldPlan scaffoldPlan)
        {
            return ValidatePromptPreview(null, redaction, referenceFeature, scaffoldPlan);
        }

        public ValidationReport ValidatePromptPreview(DomainScaffoldingRequest request, RedactionResult redaction, ReferenceFeatureMatch referenceFeature, ScaffoldPlan scaffoldPlan)
        {
            var findings = new List<ValidationFinding>();

            ValidateRequirementInput(request, redaction, findings);

            if (redaction != null && redaction.HasRedactions)
            {
                findings.Add(ValidationFinding.Warning("Sensitive data was redacted before prompt generation."));
            }

            if (referenceFeature == null || referenceFeature.RequiresManualSelection)
            {
                findings.Add(ValidationFinding.Warning(referenceFeature == null ? "Reference feature has not been detected." : referenceFeature.Message));
            }

            if (scaffoldPlan == null || scaffoldPlan.Files.Count == 0)
            {
                findings.Add(ValidationFinding.Warning("No scaffold preview files were proposed."));
            }
            else if (scaffoldPlan.Files.Any(file => file.Exists))
            {
                findings.Add(ValidationFinding.Warning("One or more target files already exist and will be skipped by default."));
            }

            return new ValidationReport(findings.Any(finding => finding.Severity == ValidationSeverity.Error) ? "Failed" : "Passed", findings);
        }

        private static void ValidateRequirementInput(
            DomainScaffoldingRequest request,
            RedactionResult redaction,
            ICollection<ValidationFinding> findings)
        {
            if (request == null)
            {
                return;
            }

            var requirement = redaction == null ? request.TechnicalRequirement : redaction.Value;
            if (string.IsNullOrWhiteSpace(requirement) ||
                requirement.IndexOf("Paste the technical requirement", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                findings.Add(ValidationFinding.Error("Provide a real technical requirement before generating a scaffold or Copilot proposal."));
                return;
            }

            var target = request.TargetFeatureName == null ? string.Empty : request.TargetFeatureName.Trim();
            var source = request.SourceFeatureName == null ? string.Empty : request.SourceFeatureName.Trim();
            var featurePattern = new Regex(@"\b[A-Za-z][A-Za-z0-9]*Payment\b", RegexOptions.IgnoreCase);
            foreach (var line in requirement.Replace("\r\n", "\n").Split('\n'))
            {
                if (!DeclaresTargetFeatureOrFiles(line))
                {
                    continue;
                }

                foreach (Match match in featurePattern.Matches(line))
                {
                    var namedFeature = match.Value;
                    if (IsWorkflowOperationName(namedFeature))
                    {
                        continue;
                    }

                    if (!string.Equals(namedFeature, target, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(namedFeature, source, StringComparison.OrdinalIgnoreCase))
                    {
                        findings.Add(ValidationFinding.Error(
                            "Technical requirement names target feature '" + namedFeature +
                            "', but the selected target feature is '" + target + "'. Correct the requirement before generation."));
                        return;
                    }
                }
            }
        }

        private static bool DeclaresTargetFeatureOrFiles(string line)
        {
            if (line.IndexOf("target feature", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return Regex.IsMatch(
                line ?? string.Empty,
                @"\b(create|generate|propose)\b[^\r\n.]*\b(feature|domain|scaffold|files?)\b",
                RegexOptions.IgnoreCase);
        }

        private static bool IsWorkflowOperationName(string value)
        {
            return string.Equals(value, "ProcessPayment", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "VerifyPayment", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "UpdatePayment", StringComparison.OrdinalIgnoreCase);
        }

        public ValidationReport ValidateGeneratedFiles(ScaffoldPlan scaffoldPlan)
        {
            return ValidateGeneratedFiles(null, scaffoldPlan);
        }

        public ValidationReport ValidateGeneratedFiles(DomainScaffoldingRequest request, ScaffoldPlan scaffoldPlan)
        {
            var findings = new List<ValidationFinding>();

            if (scaffoldPlan == null)
            {
                findings.Add(ValidationFinding.Error("Scaffold plan is missing."));
                return new ValidationReport("Failed", findings);
            }

            foreach (var file in scaffoldPlan.Files.Where(file => file.Action == ScaffoldAction.Create))
            {
                if (!File.Exists(file.TargetFilePath))
                {
                    findings.Add(ValidationFinding.Error("Expected generated file is missing: " + file.TargetFilePath));
                    continue;
                }

                ValidateGeneratedFile(request, file, findings);
            }

            ValidateTestCoverageShape(scaffoldPlan, findings);
            ValidateInternalLoggingCarryForward(scaffoldPlan, findings);

            return new ValidationReport(findings.Any(finding => finding.Severity == ValidationSeverity.Error) ? "Failed" : "Passed", findings);
        }

        private static void ValidateGeneratedFile(DomainScaffoldingRequest request, ScaffoldFilePlan file, ICollection<ValidationFinding> findings)
        {
            var content = File.ReadAllText(file.TargetFilePath);
            var redaction = new SensitiveDataRedactor().Redact(content);
            if (redaction.HasRedactions)
            {
                findings.Add(ValidationFinding.Error("Sensitive-looking value detected in generated file: " + file.TargetFilePath));
            }

            if (!IsAssemblyInfo(file.TargetFilePath) &&
                request != null &&
                !string.IsNullOrWhiteSpace(request.TargetFeatureName) &&
                content.IndexOf(request.TargetFeatureName, StringComparison.OrdinalIgnoreCase) < 0)
            {
                findings.Add(ValidationFinding.Warning("Generated file does not reference the target feature name: " + file.TargetFilePath));
            }

            if (!file.TargetFilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var tree = CSharpSyntaxTree.ParseText(content);
            var root = tree.GetCompilationUnitRoot();
            foreach (var diagnostic in tree.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
            {
                findings.Add(ValidationFinding.Error("C# syntax error in " + file.TargetFilePath + ": " + diagnostic.GetMessage()));
            }

            if (IsAssemblyInfo(file.TargetFilePath))
            {
                return;
            }

            var expectedTypeName = Path.GetFileNameWithoutExtension(file.TargetFilePath);
            var typeNames = GetDeclaredTypeNames(root);

            if (typeNames.Count == 0)
            {
                findings.Add(ValidationFinding.Warning("No type declaration found in generated C# file: " + file.TargetFilePath));
            }
            else if (!typeNames.Any(name => string.Equals(name, expectedTypeName, StringComparison.Ordinal)))
            {
                findings.Add(ValidationFinding.Warning("No type name matches the target file name '" + expectedTypeName + "': " + file.TargetFilePath));
            }

            if (!root.DescendantNodes().OfType<NamespaceDeclarationSyntax>().Any() &&
                !root.DescendantNodes().OfType<FileScopedNamespaceDeclarationSyntax>().Any())
            {
                findings.Add(ValidationFinding.Warning("Generated C# file does not declare a namespace: " + file.TargetFilePath));
            }

            if (IsController(file.TargetFilePath) && !HasAsyncMethod(root))
            {
                findings.Add(ValidationFinding.Warning("Generated controller does not expose an async/Task-returning method: " + file.TargetFilePath));
            }
        }

        private static IReadOnlyList<string> GetDeclaredTypeNames(CompilationUnitSyntax root)
        {
            return root.DescendantNodes()
                .Where(node => node is TypeDeclarationSyntax || node is EnumDeclarationSyntax)
                .Select(node =>
                {
                    var typeDeclaration = node as TypeDeclarationSyntax;
                    if (typeDeclaration != null)
                    {
                        return typeDeclaration.Identifier.ValueText;
                    }

                    return ((EnumDeclarationSyntax)node).Identifier.ValueText;
                })
                .ToList();
        }

        private static void ValidateTestCoverageShape(ScaffoldPlan scaffoldPlan, ICollection<ValidationFinding> findings)
        {
            var createdFiles = scaffoldPlan.Files.Where(file => file.Action == ScaffoldAction.Create).ToList();
            if (createdFiles.Count == 0)
            {
                return;
            }

            var hasProductionFile = createdFiles.Any(file => !IsTestFile(file.TargetFilePath));
            var hasTestFile = scaffoldPlan.Files.Any(file => IsTestFile(file.TargetFilePath));
            if (hasProductionFile && !hasTestFile)
            {
                findings.Add(ValidationFinding.Warning("No generated test file was included in the scaffold plan."));
            }
        }

        private static void ValidateInternalLoggingCarryForward(ScaffoldPlan scaffoldPlan, ICollection<ValidationFinding> findings)
        {
            var referenceUsesInternalLogger = scaffoldPlan.Files.Any(file =>
                File.Exists(file.ReferenceFilePath) &&
                File.ReadAllText(file.ReferenceFilePath).IndexOf("IInternalLogger", StringComparison.OrdinalIgnoreCase) >= 0);

            if (!referenceUsesInternalLogger)
            {
                return;
            }

            var generatedUsesInternalLogger = scaffoldPlan.Files.Any(file =>
                file.Action == ScaffoldAction.Create &&
                File.Exists(file.TargetFilePath) &&
                File.ReadAllText(file.TargetFilePath).IndexOf("IInternalLogger", StringComparison.OrdinalIgnoreCase) >= 0);

            if (!generatedUsesInternalLogger)
            {
                findings.Add(ValidationFinding.Warning("Reference feature uses IInternalLogger, but generated files do not contain that logging pattern."));
            }
        }

        private static bool HasAsyncMethod(CompilationUnitSyntax root)
        {
            return root.DescendantNodes().OfType<MethodDeclarationSyntax>().Any(method =>
                method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AsyncKeyword)) ||
                method.ReturnType.ToString().IndexOf("Task", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool IsController(string filePath)
        {
            return Path.GetFileName(filePath).IndexOf("Controller", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsAssemblyInfo(string filePath)
        {
            return string.Equals(Path.GetFileName(filePath), "AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTestFile(string filePath)
        {
            var name = Path.GetFileNameWithoutExtension(filePath);
            return filePath.IndexOf("\\Tests\\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   filePath.IndexOf("/Tests/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.EndsWith("Test", StringComparison.OrdinalIgnoreCase) ||
                   name.EndsWith("Tests", StringComparison.OrdinalIgnoreCase);
        }
    }

    public sealed class ValidationReport
    {
        public ValidationReport(string result, IReadOnlyList<ValidationFinding> findings)
        {
            Result = result;
            Findings = findings;
        }

        public string Result { get; }

        public IReadOnlyList<ValidationFinding> Findings { get; }
    }

    public sealed class ValidationFinding
    {
        private ValidationFinding(ValidationSeverity severity, string message)
        {
            Severity = severity;
            Message = message;
        }

        public ValidationSeverity Severity { get; }

        public string Message { get; }

        public static ValidationFinding Error(string message)
        {
            return new ValidationFinding(ValidationSeverity.Error, message);
        }

        public static ValidationFinding Warning(string message)
        {
            return new ValidationFinding(ValidationSeverity.Warning, message);
        }
    }

    public enum ValidationSeverity
    {
        Warning,
        Error
    }
}
