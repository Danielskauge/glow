using System;
using System.Drawing;
using System.Windows.Forms;

namespace Glow
{
    sealed class SettingsForm : Form
    {
        readonly Settings settings;
        readonly Action onChange;
        readonly Label orderWarning;
        readonly Panel swatch;
        readonly Label strengthLabel;

        public SettingsForm(Settings settings, Action onChange, Action onStrengthChange)
        {
            this.settings = settings;
            this.onChange = onChange;

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            Text = "Glow Settings";
            Icon = GlowApp.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(16);

            var table = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            Header(table, "Schedule");
            TimeRow(table, "Start fading at", settings.FadeStart, v => settings.FadeStart = v);
            TimeRow(table, "Full strength by", settings.FullAt, v => settings.FullAt = v);
            TimeRow(table, "Back to normal at", settings.Morning, v => settings.Morning = v);
            orderWarning = new Label
            {
                Text = "Times should go in order: start → full → back to normal.",
                ForeColor = Color.Firebrick,
                AutoSize = true,
                Margin = new Padding(3, 0, 3, 6),
            };
            table.Controls.Add(orderWarning);
            table.SetColumnSpan(orderWarning, 2);

            Header(table, "Strength at night");
            var slider = new TrackBar
            {
                Minimum = 10,
                Maximum = 100,
                TickStyle = TickStyle.None,
                Width = 240,
                Value = (int)Math.Round(Math.Min(Math.Max(settings.Strength, 0.1), 1) * 100),
            };
            var sliderRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            sliderRow.Controls.Add(new Label { Text = "Warm", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 8, 0, 0) });
            sliderRow.Controls.Add(slider);
            sliderRow.Controls.Add(new Label { Text = "Red", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0, 8, 3, 0) });
            table.Controls.Add(sliderRow);
            table.SetColumnSpan(sliderRow, 2);

            swatch = new Panel { Width = 36, Height = 18, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(6, 3, 6, 3) };
            strengthLabel = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0, 4, 3, 3) };
            var swatchRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 6) };
            swatchRow.Controls.Add(swatch);
            swatchRow.Controls.Add(strengthLabel);
            table.Controls.Add(swatchRow);
            table.SetColumnSpan(swatchRow, 2);

            slider.ValueChanged += (s, e) =>
            {
                settings.Strength = slider.Value / 100.0;
                RefreshState();
                onChange();
                onStrengthChange();
            };

            if (!Gamma.DeepRedUnlocked)
            {
                var unlockRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 6) };
                var note = new Label
                {
                    Text = "Windows limits strong tints until deep red is unlocked.",
                    AutoSize = true,
                    ForeColor = SystemColors.GrayText,
                    Margin = new Padding(3, 7, 6, 3),
                };
                var unlock = new Button { Text = "Unlock deep red…", AutoSize = true };
                unlock.Click += (s, e) =>
                {
                    if (Gamma.UnlockDeepRed())
                    {
                        note.Text = "Done. Sign out and back in to use deep red.";
                        unlock.Visible = false;
                    }
                };
                unlockRow.Controls.Add(note);
                unlockRow.Controls.Add(unlock);
                table.Controls.Add(unlockRow);
                table.SetColumnSpan(unlockRow, 2);
            }

            var login = new CheckBox { Text = "Launch at login", AutoSize = true, Checked = Startup.Enabled, Margin = new Padding(3, 10, 3, 3) };
            login.CheckedChanged += (s, e) => Startup.Enabled = login.Checked;
            table.Controls.Add(login);
            table.SetColumnSpan(login, 2);

            Controls.Add(table);
            ResumeLayout(true);
            RefreshState();
        }

        static void Header(TableLayoutPanel table, string text)
        {
            var label = new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold),
                Margin = new Padding(3, 8, 3, 6),
            };
            table.Controls.Add(label);
            table.SetColumnSpan(label, 2);
        }

        void TimeRow(TableLayoutPanel table, string text, int minutes, Action<int> set)
        {
            var label = new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 24, 6) };
            var picker = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "HH:mm",
                ShowUpDown = true,
                Width = 80,
                Value = DateTime.Today.AddMinutes(minutes),
                Anchor = AnchorStyles.Right,
            };
            picker.ValueChanged += (s, e) =>
            {
                set(picker.Value.Hour * 60 + picker.Value.Minute);
                RefreshState();
                onChange();
            };
            table.Controls.Add(label);
            table.Controls.Add(picker);
        }

        void RefreshState()
        {
            orderWarning.Visible = !Schedule.IsValid(settings);
            var (r, g, b) = Tint.Rgb(settings.Strength);
            swatch.BackColor = Color.FromArgb((int)(r * 255), (int)(g * 255), (int)(b * 255));
            strengthLabel.Text = "White becomes this · " + Tint.Label(settings.Strength);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Closing the window just hides it; Glow keeps running in the tray.
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }
    }
}
