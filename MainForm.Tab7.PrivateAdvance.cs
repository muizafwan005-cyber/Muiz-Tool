// Tab Packet Editor, diturunkan dari Advanced Packet Editor (AppSec Labs), GPL v3.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using MuizTool.Network;

namespace RFTool;

public sealed partial class MainForm
{
    private const int MaxPacketRows = 2000;

    private PacketSession? packetSession;
    private bool packetStarting;
    private readonly ConcurrentQueue<Packet> packetQueue = new();
    private readonly System.Windows.Forms.Timer packetTimer = new() { Interval = 100 };

    private Button packetStartButton = null!;
    private Button packetStopButton = null!;
    private Button packetSendButton = null!;
    private CheckBox packetPauseCheck = null!;
    private CheckBox packetFilterCheck = null!;
    private Label packetStatusLabel = null!;
    private DataGridView packetGrid = null!;
    private DataGridView packetFilterGrid = null!;
    private TextBox packetHexBox = null!;
    private TextBox packetSocketBox = null!;
    private NumericUpDown packetTimesInput = null!;

    private void BuildTab7(TabPage tab)
    {
        var host = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = BackColorMain };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            MinimumSize = new Size(600, 420)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 20));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        host.Controls.Add(layout);
        tab.Controls.Add(host);

        // TOOLBAR
        packetStartButton = PacketButton("MULAI", StartPacketEditor);
        packetStopButton = PacketButton("HENTIKAN", () => StopPacketEditor("Stopped"));
        var clear = PacketButton("Bersihkan", () => packetGrid.Rows.Clear());
        packetPauseCheck = new CheckBox { Text = "Jeda Layar", AutoSize = true };
        packetStatusLabel = new Label { Text = "Status: -", AutoSize = true, ForeColor = ForeColorDim };
        layout.Controls.Add(PacketBar(packetStartButton, packetStopButton, clear,
            packetPauseCheck, packetStatusLabel));

        // DAFTAR PAKET
        packetGrid = PacketGrid("Waktu", "Fungsi", "ID Socket", "Panjang", "Isi Paket (hex)");
        packetGrid.ReadOnly = true;
        packetGrid.Columns[4].FillWeight = 400;
        packetGrid.CellClick += (_, e) =>
        {
            if (e.RowIndex < 0 || packetGrid.Rows[e.RowIndex].Tag is not Packet packet)
                return;
            packetHexBox.Text = BitConverter.ToString(packet.Data).Replace('-', ' ');
            packetSocketBox.Text = packet.Socket.ToString("X");
        };
        layout.Controls.Add(packetGrid);

        // EDIT & KIRIM ULANG
        packetHexBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 9F),
            BackColor = BackColorInput,
            ForeColor = ForeColorMain
        };
        layout.Controls.Add(packetHexBox);

        packetSocketBox = new TextBox { Width = 70, BackColor = BackColorInput, ForeColor = ForeColorMain };
        packetTimesInput = new NumericUpDown
        {
            Width = 70, Minimum = 1, Maximum = 1000,
            BackColor = BackColorInput, ForeColor = ForeColorMain
        };
        packetSendButton = PacketButton("Kirim Ulang", SendPacket);
        packetFilterCheck = new CheckBox { Text = "Pakai Daftar Ganti di Bawah", AutoSize = true };
        packetFilterCheck.CheckedChanged += (_, _) => ApplyPacketFilters();
        layout.Controls.Add(PacketBar(
            new Label { Text = "ID Socket (hex)", AutoSize = true }, packetSocketBox,
            new Label { Text = "Ulangi", AutoSize = true }, packetTimesInput,
            packetSendButton, packetFilterCheck));

        // FILTER
        packetFilterGrid = PacketGrid("Cari (hex)", "Ganti Jadi (hex, panjang sama)");
        packetFilterGrid.AllowUserToAddRows = true;
        packetFilterGrid.AllowUserToDeleteRows = true;
        layout.Controls.Add(packetFilterGrid);

        packetTimer.Tick += (_, _) => ShowQueuedPackets();
        UpdatePacketEditorControls();
    }

    // Target selalu mengikuti proses yang di-attach di Muiz Tool.
    private async void StartPacketEditor()
    {
        if (!IsAttached() || selectedProcess == null || packetSession != null)
            return;

        var process = selectedProcess;
        var session = new PacketSession();
        session.PacketReceived += packet =>
        {
            if (packetQueue.Count < MaxPacketRows)
                packetQueue.Enqueue(packet);
        };
        session.Closed += reason =>
        {
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(() =>
                {
                    if (packetSession == session)
                        StopPacketEditor(reason);
                });
        };

        packetSession = session;
        packetStarting = true;
        SetPacketStatus("Menyiapkan modul jaringan...", ForeColorDim);
        UpdatePacketEditorControls();

        try
        {
            await Task.Run(() => session.Start(process));

            if (packetSession != session)
            {
                session.Stop(); // Sudah di-detach saat proses pemuatan.
                return;
            }

            packetStarting = false;
            packetTimer.Start();
            SetPacketStatus("Running", Color.LightGreen);
            ApplyPacketFilters();
        }
        catch (Exception ex)
        {
            if (packetSession == session)
            {
                packetSession = null;
                SetPacketStatus(ex.Message, Color.OrangeRed);
            }
        }
        finally
        {
            packetStarting = false;
            UpdatePacketEditorControls();
        }
    }

    private void StopPacketEditor(string status = "Stopped")
    {
        PacketSession? session = packetSession;
        if (session == null)
            return;

        packetSession = null;
        // Saat masih memuat, StartPacketEditor yang menghentikan sesi setelah selesai,
        // supaya DLL sempat di-unload dengan benar.
        if (!packetStarting)
            session.Stop();
        packetTimer.Stop();
        packetQueue.Clear();
        SetPacketStatus(status, ForeColorDim);
        UpdatePacketEditorControls();
    }

    private void ShowQueuedPackets()
    {
        for (int i = 0; i < 100 && packetQueue.TryDequeue(out Packet? packet); i++)
        {
            if (packetPauseCheck.Checked)
                continue;

            if (packetGrid.Rows.Count >= MaxPacketRows)
                packetGrid.Rows.RemoveAt(0);

            string name = packet.Function switch
            {
                1 => "WSASend", 2 => "WSARecv", 3 => "send", 4 => "recv",
                5 => "WSASendTo", 6 => "WSARecvFrom", 7 => "sendto", 8 => "recvfrom",
                _ => "disconnect"
            };
            string hex = BitConverter.ToString(packet.Data, 0, Math.Min(packet.Data.Length, 64))
                .Replace('-', ' ');

            int row = packetGrid.Rows.Add(packet.Time.ToString("HH:mm:ss.fff"), name,
                packet.Socket.ToString("X"), packet.Data.Length, hex);
            packetGrid.Rows[row].Tag = packet;
            if (packet.Changed)
                packetGrid.Rows[row].DefaultCellStyle.ForeColor = Color.LightGreen;
        }
    }

    private void SendPacket()
    {
        if (packetSession == null)
            return;

        if (!TryParseHex(packetHexBox.Text, out byte[] data) ||
            !int.TryParse(packetSocketBox.Text, System.Globalization.NumberStyles.HexNumber,
                null, out int socket))
        {
            SetPacketStatus("Hex atau socket tidak valid.", Color.OrangeRed);
            return;
        }

        for (int i = 0; i < (int)packetTimesInput.Value; i++)
            packetSession.Inject(socket, data);

        SetPacketStatus($"Terkirim {packetTimesInput.Value}x", Color.LightGreen);
    }

    private void ApplyPacketFilters()
    {
        var rules = new List<FilterRule>();

        if (packetFilterCheck.Checked)
        {
            packetFilterGrid.EndEdit();

            foreach (DataGridViewRow row in packetFilterGrid.Rows)
            {
                string find = Convert.ToString(row.Cells[0].Value) ?? "";
                string replace = Convert.ToString(row.Cells[1].Value) ?? "";
                if (row.IsNewRow || find.Length + replace.Length == 0)
                    continue;

                if (!TryParseHex(find, out byte[] a) || !TryParseHex(replace, out byte[] b) ||
                    a.Length != b.Length)
                {
                    packetFilterCheck.Checked = false;
                    SetPacketStatus("Filter tidak valid.", Color.OrangeRed);
                    return;
                }
                rules.Add(new FilterRule(a, b));
            }
        }

        // Tabel dikunci selama filter aktif.
        packetFilterGrid.Enabled = !packetFilterCheck.Checked;

        if (packetSession != null && !packetStarting)
            packetSession.SetFilters(rules.ToArray());
    }

    private static bool TryParseHex(string text, out byte[] data)
    {
        string hex = new(text.Where(c => !char.IsWhiteSpace(c)).ToArray());
        data = Array.Empty<byte>();
        if (hex.Length == 0 || hex.Length % 2 != 0 || !hex.All(Uri.IsHexDigit))
            return false;
        data = Convert.FromHexString(hex);
        return true;
    }

    private void UpdatePacketEditorControls()
    {
        if (packetStartButton == null)
            return;

        bool active = packetSession != null;
        packetStartButton.Enabled = !active && !packetStarting && IsAttached();
        packetStopButton.Enabled = active && !packetStarting;
        packetSendButton.Enabled = active && !packetStarting;
    }

    private void SetPacketStatus(string text, Color color)
    {
        packetStatusLabel.Text = "Status: " + text;
        packetStatusLabel.ForeColor = color;
    }

    private static FlowLayoutPanel PacketBar(params Control[] controls)
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ForeColor = ForeColorMain };
        bar.Controls.AddRange(controls);
        return bar;
    }

    private static Button PacketButton(string text, Action click)
    {
        var button = new Button
        {
            Text = text,
            Size = new Size(75, 27),
            FlatStyle = FlatStyle.Flat,
            BackColor = BackColorInput,
            ForeColor = ForeColorMain
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => click();
        return button;
    }

    private static DataGridView PacketGrid(params string[] columns)
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = BackColorInput,
            DefaultCellStyle = { BackColor = BackColorInput, ForeColor = ForeColorMain }
        };
        foreach (string column in columns)
            grid.Columns.Add(column, column);
        return grid;
    }
}
