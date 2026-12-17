using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;
using static QuanLyChamCong.UI.UitLayout;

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
            var body = Workspace(this, "Nghỉ phép", $"{_tenNV}  ·  {_maNV}", 1100, 654, 892, 568);
            var badge = new PictureBox { Image = UitStyle.Art("stat-paid"), SizeMode = PictureBoxSizeMode.Zoom };
            _lblLeaveBalance = UitStyle.Label("Đang tải số ngày phép…", UitStyle.Value, UiTheme.EmeraldText);
            _lblAccrualNote = UitStyle.Label("Mỗi tháng bạn được cộng 1 ngày phép có lương.", UiTheme.FontSmall, UitStyle.Muted);
            var balance = new Panel { BackColor = Color.White };
            Arrange(balance, false, 0, 0, (_lblLeaveBalance, 26), (_lblAccrualNote, -1));
            var refresh = Secondary("Tải lại", "refresh", async (_, _) => await TaiDuLieuAsync());
            var overview = Sheet(14, 0, (Row(14, (badge, 42), (balance, -1), (refresh, 116)), -1));

            _dtpNgayNghi = Day(DateTime.Today);
            _cboThoiLuong = Choices(
                new OptionItem("CaNgay", "Cả ngày"),
                new OptionItem("NuaNgaySang", "Buổi sáng (0,5 ngày)"),
                new OptionItem("NuaNgayChieu", "Buổi chiều (0,5 ngày)"));
            _cboLoaiNghi = Choices(
                new OptionItem("CoLuong", "Có lương · Trừ vào ngày phép"),
                new OptionItem("KhongLuong", "Không lương · Không trừ phép"));
            _txtLyDo = Notes("Nhập lý do xin nghỉ phép");
            _btnGuiDon = Primary("Gửi đơn nghỉ phép", "send", BtnGuiDon_Click);
            var create = Sheet(18, 11,
                (Heading("Đơn nghỉ phép mới"), 28),
                (Row(10, (Editor("Ngày nghỉ", _dtpNgayNghi), 149), (Editor("Thời lượng", _cboThoiLuong), -1)), 64),
                (Editor("Loại nghỉ phép", _cboLoaiNghi), 64),
                (Editor("Lý do nghỉ (bắt buộc)", _txtLyDo), -1),
                (_btnGuiDon, 44));
            _dgvDon = Grid("Lịch sử nghỉ phép");
            _dgvDon.CellFormatting += DgvDon_CellFormatting;
            var history = Sheet(18, 11, (Heading("Đơn đã gửi"), 28), (_dgvDon, -1));
            var content = Split(true, 14, (create, 402), (history, -1));
            Arrange(body, false, 0, 14, (overview, 76), (content, -1));
            UitStyle.FinishLayout(this);
        }

        private async void FormXinNghiPhep_Load(object? sender, EventArgs e)
        {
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
            _lblLeaveBalance.Text = $"Còn {data.SoNgayPhepConLai:0.0} ngày phép có lương";
            _lblLeaveBalance.ForeColor = data.SoNgayPhepConLai > 0m ? UiTheme.EmeraldText : UiTheme.AmberText;
            if (!string.IsNullOrWhiteSpace(data.ThangCongPhepGanNhat))
                _lblAccrualNote.Text = $"Mỗi tháng cộng 1 ngày phép   ·   Đã cập nhật đến tháng {data.ThangCongPhepGanNhat}.";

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
            if (_dgvDon.Columns.Contains("Trạng thái")) _dgvDon.Columns["Trạng thái"]!.DisplayIndex = 1;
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
