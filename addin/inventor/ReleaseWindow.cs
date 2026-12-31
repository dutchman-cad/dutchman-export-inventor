using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Dutchman.Export.Inv
{
    /// <summary>Interactive commands only. The worker never calls this window or Inventor.</summary>
    internal sealed class ReleaseWindow : Form
    {
        private readonly NewVersionCheck _check;
        private readonly Label _notice;
        private readonly Button _release;
        private readonly Timer _refresh;
        private ReleaseNotice _shown;

        public ReleaseWindow(NewVersionCheck check, string result)
        {
            _check = check;
            bool about = result == null;
            Text = about ? "About Dutchman Export" : "Export to SolidCraft";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(560, 360);
            Size = new Size(720, about ? 460 : 540);
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.Dpi;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 4 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            string text = about ? "Dutchman Export " + AddinInfo.Version + "\r\nApache-2.0\r\n" + AddinInfo.ProjectPage +
                "\r\n\r\n" + AddinInfo.Credits + "\r\n\r\nYour designs never leave this computer. " + AddinInfo.Privacy : result.Replace("\r\n", "\n").Replace("\n", "\r\n");  // a text box breaks lines only at CR LF
            var body = new TextBox { Text = text, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = SystemColors.Control };
            layout.Controls.Add(body, 0, 0);
            if (about)
            {
                var enabled = new CheckBox { Text = "Ask GitHub for the newest release at most once a day", AutoSize = true,
                    Checked = _check.Enabled, Margin = new Padding(0, 12, 0, 8) };
                enabled.CheckedChanged += delegate
                {
                    if (!_check.SetEnabled(enabled.Checked))
                        MessageBox.Show(this, "The new-version preference could not be saved. It applies until Inventor closes; check that your settings folder is writable.", Text);
                    if (enabled.Checked) _check.Start();
                    RefreshNotice();
                };
                layout.Controls.Add(enabled, 0, 1);
            }
            _notice = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 8) };
            layout.Controls.Add(_notice, 0, 2);
            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.OK };
            buttons.Controls.Add(close);
            AcceptButton = close;
            CancelButton = close;
            _release = new Button { Text = "Open release page", AutoSize = true };
            _release.Click += delegate
            {
                ReleaseNotice notice = _shown;
                if (notice == null) return;
                try { Process.Start(new ProcessStartInfo(notice.Page) { UseShellExecute = true }); }
                catch (Exception) { MessageBox.Show(this, "The release page could not be opened.\r\n" + notice.Page, Text); }
            };
            buttons.Controls.Add(_release);
            layout.Controls.Add(buttons, 0, 3);
            _refresh = new Timer { Interval = 250 };
            _refresh.Tick += delegate { RefreshNotice(); };
            RefreshNotice();
            _refresh.Start();
        }

        private void RefreshNotice()
        {
            _shown = _check.Notice();
            _notice.Text = _shown == null ? "" : _shown.Line(_check.Installed);
            _release.Visible = _shown != null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _refresh != null) _refresh.Dispose();
            base.Dispose(disposing);
        }
    }
}
