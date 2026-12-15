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
            SuspendLayout();
            Text = $"Quản trị hệ thống (Admin) — {_adminTen}";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1260, 740);
            MinimumSize = new Size(1060, 640);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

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
            headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106F));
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
                Text = "BẢNG ĐIỀU KHIỂN QUẢN TRỊ VIÊN (ADMIN)",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            }, 0, 0);

            titleStack.Controls.Add(new Label
            {
                Text = "Nhân sự & Lương  •  Duyệt đơn nghỉ phép  •  Duyệt quên mật khẩu  •  Tăng ca (OT)  •  Sửa công & Audit Log  •  Chốt lương kỳ 26→25",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            }, 0, 1);

            var closeWrap = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(8, 6, 0, 6) };
            var btnClose = new ModernButton
            {
                Text = "Đóng",
                Dock = DockStyle.Fill,
                BaseColor = Color.FromArgb(51, 65, 85),
                HoverColor = UiTheme.RoseDark
            };
            btnClose.Click += (_, _) => Close();
            closeWrap.Controls.Add(btnClose);

            headerGrid.Controls.Add(titleStack, 0, 0);
            headerGrid.Controls.Add(closeWrap, 1, 0);
            header.Controls.Add(headerGrid);

            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.8F, FontStyle.Bold),
                Padding = new Point(10, 6)
            };

            var tabEmployees = new TabPage("👥 Nhân viên & Lương") { BackColor = UiTheme.Canvas, Padding = new Padding(12) };
            var tabLeaves = new TabPage("📝 Duyệt nghỉ phép") { BackColor = UiTheme.Canvas, Padding = new Padding(12) };
            var tabPwdReset = new TabPage("🔑 Quên mật khẩu") { BackColor = UiTheme.Canvas, Padding = new Padding(12) };
            var tabOvertime = new TabPage("⏱ Tăng ca (OT)") { BackColor = UiTheme.Canvas, Padding = new Padding(12) };
            var tabAttendance = new TabPage("📊 Chấm công & Sửa công") { BackColor = UiTheme.Canvas, Padding = new Padding(12) };
            var tabPayroll = new TabPage("💰 Bảng lương (26→25)") { BackColor = UiTheme.Canvas, Padding = new Padding(12) };

            BuildEmployeesTab(tabEmployees);
            BuildLeavesTab(tabLeaves);
            BuildPasswordResetTab(tabPwdReset);
            BuildOvertimeTab(tabOvertime);
            BuildAttendanceTab(tabAttendance);
            BuildPayrollTab(tabPayroll);

            tabs.TabPages.Add(tabEmployees);
            tabs.TabPages.Add(tabLeaves);
            tabs.TabPages.Add(tabPwdReset);
            tabs.TabPages.Add(tabOvertime);
            tabs.TabPages.Add(tabAttendance);
            tabs.TabPages.Add(tabPayroll);

            Controls.Add(tabs);
            Controls.Add(header);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        // -------------------- TAB 1: EMPLOYEES --------------------

        private void BuildEmployeesTab(TabPage tab)
        {
            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var leftCard = new RoundedPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0), Padding = new Padding(14) };
            var searchBar = new Panel { Dock = DockStyle.Top, Height = 44 };
            _txtSearchEmp = new TextBox
            {
                Location = new Point(0, 6),
                Size = new Size(260, 29),
                Font = UiTheme.FontBody,
                PlaceholderText = "Tìm theo mã NV hoặc họ tên..."
            };
            _txtSearchEmp.TextChanged += (_, _) => RenderEmployeeGrid();

            var btnRefreshEmp = new ModernButton
            {
                Text = "⟳ Tải lại",
                Size = new Size(100, 32),
                Location = new Point(272, 4),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark,
                Font = UiTheme.FontSmallBold
            };
            btnRefreshEmp.Click += async (_, _) => await TaiDanhSachNhanVienAsync();

            var btnAddEmp = new ModernButton
            {
                Text = "+ Tạo NV",
                Size = new Size(105, 32),
                Location = new Point(380, 4),
                BaseColor = UiTheme.Emerald,
                HoverColor = UiTheme.EmeraldDark,
                Font = UiTheme.FontSmallBold
            };
            btnAddEmp.Click += async (_, _) =>
            {
                using var frm = new FormDangKy(_sessionToken, _adminMaNV);
                if (frm.ShowDialog(this) == DialogResult.OK)
                    await TaiDanhSachNhanVienAsync();
            };

            var btnDeleteEmp = new ModernButton
            {
                Text = "🗑 Xóa NV",
                Size = new Size(105, 32),
                Location = new Point(493, 4),
                BaseColor = UiTheme.Rose,
                HoverColor = UiTheme.RoseDark,
                Font = UiTheme.FontSmallBold
            };
            btnDeleteEmp.Click += BtnDeleteEmp_Click;

            searchBar.Controls.Add(btnDeleteEmp);
            searchBar.Controls.Add(btnAddEmp);
            searchBar.Controls.Add(btnRefreshEmp);
            searchBar.Controls.Add(_txtSearchEmp);

            _dgvEmployees = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvEmployees);
            _dgvEmployees.SelectionChanged += DgvEmployees_SelectionChanged;

            leftCard.Controls.Add(_dgvEmployees);
            leftCard.Controls.Add(searchBar);

            var rightCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(18) };
            rightCard.Controls.Add(new Label
            {
                Text = "CHỈNH SỬA THÔNG TIN, CÔNG CHUẨN & QUỸ PHÉP",
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(18, 14)
            });

            int y = 50;
            _txtEmpMa = AddInput(rightCard, "Mã nhân viên", ref y, readOnly: true);
            _txtEmpTen = AddInput(rightCard, "Họ và tên", ref y);

            rightCard.Controls.Add(new Label { Text = "Chức vụ", Font = UiTheme.FontSmallBold, ForeColor = UiTheme.TextPrimary, AutoSize = true, Location = new Point(18, y) });
            rightCard.Controls.Add(new Label { Text = "Công chuẩn / kỳ", Font = UiTheme.FontSmallBold, ForeColor = UiTheme.TextPrimary, AutoSize = true, Location = new Point(205, y) });
            rightCard.Controls.Add(new Label { Text = "Phép còn lại", Font = UiTheme.FontSmallBold, ForeColor = UiTheme.TextPrimary, AutoSize = true, Location = new Point(328, y) });

            _cboEmpRole = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(18, y + 22),
                Size = new Size(175, 30),
                Font = UiTheme.FontBody
            };
            _cboEmpRole.Items.AddRange(new object[] { "NhanVien", "Admin" });
            _cboEmpRole.SelectedIndex = 0;

            _txtEmpStdDays = new TextBox { Location = new Point(205, y + 22), Size = new Size(110, 29), Font = UiTheme.FontBody, Text = "26" };
            _txtEmpLeaveBal = new TextBox { Location = new Point(328, y + 22), Size = new Size(110, 29), Font = UiTheme.FontBody, Text = "1.0" };

            rightCard.Controls.Add(_cboEmpRole);
            rightCard.Controls.Add(_txtEmpStdDays);
            rightCard.Controls.Add(_txtEmpLeaveBal);
            y += 64;

            _txtEmpSalary = AddInput(rightCard, "Mức lương cơ bản (VNĐ/tháng)", ref y);

            var btnSaveEmp = new ModernButton
            {
                Text = "✓  Lưu thay đổi nhân viên",
                Location = new Point(18, y + 4),
                Size = new Size(420, 40),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark
            };
            btnSaveEmp.Click += BtnSaveEmp_Click;
            rightCard.Controls.Add(btnSaveEmp);
            y += 58;

            rightCard.Controls.Add(new Label
            {
                Text = "Đặt lại mật khẩu trực tiếp cho nhân viên đang chọn",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextSecondary,
                AutoSize = true,
                Location = new Point(18, y)
            });

            _txtResetPass = new TextBox { Location = new Point(18, y + 24), Size = new Size(275, 29), Font = UiTheme.FontBody, Text = "123456" };
            var btnResetPass = new ModernButton
            {
                Text = "Đặt lại MK",
                Location = new Point(303, y + 22),
                Size = new Size(135, 34),
                BaseColor = UiTheme.Amber,
                HoverColor = Color.FromArgb(217, 119, 6),
                Font = UiTheme.FontSmallBold
            };
            btnResetPass.Click += BtnResetPass_Click;
            rightCard.Controls.Add(btnResetPass);
            rightCard.Controls.Add(_txtResetPass);

            var btnDeleteEmpDetail = new ModernButton
            {
                Text = "🗑  Xóa tài khoản nhân viên đang chọn",
                Location = new Point(18, y + 72),
                Size = new Size(420, 38),
                BaseColor = UiTheme.Rose,
                HoverColor = UiTheme.RoseDark,
                Font = UiTheme.FontSmallBold
            };
            btnDeleteEmpDetail.Click += BtnDeleteEmp_Click;
            rightCard.Controls.Add(btnDeleteEmpDetail);

            split.Controls.Add(leftCard, 0, 0);
            split.Controls.Add(rightCard, 1, 0);
            tab.Controls.Add(split);
        }

        // -------------------- TAB 2: LEAVE APPROVALS --------------------

        private void BuildLeavesTab(TabPage tab)
        {
            var topCard = new RoundedPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(14, 11, 14, 11) };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };

            flow.Controls.Add(new Label { Text = "Lọc trạng thái:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 8, 0) });
            _cboLeaveFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140, Margin = new Padding(0, 6, 12, 0) };
            _cboLeaveFilter.Items.AddRange(new object[] { "Tất cả", "ChoDuyet", "DaDuyet", "TuChoi" });
            _cboLeaveFilter.SelectedIndex = 0;
            _cboLeaveFilter.SelectedIndexChanged += async (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(_sessionToken)) await TaiDanhSachDonNghiAsync();
            };
            flow.Controls.Add(_cboLeaveFilter);

            var btnRefresh = new ModernButton { Text = "⟳ Tải lại", Size = new Size(105, 36), BaseColor = UiTheme.Primary, HoverColor = UiTheme.PrimaryDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 14, 0) };
            btnRefresh.Click += async (_, _) => await TaiDanhSachDonNghiAsync();
            flow.Controls.Add(btnRefresh);

            flow.Controls.Add(new Label { Text = "Lý do từ chối:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });
            _txtLeaveRejectReason = new TextBox { Width = 260, Margin = new Padding(0, 7, 12, 0), Font = UiTheme.FontBody, PlaceholderText = "Nhập lý do nếu từ chối..." };
            flow.Controls.Add(_txtLeaveRejectReason);

            var btnApprove = new ModernButton { Text = "✓ Duyệt đơn", Size = new Size(130, 36), BaseColor = UiTheme.Emerald, HoverColor = UiTheme.EmeraldDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 8, 0) };
            btnApprove.Click += async (_, _) => await XuLyDuyetDonNghiAsync(approve: true);

            var btnReject = new ModernButton { Text = "✕ Từ chối", Size = new Size(120, 36), BaseColor = UiTheme.Rose, HoverColor = UiTheme.RoseDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 0, 0) };
            btnReject.Click += async (_, _) => await XuLyDuyetDonNghiAsync(approve: false);

            flow.Controls.Add(btnApprove);
            flow.Controls.Add(btnReject);
            topCard.Controls.Add(flow);

            var gridCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            _dgvLeaves = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvLeaves);
            _dgvLeaves.CellFormatting += (_, e) => FormatLeaveAndStatusCells(_dgvLeaves, e);
            gridCard.Controls.Add(_dgvLeaves);

            tab.Controls.Add(gridCard);
            tab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            tab.Controls.Add(topCard);
        }

        // -------------------- TAB 3: PASSWORD RESET APPROVALS --------------------

        private void BuildPasswordResetTab(TabPage tab)
        {
            var topCard = new RoundedPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(14, 11, 14, 11) };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };

            flow.Controls.Add(new Label { Text = "Trạng thái:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });
            _cboPwdFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125, Margin = new Padding(0, 6, 10, 0) };
            _cboPwdFilter.Items.AddRange(new object[] { "Tất cả", "ChoDuyet", "DaDuyet", "TuChoi" });
            _cboPwdFilter.SelectedIndex = 0;
            _cboPwdFilter.SelectedIndexChanged += async (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(_sessionToken)) await TaiYeuCauQuenMatKhauAsync();
            };
            flow.Controls.Add(_cboPwdFilter);

            var btnRefresh = new ModernButton { Text = "⟳ Tải lại", Size = new Size(95, 36), BaseColor = UiTheme.Primary, HoverColor = UiTheme.PrimaryDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 10, 0) };
            btnRefresh.Click += async (_, _) => await TaiYeuCauQuenMatKhauAsync();
            flow.Controls.Add(btnRefresh);

            flow.Controls.Add(new Label { Text = "MK tạm:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 4, 0) });
            _txtPwdTemp = new TextBox { Width = 140, Margin = new Padding(0, 7, 10, 0), Font = UiTheme.FontBody, PlaceholderText = "Để trống = tự sinh" };
            flow.Controls.Add(_txtPwdTemp);

            flow.Controls.Add(new Label { Text = "Lý do từ chối:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 4, 0) });
            _txtPwdRejectReason = new TextBox { Width = 175, Margin = new Padding(0, 7, 10, 0), Font = UiTheme.FontBody, PlaceholderText = "Nếu từ chối..." };
            flow.Controls.Add(_txtPwdRejectReason);

            var btnApprove = new ModernButton { Text = "✓ Duyệt & Cấp MK tạm", Size = new Size(165, 36), BaseColor = UiTheme.Emerald, HoverColor = UiTheme.EmeraldDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 8, 0) };
            btnApprove.Click += async (_, _) => await XuLyDuyetQuenMatKhauAsync(approve: true);

            var btnReject = new ModernButton { Text = "✕ Từ chối", Size = new Size(105, 36), BaseColor = UiTheme.Rose, HoverColor = UiTheme.RoseDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 0, 0) };
            btnReject.Click += async (_, _) => await XuLyDuyetQuenMatKhauAsync(approve: false);

            flow.Controls.Add(btnApprove);
            flow.Controls.Add(btnReject);
            topCard.Controls.Add(flow);

            var gridCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            _dgvPwdResets = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvPwdResets);
            _dgvPwdResets.CellFormatting += (_, e) => FormatLeaveAndStatusCells(_dgvPwdResets, e);
            gridCard.Controls.Add(_dgvPwdResets);

            tab.Controls.Add(gridCard);
            tab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            tab.Controls.Add(topCard);
        }

        // -------------------- TAB 4: OVERTIME (OT) --------------------

        private void BuildOvertimeTab(TabPage tab)
        {
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            var topCard = new RoundedPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(14, 11, 14, 11) };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };

            flow.Controls.Add(new Label { Text = "Kỳ tháng:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });
            _cboOtThang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80, Margin = new Padding(0, 6, 10, 0) };
            for (int m = 1; m <= 12; m++) _cboOtThang.Items.Add(m);
            _cboOtThang.SelectedItem = defM;
            flow.Controls.Add(_cboOtThang);

            flow.Controls.Add(new Label { Text = "Năm:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });
            _cboOtNam = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90, Margin = new Padding(0, 6, 16, 0) };
            for (int y = DateTime.Today.Year - 2; y <= DateTime.Today.Year + 1; y++) _cboOtNam.Items.Add(y);
            _cboOtNam.SelectedItem = defY;
            flow.Controls.Add(_cboOtNam);

            var btnLoad = new ModernButton { Text = "⟳ Tải DS Tăng ca", Size = new Size(145, 36), BaseColor = UiTheme.Primary, HoverColor = UiTheme.PrimaryDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 10, 0) };
            btnLoad.Click += async (_, _) => await TaiDanhSachTangCaAsync();

            var btnCreate = new ModernButton { Text = "+ Tạo ca tăng ca (OT)", Size = new Size(175, 36), BaseColor = UiTheme.Emerald, HoverColor = UiTheme.EmeraldDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 10, 0) };
            btnCreate.Click += async (_, _) =>
            {
                using var dlg = new FormTaoTangCaDialog(_sessionToken, _adminMaNV, _employees);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    await Task.WhenAll(TaiDanhSachTangCaAsync(), TaiBangLuongCongTyAsync());
            };

            var btnDel = new ModernButton { Text = "Xóa OT đã chọn", Size = new Size(145, 36), BaseColor = UiTheme.Rose, HoverColor = UiTheme.RoseDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 0, 0) };
            btnDel.Click += BtnXoaTangCa_Click;

            flow.Controls.Add(btnLoad);
            flow.Controls.Add(btnCreate);
            flow.Controls.Add(btnDel);
            topCard.Controls.Add(flow);

            var gridCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            _dgvOvertime = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvOvertime);
            gridCard.Controls.Add(_dgvOvertime);

            tab.Controls.Add(gridCard);
            tab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            tab.Controls.Add(topCard);
        }

        // -------------------- TAB 5: ATTENDANCE & AUDIT LOG --------------------

        private void BuildAttendanceTab(TabPage tab)
        {
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            var topCard = new RoundedPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(14, 11, 14, 11) };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };

            flow.Controls.Add(new Label { Text = "Kỳ tháng:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });
            _cboAttThang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80, Margin = new Padding(0, 6, 10, 0) };
            for (int m = 1; m <= 12; m++) _cboAttThang.Items.Add(m);
            _cboAttThang.SelectedItem = defM;
            flow.Controls.Add(_cboAttThang);

            flow.Controls.Add(new Label { Text = "Năm:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });
            _cboAttNam = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90, Margin = new Padding(0, 6, 14, 0) };
            for (int y = DateTime.Today.Year - 2; y <= DateTime.Today.Year + 1; y++) _cboAttNam.Items.Add(y);
            _cboAttNam.SelectedItem = defY;
            flow.Controls.Add(_cboAttNam);

            var btnLoad = new ModernButton { Text = "⟳ Tải công & Log", Size = new Size(145, 36), BaseColor = UiTheme.Primary, HoverColor = UiTheme.PrimaryDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 10, 0) };
            btnLoad.Click += async (_, _) => await Task.WhenAll(TaiChamCongCongTyAsync(), TaiAuditLogSuaCongAsync());

            var btnEdit = new ModernButton { Text = "✏ Chỉnh sửa / Bổ sung công", Size = new Size(205, 36), BaseColor = UiTheme.Amber, HoverColor = Color.FromArgb(217, 119, 6), Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 10, 0) };
            btnEdit.Click += BtnChinhSuaCong_Click;

            var btnExport = new ModernButton { Text = "⬇ Xuất Excel Chấm Công", Size = new Size(180, 36), BaseColor = UiTheme.Emerald, HoverColor = UiTheme.EmeraldDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 0, 0) };
            btnExport.Click += BtnExportCompanyAttendance_Click;

            flow.Controls.Add(btnLoad);
            flow.Controls.Add(btnEdit);
            flow.Controls.Add(btnExport);
            topCard.Controls.Add(flow);

            var mainRows = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            mainRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            mainRows.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
            mainRows.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));

            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var gridCard = new RoundedPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0), Padding = new Padding(14) };
            _dgvAttendance = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvAttendance);
            _dgvAttendance.CellFormatting += (_, e) => FormatLeaveAndStatusCells(_dgvAttendance, e);
            gridCard.Controls.Add(_dgvAttendance);

            var chartCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            chartCard.Controls.Add(new Label { Text = "TỔNG QUAN TRẠNG THÁI CHẤM CÔNG", Dock = DockStyle.Top, Height = 26, Font = UiTheme.FontSection, ForeColor = UiTheme.TextPrimary });
            _chartCompany = new CartesianChart { Dock = DockStyle.Fill, BackColor = UiTheme.Surface };
            chartCard.Controls.Add(_chartCompany);
            _chartCompany.BringToFront();

            split.Controls.Add(gridCard, 0, 0);
            split.Controls.Add(chartCard, 1, 0);

            var auditCard = new RoundedPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0), Padding = new Padding(14) };
            auditCard.Controls.Add(new Label { Text = "AUDIT LOG CHỈNH SỬA CÔNG (AttendanceEditLogs)", Dock = DockStyle.Top, Height = 26, Font = UiTheme.FontSection, ForeColor = UiTheme.TextPrimary });
            _dgvAuditLogs = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvAuditLogs);
            auditCard.Controls.Add(_dgvAuditLogs);
            _dgvAuditLogs.BringToFront();

            mainRows.Controls.Add(split, 0, 0);
            mainRows.Controls.Add(auditCard, 0, 1);

            tab.Controls.Add(mainRows);
            tab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            tab.Controls.Add(topCard);
        }

        // -------------------- TAB 6: COMPANY PAYROLL (CYCLE 26->25) --------------------

        private void BuildPayrollTab(TabPage tab)
        {
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            var topCard = new RoundedPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(14, 11, 14, 11) };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };

            flow.Controls.Add(new Label { Text = "Kỳ tháng:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });
            _cboPayThang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 76, Margin = new Padding(0, 6, 10, 0) };
            for (int m = 1; m <= 12; m++) _cboPayThang.Items.Add(m);
            _cboPayThang.SelectedItem = defM;
            _cboPayThang.SelectedIndexChanged += (_, _) => UpdatePayCycleLabel();
            flow.Controls.Add(_cboPayThang);

            flow.Controls.Add(new Label { Text = "Năm:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });
            _cboPayNam = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 86, Margin = new Padding(0, 6, 12, 0) };
            for (int y = DateTime.Today.Year - 2; y <= DateTime.Today.Year + 1; y++) _cboPayNam.Items.Add(y);
            _cboPayNam.SelectedItem = defY;
            _cboPayNam.SelectedIndexChanged += (_, _) => UpdatePayCycleLabel();
            flow.Controls.Add(_cboPayNam);

            _lblPayCycle = new Label { Text = "", AutoSize = true, Font = UiTheme.FontSmallBold, ForeColor = UiTheme.Primary, Margin = new Padding(0, 10, 14, 0) };
            UpdatePayCycleLabel();
            flow.Controls.Add(_lblPayCycle);

            var btnCalc = new ModernButton { Text = "⟳ Tính bảng lương", Size = new Size(148, 36), BaseColor = UiTheme.Primary, HoverColor = UiTheme.PrimaryDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 8, 0) };
            btnCalc.Click += async (_, _) => await TaiBangLuongCongTyAsync();

            var btnSaveAll = new ModernButton { Text = "✓ Chốt & Lưu toàn bộ SQL", Size = new Size(185, 36), BaseColor = UiTheme.Emerald, HoverColor = UiTheme.EmeraldDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 8, 0) };
            btnSaveAll.Click += BtnSaveAllPayroll_Click;

            var btnExportPay = new ModernButton { Text = "⬇ Xuất Excel", Size = new Size(135, 36), BaseColor = UiTheme.Violet, HoverColor = Color.FromArgb(109, 40, 217), Font = UiTheme.FontSmallBold, Margin = new Padding(0, 2, 0, 0) };
            btnExportPay.Click += BtnExportCompanyPayroll_Click;

            flow.Controls.Add(btnCalc);
            flow.Controls.Add(btnSaveAll);
            flow.Controls.Add(btnExportPay);
            topCard.Controls.Add(flow);

            var kpiGrid = new TableLayoutPanel { Dock = DockStyle.Top, Height = 94, ColumnCount = 4, RowCount = 1 };
            for (int i = 0; i < 4; i++) kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _kpiPayEmp = AddKpi(kpiGrid, 0, "Tổng số nhân viên", "0", UiTheme.Primary);
            _kpiPayTotal = AddKpi(kpiGrid, 1, "Tổng quỹ lương thực lĩnh", "0 đ", UiTheme.Emerald);
            _kpiPayOt = AddKpi(kpiGrid, 2, "Tổng giờ tăng ca (OT)", "0h", UiTheme.Violet);
            _kpiPayLate = AddKpi(kpiGrid, 3, "Tổng phút muộn / về sớm", "0 phút", UiTheme.Amber);

            var gridCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            _dgvPayroll = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvPayroll);
            gridCard.Controls.Add(_dgvPayroll);

            tab.Controls.Add(gridCard);
            tab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            tab.Controls.Add(kpiGrid);
            tab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            tab.Controls.Add(topCard);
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

        private static TextBox AddInput(Control parent, string label, ref int y, bool readOnly = false)
        {
            parent.Controls.Add(new Label { Text = label, Font = UiTheme.FontSmallBold, ForeColor = UiTheme.TextPrimary, AutoSize = true, Location = new Point(18, y) });
            var txt = new TextBox { Location = new Point(18, y + 22), Size = new Size(420, 29), Font = UiTheme.FontBody, ReadOnly = readOnly };
            parent.Controls.Add(txt);
            y += 62;
            return txt;
        }

        private static Label AddKpi(TableLayoutPanel grid, int col, string title, string val, Color accent)
        {
            var card = new RoundedPanel { Dock = DockStyle.Fill, AccentColor = accent, Padding = new Padding(14, 10, 10, 8), Margin = col == 3 ? new Padding(0) : new Padding(0, 0, 10, 0) };
            var inner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
            inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            inner.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, Font = UiTheme.FontSmall, ForeColor = UiTheme.TextSecondary, UseMnemonic = false }, 0, 0);
            var lblVal = new Label { Text = val, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 13F, FontStyle.Bold), ForeColor = UiTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft };
            inner.Controls.Add(lblVal, 0, 1);
            card.Controls.Add(inner);
            grid.Controls.Add(card, col, 0);
            return lblVal;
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
            UiTheme.ApplyDpiPolish(this);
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
                    Fill = new SolidColorPaint(new SKColor(16, 185, 129)),
                    DataLabelsPaint = new SolidColorPaint(new SKColor(15, 23, 42)),
                    DataLabelsSize = 14
                }
            };
            _chartCompany.XAxes = new[] { new Axis { Labels = new[] { "Đúng giờ", "Muộn / Về sớm", "Chưa Check-Out" }, TextSize = 11 } };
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
