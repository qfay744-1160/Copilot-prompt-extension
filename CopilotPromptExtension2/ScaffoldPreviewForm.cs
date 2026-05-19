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
        private readonly TextBox promptTextBox;
        private readonly ListView fileListView;

        public ScaffoldPreviewForm(string prompt, ScaffoldPlan scaffoldPlan, ValidationReport validationReport)
        {
            this.prompt = prompt ?? string.Empty;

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
                RowCount = 5,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 66));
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

            root.Controls.Add(CreateLabel(BuildStatusText(scaffoldPlan, validationReport)), 0, 0);
            root.Controls.Add(fileListView, 0, 1);
            root.Controls.Add(CreateLabel("Prompt preview"), 0, 2);
            root.Controls.Add(promptTextBox, 0, 3);
            root.Controls.Add(CreateButtonPanel(scaffoldPlan), 0, 4);

            Controls.Add(root);
        }

        private static Label CreateLabel(string text)
        {
            return new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6),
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

        private FlowLayoutPanel CreateButtonPanel(ScaffoldPlan scaffoldPlan)
        {
            var canGenerate = scaffoldPlan != null && scaffoldPlan.Files.Any(file => file.Action == ScaffoldAction.Create);

            var generateButton = new Button
            {
                DialogResult = DialogResult.OK,
                Enabled = canGenerate,
                Text = "Confirm Generate",
                Width = 128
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

            panel.Controls.Add(generateButton);
            panel.Controls.Add(copyButton);
            panel.Controls.Add(cancelButton);
            return panel;
        }
    }
}
