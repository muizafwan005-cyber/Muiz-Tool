using System.Drawing;
using System.Windows.Forms;

namespace RFTool;

public sealed partial class MainForm
{
    // RF workspace selector is isolated under RFPrivate/UI. The RF Origin tab
    // construction and implementations remain in their original files.
    private void BuildWorkspaceModeSelector(Panel modePanel)
    {
        rfOriginModeButton = new Button
        {
            Text = "●  RF ORIGIN",
            Location = new Point(10, 7),
            Size = new Size(150, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(105, 65, 25),
            ForeColor = Color.White
        };
        rfOriginModeButton.FlatAppearance.BorderSize = 0;
        rfOriginModeButton.Click += (_, _) => ShowRFOriginWorkspace();
        modePanel.Controls.Add(rfOriginModeButton);

        rfPrivateModeButton = new Button
        {
            Text = "●  RF PRIVATE",
            Location = new Point(168, 7),
            Size = new Size(150, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(35, 65, 105),
            ForeColor = Color.White
        };
        rfPrivateModeButton.FlatAppearance.BorderSize = 0;
        rfPrivateModeButton.Click += (_, _) => ShowRFPrivateWorkspace();
        modePanel.Controls.Add(rfPrivateModeButton);
    }
}
