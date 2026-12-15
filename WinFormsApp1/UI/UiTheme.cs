using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace QuanLyChamCong.UI
{
    public static class UiTheme
    {
        public static readonly Color Navy = Color.FromArgb(15, 23, 42);
        public static readonly Color NavyLight = Color.FromArgb(30, 41, 59);
        public static readonly Color Primary = Color.FromArgb(37, 99, 235);
        public static readonly Color PrimaryDark = Color.FromArgb(29, 78, 216);
        public static readonly Color Emerald = Color.FromArgb(16, 185, 129);
        public static readonly Color EmeraldDark = Color.FromArgb(5, 150, 105);
        public static readonly Color EmeraldSoft = Color.FromArgb(220, 252, 231);
        public static readonly Color EmeraldText = Color.FromArgb(22, 101, 52);
        public static readonly Color Rose = Color.FromArgb(239, 68, 68);
        public static readonly Color RoseDark = Color.FromArgb(220, 38, 38);
        public static readonly Color RoseSoft = Color.FromArgb(254, 226, 226);
        public static readonly Color RoseText = Color.FromArgb(153, 27, 27);
        public static readonly Color Amber = Color.FromArgb(245, 158, 11);
        public static readonly Color AmberSoft = Color.FromArgb(254, 243, 199);
        public static readonly Color AmberText = Color.FromArgb(146, 64, 14);
        public static readonly Color Violet = Color.FromArgb(124, 58, 237);
        public static readonly Color Canvas = Color.FromArgb(241, 245, 249);
        public static readonly Color Surface = Color.White;
        public static readonly Color SurfaceAlt = Color.FromArgb(248, 250, 252);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);
        public static readonly Color TextSecondary = Color.FromArgb(100, 116, 139);
        public static readonly Color InfoSoft = Color.FromArgb(219, 234, 254);
        public static readonly Color InfoText = Color.FromArgb(30, 64, 175);

        public static readonly Font FontHero = new Font("Segoe UI", 22F, FontStyle.Bold);
        public static readonly Font FontTitle = new Font("Segoe UI", 15F, FontStyle.Bold);
        public static readonly Font FontSection = new Font("Segoe UI", 11.5F, FontStyle.Bold);
        public static readonly Font FontBody = new Font("Segoe UI", 10F, FontStyle.Regular);
        public static readonly Font FontBodyBold = new Font("Segoe UI", 10F, FontStyle.Bold);
        public static readonly Font FontSmall = new Font("Segoe UI", 9F, FontStyle.Regular);
        public static readonly Font FontSmallBold = new Font("Segoe UI", 9F, FontStyle.Bold);
        public static readonly Font FontGridCell = new Font("Segoe UI", 9.5F, FontStyle.Regular);

        private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

        public static string FormatVnd(decimal amount)
            => string.Format(ViCulture, "{0:N0} đ", amount);

        public static string FormatStatusVietnamese(string? status)
        {
            return status switch
            {
                "DungGio" => "Đúng giờ",
                "DiMuon" => "Đi muộn",
                "VeSom" => "Về sớm",
                "DiMuonVeSom" => "Đi muộn & Về sớm",
                "ChuaCheckOut" => "Chưa Check-Out",
                "ChoDuyet" => "Chờ duyệt",
                "DaDuyet" => "Đã duyệt",
                "TuChoi" => "Từ chối",
                "CoLuong" => "Nghỉ có lương",
                "KhongLuong" => "Nghỉ không lương",
                "CaNgay" => "Cả ngày (1.0)",
                "NuaNgaySang" => "Nửa ngày — Sáng (0.5)",
                "NuaNgayChieu" => "Nửa ngày — Chiều (0.5)",
                _ => string.IsNullOrWhiteSpace(status) ? "Chưa chấm công" : status
            };
        }

        public static void StyleDataGridView(DataGridView dgv)
        {
            dgv.BorderStyle = BorderStyle.None;
            dgv.BackgroundColor = Surface;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.GridColor = Border;
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.ColumnHeadersHeight = 40;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = NavyLight,
                ForeColor = Color.White,
                SelectionBackColor = NavyLight,
                SelectionForeColor = Color.White,
                Font = FontSmallBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0)
            };

            dgv.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Surface,
                ForeColor = TextPrimary,
                Font = FontGridCell,
                SelectionBackColor = InfoSoft,
                SelectionForeColor = TextPrimary,
                Padding = new Padding(8, 4, 8, 4)
            };

            dgv.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = SurfaceAlt,
                ForeColor = TextPrimary,
                SelectionBackColor = InfoSoft,
                SelectionForeColor = TextPrimary
            };

            dgv.RowTemplate.Height = 36;
            dgv.RowHeadersVisible = false;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.AllowUserToResizeRows = false;
            dgv.ReadOnly = true;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        }

        public static void ApplyStatusCellStyle(DataGridViewCellStyle? style, string? rawStatus)
        {
            if (style == null)
                return;

            switch (rawStatus)
            {
                case "DungGio":
                case "Đúng giờ":
                case "DaDuyet":
                case "Đã duyệt":
                case "CoLuong":
                case "Nghỉ có lương":
                    style.BackColor = EmeraldSoft;
                    style.ForeColor = EmeraldText;
                    style.SelectionBackColor = EmeraldSoft;
                    style.SelectionForeColor = EmeraldText;
                    style.Font = FontSmallBold;
                    break;
                case "DiMuon":
                case "Đi muộn":
                case "VeSom":
                case "Về sớm":
                case "KhongLuong":
                case "Nghỉ không lương":
                    style.BackColor = AmberSoft;
                    style.ForeColor = AmberText;
                    style.SelectionBackColor = AmberSoft;
                    style.SelectionForeColor = AmberText;
                    style.Font = FontSmallBold;
                    break;
                case "ChoDuyet":
                case "Chờ duyệt":
                    style.BackColor = InfoSoft;
                    style.ForeColor = InfoText;
                    style.SelectionBackColor = InfoSoft;
                    style.SelectionForeColor = InfoText;
                    style.Font = FontSmallBold;
                    break;
                case "ChuaCheckOut":
                case "Chưa Check-Out":
                case "DiMuonVeSom":
                case "Đi muộn & Về sớm":
                case "TuChoi":
                case "Từ chối":
                    style.BackColor = RoseSoft;
                    style.ForeColor = RoseText;
                    style.SelectionBackColor = RoseSoft;
                    style.SelectionForeColor = RoseText;
                    style.Font = FontSmallBold;
                    break;
            }
        }

        public static void ApplyDpiPolish(Form form)
        {
            float scale = form.DeviceDpi / 96f;
            ScaleDataGrids(form, scale);

            Rectangle workArea = Screen.FromControl(form).WorkingArea;
            int maxW = Math.Max(320, workArea.Width - 24);
            int maxH = Math.Max(240, workArea.Height - 24);

            bool resized = false;
            int w = form.Width;
            int h = form.Height;
            if (w > maxW)
            {
                w = maxW;
                resized = true;
            }
            if (h > maxH)
            {
                h = maxH;
                resized = true;
            }

            if (form.MinimumSize.Width > maxW || form.MinimumSize.Height > maxH)
            {
                form.MinimumSize = new Size(
                    Math.Min(form.MinimumSize.Width, maxW),
                    Math.Min(form.MinimumSize.Height, maxH));
            }

            if (resized)
            {
                form.Size = new Size(w, h);
            }

            if (form.StartPosition == FormStartPosition.CenterScreen)
            {
                form.Location = new Point(
                    workArea.Left + Math.Max(0, (workArea.Width - form.Width) / 2),
                    workArea.Top + Math.Max(0, (workArea.Height - form.Height) / 2));
            }
        }

        private static void ScaleDataGrids(Control root, float scale)
        {
            if (scale <= 1.01f)
                return;

            foreach (Control ctrl in root.Controls)
            {
                if (ctrl is DataGridView dgv)
                {
                    dgv.ColumnHeadersHeight = (int)Math.Round(40 * scale);
                    dgv.RowTemplate.Height = (int)Math.Round(36 * scale);
                    foreach (DataGridViewRow row in dgv.Rows)
                        row.Height = dgv.RowTemplate.Height;
                }

                if (ctrl.HasChildren)
                    ScaleDataGrids(ctrl, scale);
            }
        }
    }
}
