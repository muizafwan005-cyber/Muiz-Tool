using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using RFTool.Core;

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

    private void BuildRFPrivateWorkspace(Panel parent)
    {
        var header = new Label
        {
            Text = "RF PRIVATE",
            Font = new Font("Segoe UI", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(120, 175, 255),
            AutoSize = true,
            Location = new Point(18, 18)
        };
        parent.Controls.Add(header);

        rfPrivateAttachStatus = AddPrivateLabel(parent, "Status: menunggu attach dari Muiz Tool", 58, 300, 22, true);
        rfPrivateBaseStatus = AddPrivateLabel(parent, "Character base: RF_Online.bin+01F3B5F8", 88, 400, 22, false);
        AddPrivateLabel(parent, "Nickname", 132, 120, 20, false);
        rfPrivateNickname = AddPrivateLabel(parent, "-", 154, 500, 28, true);
        AddPrivateLabel(parent, "Koordinat karakter (X / Y / Z)", 202, 300, 20, false);
        rfPrivateCoordinates = AddPrivateLabel(parent, "- / - / -", 226, 500, 28, true);

        rfPrivateInfo = AddPrivateLabel(
            parent,
            "Mode pembacaan awal: read-only. Fitur scan/target/patch Kentuyuk belum diaktifkan sampai alamat dan perilakunya tervalidasi.",
            278,
            760,
            58,
            false);
        rfPrivateInfo.ForeColor = ForeColorDim;

        var refresh = new Button
        {
            Text = "REFRESH DATA",
            Location = new Point(18, 355),
            Size = new Size(140, 34),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(35, 65, 105),
            ForeColor = Color.White
        };
        refresh.FlatAppearance.BorderSize = 0;
        refresh.Click += (_, _) => RefreshRFPrivateSnapshot();
        parent.Controls.Add(refresh);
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
        if (IsAttached()) StartRFPrivateMonitor();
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
        if (!IsAttached() || memory == null)
        {
            rfPrivateAttachStatus.Text = "Status: belum attach — gunakan tombol ATTACH Muiz Tool.";
            rfPrivateNickname.Text = "-";
            rfPrivateCoordinates.Text = "- / - / -";
            return;
        }

        try
        {
            // Model pointer chain mengikuti helper Kentuyuk: baca pointer pada module+base,
            // lalu baca field dengan offset relatif terhadap object karakter.
            IntPtr pointerAddress = memory.ModuleAddress(RFPrivateCharacterBaseOffset);
            IntPtr character = memory.ReadPointer32(pointerAddress);
            if (character == IntPtr.Zero || character.ToInt64() < 0x10000)
                throw new InvalidOperationException("Pointer karakter NULL/tidak valid.");

            string nickname = Encoding.UTF8.GetString(memory.ReadBytes(IntPtr.Add(character, RFPrivateNicknameOffset), 32))
                .TrimEnd('\0', ' ');
            float x = memory.ReadFloat(IntPtr.Add(character, RFPrivateXOffset));
            float y = memory.ReadFloat(IntPtr.Add(character, RFPrivateYOffset));
            float z = memory.ReadFloat(IntPtr.Add(character, RFPrivateZOffset));

            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) ||
                Math.Abs(x) > 1000000 || Math.Abs(y) > 1000000 || Math.Abs(z) > 1000000)
                throw new InvalidOperationException("Nilai koordinat tidak masuk akal; base pointer perlu diuji di dalam game.");

            rfPrivateAttachStatus.Text = $"Status: attached — PID {selectedProcess?.Id}";
            rfPrivateNickname.Text = string.IsNullOrWhiteSpace(nickname) ? "(nickname kosong)" : nickname;
            rfPrivateCoordinates.Text = $"{x:0.00} / {y:0.00} / {z:0.00}";
            rfPrivateBaseStatus.Text = $"Character base: RF_Online.bin+{RFPrivateCharacterBaseOffset:X} → 0x{character.ToInt64():X}";
        }
        catch (Exception ex)
        {
            rfPrivateAttachStatus.Text = "Status: gagal membaca data karakter";
            rfPrivateNickname.Text = "-";
            rfPrivateCoordinates.Text = "- / - / -";
            rfPrivateBaseStatus.Text = $"Character base: RF_Online.bin+{RFPrivateCharacterBaseOffset:X}";
            rfPrivateInfo.Text = "Pembacaan belum valid. Periksa base pointer/offset di game. Detail: " + ex.Message;
        }
    }
}
