using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuanLyChamCong.UI
{
    public class RoundedPanel : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 12;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color CardColor { get; set; } = UiTheme.Surface;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor { get; set; } = UiTheme.Border;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int BorderThickness { get; set; } = 1;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color? AccentColor { get; set; }

        public RoundedPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor |
                ControlStyles.UserPaint,
                true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Control? p = Parent;
            while (p != null && p.BackColor == Color.Transparent)
                p = p.Parent;
            e.Graphics.Clear(Parent is RoundedPanel card ? card.CardColor : p?.BackColor ?? UiTheme.Canvas);

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            float scale = DeviceDpi / 96f;
            float radius = CornerRadius * scale;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            using GraphicsPath path = CreateRoundedPath(rect, radius);
            using (var fillBrush = new SolidBrush(CardColor))
            {
                e.Graphics.FillPath(fillBrush, path);
            }

            if (AccentColor.HasValue)
            {
                GraphicsState state = e.Graphics.Save();
                e.Graphics.SetClip(path);
                using var accentBrush = new SolidBrush(AccentColor.Value);
                e.Graphics.FillRectangle(accentBrush, 0, 0, Math.Max(4, (int)Math.Round(5 * scale)), Height);
                e.Graphics.Restore(state);
            }

            if (BorderThickness > 0)
            {
                using var pen = new Pen(BorderColor, BorderThickness);
                e.Graphics.DrawPath(pen, path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
        }

        internal static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
        {
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            var path = new GraphicsPath();
            if (d <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }

            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class ModernButton : Button
    {
        private bool _hovering;
        private bool _pressing;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 8;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BaseColor { get; set; } = UiTheme.Primary;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color HoverColor { get; set; } = UiTheme.PrimaryDark;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor { get; set; } = Color.Transparent;

        public ModernButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            ForeColor = Color.White;
            Font = UiTheme.FontBodyBold;
            Cursor = Cursors.Hand;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovering = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovering = false;
            _pressing = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            _pressing = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressing = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Control? p = Parent;
            while (p != null && p.BackColor == Color.Transparent)
                p = p.Parent;
            Color parentBack = Parent is RoundedPanel card ? card.CardColor : p?.BackColor ?? UiTheme.Canvas;
            g.Clear(parentBack);

            Color fill = BaseColor;
            if (!Enabled)
            {
                fill = Color.FromArgb(203, 213, 225);
            }
            else if (_pressing)
            {
                fill = ControlPaint.Dark(HoverColor, 0.12f);
            }
            else if (_hovering)
            {
                fill = HoverColor;
            }

            float radius = CornerRadius * (DeviceDpi / 96f);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using GraphicsPath path = RoundedPanel.CreateRoundedPath(rect, radius);
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
            }

            if (BorderColor != Color.Transparent)
            {
                using var pen = new Pen(BorderColor, 1f);
                g.DrawPath(pen, path);
            }

            Color textColor = Enabled ? ForeColor : Color.FromArgb(100, 116, 139);
            DrawContent(g, textColor);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4), textColor, fill);
        }

        private void DrawContent(Graphics g, Color color)
        {
            Rectangle bounds = ClientRectangle;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;

            const TextFormatFlags common = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            const TextFormatFlags line = common | TextFormatFlags.SingleLine;
            string caption = Text;
            // Đo toàn bộ nhãn để căn biểu tượng. Vùng vẽ chữ dùng phần còn lại của nút.
            int width = caption.Length == 0 ? 0 : TextRenderer.MeasureText(
                g, caption, Font, new Size(int.MaxValue, int.MaxValue), line).Width;
            var alignment = TextFormatFlags.HorizontalCenter;
            int margin = LogicalToDeviceUnits(4);
            if (Image is Image icon)
            {
                int size = Math.Min(LogicalToDeviceUnits(19), Math.Min(bounds.Width, bounds.Height));
                int spare = bounds.Width - size - width;
                int gap = caption.Length == 0 ? 0 : Math.Min(LogicalToDeviceUnits(10), spare - 2 * margin);

                // Khi thiếu chỗ, ưu tiên tên thao tác hơn biểu tượng trang trí.
                if (caption.Length == 0 || gap >= margin)
                {
                    bool trailing = TextImageRelation == TextImageRelation.TextBeforeImage;
                    int offset = (spare - gap) / 2;
                    if (TextAlign == ContentAlignment.MiddleLeft && caption.Length > 0)
                        offset = Math.Min(LogicalToDeviceUnits(14), offset);
                    int imageX = trailing ? bounds.Width - offset - size : offset;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(icon, imageX, (bounds.Height - size) / 2, size, size);
                    if (caption.Length == 0) return;

                    int start = trailing ? margin : imageX + size + gap;
                    int end = trailing ? imageX - gap : bounds.Width - margin;
                    bounds = Rectangle.FromLTRB(start, 0, end, bounds.Height);
                    alignment = trailing ? TextFormatFlags.Right : TextFormatFlags.Left;
                }
            }

            if (caption.Length == 0) return;
            var flags = width <= bounds.Width
                ? line | TextFormatFlags.VerticalCenter
                : common | TextFormatFlags.WordBreak;
            TextRenderer.DrawText(g, caption, Font, bounds, color, flags | alignment);
        }
    }

    public class StatusPillLabel : Label
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color PillBackColor { get; set; } = UiTheme.InfoSoft;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color PillTextColor { get; set; } = UiTheme.InfoText;

        public StatusPillLabel()
        {
            AutoSize = false;
            Font = UiTheme.FontSmallBold;
            TextAlign = ContentAlignment.MiddleCenter;
            BackColor = Color.Transparent;
        }

        public void SetState(string text, Color backColor, Color textColor)
        {
            Text = text;
            PillBackColor = backColor;
            PillTextColor = textColor;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using GraphicsPath path = RoundedPanel.CreateRoundedPath(rect, Height / 2f);
            using (var brush = new SolidBrush(PillBackColor))
            {
                e.Graphics.FillPath(brush, path);
            }

            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                ClientRectangle,
                PillTextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    public class BrandLogoPanel : Panel
    {
        public BrandLogoPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int size = Math.Min(Width, Height) - 6;
            if (size <= 8) return;

            int x = (Width - size) / 2;
            int y = (Height - size) / 2;

            using var bgBrush = new LinearGradientBrush(
                new Rectangle(x, y, size, size),
                UiTheme.Primary,
                UiTheme.Emerald,
                45f);
            g.FillEllipse(bgBrush, x, y, size, size);

            using var ringPen = new Pen(Color.FromArgb(220, 255, 255, 255), Math.Max(2f, size * 0.06f));
            int pad = (int)(size * 0.18f);
            g.DrawEllipse(ringPen, x + pad, y + pad, size - pad * 2, size - pad * 2);

            // Vẽ kim đồng hồ / dấu check sắc nét ở tâm
            using var checkPen = new Pen(Color.White, Math.Max(2.5f, size * 0.08f))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            float cx = x + size / 2f;
            float cy = y + size / 2f;
            g.DrawLines(checkPen, new[]
            {
                new PointF(cx - size * 0.17f, cy + size * 0.01f),
                new PointF(cx - size * 0.03f, cy + size * 0.15f),
                new PointF(cx + size * 0.19f, cy - size * 0.14f)
            });
        }
    }
}
