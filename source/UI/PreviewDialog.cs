using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using WUH.Shared;

namespace ScreenshotOrganizer.UI
{
    /// <summary>Shows exactly what will happen, row by row, and asks for confirmation.</summary>
    public sealed class PreviewDialog : UtilityForm
    {
        public PreviewDialog(string title, string intro, string col1, string col2, IList<string[]> rows, string confirmText)
            : base(title, intro, 820)
        {
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            var list = new ThemedListView(Theme)
            {
                Size = new Size(ContentWidth, S(300)), Margin = new Padding(0, S(6), 0, S(10)), AccessibleName = "Preview of changes",
                ShowItemToolTips = true,
            };
            var w1 = (ContentWidth - S(2)) / 2;
            list.Columns.Add(col1, w1);
            list.Columns.Add(col2, ContentWidth - w1 - S(2) - 1);
            list.BeginUpdate();
            foreach (var r in rows)
            {
                var item = new ListViewItem(r[0]) { ToolTipText = r[0] + "\n-> " + r[1] };
                item.SubItems.Add(r[1]);
                list.Items.Add(item);
            }
            list.EndUpdate();
            Root.Controls.Add(list);
            var ok = PrimaryButton(confirmText, 170);
            var cancel = SecondaryButton("Cancel");
            Root.Controls.Add(ButtonRow(cancel, ok));
            ok.DialogResult = DialogResult.OK;
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            ok.AccessibleName = confirmText;
        }
    }
}
