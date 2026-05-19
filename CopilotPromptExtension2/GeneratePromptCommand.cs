using CopilotPromptExtension2.Core;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.ComponentModel.Design;
using System.Windows.Forms;
using Task = System.Threading.Tasks.Task;

namespace CopilotPromptExtension2
{
    /// <summary>
    /// Command handler
    /// </summary>
    internal sealed class GeneratePromptCommand
    {
        /// <summary>
        /// Command ID.
        /// </summary>
        public const int CommandId = 0x0100;

        /// <summary>
        /// Command menu group (command set GUID).
        /// </summary>
        public static readonly Guid CommandSet = new Guid("801c8bdb-46e2-4929-9ac9-7fcef7d5e593");

        /// <summary>
        /// VS Package that provides this command, not null.
        /// </summary>
        private readonly AsyncPackage package;

        /// <summary>
        /// Initializes a new instance of the <see cref="GeneratePromptCommand"/> class.
        /// Adds our command handlers for menu (commands must exist in the command table file)
        /// </summary>
        /// <param name="package">Owner package, not null.</param>
        /// <param name="commandService">Command service to add command to, not null.</param>
        private GeneratePromptCommand(AsyncPackage package, OleMenuCommandService commandService)
        {
            this.package = package ?? throw new ArgumentNullException(nameof(package));
            commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));

            var menuCommandID = new CommandID(CommandSet, CommandId);
            var menuItem = new MenuCommand(this.Execute, menuCommandID);
            commandService.AddCommand(menuItem);
        }

        /// <summary>
        /// Gets the instance of the command.
        /// </summary>
        public static GeneratePromptCommand Instance
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the service provider from the owner package.
        /// </summary>
        private Microsoft.VisualStudio.Shell.IAsyncServiceProvider ServiceProvider
        {
            get
            {
                return this.package;
            }
        }

        /// <summary>
        /// Initializes the singleton instance of the command.
        /// </summary>
        /// <param name="package">Owner package, not null.</param>
        public static async Task InitializeAsync(AsyncPackage package)
        {
            // Switch to the main thread - the call to AddCommand in GeneratePromptCommand's constructor requires
            // the UI thread.
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);

            OleMenuCommandService commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            Instance = new GeneratePromptCommand(package, commandService);
        }

        /// <summary>
        /// This function is the callback used to execute the command when the menu item is clicked.
        /// See the constructor to see how the menu item is associated with this function using
        /// OleMenuCommandService service and MenuCommand class.
        /// </summary>
        /// <param name="sender">Event sender.</param>
        /// <param name="e">Event args.</param>
        private void Execute(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var dte = Package.GetGlobalService(typeof(SDTE)) as DTE2;
            if (dte == null)
            {
                VsShellUtilities.ShowMessageBox(
                    this.package,
                    "Cannot access Visual Studio DTE.",
                    "Copilot Prompt Extension",
                    OLEMSGICON.OLEMSGICON_WARNING,
                    OLEMSGBUTTON.OLEMSGBUTTON_OK,
                    OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
                return;
            }

            var solution = dte.Solution;

            if (solution == null || string.IsNullOrEmpty(solution.FullName))
            {
                VsShellUtilities.ShowMessageBox(
                    this.package,
                    "No solution is currently open.",
                    "Copilot Prompt Extension",
                    OLEMSGICON.OLEMSGICON_INFO,
                    OLEMSGBUTTON.OLEMSGBUTTON_OK,
                    OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
                return;
            }

            var snapshot = new ProjectContextSnapshot(solution.FullName);
            snapshot.GitContext = new GitContextProvider().GetContext(solution.FullName);

            foreach (Project project in solution.Projects)
            {
                AppendProject(project, snapshot);
            }

            DomainScaffoldingRequest request;
            using (var form = new PromptInputForm())
            {
                if (form.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                request = form.Request;
            }

            var redaction = new SensitiveDataRedactor().Redact(request.TechnicalRequirement);
            var referenceFeature = new ReferenceFeatureDetector().Detect(snapshot, request.SourceFeatureName);
            var scaffoldPlan = new ScaffoldPlanner().CreatePlan(request, referenceFeature);
            var validationReport = new GenerationValidator().ValidatePromptPreview(redaction, referenceFeature, scaffoldPlan);
            var prompt = new PromptTemplateBuilder().Build(request, snapshot);

            Clipboard.SetText(prompt);

            using (var previewForm = new ScaffoldPreviewForm(prompt, scaffoldPlan, validationReport))
            {
                if (previewForm.ShowDialog() != DialogResult.OK)
                {
                    VsShellUtilities.ShowMessageBox(
                        this.package,
                        "The prompt has been copied to the clipboard. No files were generated.",
                        "Copilot Scaffold Prompt",
                        OLEMSGICON.OLEMSGICON_INFO,
                        OLEMSGBUTTON.OLEMSGBUTTON_OK,
                        OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
                    return;
                }
            }

            var generationResult = new ScaffoldFileGenerator().Generate(request, scaffoldPlan);
            var generatedValidationReport = new GenerationValidator().ValidateGeneratedFiles(request, scaffoldPlan);
            var updatedGitContext = new GitContextProvider().GetContext(solution.FullName);
            var fileInstructions = new FileAdaptationInstructionBuilder().BuildMarkdown(request, scaffoldPlan);
            var fileInstructionsPath = new FileAdaptationInstructionWriter().Write(solution.FullName, fileInstructions);
            var residualScanner = new ResidualReferenceScanner();
            var residualReport = residualScanner.Scan(request, scaffoldPlan);
            var manualReviewPath = new ManualReviewFindingWriter().Write(
                solution.FullName,
                residualScanner.BuildMarkdown(residualReport));
            var summaryJson = new GenerationSummaryBuilder().BuildJson(
                request,
                redaction,
                scaffoldPlan,
                generationResult,
                generatedValidationReport,
                updatedGitContext);
            var reportPath = new GenerationSummaryWriter().Write(solution.FullName, summaryJson);

            VsShellUtilities.ShowMessageBox(
                this.package,
                BuildGenerationResultMessage(
                    generationResult,
                    generatedValidationReport,
                    updatedGitContext,
                    reportPath,
                    fileInstructionsPath,
                    manualReviewPath,
                    residualReport.Findings.Count),
                "Copilot Scaffold Result",
                OLEMSGICON.OLEMSGICON_INFO,
                OLEMSGBUTTON.OLEMSGBUTTON_OK,
                OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
        }

        private void AppendProject(Project project, ProjectContextSnapshot snapshot)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (project == null)
                return;

            if (IsSolutionFolder(project))
            {
                AppendSolutionFolderProjects(project, snapshot);
                return;
            }

            var projectContext = new ProjectContextInfo(project.Name);
            snapshot.Projects.Add(projectContext);

            try
            {
                if (project.ProjectItems != null)
                {
                    foreach (ProjectItem item in project.ProjectItems)
                    {
                        AppendProjectItem(item, projectContext, 0);
                    }
                }
            }
            catch (Exception ex)
            {
                projectContext.Items.Add(new ProjectItemContextInfo("[Error reading project items: " + ex.Message + "]", "Error", 0, null));
            }
        }

        private void AppendSolutionFolderProjects(Project project, ProjectContextSnapshot snapshot)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                if (project.ProjectItems == null)
                    return;

                foreach (ProjectItem item in project.ProjectItems)
                {
                    AppendProject(TryGetSubProject(item), snapshot);
                }
            }
            catch (Exception)
            {
            }
        }

        private void AppendProjectItem(ProjectItem item, ProjectContextInfo projectContext, int depth)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (item == null)
                return;

            projectContext.Items.Add(new ProjectItemContextInfo(item.Name, item.Kind, depth, TryGetFilePath(item)));

            if (item.ProjectItems == null)
                return;

            foreach (ProjectItem childItem in item.ProjectItems)
            {
                AppendProjectItem(childItem, projectContext, depth + 1);
            }
        }

        private static string TryGetFilePath(ProjectItem item)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                if (item.FileCount > 0)
                {
                    return item.FileNames[1];
                }
            }
            catch (ArgumentException)
            {
            }
            catch (NotImplementedException)
            {
            }

            return null;
        }

        private static bool IsSolutionFolder(Project project)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                return string.Equals(project.Kind, ProjectKinds.vsProjectKindSolutionFolder, StringComparison.OrdinalIgnoreCase);
            }
            catch (NotImplementedException)
            {
                return false;
            }
        }

        private static Project TryGetSubProject(ProjectItem item)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                return item == null ? null : item.SubProject;
            }
            catch (NotImplementedException)
            {
                return null;
            }
        }

        private static string BuildGenerationResultMessage(
            ScaffoldGenerationResult generationResult,
            ValidationReport validationReport,
            GitContextInfo gitContext,
            string reportPath,
            string fileInstructionsPath,
            string manualReviewPath,
            int manualReviewFindingCount)
        {
            var message = "Scaffold generation completed." + Environment.NewLine +
                          "Created: " + generationResult.CreatedCount + Environment.NewLine +
                          "Skipped: " + generationResult.SkippedCount + Environment.NewLine +
                          "Failed: " + generationResult.FailedCount + Environment.NewLine +
                          "Validation: " + validationReport.Result + Environment.NewLine +
                          "Summary report: " + reportPath + Environment.NewLine +
                          "File adaptation instructions: " + fileInstructionsPath + Environment.NewLine +
                          "Manual review findings: " + manualReviewPath + " (" + manualReviewFindingCount + ")" + Environment.NewLine +
                          Environment.NewLine;

            foreach (var file in generationResult.Files)
            {
                message += file.Status + ": " + file.FilePath + " - " + file.Message + Environment.NewLine;
            }

            message += Environment.NewLine + "Git modified files:" + Environment.NewLine;
            if (gitContext == null || !gitContext.IsAvailable || string.IsNullOrWhiteSpace(gitContext.ModifiedFiles))
            {
                message += "No modified files reported by git status.";
            }
            else
            {
                message += gitContext.ModifiedFiles;
            }

            return message;
        }
    }
}
