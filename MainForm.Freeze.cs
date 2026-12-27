using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using RFTool.Config;
using RFTool.Core;
using RFTool.Features;

namespace RFTool;


public sealed partial class MainForm
{
    // =========================================================
    // TAB 1 (EDIT + FREEZE) & BASE POINTER - DAFTAR ISI
    //
    // Urutan bagian di file ini:
    //   1. FIELD
    //   2. TIPE DATA
    //   3. BASE POINTER
    //   4. BUILD TAB 1
    //   5. BACA NILAI
    //   6. APPLY / TULIS NILAI
    //   7. FREEZE TIMER
    //
    // Cari "// 1." sampai "// 7." untuk loncat ke bagiannya.
    // =========================================================


    // =========================================================
    // 1. FIELD
    // =========================================================

    private Panel tab1Scroll = null!;
    private Panel tab1Content = null!;
    private System.Windows.Forms.Timer freezeTimer = null!;
    private System.Windows.Forms.Timer liveTimer = null!;
    private const int LiveIntervalMs = 200;
    private bool updatingValueText;
    private readonly List<FreezeEntry> freezeEntries = new();

    // =========================================================
    // 2. TIPE DATA
    // Jenis nilai dan satu baris data freeze.
    // =========================================================

    private enum FreezeType
    {
        String6,
        Byte,
        Float
    }

    private sealed class FreezeEntry
    {
        public string Name { get; }

        public long Offset { get; }

        public FreezeType Type { get; }

        public CheckBox Freeze { get; }

        // Hanya untuk fitur dengan isian value.
        public TextBox? TextBox { get; init; }

        // Hanya untuk fitur tanpa isian value.
        public byte OnValue { get; init; }

        // Ditulis saat check box dimatikan. null = tidak menulis apa-apa.
        public byte? OffValue { get; init; }

        // true setelah check box berhasil diaktifkan.
        public bool Active { get; set; }

        // Value yang sedang di-freeze (fitur dengan isian value).
        public string TargetText { get; set; } = "";

        // Nilai asli karakter, dibaca sebelum freeze diaktifkan.
        public string? OriginalText { get; set; }
        public IntPtr OriginalAddress { get; set; }
        public bool OwnsCapture { get; set; }

        // true = user sedang mengetik, jangan ditimpa pembacaan realtime.
        public bool Dirty { get; set; }

        // Value yang akan ditulis ke game.
        public string Value =>
            TextBox == null ? OnValue.ToString() : TargetText;


        public FreezeEntry(
            string name,
            long offset,
            FreezeType type,
            CheckBox freeze)
        {
            Name = name;
            Offset = offset;
            Type = type;
            Freeze = freeze;
        }
    }

    // =========================================================
    // 3. BASE POINTER
    // Kotak BASE POINTER di bagian atas aplikasi, dikunci dengan password.
    // =========================================================

    // -----------------------------------------------------
    // KUNCI BASE POINTER
    // Password tidak disimpan sebagai teks, hanya hash SHA-256.
    // -----------------------------------------------------

    private const string BasePointerSalt = "MuizTool.BasePointer.v1|";

    private const string BasePointerPasswordHash =
        "775499f6cce0264183e105cb85d729a3b419da2632dfd437040c8c4f07575672";

    private bool basePointerUnlocked;

    private static bool VerifyBasePointerPassword(string password)
    {
        byte[] actual =
            System.Security.Cryptography.SHA256.HashData(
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
        // Sedang terbuka -> kunci kembali.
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

    private string? PromptBasePointerPassword(string title = "Buka kunci Base Pointer")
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

    // Dipanggil saat aplikasi dibuka: tampilkan Base Pointer terakhir yang tersimpan.
    private void LoadSavedBasePointer()
    {
        MainBasePointerSettings? saved = MainBasePointerStore.Load();

        if (saved == null ||
            !TryParseBasePointerOffset(saved.Offset, out long offset))
        {
            return;
        }

        basePointerTextBox.Text = $"{BasePointerModuleName}+{offset:X}";
    }

    // Dipanggil saat attach: pakai Base Pointer yang tampil di kotak (hasil simpanan terakhir).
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

        // validate:false -> offset tetap dipakai walau karakter belum masuk game.
        features.SetPlayerPointerOffset(offset, validate: false);
    }

    private void ApplyBasePointer()
    {
        if (!basePointerUnlocked)
        {
            statusLabel.Text = "Status: Base Pointer terkunci.";
            return;
        }

        if (!TryParseBasePointerOffset(
            basePointerTextBox.Text,
            out long newOffset))
        {
            statusLabel.Text = "Status: Format Base Pointer tidak valid.";
            return;
        }

        try
        {
            // Jika sedang attach, validasi dulu sebelum disimpan.
            if (features != null && memory != null && IsAttached())
            {
                features.SetPlayerPointerOffset(newOffset);
            }

            // Simpan permanen -> tetap ada setelah aplikasi ditutup.
            MainBasePointerStore.Save(BasePointerModuleName, newOffset);

            basePointerTextBox.Text = $"{BasePointerModuleName}+{newOffset:X}";

            statusLabel.Text =
                $"Status: Base Pointer disimpan → +{newOffset:X}";

            // Kunci lagi setelah berhasil diterapkan.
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
    // Daftar fitur (dengan value dan ON / OFF) ada di BuildTab1.
    // =========================================================

    private void BuildTab1(
        TabPage tab)
    {
        tab1Scroll = new Panel
        {
            Dock =
                DockStyle.Fill,

            AutoScroll =
                true,

            BackColor =
                BackColorMain,

            Padding =
                new Padding(5)
        };

        tab.Controls.Add(
            tab1Scroll);

        tab1Content = new Panel
        {
            Location =
                new Point(
                    0,
                    0),

            Width =
                300,

            Height =
                700,

            BackColor =
                BackColorMain
        };

        tab1Scroll.Controls.Add(
            tab1Content);

        int y = 5;


        // ---------------- FITUR DENGAN ISIAN VALUE ----------------

        AddSectionHeader(tab1Content, "DENGAN VALUE", ref y);

        AddFreezeRow(tab1Content, "Nick", 0x10, FreezeType.String6, ref y);
        AddFreezeRow(tab1Content, "aspd 255", 0x96, FreezeType.Byte, ref y);
        AddFreezeRow(tab1Content, "aspd 65", 0x97, FreezeType.Byte, ref y);
        AddFreezeRow(tab1Content, "Speed Float", 0x708, FreezeType.Float, ref y);
        AddFreezeRow(tab1Content, "TAB Bell[01]Cora[23]Acc[4]", 0x4524, FreezeType.Byte, ref y);


        // ---------------- FITUR ON / OFF (TANPA VALUE) ------------

        y += 8;

        AddSectionHeader(tab1Content, "ON / OFF", ref y);

        AddToggleRow(tab1Content, "Detect Trap", 0x802, 1, 0, ref y);
        AddToggleRow(tab1Content, "Detect Invis", 0x801, 1, 0, ref y);
        AddToggleRow(tab1Content, "AntiStun", 0x804, 0, null, ref y);
        AddToggleRow(tab1Content, "Anti Stun 2", 0x808, 0, null, ref y);
        AddToggleRow(tab1Content, "buta", 0x816, 1, 0, ref y);

        // Purse Charger: [RF_Online.bin + base pointer Player] + 0x4628
        AddToggleRow(tab1Content, "Purse Charger", 0x4628, 1, 0, ref y);


        tab1Content.Height =
            Math.Max(
                700,
                y + 10);

        // Baca value dari game secara realtime.
        liveTimer = new System.Windows.Forms.Timer
        {
            Interval = LiveIntervalMs
        };

        liveTimer.Tick += LiveTimer_Tick;
        liveTimer.Start();
    }

    private void AddSectionHeader(
        Control parent,
        string text,
        ref int y)
    {
        parent.Controls.Add(
            new Label
            {
                Text = text,
                AutoSize = false,
                Location = new Point(5, y),
                Size = new Size(290, 20),
                ForeColor = ForeColorDim
            });

        y += 24;
    }

    // Baris dengan isian value: nama, kotak value, FREEZE.
    private void AddFreezeRow(
        Control parent,
        string name,
        long offset,
        FreezeType type,
        ref int y)
    {
        parent.Controls.Add(
            new Label
            {
                Text = name,
                AutoSize = false,
                Location = new Point(5, y),
                Size = new Size(290, 20),
                ForeColor = ForeColorMain
            });

        y += 21;

        var textBox = new TextBox
        {
            Location = new Point(5, y),
            Size = new Size(205, 25),
            BackColor = BackColorInput,
            ForeColor = ForeColorMain,
            BorderStyle = BorderStyle.FixedSingle
        };

        parent.Controls.Add(textBox);

        var freeze = new CheckBox
        {
            Text = "FREEZE",
            AutoSize = false,
            Location = new Point(215, y),
            Size = new Size(75, 25),
            ForeColor = ForeColorMain,
            BackColor = BackColorMain
        };

        parent.Controls.Add(freeze);

        var entry =
            new FreezeEntry(name, offset, type, freeze)
            {
                TextBox = textBox
            };

        textBox.TextChanged +=
            (_, _) =>
            {
                if (!updatingValueText)
                    entry.Dirty = true;
            };

        // Saat sedang freeze, value baru dipakai setelah Enter
        // atau pindah dari kotak (bukan per huruf yang diketik).
        textBox.Leave +=
            (_, _) => CommitValue(entry);

        textBox.KeyDown +=
            (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    CommitValue(entry);
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    entry.Dirty = false;
                    SetValueText(entry, entry.Active ? entry.TargetText : "");
                }
            };

        RegisterFreezeEntry(entry);

        y += 31;
    }

    // Baris tanpa isian value: cukup satu check box (aktif + freeze).
    private void AddToggleRow(
        Control parent,
        string name,
        long offset,
        byte onValue,
        byte? offValue,
        ref int y)
    {
        var check = new CheckBox
        {
            Text = name,
            AutoSize = false,
            Location = new Point(5, y),
            Size = new Size(290, 25),
            ForeColor = ForeColorMain,
            BackColor = BackColorMain
        };

        parent.Controls.Add(check);

        RegisterFreezeEntry(
            new FreezeEntry(name, offset, FreezeType.Byte, check)
            {
                OnValue = onValue,
                OffValue = offValue
            });

        y += 28;
    }

    private void RegisterFreezeEntry(
        FreezeEntry entry)
    {
        freezeEntries.Add(entry);

        entry.Freeze.CheckedChanged +=
            (_, _) => FreezeEntry_CheckedChanged(entry);
    }

    private void FreezeEntry_CheckedChanged(
        FreezeEntry entry)
    {
        if (!entry.Freeze.Checked)
        {
            bool wasActive = entry.Active;

            entry.Active = false;

            // Fitur dengan value: kembalikan ke nilai asli karakter.
            if (wasActive &&
                entry.TextBox != null &&
                IsAttached())
            {
                RestoreOriginal(entry);
            }

            // Kembalikan ke OffValue, hanya jika sebelumnya benar-benar aktif.
            if (wasActive &&
                entry.OffValue is byte offValue &&
                IsAttached())
            {
                try
                {
                    features!.WritePlayerByte(entry.Offset, offValue);

                    statusLabel.Text =
                        $"Status: {entry.Name} OFF";
                }
                catch (Exception ex)
                {
                    HandleFeatureError(entry.Name, ex);
                }
            }

            StopFreezeTimerIfNeeded();
            return;
        }

        if (!IsAttached())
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

        if (entry.TextBox != null &&
            !PrepareValueEntry(entry))
        {
            ResetCheckBox(entry.Freeze, false);
            return;
        }

        if (!ApplyEntry(entry))
        {
            ResetCheckBox(entry.Freeze, false);
            return;
        }

        entry.Active = true;

        EnsureFreezeTimer();
    }

    // Simpan nilai asli, lalu tentukan value yang akan di-freeze.
    private bool PrepareValueEntry(
        FreezeEntry entry)
    {
        try
        {
            string current =
                ReadGameValue(entry, out IntPtr address);

            entry.OriginalText = current;
            entry.OriginalAddress = address;
            entry.OwnsCapture = !features!.HasCapture(entry.Offset);

            string typed = entry.TextBox!.Text.Trim();

            entry.TargetText =
                entry.Dirty && typed.Length > 0 ? typed : current;

            entry.Dirty = false;
            SetValueText(entry, entry.TargetText);

            return true;
        }
        catch (Exception ex)
        {
            HandleFeatureError(entry.Name, ex);
            return false;
        }
    }

    private void RestoreOriginal(
        FreezeEntry entry)
    {
        if (entry.OriginalText == null)
            return;

        try
        {
            // Address berubah (ganti karakter / relog): nilai lama tidak dipakai.
            if (memory!.ResolvePointer32(
                    features!.PlayerPointerOffset,
                    entry.Offset) != entry.OriginalAddress)
            {
                return;
            }

            entry.TargetText = entry.OriginalText;

            if (ApplyEntry(entry))
            {
                if (entry.OwnsCapture)
                    features.DropCapture(entry.Offset);

                entry.Dirty = false;
                SetValueText(entry, entry.OriginalText);

                statusLabel.Text =
                    $"Status: {entry.Name} OFF → {entry.OriginalText}";
            }
        }
        catch (Exception ex)
        {
            HandleFeatureError(entry.Name, ex);
        }
    }

    // Ganti value saat freeze sedang aktif.
    private void CommitValue(
        FreezeEntry entry)
    {
        if (!entry.Active || !entry.Dirty)
            return;

        entry.Dirty = false;

        string previous = entry.TargetText;
        string typed = entry.TextBox!.Text.Trim();

        if (typed.Length > 0)
        {
            entry.TargetText = typed;

            if (ApplyEntry(entry))
                return;
        }

        entry.TargetText = previous;
        SetValueText(entry, previous);
    }

    private void SetValueText(
        FreezeEntry entry,
        string text)
    {
        if (entry.TextBox == null || entry.TextBox.Text == text)
            return;

        updatingValueText = true;
        entry.TextBox.Text = text;
        updatingValueText = false;
    }

    // =========================================================
    // 5. BACA NILAI
    // Resolve pointer, baca nilai saat ini ke kotak value.
    // =========================================================

    private string ReadGameValue(
        FreezeEntry entry,
        out IntPtr address)
    {
        address =
            memory!.ResolvePointer32(
                features!.PlayerPointerOffset,
                entry.Offset);

        switch (entry.Type)
        {
            case FreezeType.String6:
            {
                byte[] data = memory.ReadBytes(address, 6);

                int length = 0;

                while (length < data.Length && data[length] != 0)
                    length++;

                return System.Text.Encoding.ASCII.GetString(data, 0, length);
            }

            case FreezeType.Float:
                return BitConverter
                    .ToSingle(memory.ReadBytes(address, 4), 0)
                    .ToString(System.Globalization.CultureInfo.InvariantCulture);

            default:
                return memory.ReadByte(address).ToString();
        }
    }

    private void RefreshValue(
        FreezeEntry entry)
    {
        try
        {
            SetValueText(entry, ReadGameValue(entry, out _));
        }
        catch
        {
            // Karakter belum masuk game: coba lagi di putaran berikutnya.
        }
    }

    // Dipanggil saat attach.
    private void ReadAllPlayerValues()
    {
        if (!IsAttached())
            return;

        foreach (var entry in freezeEntries)
        {
            if (entry.TextBox == null)
                continue;

            entry.Dirty = false;
            RefreshValue(entry);
        }
    }

    private void LiveTimer_Tick(
        object? sender,
        EventArgs e)
    {
        if (!IsAttached())
            return;

        foreach (var entry in freezeEntries)
        {
            if (entry.TextBox != null &&
                !entry.Active &&
                !entry.Dirty &&
                !entry.TextBox.Focused)
            {
                RefreshValue(entry);
            }
        }
    }

    // =========================================================
    // 6. APPLY / TULIS NILAI
    // =========================================================

    private bool ApplyEntry(
        FreezeEntry entry)
    {
        if (!IsAttached() ||
            features == null)
        {
            MessageBox.Show(
                this,
                "Attach process terlebih dahulu.",
                "RF Tool",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            return false;
        }

        try
        {
            string value =
                entry.Value;


            switch (entry.Type)
            {
                case FreezeType.String6:

                    features.WritePlayerString(
                        entry.Offset,
                        value,
                        6);

                    break;


                case FreezeType.Byte:

                    if (!TryParseByte(
                        value,
                        out byte byteValue))
                    {
                        MessageBox.Show(
                            this,
                            $"Value untuk {entry.Name} harus 0-255.",
                            "Value tidak valid",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);

                        return false;
                    }


                    if (
                        entry.Name ==
                        "TAB Bell[01]Cora[23]Acc[4]" ||

                        entry.Name ==
                        "buta" ||

                        entry.Name ==
                        "Purse Charger")
                    {
                        var result =
                            features.WritePlayerByteVerified(
                                entry.Offset,
                                byteValue);

                        statusLabel.Text =
                            $"Status: {entry.Name} = {result.Value}";

                        if (
                            result.Value !=
                            byteValue)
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

                            return false;
                        }

                        return true;
                    }


                    features.WritePlayerByte(
                        entry.Offset,
                        byteValue);

                    break;


                case FreezeType.Float:

                    if (!float.TryParse(
                        value,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out float floatValue))
                    {
                        MessageBox.Show(
                            this,
                            $"Nilai FLOAT tidak valid: {value}",
                            "Value tidak valid",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);

                        return false;
                    }

                    features.WritePlayerFloat(
                        entry.Offset,
                        floatValue);

                    break;


                default:

                    return false;
            }


            statusLabel.Text =
                $"Status: Applied {entry.Name}";

            return true;
        }
        catch (Exception ex)
        {
            HandleFeatureError(
                entry.Name,
                ex);

            return false;
        }
    }

    private void ApplyEntrySilently(
        FreezeEntry entry)
    {
        if (features == null)
            return;

        string value =
            entry.Value;

        switch (entry.Type)
        {
            case FreezeType.String6:

                features.WritePlayerString(
                    entry.Offset,
                    value,
                    6);

                break;


            case FreezeType.Byte:

                if (
                    TryParseByte(
                        value,
                        out byte byteValue))
                {
                    features.WritePlayerByte(
                        entry.Offset,
                        byteValue);
                }

                break;


            case FreezeType.Float:

                if (
                    float.TryParse(
                        value,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out float floatValue))
                {
                    features.WritePlayerFloat(
                        entry.Offset,
                        floatValue);
                }

                break;
        }
    }

    // =========================================================
    // 7. FREEZE TIMER
    // =========================================================

    private void FreezeTimer_Tick(
        object? sender,
        EventArgs e)
    {
        if (!IsAttached() ||
            features == null)
        {
            freezeTimer.Stop();

            return;
        }

        bool anyActive = false;

        foreach (
            var entry
            in freezeEntries)
        {
            if (!entry.Freeze.Checked)
                continue;

            anyActive = true;

            try
            {
                ApplyEntrySilently(
                    entry);
            }
            catch
            {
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
            freezeEntries.Any(
                x => x.Freeze.Checked);

        if (!active)
        {
            freezeTimer.Stop();
        }
    }
}
