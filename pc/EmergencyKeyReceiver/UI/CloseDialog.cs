using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
        internal enum CloseChoice { Cancel, Minimize, Exit }

    internal static class CloseDialog
    {
        internal static CloseChoice Show(Form owner)
        {
            using (var f = new Form())
            {
                f.Text = "关闭 PCEK";
                f.FormBorderStyle = FormBorderStyle.None;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ShowInTaskbar = false;
                f.BackColor = Palette.Ink;
                f.ForeColor = Palette.Text;
                f.ClientSize = new Size(380, 210);
                f.AutoScaleMode = AutoScaleMode.None;
                f.Padding = new Padding(22, 18, 22, 18);
                f.Paint += delegate(object s, PaintEventArgs e)
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var path = RoundedPanel.RoundPath(
                        new Rectangle(0, 0, f.Width - 1, f.Height - 1), 14))
                    using (var pen = new Pen(Palette.Hairline))
                        e.Graphics.DrawPath(pen, path);
                };

                var title = new Label
                {
                    Text = "关闭 PCEK 接收器",
                    Font = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold),
                    ForeColor = Palette.Text,
                    AutoSize = true,
                    Location = new Point(22, 20)
                };
                var text = new Label
                {
                    Text = "最小化到任务栏继续接收，还是完全退出程序？",
                    Font = new Font("Microsoft YaHei UI", 9.5f),
                    ForeColor = Palette.Muted,
                    AutoSize = false,
                    Location = new Point(22, 62),
                    Size = new Size(330, 44)
                };
                f.Controls.Add(title);
                f.Controls.Add(text);

                var row = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    Location = new Point(22, 142),
                    Size = new Size(336, 44),
                    BackColor = Palette.Ink
                };
                var minimize = new RoundedButton
                {
                    Text = "最小化",
                    Width = 112,
                    Height = 38,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Palette.Accent,
                    ForeColor = Palette.AccentInk,
                    Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold),
                    DialogResult = DialogResult.OK
                };
                minimize.FlatAppearance.BorderSize = 0;
                var exit = new RoundedButton
                {
                    Text = "退出程序",
                    Width = 104,
                    Height = 38,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Palette.Raised,
                    ForeColor = Palette.Error,
                    Font = new Font("Microsoft YaHei UI", 9f),
                    DialogResult = DialogResult.Yes,
                    Margin = new Padding(8, 0, 0, 0)
                };
                exit.FlatAppearance.BorderColor = Palette.Hairline;
                var cancel = new RoundedButton
                {
                    Text = "取消",
                    Width = 80,
                    Height = 38,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Palette.Raised,
                    ForeColor = Palette.Text,
                    Font = new Font("Microsoft YaHei UI", 9f),
                    DialogResult = DialogResult.Cancel,
                    Margin = new Padding(8, 0, 0, 0)
                };
                cancel.FlatAppearance.BorderColor = Palette.Hairline;
                row.Controls.Add(minimize);
                row.Controls.Add(exit);
                row.Controls.Add(cancel);
                f.Controls.Add(row);

                f.CreateControl();
                DpiUtil.Scale(f, DpiUtil.Factor(f));
                WindowStyle.ApplyRoundRegion(f);
                var result = f.ShowDialog(owner);
                if (result == DialogResult.Yes) return CloseChoice.Exit;
                if (result == DialogResult.OK) return CloseChoice.Minimize;
                return CloseChoice.Cancel;
            }
        }
    }
}
