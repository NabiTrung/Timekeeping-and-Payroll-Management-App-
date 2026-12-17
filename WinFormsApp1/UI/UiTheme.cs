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
            => amount == 0m ? "0 đ" : string.Format(ViCulture, "{0:N0} đ", amount);

        public static string FormatStatusVietnamese(string? status)
        {
            return status switch
            {
                "DungGio" => "Đúng giờ",
                "DiMuon" => "Đi muộn",
                "VeSom" => "Về sớm",
                "DiMuonVeSom" => "Muộn, về sớm",
                "ChuaCheckOut" => "Chưa ra ca",
                "ChoDuyet" => "Chờ duyệt",
                "DaDuyet" => "Đã duyệt",
                "TuChoi" => "Từ chối",
                "CoLuong" => "Nghỉ có lương",
                "KhongLuong" => "Nghỉ không lương",
                "CaNgay" => "Cả ngày",
                "NuaNgaySang" => "Buổi sáng",
                "NuaNgayChieu" => "Buổi chiều",
                _ => string.IsNullOrWhiteSpace(status) ? "Chưa chấm công" : status
            };
        }

        internal static (Color Background, Color Text) StatusColors(string? status)
            => FormatStatusVietnamese(status) switch
            {
                "Đúng giờ" or "Đã duyệt" or "Nghỉ có lương" => (EmeraldSoft, EmeraldText),
                "Đi muộn" or "Về sớm" or "Nghỉ không lương" => (AmberSoft, AmberText),
                "Chờ duyệt" => (InfoSoft, InfoText),
                "Chưa ra ca" or "Chưa Check-Out" or "Muộn, về sớm" or "Đi muộn & Về sớm" or "Từ chối" => (RoseSoft, RoseText),
                _ => (SurfaceAlt, TextSecondary)
            };

        public static void StyleDataGridView(DataGridView dgv)
        {
            dgv.BorderStyle = BorderStyle.None;
            dgv.BackgroundColor = Surface;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.GridColor = UitStyle.Line;
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.ColumnHeadersHeight = 40;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = UitStyle.LightBlue,
                ForeColor = UitStyle.DeepBlue,
                SelectionBackColor = UitStyle.LightBlue,
                SelectionForeColor = UitStyle.DeepBlue,
                Font = FontSmallBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 4, 0)
            };

            dgv.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Surface,
                ForeColor = TextPrimary,
                Font = FontGridCell,
                SelectionBackColor = InfoSoft,
                SelectionForeColor = TextPrimary,
                Padding = new Padding(6, 3, 6, 3)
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
            dgv.MultiSelect = false;
            dgv.ShowCellToolTips = true;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgv.DataBindingComplete += (_, _) => FitColumns(dgv);
            dgv.DpiChangedAfterParent += (_, _) => FitColumns(dgv);
            dgv.Paint += (_, e) =>
            {
                if (dgv.Rows.Count != 0 || dgv.DataSource == null) return;
                var rect = dgv.ClientRectangle;
                rect.Y += dgv.ColumnHeadersHeight;
                rect.Height -= dgv.ColumnHeadersHeight;
                if (rect.Height > dgv.LogicalToDeviceUnits(32))
                    TextRenderer.DrawText(e.Graphics, "Chưa có dữ liệu", FontBody, rect,
                        UitStyle.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }

        private static void FitColumns(DataGridView grid)
        {
            foreach (DataGridViewColumn column in grid.Columns)
            {
                string key = column.Name;
                string title = key switch
                {
                    "Mức lương CB" => "Lương cơ bản",
                    "Công chuẩn" => "Công chuẩn",
                    "Chức vụ" => "Vai trò",
                    "Ảnh Check-In" => "Ảnh vào ca",
                    "Ngày OT" => "Ngày tăng ca",
                    "Giờ OT" => "Giờ tăng ca",
                    "Tiền OT" => "Tiền tăng ca",
                    "Admin tạo" => "Người tạo",
                    "Nghỉ KL" => "Nghỉ không lương",
                    "Lương CB" => "Lương cơ bản",
                    "Phản hồi / Từ chối" => "Phản hồi",
                    _ => key
                };
                if (column.HeaderText != title) column.HeaderText = title;
                bool money = key is "Lương CB" or "Mức lương CB" or "Thực lĩnh" or "Tiền OT" or "Trừ muộn/sớm" or "Lương ngày công";
                int baseline = key switch
                {
                    "ID" => 48,
                    "Mã NV" or "Kỳ lương" => 78,
                    "Họ và tên" or "Họ tên" => 154,
                    "Trạng thái" or "Loại nghỉ" or "Ca" or "Ca làm" => 130,
                    "Chức vụ" => 108,
                    "Ngày" or "Ngày công" or "Ngày nghỉ" or "Ngày OT" => 112,
                    "Ngày gửi" or "Ngày chốt" or "Thời gian sửa" => 169,
                    "Lý do" or "Ghi chú" or "Phản hồi" or "Phản hồi / Từ chối" or "Lý do chỉnh sửa" or "Lý do sửa" => 185,
                    "Chu kỳ (Từ → Đến)" or "Trạng thái cũ → mới" => 217,
                    "Giờ vào cũ → mới" or "Giờ ra cũ → mới" or "Giờ cũ (Vào - Ra)" or "Giờ mới (Vào - Ra)" => 166,
                    "Giờ vào" or "Giờ ra" or "Từ giờ" or "Đến giờ" => 90,
                    _ => money ? 130 : 86
                };
                int width = Math.Max(grid.LogicalToDeviceUnits(baseline),
                    TextRenderer.MeasureText(title, FontSmallBold).Width + grid.LogicalToDeviceUnits(28));
                if (column.MinimumWidth != width) column.MinimumWidth = width;
                if (column.FillWeight != baseline) column.FillWeight = baseline;
                if (money)
                {
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                if (key == "Thực lĩnh")
                {
                    column.DefaultCellStyle.Font = FontBodyBold;
                    column.DefaultCellStyle.ForeColor = UitStyle.DeepBlue;
                }
            }
        }

        public static void ApplyStatusCellStyle(DataGridViewCellStyle? style, string? rawStatus)
        {
            if (style == null)
                return;

            var colors = StatusColors(rawStatus);
            style.BackColor = style.SelectionBackColor = colors.Background;
            style.ForeColor = style.SelectionForeColor = colors.Text;
            style.Font = FontSmallBold;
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
