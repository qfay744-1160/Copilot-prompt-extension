using CopilotPromptExtension2.Core;
using System.Drawing;
using System.Windows.Forms;

namespace CopilotPromptExtension2
{
    internal sealed class CopilotPatchReviewForm : Form
    {
        private readonly CheckBox approvalCheckBox;
        private readonly Button requestButton;

        public CopilotPatchReviewForm(CopilotPatchContextPackage package)
        {
            Text = "Approve Target-Only Copilot Patch Preview";
            ClientSize = new Size(1000, 720);
            MinimumSize = new Size(780, 560);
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
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            root.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "Review the exact redacted source context before it is sent. Copilot may propose changes only to the listed target files."
            }, 0, 0);
            root.Controls.Add(new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 8, 0, 8),
                Text = "Editable target files: " + package.EditableTargetFiles.Count +
                       " | Approved dependency additions: " + package.AdditionalEditableTargetFiles.Count +
                       " | Redactions applied: " + package.RedactionCount
            }, 0, 1);
            root.Controls.Add(new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = new Font(FontFamily.GenericMonospace, 9),
                Text = package.Markdown
            }, 0, 2);

            approvalCheckBox = new CheckBox
            {
                AutoSize = true,
                Margin = new Padding(0, 10, 0, 6),
                Text = "I approve sending this redacted, target-limited code context to Copilot for a patch preview only."
            };
            approvalCheckBox.CheckedChanged += (sender, args) => requestButton.Enabled = approvalCheckBox.Checked;
            root.Controls.Add(approvalCheckBox, 0, 3);

            requestButton = new Button
            {
                Enabled = false,
                Text = "Request Patch Preview",
                Width = 170,
                DialogResult = DialogResult.OK
            };
            var cancelButton = new Button
            {
                Text = "Skip Patch Preview",
                Width = 140,
                DialogResult = DialogResult.Cancel
            };
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 12, 0, 0)
            };
            buttons.Controls.Add(requestButton);
            buttons.Controls.Add(cancelButton);
            root.Controls.Add(buttons, 0, 4);

            AcceptButton = requestButton;
            CancelButton = cancelButton;
            Controls.Add(root);
        }
    }
}
