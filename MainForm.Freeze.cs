using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using RFTool.Config;
using RFTool.Core;
using RFTool.Features;

namespace RFTool;

public sealed partial class MainForm
{
    // =========================================================
    // TAB 1 - EDIT + FREEZE & BASE POINTER
    // =========================================================

    // 1. FIELD

    private Panel tab1Scroll = null!;
    private Panel tab1Content = null!;
    private System.Windows.Forms.Timer freezeTimer = null!;
    private System.Windows.Forms.Timer? valueRefreshTimer;

    private readonly List<FreezeEntry> freezeEntries = new();

    // 2. TIPE DATA

    private enum FreezeType
    {
        String6,
        Byte,
        Float
    }

    private enum FreezeMode
    {
        // Memiliki input value dan checkbox freeze.
        Editable,

        // Tanpa input. Checked = 1, unchecked = 0.
        ToggleValue,

        // Tanpa input. Value tetap 0 dan checkbox hanya untuk freeze.
        FreezeOnly
    }

    private sealed class FreezeEntry
    {
        public string Name { get; }
        public long Offset { get; }
        public FreezeType Type { get; }
        public FreezeMode Mode { get; }
        public TextBox TextBox { get; }
        public CheckBox Freeze { get; }
        public Label AddressLabel { get; }
        public IntPtr Address { get; set; }

        public FreezeEntry(
            string name,
            long offset,
            FreezeType type,
            FreezeMode mode,
            TextBox textBox,
            CheckBox freeze,
            Label addressLabel)
        {
            Name = name;
            Offset = offset;
            Type = type;
            Mode = mode;
            TextBox = textBox;
            Freeze = freeze;
            AddressLabel = addressLabel;
            Address = IntPtr.Zero;
        }
    }

    // =========================================================
    // 3. BASE POINTER
    // =========================================================

    private const string BasePointerSalt = "MuizTool.BasePointer.v1|";

    private const string BasePointerPasswordHash =
        "775499f6cce0264183e105cb85d729a3b419da2632dfd437040c8c4f07575672";

    private bool basePointerUnlocked;

    private static bool VerifyBasePointerPassword(string password)
    {
        byte[] actual = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(
                BasePointerSalt + password));

        byte[] expected =
            Convert.FromHexString(BasePointerPasswordHash);

        return System.Security.Cryptography.CryptographicOperations
            .FixedTimeEquals(actual, expected);
    }

    private void SetBasePointerLocked(bool locked)
    {
        basePointerUnlocked = !locked;
        basePointerTextBox.ReadOnly = locked;
        basePointerApplyButton.Enabled = !locked;
        basePointerLockButton.Text = locked ? "UNLOCK" : "LOCK";
    }

    private void BasePointerLockButton_Click(
        object? sender,
        EventArgs e)
    {
        if (basePointerUnlocked)
        {
            SetBasePointerLocked(true);
            statusLabel.Text = "Status: Base Pointer dikunci";
            return;
        }

        string? password = PromptBasePointerPassword();

        if (password == null)
            return;

        if (VerifyBasePointerPassword(password))
        {
            SetBasePointerLocked(false);
            statusLabel.Text = "Status: Base Pointer terbuka";
            return;
        }

        MessageBox.Show(
            this,
            "Password salah.",
            "Base Pointer",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private string? PromptBasePointerPassword(
        string title = "Buka kunci Base Pointer")
    {
        using var dialog = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(280, 104),
            BackColor = BackColorMain,
            ForeColor = ForeColorMain
        };

        var label = new Label
        {
            Text = "Masukkan password:",
            AutoSize = true,
            Location = new Point(12, 12)
        };

        var box = new TextBox
        {
            Location = new Point(12, 34),
            Size = new Size(256, 25),
            UseSystemPasswordChar = true,
            BackColor = BackColorInput,
            ForeColor = ForeColorMain,
            BorderStyle = BorderStyle.FixedSingle
        };

        var ok = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Location = new Point(112, 68),
            Size = new Size(75, 27),
            FlatStyle = FlatStyle.Flat,
            BackColor = BackColorInput,
            ForeColor = ForeColorMain
        };

        var cancel = new Button
        {
            Text = "BATAL",
            DialogResult = DialogResult.Cancel,
            Location = new Point(193, 68),
            Size = new Size(75, 27),
            FlatStyle = FlatStyle.Flat,
            BackColor = BackColorInput,
            ForeColor = ForeColorMain
        };

        ok.FlatAppearance.BorderSize = 0;
        cancel.FlatAppearance.BorderSize = 0;

        dialog.Controls.AddRange(
            new Control[] { label, box, ok, cancel });

        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;

        return dialog.ShowDialog(this) == DialogResult.OK
            ? box.Text
            : null;
    }

    private bool TryParseBasePointerOffset(
        string input,
        out long offset)
    {
        offset = 0;

        string value = input.Trim();
        const string prefix = "RF_Online.bin+";

        if (value.StartsWith(
                prefix,
                StringComparison.OrdinalIgnoreCase))
        {
            value = value.Substring(prefix.Length);
        }

        if (value.StartsWith(
                "0x",
                StringComparison.OrdinalIgnoreCase))
        {
            value = value.Substring(2);
        }

        return long.TryParse(
                   value,
                   System.Globalization.NumberStyles.HexNumber,
                   System.Globalization.CultureInfo.InvariantCulture,
                   out offset)
               && offset >= 0;
    }

    private const string BasePointerModuleName = "RF_Online.bin";

    private void LoadSavedBasePointer()
    {
        MainBasePointerSettings? saved = MainBasePointerStore.Load();

        if (saved == null ||
            !TryParseBasePointerOffset(
                saved.Offset,
                out long offset))
        {
            return;
        }

        basePointerTextBox.Text =
            $"{BasePointerModuleName}+{offset:X}";
    }

    private void ApplySavedBasePointerOnAttach()
    {
        if (features == null)
            return;

        if (!TryParseBasePointerOffset(
                basePointerTextBox.Text,
                out long offset))
        {
            return;
        }

        features.SetPlayerPointerOffset(
            offset,
            validate: false);
    }

    private void ApplyBasePointer()
    {
        if (!basePointerUnlocked)
        {
            statusLabel.Text =
                "Status: Base Pointer terkunci.";

            return;
        }

        if (!TryParseBasePointerOffset(
                basePointerTextBox.Text,
                out long newOffset))
        {
            statusLabel.Text =
                "Status: Format Base Pointer tidak valid.";

            return;
        }

        try
        {
            if (features != null &&
                memory != null &&
                IsAttached())
            {
                features.SetPlayerPointerOffset(newOffset);
                UpdateAllAddresses();
            }

            MainBasePointerStore.Save(
                BasePointerModuleName,
                newOffset);

            basePointerTextBox.Text =
                $"{BasePointerModuleName}+{newOffset:X}";

            statusLabel.Text =
                $"Status: Base Pointer disimpan → +{newOffset:X}";

            SetBasePointerLocked(true);
        }
        catch (Exception ex)
        {
            statusLabel.Text =
                "Status: Gagal menerapkan Base Pointer.";

            MessageBox.Show(
                this,
                ex.Message,
                "Base Pointer gagal",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    // =========================================================
    // 4. BUILD TAB 1
    // Layout: 2 kolom, 5 baris.
    // =========================================================

    private void BuildTab1(TabPage tab)
    {
        tab1Scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = BackColorMain,
            Padding = new Padding(5)
        };

        tab.Controls.Add(tab1Scroll);

        tab1Content = new Panel
        {
            Location = Point.Empty,
            Width = 625,
            Height = 195,
            BackColor = BackColorMain
        };

        tab1Scroll.Controls.Add(tab1Content);

        var layout = new TableLayoutPanel
        {
            Location = Point.Empty,
            Size = new Size(620, 190),
            ColumnCount = 2,
            RowCount = 5,
            BackColor = BackColorMain,
            Margin = Padding.Empty
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Absolute, 310));

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Absolute, 310));

        for (int i = 0; i < 5; i++)
        {
            layout.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 38));
        }

        tab1Content.Controls.Add(layout);

        // Freeze timer.
        if (freezeTimer == null)
        {
            freezeTimer = new System.Windows.Forms.Timer();
        }

        freezeTimer.Interval = 10;
        freezeTimer.Stop();

        // Hindari event Tick terdaftar dua kali.
        freezeTimer.Tick -= FreezeTimer_Tick;
        freezeTimer.Tick += FreezeTimer_Tick;

        // Timer untuk membaca nilai secara real-time.
        if (valueRefreshTimer == null)
        {
            valueRefreshTimer =
                new System.Windows.Forms.Timer();

            valueRefreshTimer.Tick +=
                ValueRefreshTimer_Tick;
        }

        valueRefreshTimer.Interval = 200;
        valueRefreshTimer.Start();

        freezeEntries.Clear();

        // Kolom kiri.
        AddFreezeCell(
            layout, 0, 0,
            "aspd 255",
            0x96,
            FreezeType.Byte,
            FreezeMode.Editable);

        AddFreezeCell(
            layout, 0, 1,
            "aspd 65",
            0x97,
            FreezeType.Byte,
            FreezeMode.Editable);

        AddFreezeCell(
            layout, 0, 2,
            "Speed Float",
            0x708,
            FreezeType.Float,
            FreezeMode.Editable);

        AddFreezeCell(
            layout, 0, 3,
            "Detect Trap",
            0x802,
            FreezeType.Byte,
            FreezeMode.ToggleValue);

        AddFreezeCell(
            layout, 0, 4,
            "buta",
            0x816,
            FreezeType.Byte,
            FreezeMode.ToggleValue);

        // Kolom kanan.
        AddFreezeCell(
            layout, 1, 0,
            "Detect Invis",
            0x801,
            FreezeType.Byte,
            FreezeMode.ToggleValue);

        AddFreezeCell(
            layout, 1, 1,
            "AntiStun",
            0x804,
            FreezeType.Byte,
            FreezeMode.FreezeOnly);

        AddFreezeCell(
            layout, 1, 2,
            "Anti Stun 2",
            0x808,
            FreezeType.Byte,
            FreezeMode.FreezeOnly);

        AddFreezeCell(
            layout, 1, 3,
            "TAB Bell[01]Cora[23]Acc[4]",
            0x4524,
            FreezeType.Byte,
            FreezeMode.Editable);

        AddFreezeCell(
            layout, 1, 4,
            "Purse Charger",
            0x4628,
            FreezeType.Byte,
            FreezeMode.ToggleValue);

        tab1Content.Height =
            Math.Max(195, layout.Height + 5);
    }

    private static string GetTab1DisplayName(string name)
    {
        return name switch
        {
            "aspd 255" => "ASPD 255",
            "aspd 65" => "ASPD 65",
            "TAB Bell[01]Cora[23]Acc[4]" =>
                "TAB Bell/Cora/Acc",
            _ => name
        };
    }

    private void AddFreezeCell(
        TableLayoutPanel layout,
        int column,
        int row,
        string name,
        long offset,
        FreezeType type,
        FreezeMode mode)
    {
        var cell = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            BackColor = BackColorMain
        };

        var nameLabel = new Label
        {
            Text = GetTab1DisplayName(name),
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(0, 7),
            Size = new Size(
                mode == FreezeMode.Editable ? 180 : 260,
                24),
            ForeColor = ForeColorMain
        };

        cell.Controls.Add(nameLabel);

        // Tetap dibuat untuk kompatibilitas logika address,
        // tetapi tidak ditampilkan agar tampilan lebih ringkas.
        var addressLabel = new Label
        {
            Text = "Address: -",
            AutoSize = false,
            Size = new Size(290, 18),
            ForeColor = ForeColorDim
        };

        // TextBox tetap dibuat untuk semua fitur karena digunakan
        // sebagai tempat penyimpanan value oleh logika yang ada.
        // Untuk fitur tanpa input, TextBox tidak ditambahkan ke UI.
        var textBox = new TextBox
        {
            Location = new Point(185, 4),
            Size = new Size(80, 23),
            BackColor = BackColorInput,
            ForeColor = ForeColorMain,
            BorderStyle = BorderStyle.FixedSingle
        };

        if (mode == FreezeMode.Editable)
        {
            cell.Controls.Add(textBox);
        }

        var freeze = new CheckBox
        {
            Text = "",
            AutoSize = false,
            CheckAlign = ContentAlignment.MiddleCenter,
            Location = new Point(275, 4),
            Size = new Size(24, 24),
            ForeColor = ForeColorMain,
            BackColor = BackColorMain,
            Cursor = Cursors.Hand
        };

        cell.Controls.Add(freeze);

        var entry = new FreezeEntry(
            name,
            offset,
            type,
            mode,
            textBox,
            freeze,
            addressLabel);

        freezeEntries.Add(entry);

        if (mode == FreezeMode.Editable)
        {
            // Pengganti tombol APPLY:
            // nilai diterapkan saat input kehilangan fokus.
            textBox.Leave += (_, _) =>
            {
                if (!IsAttached() || features == null)
                    return;

                if (string.IsNullOrWhiteSpace(textBox.Text))
                    return;

                ApplyEntry(entry);
            };

            // Nilai juga dapat diterapkan dengan tombol Enter.
            textBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                    return;

                e.SuppressKeyPress = true;
                e.Handled = true;

                if (!IsAttached() || features == null)
                    return;

                if (string.IsNullOrWhiteSpace(textBox.Text))
                    return;

                ApplyEntry(entry);
            };
        }

        freeze.CheckedChanged += (_, _) =>
            HandleFreezeCheckChanged(entry);

        layout.Controls.Add(cell, column, row);
    }

    private void HandleFreezeCheckChanged(FreezeEntry entry)
    {
        if (entry.Freeze.Checked)
        {
            if (!IsAttached() ||
                features == null ||
                memory == null)
            {
                MessageBox.Show(
                    this,
                    "Attach process terlebih dahulu.",
                    "RF Tool",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                ResetCheckBox(entry.Freeze, false);
                return;
            }

            try
            {
                switch (entry.Mode)
                {
                    case FreezeMode.ToggleValue:
                        // Detect Trap, Detect Invis, buta,
                        // dan Purse Charger: checked = 1.
                        entry.TextBox.Text = "1";
                        break;

                    case FreezeMode.FreezeOnly:
                        // AntiStun dan Anti Stun 2 tetap 0.
                        entry.TextBox.Text = "0";
                        break;

                    case FreezeMode.Editable:
                        if (string.IsNullOrWhiteSpace(
                                entry.TextBox.Text))
                        {
                            TryReadCurrentValue(entry);
                        }
                        break;
                }

                if (string.IsNullOrWhiteSpace(
                        entry.TextBox.Text) ||
                    !ApplyEntry(entry))
                {
                    ResetCheckBox(entry.Freeze, false);
                    return;
                }

                EnsureFreezeTimer();
            }
            catch
            {
                ResetCheckBox(entry.Freeze, false);
            }

            return;
        }

        // Saat checkbox ToggleValue dimatikan, kembalikan value ke 0.
        if (entry.Mode == FreezeMode.ToggleValue &&
            IsAttached() &&
            features != null)
        {
            entry.TextBox.Text = "0";

            if (!ApplyEntry(entry, showErrors: false))
            {
                statusLabel.Text =
                    $"Status: Gagal mengembalikan {entry.Name} ke 0.";
            }
        }

        StopFreezeTimerIfNeeded();
    }

    // =========================================================
    // 5. ADDRESS & BACA NILAI
    // =========================================================

    private void UpdateAllAddresses()
    {
        foreach (var entry in freezeEntries)
        {
            if (!IsAttached() || memory == null)
            {
                entry.Address = IntPtr.Zero;
                entry.AddressLabel.Text = "Address: -";
                continue;
            }

            try
            {
                IntPtr address =
                    memory.ResolvePointer32(
                        features!.PlayerPointerOffset,
                        entry.Offset);

                entry.Address = address;
                entry.AddressLabel.Text =
                    $"Address: 0x{address.ToInt64():X8}";
            }
            catch
            {
                entry.Address = IntPtr.Zero;
                entry.AddressLabel.Text = "Address: ERROR";
            }
        }
    }

    private void UpdateEntryAddress(FreezeEntry entry)
    {
        if (!IsAttached() || memory == null)
        {
            entry.Address = IntPtr.Zero;
            entry.AddressLabel.Text = "Address: -";
            return;
        }

        try
        {
            IntPtr address =
                memory.ResolvePointer32(
                    features!.PlayerPointerOffset,
                    entry.Offset);

            entry.Address = address;
            entry.AddressLabel.Text =
                $"Address: 0x{address.ToInt64():X8}";
        }
        catch
        {
            entry.Address = IntPtr.Zero;
            entry.AddressLabel.Text = "Address: ERROR";
        }
    }

    private void TryReadCurrentValue(FreezeEntry entry)
    {
        if (!IsAttached() || memory == null)
            return;

        try
        {
            IntPtr address =
                memory.ResolvePointer32(
                    features!.PlayerPointerOffset,
                    entry.Offset);

            entry.Address = address;
            entry.AddressLabel.Text =
                $"Address: 0x{address.ToInt64():X8}";

            switch (entry.Type)
            {
                case FreezeType.String6:
                {
                    byte[] data =
                        memory.ReadBytes(address, 6);

                    int length = 0;

                    while (length < data.Length &&
                           data[length] != 0)
                    {
                        length++;
                    }

                    entry.TextBox.Text =
                        System.Text.Encoding.ASCII.GetString(
                            data,
                            0,
                            length);

                    break;
                }

                case FreezeType.Byte:
                    entry.TextBox.Text =
                        memory.ReadByte(address).ToString();
                    break;

                case FreezeType.Float:
                {
                    byte[] data =
                        memory.ReadBytes(address, 4);

                    float value =
                        BitConverter.ToSingle(data, 0);

                    entry.TextBox.Text =
                        value.ToString(
                            System.Globalization
                                .CultureInfo.InvariantCulture);

                    break;
                }
            }
        }
        catch
        {
            entry.Address = IntPtr.Zero;
            entry.AddressLabel.Text = "Address: ERROR";
        }
    }

    private void ReadAllPlayerValues()
    {
        if (!IsAttached() ||
            memory == null ||
            features == null)
        {
            return;
        }

        foreach (var entry in freezeEntries)
        {
            if (entry.Freeze.Checked)
                continue;

            if (entry.Mode == FreezeMode.Editable &&
                entry.TextBox.Focused)
            {
                continue;
            }

            TryReadCurrentValue(entry);
        }
    }

    // =========================================================
    // 6. REAL-TIME VALUE REFRESH
    // =========================================================

    private void ValueRefreshTimer_Tick(
        object? sender,
        EventArgs e)
    {
        if (!IsAttached() ||
            memory == null ||
            features == null)
        {
            return;
        }

        foreach (var entry in freezeEntries)
        {
            // Hanya input yang ditampilkan yang perlu di-refresh.
            if (entry.Mode != FreezeMode.Editable)
                continue;

            // Jangan timpa value ketika sedang di-freeze.
            if (entry.Freeze.Checked)
                continue;

            // Jangan timpa input ketika sedang diketik pengguna.
            if (entry.TextBox.Focused)
                continue;

            TryReadCurrentValue(entry);
        }
    }

    // =========================================================
    // 7. APPLY / TULIS NILAI
    // =========================================================

    private static bool RequiresVerifiedWrite(
        FreezeEntry entry)
    {
        return entry.Name ==
                   "TAB Bell[01]Cora[23]Acc[4]" ||
               entry.Name == "buta" ||
               entry.Name == "Purse Charger";
    }

    private bool ApplyEntry(
        FreezeEntry entry,
        bool showErrors = true)
    {
        if (!IsAttached() ||
            features == null ||
            memory == null)
        {
            if (showErrors)
            {
                MessageBox.Show(
                    this,
                    "Attach process terlebih dahulu.",
                    "RF Tool",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            return false;
        }

        try
        {
            string value =
                entry.TextBox.Text.Trim();

            switch (entry.Type)
            {
                case FreezeType.String6:
                    features.WritePlayerString(
                        entry.Offset,
                        value,
                        6);
                    break;

                case FreezeType.Byte:
                {
                    if (!TryParseByte(
                            value,
                            out byte byteValue))
                    {
                        if (showErrors)
                        {
                            MessageBox.Show(
                                this,
                                $"Value untuk {entry.Name} " +
                                "harus 0-255.",
                                "Value tidak valid",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);
                        }

                        return false;
                    }

                    if (RequiresVerifiedWrite(entry))
                    {
                        var result =
                            features.WritePlayerByteVerified(
                                entry.Offset,
                                byteValue);

                        entry.Address = result.Address;
                        entry.AddressLabel.Text =
                            $"Address: 0x{result.Address.ToInt64():X8}";

                        if (result.Value != byteValue)
                        {
                            if (showErrors)
                            {
                                MessageBox.Show(
                                    this,
                                    $"{entry.Name} gagal read-back.\r\n\r\n" +
                                    $"Address : 0x{result.Address.ToInt64():X8}\r\n" +
                                    $"Write   : {byteValue}\r\n" +
                                    $"ReadBack: {result.Value}",
                                    "Write tidak sesuai",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                            }

                            return false;
                        }
                    }
                    else
                    {
                        features.WritePlayerByte(
                            entry.Offset,
                            byteValue);
                    }

                    break;
                }

                case FreezeType.Float:
                {
                    if (!float.TryParse(
                            value,
                            System.Globalization
                                .NumberStyles.Float,
                            System.Globalization
                                .CultureInfo.InvariantCulture,
                            out float floatValue))
                    {
                        if (showErrors)
                        {
                            MessageBox.Show(
                                this,
                                $"Nilai FLOAT tidak valid: {value}",
                                "Value tidak valid",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);
                        }

                        return false;
                    }

                    features.WritePlayerFloat(
                        entry.Offset,
                        floatValue);

                    break;
                }

                default:
                    return false;
            }

            UpdateEntryAddress(entry);

            if (showErrors)
            {
                statusLabel.Text =
                    $"Status: Applied {entry.Name}";
            }

            return true;
        }
        catch (Exception ex)
        {
            if (showErrors)
            {
                HandleFeatureError(entry.Name, ex);
            }
            else
            {
                statusLabel.Text =
                    $"Status: Gagal menulis {entry.Name}.";
            }

            return false;
        }
    }

    private void ApplyEntrySilently(FreezeEntry entry)
    {
        if (features == null)
            return;

        string value =
            entry.TextBox.Text.Trim();

        switch (entry.Type)
        {
            case FreezeType.String6:
                features.WritePlayerString(
                    entry.Offset,
                    value,
                    6);
                break;

            case FreezeType.Byte:
            {
                if (TryParseByte(
                        value,
                        out byte byteValue))
                {
                    features.WritePlayerByte(
                        entry.Offset,
                        byteValue);
                }

                break;
            }

            case FreezeType.Float:
            {
                if (float.TryParse(
                        value,
                        System.Globalization
                            .NumberStyles.Float,
                        System.Globalization
                            .CultureInfo.InvariantCulture,
                        out float floatValue))
                {
                    features.WritePlayerFloat(
                        entry.Offset,
                        floatValue);
                }

                break;
            }
        }
    }

    // =========================================================
    // 8. FREEZE TIMER
    // =========================================================

    private void FreezeTimer_Tick(
        object? sender,
        EventArgs e)
    {
        if (!IsAttached() || features == null)
        {
            freezeTimer.Stop();
            return;
        }

        bool anyActive = false;

        foreach (var entry in freezeEntries)
        {
            if (!entry.Freeze.Checked)
                continue;

            anyActive = true;

            try
            {
                ApplyEntrySilently(entry);
            }
            catch
            {
                // Kesalahan satu entry tidak menghentikan
                // proses freeze entry lainnya.
            }
        }

        if (!anyActive)
        {
            freezeTimer.Stop();
        }
    }

    private void EnsureFreezeTimer()
    {
        if (!freezeTimer.Enabled)
        {
            freezeTimer.Start();
        }
    }

    private void StopFreezeTimerIfNeeded()
    {
        bool active =
            freezeEntries.Any(x => x.Freeze.Checked);

        if (!active)
        {
            freezeTimer.Stop();
        }
    }
}
