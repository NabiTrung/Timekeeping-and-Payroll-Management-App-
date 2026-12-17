using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuanLyChamCong.UI
{
    internal static class UitStyle
    {
        internal static readonly Color Blue = Color.FromArgb(22, 87, 181);
        internal static readonly Color DeepBlue = Color.FromArgb(15, 66, 147);
        internal static readonly Color Ink = Color.FromArgb(20, 43, 76);
        internal static readonly Color Muted = Color.FromArgb(81, 105, 134);
        internal static readonly Color Canvas = Color.FromArgb(241, 246, 253);
        internal static readonly Color Line = Color.FromArgb(220, 230, 243);
        internal static readonly Color InputLine = Color.FromArgb(190, 207, 229);
        internal static readonly Color LightBlue = Color.FromArgb(232, 242, 255);
        internal static readonly Color LightHover = Color.FromArgb(214, 233, 255);
        internal static readonly Font Heading = new("Segoe UI", 14f, FontStyle.Bold);
        internal static readonly Font Value = new("Segoe UI", 12f, FontStyle.Bold);
        internal static readonly Font Input = new("Segoe UI", 10.5f);
        internal static readonly Font Action = new("Segoe UI", 11f, FontStyle.Bold);

        // One shared copy per asset. No file paths relative to the working directory.
        private static readonly Dictionary<string, Image> Images = new();
        internal static Image Art(string name)
        {
            if (!Images.TryGetValue(name, out Image? image))
            {
                using var stream = typeof(UitStyle).Assembly.GetManifestResourceStream($"UIT.{name}.png")
                    ?? throw new InvalidOperationException($"Thiếu tài nguyên UIT: {name}");
                using var source = Image.FromStream(stream);
                Images[name] = image = new Bitmap(source);
            }
            return image;
        }

        internal static PictureBox Logo() => new()
        {
            Image = Art("uit"), SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent, TabStop = false,
            AccessibleName = "Kỷ niệm 20 năm Trường Đại học Công nghệ Thông tin, ĐHQG-HCM"
        };

        internal static Label Label(string text, Font font, Color color,
            ContentAlignment align = ContentAlignment.MiddleLeft) => new()
        {
            Text = text, Font = font, ForeColor = color, TextAlign = align,
            AutoSize = false, AutoEllipsis = true, UseMnemonic = false,
            BackColor = Color.Transparent, Margin = Padding.Empty
        };

        internal static ModernButton Button(string text, string icon, Color fill, Color hover, Color foreground) => new()
        {
            Text = text, Image = Art(icon), BaseColor = fill, HoverColor = hover, ForeColor = foreground,
            Font = UiTheme.FontBodyBold, CornerRadius = 10, Margin = Padding.Empty, UseMnemonic = false
        };

        // Leave the editor native so keyboard navigation, IME and password masking still work.
        internal static RoundedPanel Field(Control editor, string? icon = null, Button? suffix = null)
        {
            var frame = new RoundedPanel
            {
                BorderColor = InputLine, CornerRadius = 9, TabStop = false, Margin = Padding.Empty
            };
            editor.TabIndex = 0;
            editor.ForeColor = Ink;
            editor.BackColor = Color.White;
            if (editor is TextBox box)
                box.BorderStyle = BorderStyle.None;
            if (editor is NumericUpDown number)
                number.BorderStyle = BorderStyle.None;
            frame.Controls.Add(editor);
            if (suffix != null)
            {
                suffix.TabIndex = 1;
                frame.Controls.Add(suffix);
            }

            frame.Layout += (_, _) =>
            {
                int start = frame.LogicalToDeviceUnits(icon == null ? 11 : 43);
                int end = frame.LogicalToDeviceUnits(suffix == null ? 11 : 44);
                int h = editor is TextBox { Multiline: true }
                    ? Math.Max(1, frame.Height - frame.LogicalToDeviceUnits(16))
                    : editor.PreferredSize.Height;
                editor.SetBounds(start, (frame.Height - h) / 2, Math.Max(1, frame.Width - start - end), h);
                if (suffix != null)
                {
                    int size = frame.LogicalToDeviceUnits(34);
                    suffix.SetBounds(frame.Width - end, (frame.Height - size) / 2, size, size);
                }
            };
            if (icon != null)
            {
                Image image = Art(icon);
                frame.Paint += (_, e) =>
                {
                    int size = frame.LogicalToDeviceUnits(19);
                    e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    e.Graphics.DrawImage(image, frame.LogicalToDeviceUnits(14), (frame.Height - size) / 2, size, size);
                };
            }
            frame.Click += (_, _) => editor.Focus();
            frame.Enter += (_, _) => { frame.BorderColor = Blue; frame.BorderThickness = 2; frame.Invalidate(); };
            frame.Leave += (_, _) => { frame.BorderColor = InputLine; frame.BorderThickness = 1; frame.Invalidate(); };
            return frame;
        }

        // Use a scrollable viewport only when even the compact layout cannot fit the display.
        internal static Panel Page(Form form, int minWidth, int minHeight)
        {
            var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = form.BackColor };
            var page = new Panel { BackColor = form.BackColor };
            viewport.Controls.Add(page);
            form.Controls.Add(viewport);
            void Fit()
            {
                page.Size = new Size(Math.Max(viewport.ClientSize.Width, form.LogicalToDeviceUnits(minWidth)),
                                     Math.Max(viewport.ClientSize.Height, form.LogicalToDeviceUnits(minHeight)));
            }
            viewport.Resize += (_, _) => Fit();
            form.Load += (_, _) => { UiTheme.ApplyDpiPolish(form); Fit(); page.PerformLayout(); };
            form.DpiChanged += (_, _) => Fit();
            Fit();
            return page;
        }

        internal static void FinishLayout(Form form)
        {
            form.AutoScaleDimensions = new SizeF(96f, 96f);
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.ResumeLayout(false);
            form.PerformLayout();
        }
    }
}
