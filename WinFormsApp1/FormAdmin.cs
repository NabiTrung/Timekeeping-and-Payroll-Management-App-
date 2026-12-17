using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WinForms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;
using static QuanLyChamCong.UI.UitLayout;
using SkiaSharp;

namespace QuanLyChamCong
{
    public class FormAdmin : Form
    {
        private readonly string _adminMaNV;
        private readonly string _adminTen;
        private readonly string _sessionToken;

        // Tab 1: Employees
        private DataGridView _dgvEmployees = null!;
        private TextBox _txtSearchEmp = null!;
        private TextBox _txtEmpMa = null!;
        private TextBox _txtEmpTen = null!;
        private ComboBox _cboEmpRole = null!;
        private TextBox _txtEmpSalary = null!;
        private TextBox _txtEmpStdDays = null!;
        private TextBox _txtEmpLeaveBal = null!;
        private TextBox _txtResetPass = null!;

        // Tab 2: Leave Approvals
        private ComboBox _cboLeaveFilter = null!;
        private DataGridView _dgvLeaves = null!;
        private TextBox _txtLeaveRejectReason = null!;

        // Tab 3: Password Reset Logs (Cách B)
        private ComboBox _cboPwdFilter = null!;
        private DataGridView _dgvPwdResets = null!;
        private TextBox _txtPwdTemp = null!;
        private TextBox _txtPwdRejectReason = null!;

        // Tab 4: Overtime Management
        private ComboBox _cboOtThang = null!;
        private ComboBox _cboOtNam = null!;
        private DataGridView _dgvOvertime = null!;

        // Tab 5: Attendance & Edit Audit Log
        private ComboBox _cboAttThang = null!;
        private ComboBox _cboAttNam = null!;
        private DataGridView _dgvAttendance = null!;
        private DataGridView _dgvAuditLogs = null!;
        private CartesianChart _chartCompany = null!;

        // Tab 6: Company Payroll (Cycle 26->25)
        private ComboBox _cboPayThang = null!;
        private ComboBox _cboPayNam = null!;
        private Label _lblPayCycle = null!;
        private DataGridView _dgvPayroll = null!;
        private Label _kpiPayEmp = null!;
        private Label _kpiPayTotal = null!;
        private Label _kpiPayOt = null!;
        private Label _kpiPayLate = null!;

        private List<EmployeeDto> _employees = new();
        private List<LeaveRequestDto> _leaves = new();
        private List<PasswordResetLogDto> _pwdLogs = new();
        private List<OvertimeDto> _overtimes = new();
        private List<PayrollSummaryDto> _payrolls = new();
        private List<HistoryItemDto> _allAttendance = new();

        public FormAdmin(string adminMaNV, string adminTen, string sessionToken)
        {
            _adminMaNV = adminMaNV;
            _adminTen = adminTen;
            _sessionToken = sessionToken;

            InitializeLayout();
            Load += FormAdmin_Load;
        }

        private void InitializeLayout()
        {
            var body = Workspace(this, "Quản trị nhân sự", $"{_adminTen}  ·  {_adminMaNV}", 1260, 724, 1000, 612);
            Sections(this, body,
                ("Nhân viên", "team", BuildEmployeesTab()),
                ("Nghỉ phép", "vacation", BuildLeavesTab()),
                ("Mật khẩu", "reset", BuildPasswordResetTab()),
                ("Tăng ca", "extra", BuildOvertimeTab()),
                ("Chấm công", "record", BuildAttendanceTab()),
                ("Bảng lương", "salary", BuildPayrollTab()));
            UitStyle.FinishLayout(this);
        }

        private Panel BuildEmployeesTab()
        {
            _txtSearchEmp = Input("Tìm theo mã hoặc họ tên");
            var refresh = Secondary("Tải lại", "refresh", async (_, _) => await TaiDanhSachNhanVienAsync());
            var add = Primary("Tạo tài khoản", "add", async (_, _) =>
            {
                using var frm = new FormDangKy(_sessionToken, _adminMaNV);
                if (frm.ShowDialog(this) == DialogResult.OK)
                    await TaiDanhSachNhanVienAsync();
            });
            var toolbar = Row(10, (Framed(_txtSearchEmp, "Tìm nhân viên", "search"), -1), (refresh, 108), (add, 152));
            _dgvEmployees = Grid("Danh sách nhân viên");
            var list = Sheet(16, 14, (toolbar, 42), (_dgvEmployees, -1));

            _txtEmpMa = Input();
            _txtEmpMa.ReadOnly = true;
            _txtEmpTen = Input();
            _cboEmpRole = Roles();
            _txtEmpSalary = Input();
            _txtEmpStdDays = Input(value: "26");
            _txtEmpLeaveBal = Input(value: "1.0");
            _txtResetPass = Input("Mật khẩu mới", "123456", password: true);
            var save = Primary("Lưu thay đổi", "save", BtnSaveEmp_Click);
            var reset = Warning("Đặt lại", "unlock", BtnResetPass_Click);
            var remove = Warning("Xóa tài khoản", "remove", BtnDeleteEmp_Click, true);
            var info = Row(12, (Editor("Mã nhân viên", _txtEmpMa), 123), (Editor("Họ và tên", _txtEmpTen), -1));
            var pay = Row(12, (Editor("Vai trò", _cboEmpRole), 153), (Editor("Lương cơ bản (đồng)", _txtEmpSalary), -1));
            var days = Row(12, (Editor("Công chuẩn mỗi kỳ", _txtEmpStdDays), -1),
                (Editor("Ngày phép còn lại", _txtEmpLeaveBal), -1));
            var actions = Row(12, (remove, -1), (save, -1));
            var resetBar = Row(10, (Framed(_txtResetPass, "Mật khẩu mới", "key"), -1), (reset, 110));
            var detail = Sheet(16, 9, (Heading("Thông tin nhân viên"), 27), (info, 62), (pay, 62), (days, 62),
                (actions, 40), (Rule(), 1), (Caption("Đặt lại mật khẩu cho tài khoản đang chọn"), 21), (resetBar, 40));
            _txtSearchEmp.TextChanged += (_, _) => RenderEmployeeGrid();
            _dgvEmployees.SelectionChanged += DgvEmployees_SelectionChanged;
            _dgvEmployees.CellFormatting += (_, e) =>
            {
                if (e.ColumnIndex < 0 || _dgvEmployees.Columns[e.ColumnIndex].Name != "Chức vụ") return;
                if (e.Value is "NhanVien" or "Admin")
                {
                    e.Value = e.Value is "Admin" ? "Quản trị viên" : "Nhân viên";
                    e.FormattingApplied = true;
                }
            };
            return Split(true, 14, (list, -1), (detail, 404));
        }

        private static ComboBox StatusFilter()
        {
            var box = Choices("Tất cả", "ChoDuyet", "DaDuyet", "TuChoi");
            box.Format += (_, e) => e.Value = UiTheme.FormatStatusVietnamese(e.ListItem?.ToString());
            return box;
        }

        private Panel BuildLeavesTab()
        {
            _cboLeaveFilter = StatusFilter();
            _cboLeaveFilter.SelectedIndexChanged += async (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(_sessionToken)) await TaiDanhSachDonNghiAsync();
            };
            var refresh = Secondary("Tải lại", "refresh", async (_, _) => await TaiDanhSachDonNghiAsync());
            var header = Row(10, (Heading("Duyệt đơn nghỉ phép"), -1), (Caption("Trạng thái"), 74),
                (Framed(_cboLeaveFilter, "Lọc đơn nghỉ phép"), 165), (refresh, 114));
            _txtLeaveRejectReason = Input("Nhập lý do nếu từ chối đơn");
            var approve = Primary("Duyệt đơn", "ok", async (_, _) => await XuLyDuyetDonNghiAsync(true));
            var reject = Warning("Từ chối", "close", async (_, _) => await XuLyDuyetDonNghiAsync(false), true);
            var actions = Row(10, (Caption("Lý do từ chối"), 99), (Framed(_txtLeaveRejectReason, "Lý do từ chối"), -1),
                (reject, 126), (approve, 146));
            _dgvLeaves = Grid("Đơn xin nghỉ phép");
            _dgvLeaves.CellFormatting += (_, e) => FormatLeaveAndStatusCells(_dgvLeaves, e);
            return Sheet(18, 14, (header, 40), (_dgvLeaves, -1), (Rule(), 1), (actions, 42));
        }

        private Panel BuildPasswordResetTab()
        {
            _cboPwdFilter = StatusFilter();
            _cboPwdFilter.SelectedIndexChanged += async (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(_sessionToken)) await TaiYeuCauQuenMatKhauAsync();
            };
            var refresh = Secondary("Tải lại", "refresh", async (_, _) => await TaiYeuCauQuenMatKhauAsync());
            var header = Row(10, (Heading("Yêu cầu khôi phục mật khẩu"), -1), (Caption("Trạng thái"), 74),
                (Framed(_cboPwdFilter, "Lọc yêu cầu khôi phục"), 165), (refresh, 114));
            _txtPwdTemp = Input("Để trống để tự tạo", password: true);
            _txtPwdRejectReason = Input("Nhập lý do nếu từ chối");
            var approve = Primary("Cấp mật khẩu tạm", "ok", async (_, _) => await XuLyDuyetQuenMatKhauAsync(true));
            var reject = Warning("Từ chối", "close", async (_, _) => await XuLyDuyetQuenMatKhauAsync(false), true);
            var actions = Row(10, (Caption("Mật khẩu tạm"), 98), (Framed(_txtPwdTemp, "Mật khẩu tạm"), -1),
                (approve, 181), (Rule(), 1), (Framed(_txtPwdRejectReason, "Lý do từ chối"), -1), (reject, 119));
            _dgvPwdResets = Grid("Yêu cầu khôi phục mật khẩu");
            _dgvPwdResets.CellFormatting += (_, e) => FormatLeaveAndStatusCells(_dgvPwdResets, e);
            return Sheet(18, 14, (header, 40), (_dgvPwdResets, -1), (Rule(), 1), (actions, 42));
        }

        private Panel BuildOvertimeTab()
        {
            var period = Period(out _cboOtThang, out _cboOtNam);
            var load = Secondary("Tải lại", "refresh", async (_, _) => await TaiDanhSachTangCaAsync());
            var create = Primary("Phân công tăng ca", "add", async (_, _) =>
            {
                using var dlg = new FormTaoTangCaDialog(_sessionToken, _adminMaNV, _employees);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    await Task.WhenAll(TaiDanhSachTangCaAsync(), TaiBangLuongCongTyAsync());
            });
            var delete = Warning("Xóa ca", "remove", BtnXoaTangCa_Click, true);
            var top = Row(10, (period, 290), (load, 110), (new Panel(), -1), (delete, 120), (create, 191));
            _dgvOvertime = Grid("Danh sách tăng ca");
            return Sheet(18, 14, (top, 40), (_dgvOvertime, -1));
        }

        private Panel BuildAttendanceTab()
        {
            var period = Period(out _cboAttThang, out _cboAttNam);
            var load = Secondary("Tải lại", "refresh", async (_, _) =>
                await Task.WhenAll(TaiChamCongCongTyAsync(), TaiAuditLogSuaCongAsync()));
            var edit = Warning("Sửa hoặc bổ sung công", "edit", BtnChinhSuaCong_Click);
            var export = Secondary("Xuất Excel", "download", BtnExportCompanyAttendance_Click);
            var top = Row(10, (period, 290), (load, 110), (new Panel(), -1), (edit, 222), (export, 142));
            _dgvAttendance = Grid("Bảng chấm công");
            _dgvAttendance.CellFormatting += (_, e) => FormatLeaveAndStatusCells(_dgvAttendance, e);
            _chartCompany = new CartesianChart { BackColor = Color.White };
            _dgvAuditLogs = Grid("Nhật ký chỉnh sửa công");
            var totals = Sheet(12, 6, (Heading("Tổng quan chấm công"), 24), (_chartCompany, -1));
            var table = Sheet(12, 6, (Heading("Bảng chấm công"), 24), (_dgvAttendance, -1));
            var history = Sheet(12, 6, (Heading("Nhật ký chỉnh sửa công"), 24), (_dgvAuditLogs, -1));
            return Split(false, 10, (Sheet(12, 0, (top, -1)), 64),
                (Split(true, 12, (table, -67), (totals, -33)), -56), (history, -44));
        }

        private Panel BuildPayrollTab()
        {
            var period = Period(out _cboPayThang, out _cboPayNam);
            _lblPayCycle = UitStyle.Label("", UiTheme.FontSmallBold, UitStyle.Blue);
            _cboPayThang.SelectedIndexChanged += (_, _) => UpdatePayCycleLabel();
            _cboPayNam.SelectedIndexChanged += (_, _) => UpdatePayCycleLabel();
            UpdatePayCycleLabel();
            var calculate = Secondary("Tính lương", "refresh", async (_, _) => await TaiBangLuongCongTyAsync());
            var save = Primary("Chốt bảng lương", "ok", BtnSaveAllPayroll_Click);
            var export = Secondary("Xuất Excel", "download", BtnExportCompanyPayroll_Click);
            var top = Row(10, (period, 290), (_lblPayCycle, -1), (calculate, 145), (export, 138), (save, 179));

            var employees = Metric("Nhân viên", "0", "employee", out _kpiPayEmp);
            var total = Metric("Tổng thực lĩnh", "0 đ", "total", out _kpiPayTotal);
            var hours = Metric("Tăng ca", "0 giờ", "hours", out _kpiPayOt);
            var late = Metric("Đi muộn và về sớm", "0 phút", "late", out _kpiPayLate);
            var numbers = Row(16, (employees, -22), (total, -30), (hours, -21), (late, -27));
            _dgvPayroll = Grid("Bảng lương toàn công ty");
            _dgvPayroll.CellFormatting += (_, e) =>
            {
                if (e.ColumnIndex >= 0 && _dgvPayroll.Columns[e.ColumnIndex].Name == "Trạng thái")
                    UiTheme.ApplyStatusCellStyle(e.CellStyle, e.Value is "Tạm tính" ? "ChoDuyet" : "DaDuyet");
            };
            return Split(false, 12, (Sheet(12, 0, (top, -1)), 64), (Sheet(16, 0, (numbers, -1)), 84),
                (Sheet(14, 0, (_dgvPayroll, -1)), -1));
        }

        private void UpdatePayCycleLabel()
        {
            if (_cboPayThang == null || _cboPayNam == null || _lblPayCycle == null) return;
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            int m = _cboPayThang.SelectedItem is int sm ? sm : defM;
            int y = _cboPayNam.SelectedItem is int sy ? sy : defY;
            (DateTime s, DateTime e) = PayrollCalculator.GetPayrollCycleDates(m, y);
            _lblPayCycle.Text = $"({s:dd/MM} → {e:dd/MM})";
        }

        private static void FormatLeaveAndStatusCells(DataGridView dgv, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Value == null)
                return;

            string colName = dgv.Columns[e.ColumnIndex].Name;
            if (colName is "Trạng thái" or "Loại nghỉ")
            {
                string raw = e.Value.ToString() ?? "";
                UiTheme.ApplyStatusCellStyle(e.CellStyle, raw);
                e.Value = UiTheme.FormatStatusVietnamese(raw);
                e.FormattingApplied = true;
            }
        }

        private async void FormAdmin_Load(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_sessionToken))
                return;

            await Task.WhenAll(
                TaiDanhSachNhanVienAsync(),
                TaiDanhSachDonNghiAsync(),
                TaiYeuCauQuenMatKhauAsync(),
                TaiDanhSachTangCaAsync(),
                TaiChamCongCongTyAsync(),
                TaiAuditLogSuaCongAsync(),
                TaiBangLuongCongTyAsync());
        }

        // -------------------- DATA LOAD & ACTIONS --------------------

        private async Task TaiDanhSachNhanVienAsync()
        {
            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetEmployees, _sessionToken, _adminMaNV);
            if (IsDisposed || !res.Success) return;
            _employees = res.DeserializeData<List<EmployeeDto>>() ?? new();
            RenderEmployeeGrid();
        }

        private void RenderEmployeeGrid()
        {
            string q = _txtSearchEmp.Text.Trim();
            var filtered = string.IsNullOrEmpty(q)
                ? _employees
                : _employees.Where(e => e.MaNV.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Ten.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

            var dt = new DataTable();
            dt.Columns.Add("Mã NV");
            dt.Columns.Add("Họ và tên");
            dt.Columns.Add("Chức vụ");
            dt.Columns.Add("Mức lương CB");
            dt.Columns.Add("Công chuẩn");
            dt.Columns.Add("Phép còn");

            foreach (EmployeeDto emp in filtered)
                dt.Rows.Add(emp.MaNV, emp.Ten, emp.ChucVu, UiTheme.FormatVnd(emp.MucLuong), emp.SoNgayCongChuan, $"{emp.SoNgayPhepConLai:0.0}");

            _dgvEmployees.DataSource = dt;
            if (filtered.Count == 0)
            {
                _txtEmpMa.Clear();
                _txtEmpTen.Clear();
                _txtEmpSalary.Clear();
                _txtEmpLeaveBal.Clear();
                _txtEmpStdDays.Clear();
            }
        }

        private void DgvEmployees_SelectionChanged(object? sender, EventArgs e)
        {
            if (_dgvEmployees.CurrentRow == null) return;
            string? ma = _dgvEmployees.CurrentRow.Cells["Mã NV"].Value?.ToString();
            EmployeeDto? emp = _employees.FirstOrDefault(x => x.MaNV == ma);
            if (emp == null) return;

            _txtEmpMa.Text = emp.MaNV;
            _txtEmpTen.Text = emp.Ten;
            _cboEmpRole.SelectedItem = emp.ChucVu == "Admin" ? "Admin" : "NhanVien";
            _txtEmpSalary.Text = emp.MucLuong.ToString("0", CultureInfo.InvariantCulture);
            _txtEmpStdDays.Text = emp.SoNgayCongChuan.ToString(CultureInfo.InvariantCulture);
            _txtEmpLeaveBal.Text = emp.SoNgayPhepConLai.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private async void BtnSaveEmp_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtEmpMa.Text)) return;

            string raw = _txtEmpSalary.Text.Replace(",", "").Replace(".", "").Trim();
            if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal mucLuong) || mucLuong < 0)
            {
                MessageBox.Show("Mức lương không hợp lệ.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!int.TryParse(_txtEmpStdDays.Text.Trim(), out int stdDays) || stdDays < 1 || stdDays > 31)
            {
                MessageBox.Show("Công chuẩn phải từ 1 đến 31.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!decimal.TryParse(_txtEmpLeaveBal.Text.Replace(",", ".").Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal leaveBal) || leaveBal < 0)
            {
                MessageBox.Show("Số ngày phép còn lại không hợp lệ.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                TcpActions.UpdateEmployee,
                _sessionToken,
                _adminMaNV,
                new UpdateEmployeeRequestData
                {
                    MaNV = _txtEmpMa.Text.Trim(),
                    Ten = _txtEmpTen.Text.Trim(),
                    ChucVu = _cboEmpRole.SelectedItem?.ToString() ?? "NhanVien",
                    MucLuong = mucLuong,
                    SoNgayCongChuan = stdDays,
                    SoNgayPhepConLai = leaveBal
                });

            if (res.Success)
            {
                MessageBox.Show(res.Message, "Cập nhật nhân viên", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await Task.WhenAll(TaiDanhSachNhanVienAsync(), TaiBangLuongCongTyAsync());
            }
            else
            {
                MessageBox.Show(res.FormatErrorDisplay("Cập nhật thất bại."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void BtnResetPass_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtEmpMa.Text)) return;
            ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                TcpActions.ResetPassword,
                _sessionToken,
                _adminMaNV,
                new ResetPasswordRequestData { MaNV = _txtEmpMa.Text.Trim(), MatKhauMoi = _txtResetPass.Text });

            MessageBox.Show(
                res.Success ? res.Message : res.FormatErrorDisplay("Đặt lại mật khẩu thất bại."),
                "Đặt lại mật khẩu",
                MessageBoxButtons.OK,
                res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        }

        private async void BtnDeleteEmp_Click(object? sender, EventArgs e)
        {
            string maNV = _txtEmpMa.Text.Trim();
            if (string.IsNullOrWhiteSpace(maNV))
            {
                MessageBox.Show("Vui lòng chọn một nhân viên để xóa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(
                $"Bạn có chắc chắn muốn XÓA VĨNH VIỄN tài khoản '{maNV}'?\n\nToàn bộ dữ liệu chấm công, đơn nghỉ phép, tăng ca và bảng lương của nhân viên này sẽ bị xóa và không thể khôi phục.",
                "Xác nhận xóa tài khoản nhân viên",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                return;
            }

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                TcpActions.DeleteEmployee,
                _sessionToken,
                _adminMaNV,
                new { maNV });

            if (IsDisposed)
                return;

            if (res.Success)
            {
                _txtEmpMa.Clear();
                _txtEmpTen.Clear();
                _txtEmpSalary.Clear();
                await Task.WhenAll(
                    TaiDanhSachNhanVienAsync(),
                    TaiDanhSachDonNghiAsync(),
                    TaiYeuCauQuenMatKhauAsync(),
                    TaiDanhSachTangCaAsync(),
                    TaiChamCongCongTyAsync(),
                    TaiAuditLogSuaCongAsync(),
                    TaiBangLuongCongTyAsync());
                MessageBox.Show(res.Message, "Xóa tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(res.FormatErrorDisplay("Không thể xóa tài khoản."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task TaiDanhSachDonNghiAsync()
        {
            string? filter = _cboLeaveFilter.SelectedIndex > 0 ? _cboLeaveFilter.SelectedItem?.ToString() : null;
            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetAllLeaveRequests, _sessionToken, _adminMaNV, new { trangThai = filter });
            if (IsDisposed || !res.Success) return;
            BindLeaves(res.DeserializeData<List<LeaveRequestDto>>() ?? new());
        }

        private void BindLeaves(List<LeaveRequestDto> list)
        {
            _leaves = list;
            var dt = new DataTable();
            dt.Columns.Add("ID");
            dt.Columns.Add("Mã NV");
            dt.Columns.Add("Họ tên");
            dt.Columns.Add("Phép còn");
            dt.Columns.Add("Ngày nghỉ");
            dt.Columns.Add("Thời lượng");
            dt.Columns.Add("Số ngày");
            dt.Columns.Add("Loại nghỉ");
            dt.Columns.Add("Lý do");
            dt.Columns.Add("Trạng thái");
            dt.Columns.Add("Phản hồi");

            foreach (LeaveRequestDto d in list)
            {
                dt.Rows.Add(d.ID, d.MaNV, d.TenNV, $"{d.SoNgayPhepConLai:0.0}", d.NgayNghi, UiTheme.FormatStatusVietnamese(d.ThoiLuong), $"{d.SoNgay:0.0}", d.LoaiNghi, d.LyDo, d.TrangThai, d.LyDoTuChoi ?? d.NguoiDuyet ?? "");
            }
            _dgvLeaves.DataSource = dt;
            if (_dgvLeaves.Columns.Contains("Trạng thái")) _dgvLeaves.Columns["Trạng thái"]!.DisplayIndex = 3;
        }

        private async Task XuLyDuyetDonNghiAsync(bool approve)
        {
            if (_dgvLeaves.CurrentRow == null || !int.TryParse(_dgvLeaves.CurrentRow.Cells["ID"].Value?.ToString(), out int id))
            {
                MessageBox.Show("Vui lòng chọn một đơn nghỉ phép.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string reason = _txtLeaveRejectReason.Text.Trim();
            if (!approve && string.IsNullOrWhiteSpace(reason))
            {
                MessageBox.Show("Vui lòng nhập lý do từ chối đơn.", "Thiếu lý do", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                TcpActions.ReviewLeaveRequest,
                _sessionToken,
                _adminMaNV,
                new ReviewLeaveRequestData { Id = id, Approve = approve, LyDoTuChoi = reason });

            if (res.Success)
            {
                _txtLeaveRejectReason.Clear();
                await Task.WhenAll(TaiDanhSachDonNghiAsync(), TaiDanhSachNhanVienAsync(), TaiBangLuongCongTyAsync());
                MessageBox.Show(res.Message, "Duyệt đơn nghỉ phép", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(res.FormatErrorDisplay("Không thể xử lý đơn."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task TaiYeuCauQuenMatKhauAsync()
        {
            string? filter = _cboPwdFilter.SelectedIndex > 0 ? _cboPwdFilter.SelectedItem?.ToString() : null;
            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetPasswordResetLogs, _sessionToken, _adminMaNV, new { trangThai = filter });
            if (IsDisposed || !res.Success) return;
            BindPwdResetLogs(res.DeserializeData<List<PasswordResetLogDto>>() ?? new());
        }

        private void BindPwdResetLogs(List<PasswordResetLogDto> list)
        {
            _pwdLogs = list;
            var dt = new DataTable();
            dt.Columns.Add("ID");
            dt.Columns.Add("Mã NV");
            dt.Columns.Add("Họ tên");
            dt.Columns.Add("Liên hệ");
            dt.Columns.Add("Lý do");
            dt.Columns.Add("Trạng thái");
            dt.Columns.Add("Mật khẩu tạm");
            dt.Columns.Add("Người duyệt");
            dt.Columns.Add("Lý do từ chối");
            dt.Columns.Add("Ngày gửi");

            foreach (PasswordResetLogDto p in list)
                dt.Rows.Add(p.ID, p.MaNV, p.TenNV, p.ThongTinLienHe ?? "", p.LyDo ?? "", p.TrangThai, p.MatKhauTam ?? "", p.NguoiDuyet ?? "", p.LyDoTuChoi ?? "", p.NgayTao);
            _dgvPwdResets.DataSource = dt;
        }

        private async Task XuLyDuyetQuenMatKhauAsync(bool approve)
        {
            if (_dgvPwdResets.CurrentRow == null || !int.TryParse(_dgvPwdResets.CurrentRow.Cells["ID"].Value?.ToString(), out int id))
            {
                MessageBox.Show("Vui lòng chọn một yêu cầu quên mật khẩu.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string reason = _txtPwdRejectReason.Text.Trim();
            if (!approve && string.IsNullOrWhiteSpace(reason))
            {
                MessageBox.Show("Vui lòng nhập lý do từ chối.", "Thiếu lý do", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                TcpActions.ReviewPasswordReset,
                _sessionToken,
                _adminMaNV,
                new ReviewPasswordResetRequestData
                {
                    Id = id,
                    Approve = approve,
                    MatKhauTam = _txtPwdTemp.Text.Trim(),
                    LyDoTuChoi = reason
                });

            if (res.Success)
            {
                _txtPwdTemp.Clear();
                _txtPwdRejectReason.Clear();
                await TaiYeuCauQuenMatKhauAsync();
                MessageBox.Show(res.Message, "Quên mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(res.FormatErrorDisplay("Không thể xử lý yêu cầu."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task TaiDanhSachTangCaAsync()
        {
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            int thang = _cboOtThang.SelectedItem is int m ? m : defM;
            int nam = _cboOtNam.SelectedItem is int y ? y : defY;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetAllOvertime, _sessionToken, _adminMaNV, new HistoryRequestData { Thang = thang, Nam = nam });
            if (IsDisposed || !res.Success) return;
            BindOvertimes(res.DeserializeData<List<OvertimeDto>>() ?? new());
        }

        private void BindOvertimes(List<OvertimeDto> list)
        {
            _overtimes = list;
            var dt = new DataTable();
            dt.Columns.Add("ID");
            dt.Columns.Add("Mã NV");
            dt.Columns.Add("Họ tên");
            dt.Columns.Add("Ngày OT");
            dt.Columns.Add("Từ giờ");
            dt.Columns.Add("Đến giờ");
            dt.Columns.Add("Số giờ");
            dt.Columns.Add("Hệ số");
            dt.Columns.Add("Ghi chú");
            dt.Columns.Add("Người tạo");

            foreach (OvertimeDto o in list)
                dt.Rows.Add(o.ID, o.MaNV, o.TenNV, o.NgayTangCa, o.TuGio ?? "-", o.DenGio ?? "-", $"{o.SoGio:0.##}h", $"x{o.HeSoLuong:0.##}", o.GhiChu ?? "", o.NguoiTao);
            _dgvOvertime.DataSource = dt;
        }

        private async void BtnXoaTangCa_Click(object? sender, EventArgs e)
        {
            if (_dgvOvertime.CurrentRow == null || !int.TryParse(_dgvOvertime.CurrentRow.Cells["ID"].Value?.ToString(), out int id))
                return;

            if (MessageBox.Show($"Xác nhận xóa bản ghi tăng ca #{id}?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.DeleteOvertime, _sessionToken, _adminMaNV, new { id });
            if (res.Success)
                await Task.WhenAll(TaiDanhSachTangCaAsync(), TaiBangLuongCongTyAsync());
            else
                MessageBox.Show(res.FormatErrorDisplay("Không thể xóa tăng ca."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private async Task TaiChamCongCongTyAsync()
        {
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            int thang = _cboAttThang.SelectedItem is int m ? m : defM;
            int nam = _cboAttNam.SelectedItem is int y ? y : defY;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetAllAttendance, _sessionToken, _adminMaNV, new HistoryRequestData { Thang = thang, Nam = nam });
            if (!IsDisposed && res.Success)
                BindAttendance(res.DeserializeData<List<HistoryItemDto>>() ?? new());
        }

        private async Task TaiAuditLogSuaCongAsync()
        {
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            int thang = _cboAttThang.SelectedItem is int m ? m : defM;
            int nam = _cboAttNam.SelectedItem is int y ? y : defY;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetAllAttendanceEditLogs, _sessionToken, _adminMaNV, new HistoryRequestData { Thang = thang, Nam = nam });
            if (!IsDisposed && res.Success)
                BindAuditLogs(res.DeserializeData<List<AttendanceEditLogDto>>() ?? new());
        }

        private void BindAttendance(List<HistoryItemDto> records)
        {
            _allAttendance = records;
            var dt = new DataTable();
            dt.Columns.Add("Mã NV");
            dt.Columns.Add("Họ tên");
            dt.Columns.Add("Ngày");
            dt.Columns.Add("Ca");
            dt.Columns.Add("Giờ vào");
            dt.Columns.Add("Giờ ra");
            dt.Columns.Add("Số giờ");
            dt.Columns.Add("Trạng thái");

            int dungGio = 0, diMuon = 0, chuaOut = 0;
            foreach (HistoryItemDto r in records)
            {
                if (r.TrangThai == "DungGio") dungGio++;
                else if (r.TrangThai is "DiMuon" or "VeSom" or "DiMuonVeSom") diMuon++;
                if (string.IsNullOrWhiteSpace(r.GioRa)) chuaOut++;

                dt.Rows.Add(r.MaNV, r.TenNV, r.NgayChamCong, r.TenCa, r.GioVao, string.IsNullOrWhiteSpace(r.GioRa) ? "Chưa ra" : r.GioRa, r.SoGioLam > 0 ? $"{r.SoGioLam:0.00}h" : "-", r.TrangThai);
            }

            _dgvAttendance.DataSource = dt;
            _chartCompany.Series = new ISeries[]
            {
                new ColumnSeries<int>
                {
                    Name = "Lượt",
                    Values = new[] { dungGio, diMuon, chuaOut },
                    Fill = new SolidColorPaint(new SKColor(22, 87, 181)),
                    DataLabelsPaint = new SolidColorPaint(new SKColor(20, 43, 76)),
                    DataLabelsSize = 14
                }
            };
            _chartCompany.XAxes = new[] { new Axis { Labels = new[] { "Đúng giờ", "Muộn / sớm", "Chưa ra ca" }, TextSize = 11 } };
        }

        private void BindAuditLogs(List<AttendanceEditLogDto> logs)
        {
            var dt = new DataTable();
            dt.Columns.Add("Mã NV");
            dt.Columns.Add("Họ tên");
            dt.Columns.Add("Ngày công");
            dt.Columns.Add("Giờ cũ (Vào - Ra)");
            dt.Columns.Add("Giờ mới (Vào - Ra)");
            dt.Columns.Add("Trạng thái cũ → mới");
            dt.Columns.Add("Người sửa");
            dt.Columns.Add("Thời gian sửa");
            dt.Columns.Add("Lý do sửa");

            foreach (AttendanceEditLogDto l in logs)
            {
                dt.Rows.Add(
                    l.MaNV, l.TenNV, l.NgayChamCong,
                    $"{l.GioVaoCu} - {l.GioRaCu}",
                    $"{l.GioVaoMoi} - {l.GioRaMoi}",
                    $"{UiTheme.FormatStatusVietnamese(l.TrangThaiCu)} → {UiTheme.FormatStatusVietnamese(l.TrangThaiMoi)}",
                    l.NguoiSua, l.ThoiGianSua, l.LyDo);
            }
            _dgvAuditLogs.DataSource = dt;
        }

        private async void BtnChinhSuaCong_Click(object? sender, EventArgs e)
        {
            HistoryItemDto? selected = null;
            if (_dgvAttendance.CurrentRow != null)
            {
                string? ma = _dgvAttendance.CurrentRow.Cells["Mã NV"].Value?.ToString();
                string? ngay = _dgvAttendance.CurrentRow.Cells["Ngày"].Value?.ToString();
                selected = _allAttendance.FirstOrDefault(x => x.MaNV == ma && x.NgayChamCong == ngay);
            }

            using var dlg = new FormSuaCongDialog(_sessionToken, _adminMaNV, _employees, selected);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                await Task.WhenAll(TaiChamCongCongTyAsync(), TaiAuditLogSuaCongAsync(), TaiBangLuongCongTyAsync());
            }
        }

        private async Task TaiBangLuongCongTyAsync()
        {
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            int thang = _cboPayThang.SelectedItem is int m ? m : defM;
            int nam = _cboPayNam.SelectedItem is int y ? y : defY;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetAllPayroll, _sessionToken, _adminMaNV, new PayrollRequestData { Thang = thang, Nam = nam });
            if (!IsDisposed && res.Success)
                BindPayroll(res.DeserializeData<List<PayrollSummaryDto>>() ?? new());
        }

        private void BindPayroll(List<PayrollSummaryDto> list)
        {
            _payrolls = list;
            var dt = new DataTable();
            dt.Columns.Add("Mã NV");
            dt.Columns.Add("Họ tên");
            dt.Columns.Add("Lương CB");
            dt.Columns.Add("Công (Làm+Phép)");
            dt.Columns.Add("Nghỉ KL");
            dt.Columns.Add("Tổng giờ");
            dt.Columns.Add("Giờ OT");
            dt.Columns.Add("Phút muộn/sớm");
            dt.Columns.Add("Lương ngày công");
            dt.Columns.Add("Tiền OT");
            dt.Columns.Add("Trừ muộn/sớm");
            dt.Columns.Add("Thực lĩnh");
            dt.Columns.Add("Trạng thái");

            decimal total = 0m, totalOt = 0m;
            int totalMins = 0;

            foreach (PayrollSummaryDto p in list)
            {
                dt.Rows.Add(
                    p.MaNV, p.TenNV, UiTheme.FormatVnd(p.MucLuongCoBan),
                    $"{p.SoNgayCong:0.0} / {p.SoNgayCongChuan}", $"{p.SoNgayNghiKhongLuong:0.0}",
                    $"{p.TongGioLam:0.0}h", $"{p.GioTangCa:0.##}h", $"{p.TongPhutDiMuonVeSom}p",
                    UiTheme.FormatVnd(p.LuongNgayCong), UiTheme.FormatVnd(p.TienTangCa),
                    UiTheme.FormatVnd(p.TienPhatDiMuon), UiTheme.FormatVnd(p.ThucLinh),
                    p.DaChotLuong ? (p.IsAutoClosed ? "Chốt ngày 25" : "Đã chốt") : "Tạm tính");

                total += p.ThucLinh;
                totalOt += p.GioTangCa;
                totalMins += p.TongPhutDiMuonVeSom;
            }

            _dgvPayroll.DataSource = dt;
            if (_dgvPayroll.Columns.Contains("Thực lĩnh")) _dgvPayroll.Columns["Thực lĩnh"]!.DisplayIndex = 2;
            _kpiPayEmp.Text = $"{list.Count} nhân viên";
            _kpiPayTotal.Text = UiTheme.FormatVnd(total);
            _kpiPayOt.Text = $"{totalOt:0.##} giờ";
            _kpiPayLate.Text = $"{totalMins} phút";
        }

        private async void BtnSaveAllPayroll_Click(object? sender, EventArgs e)
        {
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            int thang = _cboPayThang.SelectedItem is int m ? m : defM;
            int nam = _cboPayNam.SelectedItem is int y ? y : defY;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.SaveAllPayroll, _sessionToken, _adminMaNV, new PayrollRequestData { Thang = thang, Nam = nam });
            if (!IsDisposed && res.Success)
            {
                BindPayroll(res.DeserializeData<List<PayrollSummaryDto>>() ?? new());
                MessageBox.Show(res.Message, "Chốt lương toàn công ty", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else if (!IsDisposed)
            {
                MessageBox.Show(res.FormatErrorDisplay("Chốt lương thất bại."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnExportCompanyPayroll_Click(object? sender, EventArgs e)
        {
            if (_payrolls.Count == 0)
            {
                MessageBox.Show("Chưa có dữ liệu bảng lương để xuất.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            int thang = _cboPayThang.SelectedItem is int m ? m : defM;
            int nam = _cboPayNam.SelectedItem is int y ? y : defY;
            using var sfd = new SaveFileDialog { Filter = "Excel Workbook (*.xlsx)|*.xlsx", FileName = $"BangLuongCongTy_{nam}_{thang:00}.xlsx" };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                ExcelExportHelper.ExportCompanyPayroll(sfd.FileName, thang, nam, _payrolls);
                MessageBox.Show("Xuất Excel bảng lương thành công!", "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void BtnExportCompanyAttendance_Click(object? sender, EventArgs e)
        {
            if (_allAttendance.Count == 0)
            {
                MessageBox.Show("Chưa có dữ liệu chấm công để xuất.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            int thang = _cboAttThang.SelectedItem is int m ? m : defM;
            int nam = _cboAttNam.SelectedItem is int y ? y : defY;
            using var sfd = new SaveFileDialog { Filter = "Excel Workbook (*.xlsx)|*.xlsx", FileName = $"ChamCongCongTy_{nam}_{thang:00}.xlsx" };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                ExcelExportHelper.ExportCompanyAttendance(sfd.FileName, thang, nam, _allAttendance);
                MessageBox.Show("Xuất Excel chấm công thành công!", "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        public void ApplyDemoVisualState()
        {
            _employees = new List<EmployeeDto>
            {
                new() { MaNV = "ADMIN", Ten = "Quản trị viên", ChucVu = "Admin", MucLuong = 18_000_000m, SoNgayCongChuan = 26, SoNgayPhepConLai = 1.0m },
                new() { MaNV = "NV001", Ten = "Nguyễn Văn An", ChucVu = "NhanVien", MucLuong = 10_400_000m, SoNgayCongChuan = 26, SoNgayPhepConLai = 1.0m },
                new() { MaNV = "NV002", Ten = "Trần Thị Bình", ChucVu = "NhanVien", MucLuong = 9_100_000m, SoNgayCongChuan = 26, SoNgayPhepConLai = 1.0m }
            };
            RenderEmployeeGrid();
            _txtEmpMa.Text = "NV001";
            _txtEmpTen.Text = "Nguyễn Văn An";
            _txtEmpSalary.Text = "10400000";
            _txtEmpStdDays.Text = "26";
            _txtEmpLeaveBal.Text = "1.0";

            BindLeaves(new List<LeaveRequestDto>
            {
                new() { ID = 1, MaNV = "NV001", TenNV = "Nguyễn Văn An", SoNgayPhepConLai = 1.0m, NgayNghi = "2026-12-16", ThoiLuong = "CaNgay", SoNgay = 1.0m, LoaiNghi = "CoLuong", LyDo = "Việc gia đình", TrangThai = "ChoDuyet" }
            });
            BindPwdResetLogs(new List<PasswordResetLogDto>
            {
                new() { ID = 1, MaNV = "NV002", TenNV = "Trần Thị Bình", ThongTinLienHe = "0901234567", LyDo = "Quên mật khẩu khi cài lại máy", TrangThai = "ChoDuyet", NgayTao = "2026-12-15 10:15:00" }
            });
            BindOvertimes(new List<OvertimeDto>
            {
                new() { ID = 1, MaNV = "NV001", TenNV = "Nguyễn Văn An", NgayTangCa = "2026-12-14", TuGio = "17:30", DenGio = "19:30", SoGio = 2.0m, HeSoLuong = 1.5m, GhiChu = "Hoàn tất báo cáo", NguoiTao = "ADMIN" }
            });
            BindPayroll(new List<PayrollSummaryDto>
            {
                new() { MaNV = "ADMIN", TenNV = "Quản trị viên", MucLuongCoBan = 18_000_000m, SoNgayCongChuan = 26, SoNgayCong = 5m, TongGioLam = 40m, LuongNgayCong = 3_461_538m, ThucLinh = 3_461_538m, DaChotLuong = true },
                new() { MaNV = "NV001", TenNV = "Nguyễn Văn An", MucLuongCoBan = 10_400_000m, SoNgayCongChuan = 26, SoNgayCong = 4m, TongGioLam = 32m, GioTangCa = 2m, TongPhutDiMuonVeSom = 15, LuongNgayCong = 1_600_000m, TienTangCa = 150_000m, TienPhatDiMuon = 12_500m, ThucLinh = 1_737_500m, DaChotLuong = false },
                new() { MaNV = "NV002", TenNV = "Trần Thị Bình", MucLuongCoBan = 9_100_000m, SoNgayCongChuan = 26, SoNgayCong = 4m, TongGioLam = 32m, LuongNgayCong = 1_400_000m, ThucLinh = 1_400_000m, DaChotLuong = false }
            });
        }
    }
}
