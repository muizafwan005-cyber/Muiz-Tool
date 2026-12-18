using System.Windows.Forms;

namespace RFTool;

public sealed partial class MainForm
{
    // Tab 7 hanya menyediakan area kosong untuk fitur berikutnya.
    private void BuildTab7(TabPage tab)
    {
        tab.Controls.Add(new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = BackColorMain
        });
    }
}
