using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;

namespace QuanLyChamCong
{
    public class FormXinNghiPhep : Form
    {
        private readonly string _maNV;
        private readonly string _tenNV;
        private readonly string _sessionToken;

        private decimal _soNgayPhepConLai = 1.0m;
        private Label _lblLeaveBalance = null!;
        private Label _lblAccrualNote = null!;
        private DateTimePicker _dtpNgayNghi = null!;
        private ComboBox _cboThoiLuong = null!;
        private ComboBox _cboLoaiNghi = null!;
        private TextBox _txtLyDo = null!;
        private ModernButton _btnGuiDon = null!;
        private DataGridView _dgvDon = null!;

        public FormXinNghiPhep(string maNV, string tenNV, string sessionToken)
        {
            _maNV = maNV;
            _tenNV = tenNV;
            _sessionToken = sessionToken;

            InitializeLayout();
            Load += FormXinNghiPhep_Load;
        }

        private sealed class OptionItem
        {
            public string Value { get; }
            public string Text { get; }
            public OptionItem(string value, string text) { Value = value; Text = text; }
            public override string ToString() => Text;
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = $"Xin nghỉ phép & Quỹ ngày phép — {_tenNV} ({_maNV})";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1060, 640);
            MinimumSize = new Size(940, 560);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            // Header
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 78,
                BackColor = UiTheme.Navy,
                Padding = new Padding(20, 10, 20, 10)
            };

            var headerGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));
            headerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var titleStack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            titleStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            titleStack.RowStyles.Add(new RowStyle(SizeType.Percent, 54F));
            titleStack.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));

            titleStack.Controls.Add(new Label
            {
                Text = "XIN NGHỈ PHÉP & THEO DÕI QUỸ NGÀY PHÉP",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            }, 0, 0);

            titleStack.Controls.Add(new Label
            {
                Text = "Quy tắc: Mỗi tháng cộng +1.0 ngày phép có lương • Phân biệt Nghỉ có lương (trừ quỹ phép) và Nghỉ không lương",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            }, 0, 1);

            var closeWrap = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(8, 6, 0, 6) };
            var btnDong = new ModernButton
            {
                Text = "Đóng",
                Dock = DockStyle.Fill,
                BaseColor = Color.FromArgb(51, 65, 85),
                HoverColor = UiTheme.RoseDark
            };
            btnDong.Click += (_, _) => Close();
            closeWrap.Controls.Add(btnDong);

            headerGrid.Controls.Add(titleStack, 0, 0);
            headerGrid.Controls.Add(closeWrap, 1, 0);
            header.Controls.Add(headerGrid);

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 14, 18, 18),
                BackColor = UiTheme.Canvas
            };

            // Top Leave Balance Card
            var balanceCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 76,
                AccentColor = UiTheme.Emerald,
                Padding = new Padding(20, 10, 20, 10)
            };

            var balGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            balGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            balGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            balGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var balLeft = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
            balLeft.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            balLeft.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            balLeft.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));

            _lblLeaveBalance = new Label
            {
                Text = "Số ngày phép có lương còn lại: 1.0 ngày",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = UiTheme.EmeraldText,
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            };

            _lblAccrualNote = new Label
            {
                Text = "Hệ thống tự động cộng +1.0 ngày phép mỗi tháng (không cộng trùng trong cùng tháng).",
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.TextSecondary,
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            };

            balLeft.Controls.Add(_lblLeaveBalance, 0, 0);
            balLeft.Controls.Add(_lblAccrualNote, 0, 1);

            var balRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };
            var btnRefresh = new ModernButton
            {
                Text = "⟳  Tải lại dữ liệu",
                Size = new Size(155, 38),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark,
                Font = UiTheme.FontSmallBold
            };
            btnRefresh.Click += async (_, _) => await TaiDuLieuAsync();
            balRight.Controls.Add(btnRefresh);

            balGrid.Controls.Add(balLeft, 0, 0);
            balGrid.Controls.Add(balRight, 1, 0);
            balanceCard.Controls.Add(balGrid);

            var spacer = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = UiTheme.Canvas };

            // Split: Left Create Form (38%) + Right History Grid (62%)
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var leftCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 12, 0),
                Padding = new Padding(18)
            };

            leftCard.Controls.Add(new Label
            {
                Text = "TẠO ĐƠN XIN NGHỈ MỚI",
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(18, 16)
            });

            int y = 52;
            leftCard.Controls.Add(new Label { Text = "Ngày xin nghỉ", Font = UiTheme.FontSmallBold, Location = new Point(18, y), AutoSize = true });
            _dtpNgayNghi = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Location = new Point(18, y + 22),
                Size = new Size(340, 29),
                Font = UiTheme.FontBody,
                Value = DateTime.Today
            };
            leftCard.Controls.Add(_dtpNgayNghi);
            y += 64;

            leftCard.Controls.Add(new Label { Text = "Thời lượng nghỉ", Font = UiTheme.FontSmallBold, Location = new Point(18, y), AutoSize = true });
            _cboThoiLuong = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(18, y + 22),
                Size = new Size(340, 30),
                Font = UiTheme.FontBody
            };
            _cboThoiLuong.Items.Add(new OptionItem("CaNgay", "Cả ngày (1.0 ngày — 08:00 đến 17:00)"));
            _cboThoiLuong.Items.Add(new OptionItem("NuaNgaySang", "Nửa ngày — Buổi sáng (0.5 ngày — làm chiều)"));
            _cboThoiLuong.Items.Add(new OptionItem("NuaNgayChieu", "Nửa ngày — Buổi chiều (0.5 ngày — làm sáng)"));
            _cboThoiLuong.SelectedIndex = 0;
            leftCard.Controls.Add(_cboThoiLuong);
            y += 66;

            leftCard.Controls.Add(new Label { Text = "Loại nghỉ phép (Tính công & Trừ phép)", Font = UiTheme.FontSmallBold, Location = new Point(18, y), AutoSize = true });
            _cboLoaiNghi = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(18, y + 22),
                Size = new Size(340, 30),
                Font = UiTheme.FontBody
            };
            _cboLoaiNghi.Items.Add(new OptionItem("CoLuong", "Nghỉ có lương (Trừ quỹ phép, hưởng đủ lương)"));
            _cboLoaiNghi.Items.Add(new OptionItem("KhongLuong", "Nghỉ không lương (Không trừ phép, không tính công)"));
            _cboLoaiNghi.SelectedIndex = 0;
            leftCard.Controls.Add(_cboLoaiNghi);
            y += 66;

            leftCard.Controls.Add(new Label { Text = "Lý do xin nghỉ *", Font = UiTheme.FontSmallBold, Location = new Point(18, y), AutoSize = true });
            _txtLyDo = new TextBox
            {
                Location = new Point(18, y + 22),
                Size = new Size(340, 72),
                Multiline = true,
                Font = UiTheme.FontBody,
                PlaceholderText = "Nhập rõ lý do xin nghỉ phép..."
            };
            leftCard.Controls.Add(_txtLyDo);
            y += 108;

            _btnGuiDon = new ModernButton
            {
                Text = "✓  Gửi đơn xin nghỉ tới Admin",
                Location = new Point(18, y),
                Size = new Size(340, 42),
                BaseColor = UiTheme.Emerald,
                HoverColor = UiTheme.EmeraldDark
            };
            _btnGuiDon.Click += BtnGuiDon_Click;
            leftCard.Controls.Add(_btnGuiDon);

            // Right card: Leave History
            var rightCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16)
            };

            rightCard.Controls.Add(new Label
            {
                Text = "LỊCH SỬ ĐƠN XIN NGHỈ & TRẠNG THÁI DUYỆT",
                Dock = DockStyle.Top,
                Height = 28,
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary
            });

            _dgvDon = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvDon);
            _dgvDon.CellFormatting += DgvDon_CellFormatting;
            rightCard.Controls.Add(_dgvDon);
            _dgvDon.BringToFront();

            split.Controls.Add(leftCard, 0, 0);
            split.Controls.Add(rightCard, 1, 0);

            body.Controls.Add(split);
            body.Controls.Add(spacer);
            body.Controls.Add(balanceCard);

            Controls.Add(body);
            Controls.Add(header);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private async void FormXinNghiPhep_Load(object? sender, EventArgs e)
        {
            UiTheme.ApplyDpiPolish(this);
            if (!string.IsNullOrWhiteSpace(_sessionToken))
                await TaiDuLieuAsync();
        }

        private async Task TaiDuLieuAsync()
        {
            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetMyLeaveData, _sessionToken, _maNV);
            if (IsDisposed || !res.Success)
                return;

            MyLeaveDataResponseDto? data = res.DeserializeData<MyLeaveDataResponseDto>();
            if (data != null)
                BindData(data);
        }

        private void BindData(MyLeaveDataResponseDto data)
        {
            _soNgayPhepConLai = data.SoNgayPhepConLai;
            _lblLeaveBalance.Text = $"Số ngày phép có lương còn lại: {data.SoNgayPhepConLai:0.0} ngày";
            _lblLeaveBalance.ForeColor = data.SoNgayPhepConLai > 0m ? UiTheme.EmeraldText : UiTheme.AmberText;
            if (!string.IsNullOrWhiteSpace(data.ThangCongPhepGanNhat))
                _lblAccrualNote.Text = $"Đã đồng bộ cộng phép tự động (+1.0/tháng) tới kỳ {data.ThangCongPhepGanNhat}.";

            var dt = new DataTable();
            dt.Columns.Add("Ngày nghỉ");
            dt.Columns.Add("Thời lượng");
            dt.Columns.Add("Số ngày");
            dt.Columns.Add("Loại nghỉ");
            dt.Columns.Add("Lý do");
            dt.Columns.Add("Trạng thái");
            dt.Columns.Add("Phản hồi / Từ chối");

            foreach (LeaveRequestDto d in data.DanhSachDon)
            {
                dt.Rows.Add(
                    d.NgayNghi,
                    UiTheme.FormatStatusVietnamese(d.ThoiLuong),
                    $"{d.SoNgay:0.0}",
                    d.LoaiNghi,
                    d.LyDo,
                    d.TrangThai,
                    !string.IsNullOrWhiteSpace(d.LyDoTuChoi) ? d.LyDoTuChoi : (d.NguoiDuyet ?? ""));
            }

            _dgvDon.DataSource = dt;
        }

        private void DgvDon_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Value == null)
                return;

            string colName = _dgvDon.Columns[e.ColumnIndex].Name;
            if (colName is "Trạng thái" or "Loại nghỉ")
            {
                string raw = e.Value.ToString() ?? "";
                UiTheme.ApplyStatusCellStyle(e.CellStyle, raw);
                e.Value = UiTheme.FormatStatusVietnamese(raw);
                e.FormattingApplied = true;
            }
        }

        private async void BtnGuiDon_Click(object? sender, EventArgs e)
        {
            string thoiLuong = (_cboThoiLuong.SelectedItem as OptionItem)?.Value ?? "CaNgay";
            string loaiNghi = (_cboLoaiNghi.SelectedItem as OptionItem)?.Value ?? "CoLuong";
            decimal soNgay = thoiLuong == "CaNgay" ? 1.0m : 0.5m;
            string lyDo = _txtLyDo.Text.Trim();

            if (string.IsNullOrWhiteSpace(lyDo))
            {
                MessageBox.Show("Vui lòng nhập lý do xin nghỉ phép.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (loaiNghi == "CoLuong" && _soNgayPhepConLai < soNgay)
            {
                MessageBox.Show(
                    $"Số ngày phép có lương còn lại ({_soNgayPhepConLai:0.0}) không đủ cho đơn {soNgay:0.0} ngày.\nVui lòng chọn 'Nghỉ không lương' hoặc điều chỉnh thời lượng.",
                    "Không đủ ngày phép",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            _btnGuiDon.Enabled = false;
            try
            {
                ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CreateLeaveRequest,
                    _sessionToken,
                    _maNV,
                    new CreateLeaveRequestData
                    {
                        NgayNghi = _dtpNgayNghi.Value.ToString("yyyy-MM-dd"),
                        ThoiLuong = thoiLuong,
                        LoaiNghi = loaiNghi,
                        LyDo = lyDo
                    });

                if (IsDisposed)
                    return;

                if (res.Success)
                {
                    _txtLyDo.Clear();
                    await TaiDuLieuAsync();
                    MessageBox.Show(res.Message, "Xin nghỉ phép", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(res.FormatErrorDisplay("Không thể gửi đơn xin nghỉ."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                    _btnGuiDon.Enabled = true;
            }
        }

        public void ApplyDemoVisualState()
        {
            BindData(new MyLeaveDataResponseDto
            {
                SoNgayPhepConLai = 1.5m,
                ThangCongPhepGanNhat = DateTime.Today.ToString("yyyy-MM"),
                DanhSachDon = new List<LeaveRequestDto>
                {
                    new() { ID = 1, MaNV = _maNV, TenNV = _tenNV, NgayNghi = DateTime.Today.AddDays(-3).ToString("yyyy-MM-dd"), ThoiLuong = "NuaNgaySang", SoNgay = 0.5m, LoaiNghi = "CoLuong", LyDo = "Khám sức khỏe định kỳ buổi sáng", TrangThai = "DaDuyet", NguoiDuyet = "ADMIN" },
                    new() { ID = 2, MaNV = _maNV, TenNV = _tenNV, NgayNghi = DateTime.Today.AddDays(2).ToString("yyyy-MM-dd"), ThoiLuong = "CaNgay", SoNgay = 1.0m, LoaiNghi = "CoLuong", LyDo = "Về quê giải quyết việc gia đình", TrangThai = "ChoDuyet" }
                }
            });
        }
    }
}
