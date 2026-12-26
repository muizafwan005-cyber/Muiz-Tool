using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using RFTool.RFClicker;

namespace RFTool;

public sealed partial class MainForm
{
    // =====================================================
    // TAB 6 - RF CLICKER
    // Port dari RFClicker.exe (kredit asli: cypto [Critical])
    // =====================================================

    private const int RFClickerSlots = 4;
    private const int RFClickerMaxDelay = 86400000; // 24 jam

    private readonly RFClickerEngine rfClickerEngine = new();
    private readonly KeyboardRecorder rfClickerRecorder = new();
    private readonly List<MacroStep> rfClickerRecorded = new();
    private readonly TextBox[] rfClickerKeyBoxes = new TextBox[RFClickerSlots];
    private readonly NumericUpDown[] rfClickerDelayInputs = new NumericUpDown[RFClickerSlots];
    private readonly int[] rfClickerKeys = new int[RFClickerSlots];

    private CheckBox rfClickerRecordedOnly = null!;
    private GroupBox rfClickerKeyGroup = null!;
    private DataGridView rfClickerGrid = null!;
    private TextBox rfClickerReplaceBox = null!;
    private Button rfClickerRecordButton = null!;
    private Button rfClickerClearButton = null!;
    private Button rfClickerStartButton = null!;
    private Button rfClickerStopButton = null!;
    private Label rfClickerStatusLabel = null!;

    private bool rfClickerRecording;
    private bool rfClickerPlayingRecorded;
    private long rfClickerLastKeyTime;

    private void BuildTab6(TabPage tab)
    {
        var root = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = BackColorMain
        };
        tab.Controls.Add(root);

        // EMPAT TOMBOL STANDAR
        rfClickerKeyGroup = NewRFClickerGroup("Key (Non Movement)", 8, 8, 290, 185);
        root.Controls.Add(rfClickerKeyGroup);

        rfClickerKeyGroup.Controls.Add(new Label
        {
            Text = "Delay (ms)",
            Location = new Point(145, 20),
            AutoSize = true
        });

        for (int i = 0; i < RFClickerSlots; i++)
        {
            int slot = i;
            int y = 42 + slot * 34;

            var keyBox = NewRFClickerKeyBox(key =>
            {
                rfClickerKeys[slot] = key;
                rfClickerKeyBoxes[slot].Text = RFClickerKeyName(key);
            });
            keyBox.Location = new Point(10, y);
            rfClickerKeyBoxes[slot] = keyBox;
            rfClickerKeyGroup.Controls.Add(keyBox);

            var clear = NewRFClickerButton("Clear", 90, y - 1, 48);
            clear.Click += (_, _) =>
            {
                rfClickerKeys[slot] = 0;
                keyBox.Clear();
            };
            rfClickerKeyGroup.Controls.Add(clear);

            var delay = new NumericUpDown
            {
                Location = new Point(145, y),
                Width = 135,
                Minimum = 0,
                Maximum = RFClickerMaxDelay,
                BackColor = BackColorInput,
                ForeColor = ForeColorMain
            };
            rfClickerDelayInputs[slot] = delay;
            rfClickerKeyGroup.Controls.Add(delay);
        }

        // START / STOP
        rfClickerStopButton = NewRFClickerButton("STOP", 8, 203, 140);
        rfClickerStopButton.Height = 35;
        rfClickerStopButton.Click += (_, _) => StopRFClicker();
        root.Controls.Add(rfClickerStopButton);

        rfClickerStartButton = NewRFClickerButton("START", 158, 203, 140);
        rfClickerStartButton.Height = 35;
        rfClickerStartButton.Click += (_, _) => StartRFClicker();
        root.Controls.Add(rfClickerStartButton);

        rfClickerStatusLabel = new Label
        {
            Text = "Status: Ready",
            Location = new Point(8, 246),
            Size = new Size(290, 40),
            ForeColor = ForeColorDim
        };
        root.Controls.Add(rfClickerStatusLabel);

        root.Controls.Add(new Label
        {
            Text = "RF Clicker asli: cypto [Critical]",
            Location = new Point(8, 290),
            AutoSize = true,
            ForeColor = ForeColorDim
        });

        // MACRO REKAMAN
        var macroGroup = NewRFClickerGroup("Recorded Macro", 308, 8, 290, 370);
        root.Controls.Add(macroGroup);

        rfClickerRecordButton = NewRFClickerButton("Record", 10, 22, 85);
        rfClickerRecordButton.Click += (_, _) => ToggleRFClickerRecording();
        macroGroup.Controls.Add(rfClickerRecordButton);

        rfClickerClearButton = NewRFClickerButton("Clear", 100, 22, 60);
        rfClickerClearButton.Click += (_, _) => ClearRFClickerMacro();
        macroGroup.Controls.Add(rfClickerClearButton);

        rfClickerRecordedOnly = new CheckBox
        {
            Text = "Recorded Only",
            Location = new Point(170, 26),
            AutoSize = true
        };
        macroGroup.Controls.Add(rfClickerRecordedOnly);

        rfClickerGrid = new DataGridView
        {
            Location = new Point(10, 57),
            Size = new Size(270, 265),
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = BackColorInput,
            BorderStyle = BorderStyle.None,
            DefaultCellStyle = { BackColor = BackColorInput, ForeColor = ForeColorMain }
        };
        rfClickerGrid.Columns.Add("Value", "Tombol / ms");
        rfClickerGrid.Columns.Add("Type", "Jenis");
        rfClickerGrid.Columns[1].ReadOnly = true;
        foreach (DataGridViewColumn column in rfClickerGrid.Columns)
            column.SortMode = DataGridViewColumnSortMode.NotSortable;

        // Hanya baris jeda yang bisa diketik langsung.
        rfClickerGrid.CellBeginEdit += (_, e) =>
            e.Cancel = rfClickerEngine.IsRunning || rfClickerRecording ||
                       !rfClickerRecorded[e.RowIndex].IsDelay;

        rfClickerGrid.CellEndEdit += (_, e) =>
        {
            MacroStep step = rfClickerRecorded[e.RowIndex];
            var cell = rfClickerGrid[e.ColumnIndex, e.RowIndex];

            if (int.TryParse(Convert.ToString(cell.Value), out int ms) &&
                ms >= 0 && ms <= RFClickerMaxDelay)
                step.Value = ms;

            cell.Value = step.Value.ToString();
        };

        rfClickerGrid.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Delete || rfClickerEngine.IsRunning || rfClickerRecording)
                return;

            foreach (int index in rfClickerGrid.SelectedRows
                         .Cast<DataGridViewRow>()
                         .Select(row => row.Index)
                         .OrderByDescending(index => index)
                         .ToList())
            {
                rfClickerRecorded.RemoveAt(index);
                rfClickerGrid.Rows.RemoveAt(index);
            }

            e.Handled = true;
            UpdateRFClickerControls();
        };
        macroGroup.Controls.Add(rfClickerGrid);

        macroGroup.Controls.Add(new Label
        {
            Text = "Ganti tombol baris terpilih:",
            Location = new Point(10, 337),
            AutoSize = true
        });

        rfClickerReplaceBox = NewRFClickerKeyBox(key =>
        {
            int row = rfClickerGrid.CurrentRow?.Index ?? -1;

            if (row < 0 || rfClickerRecorded[row].IsDelay)
                return;

            rfClickerRecorded[row].Value = key;
            rfClickerGrid[0, row].Value = RFClickerKeyName(key);
        });
        rfClickerReplaceBox.Location = new Point(205, 334);
        macroGroup.Controls.Add(rfClickerReplaceBox);

        // EVENT (dari thread lain dikembalikan ke UI thread)
        rfClickerRecorder.KeyPressed += OnRFClickerKeyRecorded;

        rfClickerEngine.StepStarted += (sequence, step) => RunOnRFClickerUi(() =>
        {
            // Macro rekaman selalu sequence pertama.
            if (!rfClickerPlayingRecorded || sequence != 0 ||
                step >= rfClickerGrid.Rows.Count)
                return;

            rfClickerGrid.ClearSelection();
            rfClickerGrid.Rows[step].Selected = true;
        });

        rfClickerEngine.TargetLost += () => RunOnRFClickerUi(() =>
        {
            StopRFClicker();
            SetRFClickerStatus("Jendela target ditutup.", Color.OrangeRed);
        });

        UpdateRFClickerControls();
    }

    // Dipanggil MainForm setiap kali attach / detach.
    private void UpdateRFClickerButtons()
    {
        UpdateRFClickerControls();
    }

    // =====================================================
    // START / STOP
    // =====================================================

    private void StartRFClicker()
    {
        if (rfClickerRecording)
        {
            SetRFClickerStatus("Stop rekaman dulu.", Color.OrangeRed);
            return;
        }

        if (!IsAttached() || selectedProcess == null || selectedProcess.HasExited)
        {
            SetRFClickerStatus("Attach RF Online terlebih dahulu.", Color.OrangeRed);
            return;
        }

        selectedProcess.Refresh();
        IntPtr target = selectedProcess.MainWindowHandle;

        var sequences = new List<IReadOnlyList<MacroStep>>();
        rfClickerPlayingRecorded = rfClickerRecorded.Count > 0;

        if (rfClickerPlayingRecorded)
            sequences.Add(rfClickerRecorded);

        if (!rfClickerRecordedOnly.Checked)
        {
            for (int i = 0; i < RFClickerSlots; i++)
            {
                int delay = (int)rfClickerDelayInputs[i].Value;

                if (rfClickerKeys[i] != 0 && delay > 0)
                {
                    sequences.Add(new[]
                    {
                        MacroStep.Key(rfClickerKeys[i]),
                        MacroStep.Delay(delay)
                    });
                }
            }
        }

        try
        {
            rfClickerEngine.Start(target, sequences);
            SetRFClickerStatus($"Running → {selectedProcess.ProcessName} ({selectedProcess.Id})", Color.LightGreen);
        }
        catch (InvalidOperationException ex)
        {
            SetRFClickerStatus(ex.Message, Color.OrangeRed);
        }

        UpdateRFClickerControls();
    }

    // Menghentikan macro dan rekaman.
    private void StopRFClicker()
    {
        rfClickerEngine.Stop();
        StopRFClickerRecording();
        SetRFClickerStatus("Stopped", ForeColorDim);
        UpdateRFClickerControls();
    }

    // =====================================================
    // REKAM MACRO
    // =====================================================

    private void ToggleRFClickerRecording()
    {
        if (rfClickerRecording)
        {
            StopRFClickerRecording();
            SetRFClickerStatus("Rekaman selesai.", ForeColorDim);
        }
        else
        {
            try
            {
                rfClickerRecorder.Start();
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                SetRFClickerStatus(ex.Message, Color.OrangeRed);
                return;
            }

            rfClickerRecording = true;
            rfClickerLastKeyTime = Environment.TickCount64;
            rfClickerRecordButton.Text = "Stop Rec";
            SetRFClickerStatus("Merekam tombol...", Color.LightGreen);
        }

        // Pindahkan fokus agar Space/Enter tidak menekan tombol Record lagi.
        rfClickerGrid.Focus();
        UpdateRFClickerControls();
    }

    private void StopRFClickerRecording()
    {
        if (!rfClickerRecording)
            return;

        rfClickerRecorder.Stop();
        rfClickerRecording = false;
        rfClickerRecordButton.Text = "Record";

        // Jeda 1 detik sebelum macro diulang (sama seperti aslinya).
        AddRFClickerStep(MacroStep.Delay(1000));
    }

    private void OnRFClickerKeyRecorded(int key)
    {
        long now = Environment.TickCount64;
        AddRFClickerStep(MacroStep.Delay(
            (int)Math.Min(now - rfClickerLastKeyTime, RFClickerMaxDelay)));
        AddRFClickerStep(MacroStep.Key(key));
        rfClickerLastKeyTime = now;
    }

    private void AddRFClickerStep(MacroStep step)
    {
        rfClickerRecorded.Add(step);
        rfClickerGrid.Rows.Add(
            step.IsDelay ? step.Value.ToString() : RFClickerKeyName(step.Value),
            step.IsDelay ? "Delay" : "Keypress");
    }

    private void ClearRFClickerMacro()
    {
        StopRFClickerRecording();
        rfClickerRecorded.Clear();
        rfClickerGrid.Rows.Clear();
        SetRFClickerStatus("Macro dihapus.", ForeColorDim);
        UpdateRFClickerControls();
    }

    // =====================================================
    // HELPER
    // =====================================================

    private void UpdateRFClickerControls()
    {
        // Dipanggil juga saat UI belum selesai dibuat.
        if (rfClickerGrid == null)
            return;

        bool running = rfClickerEngine.IsRunning;

        rfClickerStartButton.Enabled =
            !running && !rfClickerRecording &&
            IsAttached() && selectedProcess is { HasExited: false };
        rfClickerStopButton.Enabled = running;
        rfClickerKeyGroup.Enabled = !running;
        rfClickerRecordedOnly.Enabled = !running;
        rfClickerRecordButton.Enabled = !running;
        rfClickerClearButton.Enabled = !running;
        rfClickerReplaceBox.Enabled = !running && !rfClickerRecording;
    }

    private void SetRFClickerStatus(string text, Color color)
    {
        if (rfClickerStatusLabel == null)
            return;

        rfClickerStatusLabel.Text = $"Status: {text}";
        rfClickerStatusLabel.ForeColor = color;
    }

    private void RunOnRFClickerUi(Action action)
    {
        if (IsHandleCreated && !IsDisposed)
            BeginInvoke(action);
    }

    private static GroupBox NewRFClickerGroup(string text, int x, int y, int width, int height) =>
        new()
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, height),
            ForeColor = ForeColorDim,
            BackColor = BackColorMain
        };

    private static Button NewRFClickerButton(string text, int x, int y, int width)
    {
        var button = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, 27),
            FlatStyle = FlatStyle.Flat,
            BackColor = BackColorInput,
            ForeColor = ForeColorMain
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private static TextBox NewRFClickerKeyBox(Action<int> onKey)
    {
        var box = new TextBox
        {
            Width = 75,
            ReadOnly = true,
            ShortcutsEnabled = false,
            TextAlign = HorizontalAlignment.Center,
            BackColor = BackColorInput,
            ForeColor = ForeColorMain,
            Cursor = Cursors.Hand
        };

        // Tab, panah, dll. jangan dipakai untuk pindah fokus.
        box.PreviewKeyDown += (_, e) => e.IsInputKey = true;
        box.KeyDown += (_, e) =>
        {
            e.SuppressKeyPress = true;
            box.Text = RFClickerKeyName(e.KeyValue);
            onKey(e.KeyValue);
        };
        return box;
    }

    private static string RFClickerKeyName(int key) => (Keys)key switch
    {
        Keys.ControlKey => "CTRL",
        Keys.ShiftKey => "SHIFT",
        Keys.Menu => "ALT",
        Keys.Return => "ENTER",
        Keys.Prior => "PAGEUP",
        Keys.Next => "PAGEDOWN",
        >= Keys.D0 and <= Keys.D9 => ((char)key).ToString(),
        var other => other.ToString().ToUpperInvariant()
    };
}
