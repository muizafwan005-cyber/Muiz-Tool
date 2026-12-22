using System;
using System.Windows.Forms;

namespace RFTool;

// Pengaturan perpindahan workspace RF Origin / RF Private.
// RF Private memakai panel dan proses attach utama milik MainForm.
public sealed partial class MainForm
{
    private void ShowRFOriginWorkspace()
    {
        if (tabs == null || rfPrivatePanel == null) return;
        StopRFPrivateMonitor();
        tabs.Visible = true;
        rfPrivatePanel.Visible = false;
        tabs.BringToFront();
        if (rfOriginModeButton != null)
            rfOriginModeButton.BackColor = System.Drawing.Color.FromArgb(125, 75, 25);
        if (rfPrivateModeButton != null)
            rfPrivateModeButton.BackColor = System.Drawing.Color.FromArgb(35, 65, 105);
    }

    private void ShowRFPrivateWorkspace()
    {
        if (tabs == null || rfPrivatePanel == null) return;
        tabs.Visible = false;
        rfPrivatePanel.Visible = true;
        if (rfOriginModeButton != null)
            rfOriginModeButton.BackColor = System.Drawing.Color.FromArgb(105, 65, 25);
        if (rfPrivateModeButton != null)
            rfPrivateModeButton.BackColor = System.Drawing.Color.FromArgb(45, 95, 155);
        RefreshRFPrivateSnapshot();
        if (IsAttached()) StartRFPrivateMonitor();
    }

    private void StartRFPrivateMonitor()
    {
        if (rfPrivateTimer == null)
        {
            rfPrivateTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            rfPrivateTimer.Tick += (_, _) =>
            {
                if (rfPrivatePanel != null && rfPrivatePanel.Visible)
                    RefreshRFPrivateSnapshot();
            };
        }
        if (rfPrivatePanel != null && rfPrivatePanel.Visible && IsAttached())
            rfPrivateTimer.Start();
    }

    private void StopRFPrivateMonitor() => rfPrivateTimer?.Stop();
}
