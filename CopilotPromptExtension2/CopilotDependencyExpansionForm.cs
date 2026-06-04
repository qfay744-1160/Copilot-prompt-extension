using CopilotPromptExtension2.Core;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CopilotPromptExtension2
{
    internal sealed class CopilotDependencyExpansionForm : Form
    {
        private readonly CheckedListBox requestedFilesList;
        private readonly CheckBox approvalCheckBox;
        private readonly Button approveButton;

        public CopilotDependencyExpansionForm(CopilotDependencyExpansionRequest request)
        {
            Text = "Review Copilot Dependency Expansion Request";
            ClientSize = new Size(980, 620);
            MinimumSize = new Size(780, 560);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = true;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding(12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            root.Controls.Add(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(930, 0),
                Text = "Copilot reported that the previous editable batch is insufficient. Select only the additional target files you approve for candidate replacement code."
            }, 0, 0);
            root.Controls.Add(new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 10, 0, 8),
                Text = "Eligible target-domain dependency requests: " + request.ApprovableTargetFiles.Count
            }, 0, 1);

            requestedFilesList = new CheckedListBox
            {
                Dock = DockStyle.Fill,
                CheckOnClick = true,
                HorizontalScrollbar = true
            };
            foreach (var file in request.ApprovableTargetFiles)
            {
                requestedFilesList.Items.Add(file, true);
            }

            requestedFilesList.ItemCheck += (sender, args) => BeginInvoke((MethodInvoker)UpdateButtonState);
            root.Controls.Add(requestedFilesList, 0, 2);

            var rejectionText = request.RejectedPaths.Count == 0
                ? "No outside-scope paths were requested."
                : "Blocked outside-scope requests: " + string.Join("; ", request.RejectedPaths);
            root.Controls.Add(new Label
            {
                AutoSize = true,
                ForeColor = request.RejectedPaths.Count == 0 ? SystemColors.ControlText : Color.DarkRed,
                Margin = new Padding(0, 8, 0, 0),
                MaximumSize = new Size(930, 0),
                Text = rejectionText
            }, 0, 3);

            approvalCheckBox = new CheckBox
            {
                AutoSize = true,
                MaximumSize = new Size(930, 0),
                Margin = new Padding(0, 12, 0, 6),
                Text = "I approve the selected additional target files for a new Copilot candidate patch preview only."
            };
            approvalCheckBox.CheckedChanged += (sender, args) => UpdateButtonState();
            root.Controls.Add(approvalCheckBox, 0, 4);

            approveButton = new Button
            {
                Enabled = false,
                Text = "Approve and Continue",
                Width = 170,
                DialogResult = DialogResult.OK
            };
            var skipButton = new Button
            {
                Text = "Do Not Expand",
                Width = 130,
                DialogResult = DialogResult.Cancel
            };
            var buttons = new FlowLayoutPanel
            {
                Anchor = AnchorStyles.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 10, 0, 0)
            };
            buttons.Controls.Add(approveButton);
            buttons.Controls.Add(skipButton);
            root.Controls.Add(buttons, 0, 5);

            AcceptButton = approveButton;
            CancelButton = skipButton;
            Controls.Add(root);
        }

        public IReadOnlyList<string> ApprovedTargetFiles
        {
            get
            {
                return requestedFilesList.CheckedItems
                    .Cast<string>()
                    .ToList();
            }
        }

        private void UpdateButtonState()
        {
            approveButton.Enabled = approvalCheckBox.Checked && requestedFilesList.CheckedItems.Count > 0;
        }
    }
}
