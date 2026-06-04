using CopilotPromptExtension2.Core;
using System;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace CopilotPromptExtension2
{
    internal sealed class ScaffoldPreviewForm : Form
    {
        private readonly string prompt;
        private readonly bool copilotAssistanceRequested;
        private readonly TextBox promptTextBox;
        private readonly ListView fileListView;
        private readonly CheckBox externalSharingApprovalCheckBox;
        private Button copilotButton;

        public ScaffoldPreviewForm(string prompt, ScaffoldPlan scaffoldPlan, ValidationReport validationReport, bool copilotAssistanceRequested)
        {
            this.prompt = prompt ?? string.Empty;
            this.copilotAssistanceRequested = copilotAssistanceRequested;

            Text = "Review Copilot Prompt and Scaffold Preview";
            Width = 980;
            Height = 720;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = true;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 66));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            fileListView = CreateFileList(scaffoldPlan);
            promptTextBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = new Font(FontFamily.GenericMonospace, 9),
                Text = this.prompt
            };
            externalSharingApprovalCheckBox = new CheckBox
            {
                AutoSize = true,
                Visible = copilotAssistanceRequested,
                Text = "I reviewed this redacted prompt context and approve sending it to Copilot for a proposal only.",
                Margin = new Padding(0, 10, 0, 6)
            };
            externalSharingApprovalCheckBox.CheckedChanged += (sender, args) =>
            {
                if (copilotButton != null)
                {
                    copilotButton.Enabled = externalSharingApprovalCheckBox.Checked;
                }
            };

            root.Controls.Add(CreateLabel(BuildStatusText(scaffoldPlan, validationReport)), 0, 0);
            root.Controls.Add(CreateValidationDetails(validationReport), 0, 1);
            root.Controls.Add(fileListView, 0, 2);
            root.Controls.Add(CreateLabel("Prompt preview"), 0, 3);
            root.Controls.Add(promptTextBox, 0, 4);
            root.Controls.Add(externalSharingApprovalCheckBox, 0, 5);
            root.Controls.Add(CreateButtonPanel(scaffoldPlan, validationReport), 0, 6);

            Controls.Add(root);
        }

        public bool SendToCopilot { get; private set; }

        private static Label CreateLabel(string text)
        {
            return new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6),
                Text = text
            };
        }

        private static Label CreateValidationDetails(ValidationReport validationReport)
        {
            var findings = validationReport == null
                ? new ValidationFinding[0]
                : validationReport.Findings
                    .Where(finding => finding.Severity == ValidationSeverity.Error)
                    .Concat(validationReport.Findings.Where(finding => finding.Severity != ValidationSeverity.Error))
                    .Take(3)
                    .ToArray();

            var text = findings.Length == 0
                ? "Validation details: no blocking findings."
                : "Validation details: " + string.Join(" | ", findings.Select(finding =>
                    finding.Severity.ToString().ToUpperInvariant() + ": " + finding.Message));

            if (validationReport != null && validationReport.Findings.Count > findings.Length)
            {
                text += " | Additional findings: " + (validationReport.Findings.Count - findings.Length) + ".";
            }

            return new Label
            {
                AutoSize = true,
                MaximumSize = new Size(930, 0),
                ForeColor = validationReport != null && string.Equals(validationReport.Result, "Failed", StringComparison.OrdinalIgnoreCase)
                    ? Color.Firebrick
                    : SystemColors.ControlText,
                Margin = new Padding(0, 0, 0, 8),
                Text = text
            };
        }

        private static string BuildStatusText(ScaffoldPlan scaffoldPlan, ValidationReport validationReport)
        {
            var fileCount = scaffoldPlan == null ? 0 : scaffoldPlan.Files.Count;
            var createCount = scaffoldPlan == null ? 0 : scaffoldPlan.Files.Count(file => file.Action == ScaffoldAction.Create);
            var skipCount = scaffoldPlan == null ? 0 : scaffoldPlan.Files.Count(file => file.Action == ScaffoldAction.SkipExisting);
            var validation = validationReport == null ? "NotRun" : validationReport.Result;

            return "Review before generation. Files proposed: " + fileCount +
                   ". Create: " + createCount +
                   ". Skip existing: " + skipCount +
                   ". Validation: " + validation + ".";
        }

        private static ListView CreateFileList(ScaffoldPlan scaffoldPlan)
        {
            var listView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true
            };

            listView.Columns.Add("Action", 120);
            listView.Columns.Add("Target file", 520);
            listView.Columns.Add("Reference file", 300);

            if (scaffoldPlan != null)
            {
                foreach (var file in scaffoldPlan.Files)
                {
                    var item = new ListViewItem(file.Action.ToString());
                    item.SubItems.Add(file.TargetFilePath);
                    item.SubItems.Add(file.ReferenceFilePath);
                    listView.Items.Add(item);
                }
            }

            return listView;
        }

        private FlowLayoutPanel CreateButtonPanel(ScaffoldPlan scaffoldPlan, ValidationReport validationReport)
        {
            var validationPassed = validationReport == null ||
                                   !string.Equals(validationReport.Result, "Failed", StringComparison.OrdinalIgnoreCase);
            var hasFilesToCreate = scaffoldPlan != null &&
                                   scaffoldPlan.Files.Any(file => file.Action == ScaffoldAction.Create);
            var canGenerateLocally = hasFilesToCreate && validationPassed;
            var canSendToCopilot = copilotAssistanceRequested && scaffoldPlan != null && validationPassed;

            var generateButton = new Button
            {
                Enabled = canGenerateLocally,
                Text = "Generate Locally",
                Width = 120
            };
            generateButton.Click += (sender, args) =>
            {
                SendToCopilot = false;
                DialogResult = DialogResult.OK;
                Close();
            };

            copilotButton = new Button
            {
                Enabled = false,
                Visible = canSendToCopilot,
                Text = "Generate + Copilot Proposal",
                Width = 190
            };
            copilotButton.Click += (sender, args) =>
            {
                SendToCopilot = true;
                DialogResult = DialogResult.OK;
                Close();
            };

            var copyButton = new Button
            {
                Text = "Copy Prompt",
                Width = 104
            };
            copyButton.Click += (sender, args) => Clipboard.SetText(prompt);

            var cancelButton = new Button
            {
                DialogResult = DialogResult.Cancel,
                Text = "Cancel",
                Width = 96
            };

            AcceptButton = generateButton;
            CancelButton = cancelButton;

            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 12, 0, 0),
                AutoSize = true
            };

            panel.Controls.Add(copilotButton);
            panel.Controls.Add(generateButton);
            panel.Controls.Add(copyButton);
            panel.Controls.Add(cancelButton);
            return panel;
        }
    }
}
