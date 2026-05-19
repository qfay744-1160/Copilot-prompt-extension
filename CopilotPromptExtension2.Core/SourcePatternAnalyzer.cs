using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CopilotPromptExtension2.Core
{
    public sealed class SourcePatternAnalyzer
    {
        public SourcePatternSummary Analyze(ProjectContextSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var summary = new SourcePatternSummary();
            foreach (var item in snapshot.Projects.SelectMany(project => project.Items))
            {
                if (!ReferenceFeatureDetector.IsEligibleSourceFile(item.FilePath))
                {
                    continue;
                }

                AnalyzeFile(item.FilePath, summary);
            }

            summary.Sort();
            return summary;
        }

        private static void AnalyzeFile(string filePath, SourcePatternSummary summary)
        {
            try
            {
                var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(filePath));
                var root = tree.GetCompilationUnitRoot();

                foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    var name = type.Identifier.ValueText;
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }

                    AddByName(summary, name);
                    AddAsyncMethods(summary, type);
                    AddConstructorDependencies(summary, type);
                    AddBaseTypes(summary, type);
                }
            }
            catch (IOException ex)
            {
                summary.Diagnostics.Add("Could not read " + filePath + ": " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                summary.Diagnostics.Add("Could not access " + filePath + ": " + ex.Message);
            }
            catch (ArgumentException ex)
            {
                summary.Diagnostics.Add("Could not parse " + filePath + ": " + ex.Message);
            }
        }

        private static void AddByName(SourcePatternSummary summary, string name)
        {
            if (name.EndsWith("Controller", StringComparison.OrdinalIgnoreCase))
            {
                summary.Controllers.Add(name);
            }
            else if (name.IndexOf("Mapper", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                summary.Mappers.Add(name);
            }
            else if (name.IndexOf("Requestor", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                summary.Requestors.Add(name);
            }
            else if (name.EndsWith("Test", StringComparison.OrdinalIgnoreCase) ||
                     name.EndsWith("Tests", StringComparison.OrdinalIgnoreCase))
            {
                summary.Tests.Add(name);
            }
            else if (name.EndsWith("Model", StringComparison.OrdinalIgnoreCase) ||
                     name.EndsWith("Dto", StringComparison.OrdinalIgnoreCase) ||
                     name.EndsWith("Request", StringComparison.OrdinalIgnoreCase) ||
                     name.EndsWith("Response", StringComparison.OrdinalIgnoreCase))
            {
                summary.Models.Add(name);
            }
        }

        private static void AddAsyncMethods(SourcePatternSummary summary, TypeDeclarationSyntax type)
        {
            foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
            {
                var returnsTask = method.ReturnType.ToString().IndexOf("Task", StringComparison.OrdinalIgnoreCase) >= 0;
                if (method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AsyncKeyword)) || returnsTask)
                {
                    summary.AsyncMethods.Add(type.Identifier.ValueText + "." + method.Identifier.ValueText);
                }
            }
        }

        private static void AddConstructorDependencies(SourcePatternSummary summary, TypeDeclarationSyntax type)
        {
            foreach (var constructor in type.Members.OfType<ConstructorDeclarationSyntax>())
            {
                foreach (var parameter in constructor.ParameterList.Parameters)
                {
                    var dependency = parameter.Type == null ? null : parameter.Type.ToString();
                    if (!string.IsNullOrWhiteSpace(dependency) && dependency.StartsWith("I", StringComparison.Ordinal))
                    {
                        summary.ConstructorDependencies.Add(type.Identifier.ValueText + " -> " + dependency);
                    }
                }
            }
        }

        private static void AddBaseTypes(SourcePatternSummary summary, TypeDeclarationSyntax type)
        {
            if (type.BaseList == null)
            {
                return;
            }

            foreach (var baseType in type.BaseList.Types)
            {
                summary.BaseTypes.Add(type.Identifier.ValueText + " : " + baseType.Type);
            }
        }

    }

    public sealed class SourcePatternSummary
    {
        public IList<string> Controllers { get; } = new List<string>();

        public IList<string> Models { get; } = new List<string>();

        public IList<string> Mappers { get; } = new List<string>();

        public IList<string> Requestors { get; } = new List<string>();

        public IList<string> Tests { get; } = new List<string>();

        public IList<string> AsyncMethods { get; } = new List<string>();

        public IList<string> ConstructorDependencies { get; } = new List<string>();

        public IList<string> BaseTypes { get; } = new List<string>();

        public IList<string> Diagnostics { get; } = new List<string>();

        internal void Sort()
        {
            Sort(Controllers);
            Sort(Models);
            Sort(Mappers);
            Sort(Requestors);
            Sort(Tests);
            Sort(AsyncMethods);
            Sort(ConstructorDependencies);
            Sort(BaseTypes);
            Sort(Diagnostics);
        }

        private static void Sort(IList<string> values)
        {
            var sorted = values.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value).ToList();
            values.Clear();
            foreach (var value in sorted)
            {
                values.Add(value);
            }
        }
    }
}
