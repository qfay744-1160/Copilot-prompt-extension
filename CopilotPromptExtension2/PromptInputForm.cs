using CopilotPromptExtension2.Core;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CopilotPromptExtension2
{
    internal sealed class PromptInputForm : Form
    {
        private readonly TextBox targetFeatureTextBox;
        private readonly TextBox sourceFeatureTextBox;
        private readonly TextBox requirementTextBox;
        private readonly CheckBox runBuildValidationCheckBox;
        private readonly CheckBox useCopilotAssistanceCheckBox;
        private readonly CheckBox requestCopilotPatchPreviewCheckBox;
        private readonly TextBox copilotBridgePathTextBox;

        public PromptInputForm()
        {
            Text = "Generate Copilot Scaffold Prompt";
            ClientSize = new Size(900, 700);
            MinimumSize = new Size(760, 600);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = true;
            FormBorderStyle = FormBorderStyle.Sizable;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 9,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            targetFeatureTextBox = CreateSingleLineTextBox("NewFeature");
            sourceFeatureTextBox = CreateSingleLineTextBox("ExistingFeature");
            requirementTextBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                AcceptsTab = true,
                Font = new Font(FontFamily.GenericSansSerif, 9),
                Text = "Paste the technical requirement document or feature summary here."
            };
            runBuildValidationCheckBox = new CheckBox
            {
                AutoSize = true,
                Text = "Run solution build validation after generation",
                Margin = new Padding(0, 10, 0, 4)
            };
            useCopilotAssistanceCheckBox = new CheckBox
            {
                AutoSize = true,
                Text = "Request an optional Copilot proposal after local generation",
                Margin = new Padding(0, 4, 0, 4)
            };
            useCopilotAssistanceCheckBox.CheckedChanged += (sender, args) => UpdateBridgeControls();
            requestCopilotPatchPreviewCheckBox = new CheckBox
            {
                AutoSize = true,
                Text = "Request an optional target-only Copilot patch preview after local generation",
                Margin = new Padding(0, 4, 0, 4)
            };
            requestCopilotPatchPreviewCheckBox.CheckedChanged += (sender, args) => UpdateBridgeControls();
            copilotBridgePathTextBox = CreateSingleLineTextBox(string.Empty);
            copilotBridgePathTextBox.Enabled = false;

            root.Controls.Add(CreateLabel("Target feature"), 0, 0);
            root.Controls.Add(targetFeatureTextBox, 0, 1);
            root.Controls.Add(CreateLabel("Reference feature"), 0, 2);
            root.Controls.Add(sourceFeatureTextBox, 0, 3);
            root.Controls.Add(CreateRequirementHeader(), 0, 4);
            root.Controls.Add(requirementTextBox, 0, 5);
            root.Controls.Add(CreateOptionPanel(), 0, 6);
            root.Controls.Add(CreateBridgePathPanel(), 0, 7);
            root.Controls.Add(CreateButtonPanel(), 0, 8);

            Controls.Add(root);
        }

        public DomainScaffoldingRequest Request
        {
            get
            {
                return new DomainScaffoldingRequest
                {
                    TargetFeatureName = targetFeatureTextBox.Text,
                    SourceFeatureName = sourceFeatureTextBox.Text,
                    TechnicalRequirement = requirementTextBox.Text,
                    RunSolutionBuildValidation = runBuildValidationCheckBox.Checked,
                    UseCopilotAssistance = useCopilotAssistanceCheckBox.Checked,
                    RequestCopilotPatchPreview = requestCopilotPatchPreviewCheckBox.Checked,
                    CopilotBridgePath = copilotBridgePathTextBox.Text
                };
            }
        }

        private static Label CreateLabel(string text)
        {
            return new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 6, 0, 4),
                Text = text
            };
        }

        private static TextBox CreateSingleLineTextBox(string value)
        {
            return new TextBox
            {
                Dock = DockStyle.Top,
                Text = value
            };
        }

        private Control CreateRequirementHeader()
        {
            var label = CreateLabel("Technical requirement");

            var importButton = new Button
            {
                Text = "Import Requirement...",
                Width = 150,
                Height = 26,
                Anchor = AnchorStyles.Right
            };
            importButton.Click += ImportRequirementButton_Click;

            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                Margin = new Padding(0, 6, 0, 4)
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.Controls.Add(label, 0, 0);
            panel.Controls.Add(importButton, 1, 0);

            return panel;
        }

        private void ImportRequirementButton_Click(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Import Technical Requirement";
                dialog.Filter = "Requirement documents (*.txt;*.md;*.docx)|*.txt;*.md;*.docx|Word documents (*.docx)|*.docx|Text files (*.txt)|*.txt|Markdown files (*.md)|*.md";
                dialog.CheckFileExists = true;
                dialog.Multiselect = false;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    requirementTextBox.Text = new RequirementDocumentReader().Read(dialog.FileName);
                    requirementTextBox.SelectionStart = 0;
                    requirementTextBox.SelectionLength = 0;
                }
                catch (IOException ex)
                {
                    ShowImportError(ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    ShowImportError(ex.Message);
                }
                catch (InvalidDataException ex)
                {
                    ShowImportError(ex.Message);
                }
                catch (NotSupportedException ex)
                {
                    ShowImportError(ex.Message);
                }
            }
        }

        private Control CreateOptionPanel()
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false
            };
            panel.Controls.Add(runBuildValidationCheckBox);
            panel.Controls.Add(useCopilotAssistanceCheckBox);
            panel.Controls.Add(requestCopilotPatchPreviewCheckBox);
            return panel;
        }

        private Control CreateBridgePathPanel()
        {
            var browseButton = new Button
            {
                Text = "Browse Bridge...",
                Width = 126,
                Enabled = false
            };
            browseButton.Click += (sender, args) =>
            {
                using (var dialog = new OpenFileDialog())
                {
                    dialog.Title = "Select Copilot AI Bridge executable";
                    dialog.Filter = "Executable files (*.exe)|*.exe";
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        copilotBridgePathTextBox.Text = dialog.FileName;
                    }
                }
            };

            useCopilotAssistanceCheckBox.Tag = browseButton;
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 3
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "Copilot Bridge:",
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 5, 8, 0)
            }, 0, 0);
            panel.Controls.Add(copilotBridgePathTextBox, 1, 0);
            panel.Controls.Add(browseButton, 2, 0);
            return panel;
        }

        private void UpdateBridgeControls()
        {
            var enabled = useCopilotAssistanceCheckBox.Checked || requestCopilotPatchPreviewCheckBox.Checked;
            copilotBridgePathTextBox.Enabled = enabled;
            var browseButton = useCopilotAssistanceCheckBox.Tag as Button;
            if (browseButton != null)
            {
                browseButton.Enabled = enabled;
            }
        }

        private void ShowImportError(string message)
        {
            MessageBox.Show(
                this,
                "Could not import the requirement document." + Environment.NewLine + message,
                "Import Requirement",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private FlowLayoutPanel CreateButtonPanel()
        {
            var generateButton = new Button
            {
                DialogResult = DialogResult.OK,
                Text = "Generate",
                Width = 96
            };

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

            panel.Controls.Add(generateButton);
            panel.Controls.Add(cancelButton);
            return panel;
        }
    }
}
