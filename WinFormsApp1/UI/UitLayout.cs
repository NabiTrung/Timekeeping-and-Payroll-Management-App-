using System;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

[assembly: InternalsVisibleTo("QuanLyChamCongServer")]

namespace QuanLyChamCong.UI
{
    internal static partial class UitLayout
    {
        private static readonly Font PageTitle = new("Segoe UI", 17, FontStyle.Bold);
        internal static Label Caption(string text) => UitStyle.Label(text, UiTheme.FontSmallBold, UitStyle.Muted);
        internal static Label Heading(string text) => UitStyle.Label(text, UiTheme.FontSection, UitStyle.Ink);
        internal static Panel Rule() => new() { BackColor = UitStyle.Line };
        internal static ModernButton Primary(string text, string icon, EventHandler click)
        {
            var button = UitStyle.Button(text, icon, UitStyle.Blue, UitStyle.DeepBlue, Color.White);
            button.Click += click;
            return button;
        }

        internal static ModernButton Secondary(string text, string icon, EventHandler click)
        {
            var button = UitStyle.Button(text, icon, UitStyle.LightBlue, UitStyle.LightHover, UitStyle.DeepBlue);
            button.Click += click;
            return button;
        }

        internal static ModernButton Warning(string text, string icon, EventHandler click, bool destructive = false)
        {
            var button = destructive
                ? UitStyle.Button(text, icon, Color.FromArgb(255, 240, 240), Color.FromArgb(255, 223, 222), UiTheme.RoseText)
                : UitStyle.Button(text, icon, Color.FromArgb(255, 242, 231), Color.FromArgb(255, 228, 206), Color.FromArgb(167, 61, 5));
            button.Click += click;
            return button;
        }

        // Positive sizes are device-independent pixels. Negative sizes share the remaining space by weight.
        internal static void Arrange(Panel parent, bool horizontal, int padding, int gap,
            params (Control Item, int Size)[] parts)
        {
            int weights = parts.Sum(p => Math.Max(0, -p.Size));
            parent.SuspendLayout();
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].Item.TabIndex = i;
                parent.Controls.Add(parts[i].Item);
            }
            parent.Layout += (_, _) =>
            {
                int D(int n) => parent.LogicalToDeviceUnits(n);
                int inset = D(padding);
                int space = D(gap);
                int available = (horizontal ? parent.ClientSize.Width : parent.ClientSize.Height) - 2 * inset;
                int across = (horizontal ? parent.ClientSize.Height : parent.ClientSize.Width) - 2 * inset;
                int remaining = available - space * (parts.Length - 1);
                foreach (var part in parts)
                    if (part.Size > 0) remaining -= D(part.Size);
                if (across <= 0 || remaining < 0) return;
                int position = inset, weight = weights;
                foreach (var (item, size) in parts)
                {
                    int length = size >= 0 ? D(size) : remaining * -size / weight;
                    if (size < 0) { remaining -= length; weight += size; }
                    if (horizontal) item.SetBounds(position, inset, length, across);
                    else item.SetBounds(inset, position, across, length);
                    position += length + space;
                }
            };
            parent.ResumeLayout(true);
        }

        internal static Panel Row(int gap, params (Control Item, int Size)[] parts)
        {
            var row = new Panel { BackColor = Color.White };
            Arrange(row, true, 0, gap, parts);
            return row;
        }

        internal static Panel Split(bool horizontal, int gap, params (Control Item, int Size)[] parts)
        {
            var panel = new Panel { BackColor = UitStyle.Canvas };
            Arrange(panel, horizontal, 0, gap, parts);
            return panel;
        }

        internal static RoundedPanel Sheet(int padding, int gap, params (Control Item, int Size)[] rows)
        {
            var sheet = new RoundedPanel { BorderColor = UitStyle.Line, CornerRadius = 14 };
            Arrange(sheet, false, padding, gap, rows);
            return sheet;
        }

        internal static Panel Workspace(Form form, string title, string subtitle,
            int width, int height, int minWidth, int minHeight, bool dialog = false, Control? status = null)
        {
            form.SuspendLayout();
            form.Text = title + " | Chấm công UIT";
            form.StartPosition = status == null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            form.BackColor = UitStyle.Canvas;
            form.Font = UiTheme.FontBody;
            if (dialog)
            {
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.MinimizeBox = form.MaximizeBox = false;
            }
            else
                form.MinimumSize = new Size(Math.Min(minWidth, 870), Math.Min(minHeight, 490));
            form.ClientSize = new Size(width, height);
            var page = UitStyle.Page(form, minWidth, minHeight);
            var header = new Panel { BackColor = Color.White };
            var logo = UitStyle.Logo();
            var separator = Rule();
            var heading = UitStyle.Label(title, dialog ? UiTheme.FontTitle : PageTitle, UitStyle.Ink);
            var detail = UitStyle.Label(subtitle, UiTheme.FontSmall, UitStyle.Muted);
            var ribbon = UitStyle.Art("ribbon");
            header.Paint += (_, e) =>
            {
                int rw = Math.Min(header.Width / 2, header.LogicalToDeviceUnits(465));
                e.Graphics.DrawImage(ribbon, header.Width - rw, 0, rw, header.Height);
            };
            header.Controls.AddRange(new Control[] { logo, separator, heading, detail });
            Control? right = status;
            if (right == null && !dialog)
            {
                var back = Secondary("Quay lại", "back", (_, _) => form.Close());
                back.BaseColor = Color.White;
                back.BorderColor = UitStyle.InputLine;
                form.CancelButton = back;
                right = back;
            }
            if (right != null) header.Controls.Add(right);
            header.Layout += (_, _) =>
            {
                int D(int n) => header.LogicalToDeviceUnits(n);
                int mid = header.Height / 2, start = D(dialog ? 119 : 138);
                int rightWidth = right == null ? 0 : D(status == null ? 118 : 168);
                int end = header.Width - rightWidth - D(20);
                int w = Math.Max(1, end - start - D(6));
                logo.SetBounds(D(14), D(6), start - D(48), header.Height - D(12));
                separator.SetBounds(start - D(18), D(16), D(1), header.Height - D(32));
                heading.SetBounds(start, mid - D(30), w, D(35));
                detail.SetBounds(start, mid + D(5), w, D(23));
                right?.SetBounds(end, mid - D(19), rightWidth, D(38));
            };
            header.SizeChanged += (_, _) => header.Invalidate(true);
            var body = new Panel { BackColor = UitStyle.Canvas, TabIndex = 0 };
            header.TabIndex = 1;
            page.Controls.AddRange(new Control[] { body, header });
            page.Layout += (_, _) =>
            {
                int inset = page.LogicalToDeviceUnits(16);
                int top = page.LogicalToDeviceUnits(dialog ? 84 : 88);
                header.SetBounds(0, 0, page.Width, top);
                body.SetBounds(inset, top + inset, page.Width - 2 * inset, page.Height - top - 2 * inset);
            };
            return body;
        }

        internal static void Dialog(Form form, string title, string subtitle, ModernButton submit,
            (Control Item, int Size)[] fields, string cancelText = "Hủy", int width = 552)
        {
            var cancel = Secondary(cancelText, "back", (_, _) => form.Close());
            var buttons = Row(12, (cancel, 144), (submit, -1));
            int height = 84 + 32 + 44 + fields.Sum(p => p.Size) + fields.Length * 13 + 44 + 4;
            var body = Workspace(form, title, subtitle, width, height, width - 24, height, true);
            var card = Sheet(22, 13, fields.Append(((Control)buttons, 44)).ToArray());
            Arrange(body, false, 0, 0, (card, -1));
            form.AcceptButton = submit;
            form.CancelButton = cancel;
            UitStyle.FinishLayout(form);
        }

        internal static TextBox Input(string placeholder = "", string value = "", bool password = false) =>
            new() { PlaceholderText = placeholder, Text = value, Font = UiTheme.FontBody, UseSystemPasswordChar = password };

        internal static TextBox Notes(string placeholder) => new()
        {
            Multiline = true, ScrollBars = ScrollBars.Vertical, Font = UiTheme.FontBody, PlaceholderText = placeholder
        };

        internal static ComboBox Choices(params object[] values)
        {
            var box = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                Font = UiTheme.FontBody, FormattingEnabled = true
            };
            box.Items.AddRange(values);
            if (values.Length > 0) box.SelectedIndex = 0;
            return box;
        }

        internal static ComboBox Roles()
        {
            var box = Choices("NhanVien", "Admin");
            box.Format += (_, e) => e.Value = e.ListItem?.ToString() == "Admin" ? "Quản trị viên" : "Nhân viên";
            return box;
        }

        internal static DateTimePicker Day(DateTime day) => new()
        {
            Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy",
            Value = day, CalendarTitleBackColor = UitStyle.Blue, Font = UiTheme.FontBody
        };

        internal static RoundedPanel Framed(Control input, string name, string? icon = null)
        {
            input.AccessibleName = name;
            ModernButton? reveal = null;
            if (input is TextBox { UseSystemPasswordChar: true } secret)
            {
                reveal = UitStyle.Button("", "eye", Color.White, UitStyle.Canvas, UitStyle.Muted);
                reveal.AccessibleName = "Hiện mật khẩu";
                reveal.Click += (_, _) =>
                {
                    secret.UseSystemPasswordChar = !secret.UseSystemPasswordChar;
                    reveal.Image = UitStyle.Art(secret.UseSystemPasswordChar ? "eye" : "hide");
                    reveal.AccessibleName = secret.UseSystemPasswordChar ? "Hiện mật khẩu" : "Ẩn mật khẩu";
                };
            }
            return UitStyle.Field(input, icon, reveal);
        }

        internal static Panel Editor(string name, Control input, string? icon = null, CheckBox? toggle = null)
        {
            var panel = new Panel { BackColor = Color.White };
            Control label = toggle != null ? toggle : UitStyle.Label(name, UiTheme.FontSmallBold, UitStyle.Ink);
            Arrange(panel, false, 0, 4, (label, 20), (Framed(input, name, icon), -1));
            return panel;
        }

        internal static Panel Metric(string title, string initial, string image, out Label value)
        {
            var icon = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, Image = UitStyle.Art("stat-" + image) };
            var caption = UitStyle.Label(title, UiTheme.FontSmall, UitStyle.Muted);
            var content = UitStyle.Label(initial, UitStyle.Value, UitStyle.Ink);
            value = content;
            var host = new Panel { BackColor = Color.White };
            host.Controls.AddRange(new Control[] { icon, caption, content });
            host.Layout += (_, _) =>
            {
                int D(int n) => host.LogicalToDeviceUnits(n);
                int mid = host.Height / 2, x = D(47), w = Math.Max(1, host.Width - x);
                icon.SetBounds(0, mid - D(18), D(36), D(36));
                caption.SetBounds(x, mid - D(24), w, D(20));
                content.SetBounds(x, mid - D(4), w, D(29));
            };
            return host;
        }

        internal static DataGridView Grid(string name)
        {
            var grid = new DataGridView { AccessibleName = name };
            UiTheme.StyleDataGridView(grid);
            return grid;
        }

        internal static void Sections(Form form, Panel body, params (string Text, string Icon, Panel Content)[] pages)
        {
            var stage = new Panel { BackColor = UitStyle.Canvas };
            var buttons = new ModernButton[pages.Length];
            int selected = -1;
            void SelectSection(int index)
            {
                if (index == selected) return;
                selected = index;
                for (int i = 0; i < pages.Length; ++i)
                {
                    bool chosen = index == i;
                    var button = buttons[i];
                    button.Image = UitStyle.Art(pages[i].Icon + (chosen ? "-white" : "-blue"));
                    button.BaseColor = chosen ? UitStyle.Blue : Color.White;
                    button.HoverColor = chosen ? UitStyle.DeepBlue : UitStyle.LightBlue;
                    button.ForeColor = chosen ? Color.White : UitStyle.DeepBlue;
                    button.AccessibleDescription = chosen ? "Đang xem" : "";
                    button.Invalidate();
                    pages[i].Content.Visible = chosen;
                }
            }
            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                var p = pages[i];
                var button = Secondary(p.Text, p.Icon + "-blue", (_, _) => SelectSection(index));
                button.AccessibleRole = AccessibleRole.PageTab;
                if (pages.Length > 4) button.Font = UiTheme.FontSmallBold;
                buttons[i] = button;
                p.Content.Dock = DockStyle.Fill;
                p.Content.BackColor = UitStyle.Canvas;
                p.Content.Visible = false;
                stage.Controls.Add(p.Content);
            }
            var tabs = Row(6, buttons.Select(b => ((Control)b, -1)).ToArray());
            Arrange(body, false, 0, 12, (Sheet(6, 0, (tabs, -1)), 52), (stage, -1));
            SelectSection(0);
            form.KeyPreview = true;
            form.KeyDown += (_, e) =>
            {
                if (!e.Control || e.KeyCode != Keys.Tab) return;
                SelectSection((selected + (e.Shift ? -1 : 1) + pages.Length) % pages.Length);
                buttons[selected].Focus();
                e.SuppressKeyPress = true;
            };
        }
    }
}
