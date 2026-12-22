using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace RFTool;

public sealed partial class MainForm
{
    private Panel? modeSelectorPanel;
    private Panel? rfPrivatePanel;
    private ComboBox? rfPrivateProcessCombo;
    private Label? rfPrivateStatus;
    private Process? rfPrivateSelectedProcess;

    private void ShowModeSelector()
    {
        if (IsAttached()) DetachCurrent();
        rfPrivateSelectedProcess?.Dispose();
        rfPrivateSelectedProcess = null;
        if (originTopPanel != null) originTopPanel.Visible = false;
        if (tabs != null) tabs.Visible = false;
        rfPrivatePanel?.Hide();
        modeSelectorPanel?.Dispose();

        modeSelectorPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(15, 16, 20),
            Padding = new Padding(24)
        };

        var heading = new Label
        {
            Text = "MUiz TOOL",
            Dock = DockStyle.Top,
            Height = 64,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 20F, FontStyle.Bold)
        };
        modeSelectorPanel.Controls.Add(heading);

        var subtitle = new Label
        {
            Text = "PILIH WORKSPACE",
            Dock = DockStyle.Top,
            Height = 35,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.FromArgb(160, 166, 180),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        modeSelectorPanel.Controls.Add(subtitle);

        var choices = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(10, 18, 10, 18)
        };
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        choices.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        modeSelectorPanel.Controls.Add(choices);

        choices.Controls.Add(CreateModeCard(
            "RFOrigin.png", "RF ORIGIN", "Fitur Muiz Tool saat ini", Color.FromArgb(255, 139, 25),
            (_, _) => EnterOriginMode()), 0, 0);

        choices.Controls.Add(CreateModeCard(
            "RFPrivate.png", "RF PRIVATE", "Workspace fitur terpisah", Color.FromArgb(35, 145, 255),
            (_, _) => EnterPrivateMode()), 1, 0);

        Controls.Add(modeSelectorPanel);
        modeSelectorPanel.BringToFront();
    }

    private Control CreateModeCard(string imageName, string title, string description, Color accent, EventHandler click)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(12),
            BackColor = Color.FromArgb(28, 30, 37),
            Cursor = Cursors.Hand
        };

        var imagePath = Path.Combine(AppContext.BaseDirectory, "Assets", imageName);
        var picture = new PictureBox
        {
            Size = new Size(250, 250),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.None,
            Cursor = Cursors.Hand
        };
        if (File.Exists(imagePath))
        {
            using var source = Image.FromFile(imagePath);
            picture.Image = new Bitmap(source);
        }

        var titleLabel = new Label
        {
            Text = title,
            Dock = DockStyle.Bottom,
            Height = 42,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = accent,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        var descriptionLabel = new Label
        {
            Text = description,
            Dock = DockStyle.Bottom,
            Height = 34,
            TextAlign = ContentAlignment.TopCenter,
            ForeColor = Color.FromArgb(180, 184, 194),
            Font = new Font("Segoe UI", 8.5F),
            Cursor = Cursors.Hand
        };

        void RaiseClick(object? sender, EventArgs e) => click(sender, e);
        card.Click += RaiseClick;
        picture.Click += RaiseClick;
        titleLabel.Click += RaiseClick;
        descriptionLabel.Click += RaiseClick;
        card.Resize += (_, _) =>
        {
            picture.Location = new Point((card.ClientSize.Width - picture.Width) / 2,
                Math.Max(8, (card.ClientSize.Height - picture.Height - 78) / 2));
        };
        card.Controls.Add(picture);
        card.Controls.Add(descriptionLabel);
        card.Controls.Add(titleLabel);
        picture.Location = new Point((card.ClientSize.Width - picture.Width) / 2, 25);
        return card;
    }

    private void EnterOriginMode()
    {
        modeSelectorPanel?.Hide();
        rfPrivatePanel?.Hide();
        if (originTopPanel != null) originTopPanel.Visible = true;
        if (tabs != null) tabs.Visible = true;
    }

    private void EnterPrivateMode()
    {
        if (IsAttached()) DetachCurrent();
        if (originTopPanel != null) originTopPanel.Visible = false;
        if (tabs != null) tabs.Visible = false;
        modeSelectorPanel?.Hide();

        if (rfPrivatePanel == null || rfPrivatePanel.IsDisposed)
            BuildPrivateWorkspace();
        rfPrivatePanel!.Show();
        rfPrivatePanel.BringToFront();
        RefreshPrivateProcesses();
    }

    private void BuildPrivateWorkspace()
    {
        rfPrivatePanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(18, 22, 31),
            Padding = new Padding(18)
        };

        var back = new Button
        {
            Text = "← PILIH MODE",
            Location = new Point(18, 16),
            Size = new Size(120, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(35, 48, 68),
            ForeColor = Color.White
        };
        back.FlatAppearance.BorderSize = 0;
        back.Click += (_, _) => ShowModeSelector();
        rfPrivatePanel.Controls.Add(back);

        var heading = new Label
        {
            Text = "RF PRIVATE",
            Location = new Point(18, 68),
            Size = new Size(500, 42),
            ForeColor = Color.FromArgb(70, 170, 255),
            Font = new Font("Segoe UI", 20F, FontStyle.Bold)
        };
        rfPrivatePanel.Controls.Add(heading);

        var processLabel = new Label
        {
            Text = "PROCESS",
            Location = new Point(20, 130),
            AutoSize = true,
            ForeColor = Color.Silver
        };
        rfPrivatePanel.Controls.Add(processLabel);

        rfPrivateProcessCombo = new ComboBox
        {
            Location = new Point(20, 153),
            Size = new Size(240, 28),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Color.FromArgb(42, 45, 54),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        rfPrivatePanel.Controls.Add(rfPrivateProcessCombo);

        var refresh = new Button
        {
            Text = "REFRESH",
            Location = new Point(268, 153),
            Size = new Size(78, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(42, 45, 54),
            ForeColor = Color.White
        };
        refresh.FlatAppearance.BorderSize = 0;
        refresh.Click += (_, _) => RefreshPrivateProcesses();
        rfPrivatePanel.Controls.Add(refresh);

        var attach = new Button
        {
            Text = "ATTACH",
            Location = new Point(354, 153),
            Size = new Size(78, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(25, 105, 190),
            ForeColor = Color.White
        };
        attach.FlatAppearance.BorderSize = 0;
        attach.Click += (_, _) => AttachPrivateProcess();
        rfPrivatePanel.Controls.Add(attach);

        rfPrivateStatus = new Label
        {
            Text = "Status: RF Private belum attach",
            Location = new Point(20, 195),
            Size = new Size(500, 24),
            ForeColor = Color.LightGray
        };
        rfPrivatePanel.Controls.Add(rfPrivateStatus);

        var note = new Label
        {
            Text = "Workspace RF Private terpisah. Fitur khusus RF Private akan ditambahkan di area ini; tab RF Origin tidak ditampilkan.",
            Location = new Point(20, 245),
            Size = new Size(560, 60),
            ForeColor = Color.FromArgb(165, 175, 190),
            Font = new Font("Segoe UI", 10F)
        };
        rfPrivatePanel.Controls.Add(note);
        Controls.Add(rfPrivatePanel);
    }

    private void RefreshPrivateProcesses()
    {
        if (rfPrivateProcessCombo == null) return;
        rfPrivateProcessCombo.Items.Clear();
        foreach (var p in Process.GetProcesses().OrderBy(p => p.ProcessName))
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(p.MainWindowTitle))
                    rfPrivateProcessCombo.Items.Add(new PrivateProcessItem(p.Id, p.ProcessName, p.MainWindowTitle));
            }
            catch { }
            finally { p.Dispose(); }
        }
        for (int i = 0; i < rfPrivateProcessCombo.Items.Count; i++)
        {
            if (rfPrivateProcessCombo.Items[i] is PrivateProcessItem item &&
                item.Name.Equals("RF_Online", StringComparison.OrdinalIgnoreCase))
            {
                rfPrivateProcessCombo.SelectedIndex = i;
                break;
            }
        }
    }

    private void AttachPrivateProcess()
    {
        if (rfPrivateProcessCombo?.SelectedItem is not PrivateProcessItem item)
        {
            MessageBox.Show(this, "Pilih process terlebih dahulu.", "RF Private", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            rfPrivateSelectedProcess?.Dispose();
            rfPrivateSelectedProcess = Process.GetProcessById(item.Id);
            rfPrivateStatus!.Text = $"Status: Process dipilih → {item.Name} ({item.Id})";
            MessageBox.Show(this,
                "Process RF Private sudah dipilih. Integrasi memory dan fitur RF Private belum diaktifkan; workspace ini terpisah dari RF Origin.",
                "RF Private", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            rfPrivateStatus!.Text = "Status: Gagal memilih process";
            MessageBox.Show(this, ex.Message, "RF Private", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private sealed class PrivateProcessItem
    {
        public int Id { get; }
        public string Name { get; }
        public string Title { get; }
        public PrivateProcessItem(int id, string name, string title) { Id = id; Name = name; Title = title; }
        public override string ToString() => $"{Name} ({Id})";
    }
}
