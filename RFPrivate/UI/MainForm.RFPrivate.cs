using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using RFTool.Core;
using System.Globalization;
using RFTool.RFPrivate.Config;

namespace RFTool;

public sealed partial class MainForm
{
    // RF Private menggunakan process + MemoryAccess yang sama dengan tombol ATTACH utama.
    // Tidak ada auto-attach Kentuyuk dan tidak ada perubahan pada tab RF Origin.
    private const long RFPrivateCharacterBaseOffset = 0x01F3B5F8;
    private const int RFPrivateNicknameOffset = 0x10;
    private const int RFPrivateXOffset = 0x50;
    private const int RFPrivateYOffset = 0x54;
    private const int RFPrivateZOffset = 0x58;

    private System.Windows.Forms.Timer? rfPrivateTimer;
    private Label rfPrivateAttachStatus = null!;
    private Label rfPrivateBaseStatus = null!;
    private Label rfPrivateNickname = null!;
    private Label rfPrivateCoordinates = null!;
    private Label rfPrivateInfo = null!;
    private TextBox rfPrivateAttackProcess = null!;
    private TextBox rfPrivateBasePointerInput = null!;
    private Button rfPrivateBasePointerApply = null!;
    private Panel rfPrivateKentuyukHost = null!;
    private App? rfPrivateKentuyukApp;

    private void BuildRFPrivateWorkspace(Panel parent)
    {
        parent.AutoScroll = true;
        var header = new Label { Text = "RF PRIVATE  •  KENTUYUK V2", Font = new Font("Segoe UI", 15F, FontStyle.Bold), ForeColor = Color.FromArgb(120, 175, 255), AutoSize = true, Location = new Point(16, 12) };
        parent.Controls.Add(header);

        var attackLabel = new Label { Text = "ATTACK PROCESS", Location = new Point(18, 52), AutoSize = true, ForeColor = ForeColorDim };
        parent.Controls.Add(attackLabel);
        rfPrivateAttackProcess = new TextBox { Location = new Point(18, 73), Size = new Size(270, 26), ReadOnly = true, BackColor = BackColorInput, ForeColor = ForeColorMain, BorderStyle = BorderStyle.FixedSingle, Text = "Belum attach — gunakan ATTACH utama Muiz Tool" };
        parent.Controls.Add(rfPrivateAttackProcess);

        var baseLabel = new Label { Text = "BASE POINTER  (module + offset)", Location = new Point(310, 52), AutoSize = true, ForeColor = ForeColorDim };
        parent.Controls.Add(baseLabel);
        rfPrivateBasePointerInput = new TextBox { Location = new Point(310, 73), Size = new Size(190, 26), BackColor = BackColorInput, ForeColor = ForeColorMain, BorderStyle = BorderStyle.FixedSingle, Text = RFPrivateBasePointerStore.Load().ToString("X8", CultureInfo.InvariantCulture) };
        parent.Controls.Add(rfPrivateBasePointerInput);
        rfPrivateBasePointerApply = new Button { Text = "APPLY", Location = new Point(510, 72), Size = new Size(76, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(35, 85, 145), ForeColor = Color.White };
        rfPrivateBasePointerApply.FlatAppearance.BorderSize = 0;
        rfPrivateBasePointerApply.Click += (_, _) => ApplyRFPrivateBasePointer();
        parent.Controls.Add(rfPrivateBasePointerApply);

        rfPrivateAttachStatus = AddPrivateLabel(parent, "Status: menunggu attach dari Muiz Tool", 108, 620, 22, true);
        rfPrivateBaseStatus = AddPrivateLabel(parent, "Character base: RF_Online.bin+01F3B5F8", 132, 620, 20, false);

        rfPrivateKentuyukHost = new Panel { Location = new Point(10, 160), Size = new Size(760, 560), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom, BackColor = Color.FromArgb(20, 20, 23) };
        parent.Controls.Add(rfPrivateKentuyukHost);
        try
        {
            var profile = new GClass4 { String_0 = "MuizTool-RFPrivate", Int32_0 = 300, String_1 = "Integrated" };
            rfPrivateKentuyukApp = new App(profile) { TopLevel = false, FormBorderStyle = FormBorderStyle.None, Dock = DockStyle.Fill, Visible = true };
            rfPrivateKentuyukHost.Controls.Add(rfPrivateKentuyukApp);
            rfPrivateKentuyukApp.Show();
            rfPrivateInfo = AddPrivateLabel(parent, "Kentuyuk V2 terintegrasi. Attach process tetap dilakukan melalui kontrol utama Muiz Tool.", 730, 760, 42, false);
        }
        catch (Exception ex)
        {
            rfPrivateInfo = AddPrivateLabel(parent, "Gagal memuat UI Kentuyuk: " + ex.Message, 730, 760, 60, false);
            rfPrivateInfo.ForeColor = Color.OrangeRed;
        }
    }

    private void ApplyRFPrivateBasePointer()
    {
        if (!TryParseRFPrivateBasePointer(rfPrivateBasePointerInput.Text, out long offset))
        {
            MessageBox.Show(this, "Masukkan offset hexadecimal yang valid, contoh: 01F3B5F8", "RF Private", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            RFPrivateBasePointerStore.Save(offset);
            rfPrivateKentuyukApp?.SetCharacterBaseOffset(offset);
            rfPrivateBaseStatus.Text = $"Character base: RF_Online.bin+{offset:X8}";
            rfPrivateInfo.Text = "Base Pointer RF Private berhasil diterapkan.";
            RefreshRFPrivateSnapshot();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Base Pointer tidak dapat diterapkan: " + ex.Message, "RF Private", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnRFPrivateAttached()
    {
        if (rfPrivatePanel == null || !rfPrivatePanel.Visible || selectedProcess == null || memory == null) return;
        rfPrivateAttackProcess.Text = $"{selectedProcess.ProcessName}  (PID {selectedProcess.Id})";
        try
        {
            rfPrivateKentuyukApp?.BindExternalProcess(selectedProcess, memory.NativeHandle);
            rfPrivateAttachStatus.Text = $"Status: attached melalui Muiz Tool — PID {selectedProcess.Id}";
            if (TryParseRFPrivateBasePointer(rfPrivateBasePointerInput.Text, out long offset))
                rfPrivateKentuyukApp?.SetCharacterBaseOffset(offset);
        }
        catch (Exception ex)
        {
            rfPrivateAttachStatus.Text = "Status: gagal menghubungkan engine Kentuyuk";
            rfPrivateInfo.Text = ex.Message;
        }
    }

    private void OnRFPrivateDetached()
    {
        try { rfPrivateKentuyukApp?.DetachExternalProcess(); } catch { }
        if (rfPrivateAttackProcess != null) rfPrivateAttackProcess.Text = "Belum attach — gunakan ATTACH utama Muiz Tool";
        if (rfPrivateAttachStatus != null) rfPrivateAttachStatus.Text = "Status: belum attach";
    }

    private static bool TryParseRFPrivateBasePointer(string value, out long offset)
    {
        string raw = (value ?? string.Empty).Trim();
        int plus = raw.LastIndexOf('+');
        if (plus >= 0) raw = raw[(plus + 1)..];
        raw = raw.Replace("0x", "", StringComparison.OrdinalIgnoreCase).Trim();
        return long.TryParse(raw, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out offset) && offset > 0 && offset <= 0x7FFFFFFF;
    }

    private static Label AddPrivateLabel(Control parent, string text, int y, int width, int height, bool prominent)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = false,
            Location = new Point(18, y),
            Size = new Size(width, height),
            ForeColor = prominent ? Color.Gainsboro : Color.FromArgb(170, 170, 175),
            Font = new Font("Segoe UI", prominent ? 10F : 9F, prominent ? FontStyle.Bold : FontStyle.Regular)
        };
        parent.Controls.Add(label);
        return label;
    }

    private void ShowRFOriginWorkspace()
    {
        if (tabs == null || rfPrivatePanel == null) return;
        StopRFPrivateMonitor();
        OnRFPrivateDetached();
        tabs.Visible = true;
        rfPrivatePanel.Visible = false;
        tabs.BringToFront();
        if (rfOriginModeButton != null)
            rfOriginModeButton.BackColor = Color.FromArgb(125, 75, 25);
        if (rfPrivateModeButton != null)
            rfPrivateModeButton.BackColor = Color.FromArgb(35, 65, 105);
    }

    private void ShowRFPrivateWorkspace()
    {
        if (tabs == null || rfPrivatePanel == null) return;
        tabs.Visible = false;
        rfPrivatePanel.Visible = true;
        if (rfOriginModeButton != null)
            rfOriginModeButton.BackColor = Color.FromArgb(105, 65, 25);
        if (rfPrivateModeButton != null)
            rfPrivateModeButton.BackColor = Color.FromArgb(45, 95, 155);
        RefreshRFPrivateSnapshot();
        if (IsAttached())
        {
            OnRFPrivateAttached();
            StartRFPrivateMonitor();
        }
    }

    private void StartRFPrivateMonitor()
    {
        if (rfPrivateTimer == null)
        {
            rfPrivateTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            rfPrivateTimer.Tick += (_, _) =>
            {
                if (rfPrivatePanel.Visible) RefreshRFPrivateSnapshot();
            };
        }
        if (rfPrivatePanel != null && rfPrivatePanel.Visible && IsAttached())
            rfPrivateTimer.Start();
    }

    private void StopRFPrivateMonitor()
    {
        rfPrivateTimer?.Stop();
    }

    private void RefreshRFPrivateSnapshot()
    {
        if (rfPrivateAttachStatus == null) return;
        if (!IsAttached())
        {
            rfPrivateAttachStatus.Text = "Status: belum attach — gunakan ATTACH utama Muiz Tool.";
            return;
        }
        rfPrivateAttachStatus.Text = $"Status: attached — PID {selectedProcess?.Id}";
    }
}
