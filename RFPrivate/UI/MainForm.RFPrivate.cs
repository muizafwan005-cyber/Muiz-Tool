using System;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using RFTool.Core;

namespace RFTool;

public sealed partial class MainForm
{
    // Base karakter RF Private. Root monster/target/state tetap terpisah.
    private const long RFPrivateDefaultCharacterBaseOffset = 0x01F3B5F8;
    private long rfPrivateCharacterBaseOffset = RFPrivateDefaultCharacterBaseOffset;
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
    private Label rfPrivateAttackProcess = null!;
    private TextBox rfPrivateBasePointerTextBox = null!;

    private void BuildRFPrivateWorkspace(Panel parent)
    {
        var header = new Label
        {
            Text = "RF PRIVATE", Font = new Font("Segoe UI", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(120, 175, 255), AutoSize = true, Location = new Point(18, 18)
        };
        parent.Controls.Add(header);

        AddPrivateLabel(parent, "ATTACK PROCESS", 58, 150, 20, false);
        rfPrivateAttackProcess = AddPrivateLabel(parent, "Belum attach — gunakan process selector utama Muiz Tool", 80, 620, 24, true);
        rfPrivateAttachStatus = AddPrivateLabel(parent, "Status: menunggu attach dari Muiz Tool", 112, 620, 22, true);

        AddPrivateLabel(parent, "BASE POINTER KARAKTER", 151, 240, 20, false);
        rfPrivateBasePointerTextBox = new TextBox
        {
            Text = FormatRFPrivateBasePointer(rfPrivateCharacterBaseOffset),
            Location = new Point(18, 176), Size = new Size(230, 27),
            BackColor = Color.FromArgb(42, 42, 47), ForeColor = Color.Gainsboro,
            BorderStyle = BorderStyle.FixedSingle
        };
        parent.Controls.Add(rfPrivateBasePointerTextBox);
        var applyBase = new Button
        {
            Text = "APPLY", Location = new Point(258, 174), Size = new Size(78, 30),
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(35, 85, 135), ForeColor = Color.White
        };
        applyBase.FlatAppearance.BorderSize = 0;
        applyBase.Click += (_, _) => ApplyRFPrivateBasePointer();
        parent.Controls.Add(applyBase);
        rfPrivateBaseStatus = AddPrivateLabel(parent, "Aktif: " + FormatRFPrivateBasePointer(rfPrivateCharacterBaseOffset), 210, 620, 22, false);

        AddPrivateLabel(parent, "NICKNAME", 250, 150, 20, false);
        rfPrivateNickname = AddPrivateLabel(parent, "-", 273, 620, 25, true);
        AddPrivateLabel(parent, "KOORDINAT KARAKTER (X / Y / Z)", 312, 300, 20, false);
        rfPrivateCoordinates = AddPrivateLabel(parent, "- / - / -", 335, 620, 25, true);

        rfPrivateInfo = AddPrivateLabel(parent,
            "Fitur Kentuyuk V2 akan ditempatkan di modul RFPrivate terpisah. Base karakter dapat diubah tanpa mengubah root monster/target/state.",
            390, 760, 58, false);
        rfPrivateInfo.ForeColor = ForeColorDim;

        var refresh = new Button
        {
            Text = "REFRESH DATA", Location = new Point(18, 465), Size = new Size(140, 34),
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(35, 65, 105), ForeColor = Color.White
        };
        refresh.FlatAppearance.BorderSize = 0;
        refresh.Click += (_, _) => RefreshRFPrivateSnapshot();
        parent.Controls.Add(refresh);
    }

    private static Label AddPrivateLabel(Control parent, string text, int y, int width, int height, bool prominent)
    {
        var label = new Label
        {
            Text = text, AutoSize = false, Location = new Point(18, y), Size = new Size(width, height),
            ForeColor = prominent ? Color.Gainsboro : Color.FromArgb(170, 170, 175),
            Font = new Font("Segoe UI", prominent ? 10F : 9F, prominent ? FontStyle.Bold : FontStyle.Regular)
        };
        parent.Controls.Add(label);
        return label;
    }

    private static string FormatRFPrivateBasePointer(long offset) => $"RF_Online.bin+{offset:X}";

    private void ApplyRFPrivateBasePointer()
    {
        string raw = rfPrivateBasePointerTextBox.Text.Trim();
        const string prefix = "RF_Online.bin+";
        if (raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            raw = raw.Substring(prefix.Length);
        raw = raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? raw[2..] : raw;
        if (!long.TryParse(raw, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long parsed) || parsed <= 0)
        {
            MessageBox.Show(this, "Format Base Pointer tidak valid. Contoh: RF_Online.bin+01F3B5F8",
                "RF Private", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        rfPrivateCharacterBaseOffset = parsed;
        rfPrivateBasePointerTextBox.Text = FormatRFPrivateBasePointer(parsed);
        rfPrivateBaseStatus.Text = "Aktif: " + FormatRFPrivateBasePointer(parsed);
        RefreshRFPrivateSnapshot();
    }

    private void RefreshRFPrivateSnapshot()
    {
        if (rfPrivateAttachStatus == null) return;
        if (!IsAttached() || memory == null)
        {
            rfPrivateAttackProcess.Text = "Belum attach — gunakan process selector utama Muiz Tool";
            rfPrivateAttachStatus.Text = "Status: belum attach";
            rfPrivateNickname.Text = "-";
            rfPrivateCoordinates.Text = "- / - / -";
            rfPrivateBaseStatus.Text = "Aktif: " + FormatRFPrivateBasePointer(rfPrivateCharacterBaseOffset);
            return;
        }

        try
        {
            IntPtr character = memory.ReadPointer32(memory.ModuleAddress(rfPrivateCharacterBaseOffset));
            if (character == IntPtr.Zero || character.ToInt64() < 0x10000)
                throw new InvalidOperationException("Pointer karakter NULL/tidak valid.");

            string nickname = Encoding.UTF8.GetString(memory.ReadBytes(IntPtr.Add(character, RFPrivateNicknameOffset), 32))
                .TrimEnd('\0', ' ');
            float x = memory.ReadFloat(IntPtr.Add(character, RFPrivateXOffset));
            float y = memory.ReadFloat(IntPtr.Add(character, RFPrivateYOffset));
            float z = memory.ReadFloat(IntPtr.Add(character, RFPrivateZOffset));
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) ||
                Math.Abs(x) > 1000000 || Math.Abs(y) > 1000000 || Math.Abs(z) > 1000000)
                throw new InvalidOperationException("Nilai koordinat tidak valid untuk base pointer ini.");

            rfPrivateAttackProcess.Text = $"{selectedProcess?.ProcessName} (PID {selectedProcess?.Id})";
            rfPrivateAttachStatus.Text = "Status: attached melalui Muiz Tool";
            rfPrivateNickname.Text = string.IsNullOrWhiteSpace(nickname) ? "(nickname kosong)" : nickname;
            rfPrivateCoordinates.Text = $"{x:0.00} / {y:0.00} / {z:0.00}";
            rfPrivateBaseStatus.Text = $"Aktif: {FormatRFPrivateBasePointer(rfPrivateCharacterBaseOffset)} → 0x{character.ToInt64():X}";
            rfPrivateInfo.Text = "Process dan memory handle memakai mekanisme attach utama Muiz Tool. Perubahan base ini hanya berlaku untuk karakter RF Private.";
        }
        catch (Exception ex)
        {
            rfPrivateAttackProcess.Text = $"{selectedProcess?.ProcessName} (PID {selectedProcess?.Id})";
            rfPrivateAttachStatus.Text = "Status: gagal membaca data karakter";
            rfPrivateNickname.Text = "-";
            rfPrivateCoordinates.Text = "- / - / -";
            rfPrivateBaseStatus.Text = "Aktif: " + FormatRFPrivateBasePointer(rfPrivateCharacterBaseOffset);
            rfPrivateInfo.Text = "Pembacaan gagal. Pastikan base pointer sesuai client. Detail: " + ex.Message;
        }
    }
}
