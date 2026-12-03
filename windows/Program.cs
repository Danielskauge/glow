using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Glow
{
    static class Program
    {
        const string ShowSettingsEvent = @"Local\Glow-show-settings";

        [STAThread]
        static void Main(string[] args)
        {
            // Opened from Downloads (or anywhere else): install a copy and hand over to it.
            if (Installer.RelaunchFromInstallLocation()) return;
            bool firstRun = Array.IndexOf(args, "--first-run") >= 0;

            using (var mutex = new Mutex(true, @"Local\Glow-single-instance", out bool first))
            {
                if (!first)
                {
                    // Already running (e.g. started again from the Start menu): open its settings instead.
                    if (EventWaitHandle.TryOpenExisting(ShowSettingsEvent, out var ev)) ev.Set();
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var app = new GlowApp();
                var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEvent);
                new Thread(() => { while (show.WaitOne()) app.ShowSettingsFromAnyThread(); }) { IsBackground = true }.Start();
                if (firstRun) app.ShowSettingsFromAnyThread();  // so a new user sees that it's running
                Application.Run(app);
            }
        }
    }

    sealed class GlowApp : ApplicationContext
    {
        readonly Settings settings = Settings.Load();
        readonly NotifyIcon tray;
        readonly ToolStripMenuItem statusItem;
        readonly ToolStripMenuItem enabledItem;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 15000 };
        readonly System.Windows.Forms.Timer previewTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        readonly Control invoker = new Control();
        readonly EventHandler displayChanged;
        readonly PowerModeChangedEventHandler powerChanged;
        readonly SessionSwitchEventHandler sessionSwitched;
        bool previewing;
        SettingsForm form;

        public static readonly Icon AppIcon = MakeIcon();

        public GlowApp()
        {
            invoker.CreateControl();

            statusItem = new ToolStripMenuItem { Enabled = false };
            enabledItem = new ToolStripMenuItem("Enabled", null, (s, e) =>
            {
                settings.Enabled = !settings.Enabled;
                settings.Save();
                Update();
            });
            var menu = new ContextMenuStrip();
            menu.Items.Add(statusItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(enabledItem);
            menu.Items.Add("Settings…", null, (s, e) => ShowSettings());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit Glow", null, (s, e) => ExitThread());
            menu.Opening += (s, e) =>
            {
                enabledItem.Checked = settings.Enabled;
                statusItem.Text = StatusText();
            };

            tray = new NotifyIcon { Icon = AppIcon, ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };

            // Re-apply regularly: keeps the fade moving and undoes resets by Windows or games.
            timer.Tick += (s, e) => Update();
            timer.Start();
            previewTimer.Tick += (s, e) => { previewTimer.Stop(); previewing = false; Update(); };

            displayChanged = (s, e) => Later(Update);
            powerChanged = (s, e) => Later(Update);
            sessionSwitched = (s, e) => Later(Update);
            SystemEvents.DisplaySettingsChanged += displayChanged;
            SystemEvents.PowerModeChanged += powerChanged;
            SystemEvents.SessionSwitch += sessionSwitched;

            Update();
        }

        void Later(Action a)
        {
            if (invoker.IsHandleCreated) invoker.BeginInvoke(a);
        }

        public void ShowSettingsFromAnyThread() => Later(ShowSettings);

        double CurrentLevel()
        {
            if (previewing) return settings.Strength;
            if (!settings.Enabled) return 0;
            Schedule.Phase(DateTime.Now, settings, out double progress);
            return progress * settings.Strength;
        }

        void Update()
        {
            Gamma.Apply(CurrentLevel());
            string text = "Glow — " + StatusText();
            tray.Text = text.Length > 63 ? text.Substring(0, 63) : text;
        }

        string StatusText()
        {
            if (!settings.Enabled) return "Disabled";
            switch (Schedule.Phase(DateTime.Now, settings, out double p))
            {
                case PhaseKind.Fading: return $"Fading {(int)(p * 100)}%, full at {Schedule.Format(settings.FullAt)}";
                case PhaseKind.Full: return $"Full strength until {Schedule.Format(settings.Morning)}";
                default: return $"Normal, fade starts at {Schedule.Format(settings.FadeStart)}";
            }
        }

        void ShowSettings()
        {
            if (form == null || form.IsDisposed)
            {
                form = new SettingsForm(settings,
                    onChange: () => { settings.Save(); Update(); },
                    onStrengthChange: () =>
                    {
                        // Show full strength briefly while the slider moves.
                        previewing = true;
                        previewTimer.Stop();
                        previewTimer.Start();
                        Update();
                    });
            }
            form.Show();
            form.WindowState = FormWindowState.Normal;
            form.Activate();
        }

        protected override void ExitThreadCore()
        {
            timer.Stop();
            SystemEvents.DisplaySettingsChanged -= displayChanged;
            SystemEvents.PowerModeChanged -= powerChanged;
            SystemEvents.SessionSwitch -= sessionSwitched;
            Gamma.Apply(0);  // Windows does not reset the ramp for us
            tray.Visible = false;
            tray.Dispose();
            base.ExitThreadCore();
        }

        static Icon MakeIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            using (var path = new GraphicsPath())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                path.AddEllipse(3, 3, 26, 26);
                using (var brush = new PathGradientBrush(path)
                {
                    CenterPoint = new PointF(12, 12),
                    CenterColor = Color.FromArgb(255, 179, 71),
                    SurroundColors = new[] { Color.FromArgb(255, 90, 42) },
                })
                {
                    g.FillPath(brush, path);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
