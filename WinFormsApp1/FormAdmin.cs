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

        private DataGridView _dgvEmployees = null!;
        private TextBox _txtSearchEmp = null!;
        private TextBox _txtEmpMa = null!;
        private TextBox _txtEmpTen = null!;
        private ComboBox _cboEmpRole = null!;
        private TextBox _txtEmpSalary = null!;
        private TextBox _txtResetPass = null!;

        private ComboBox _cboPayThang = null!;
        private ComboBox _cboPayNam = null!;
        private DataGridView _dgvPayroll = null!;
        private Label _kpiPayEmp = null!;
        private Label _kpiPayTotal = null!;
        private Label _kpiPayOt = null!;
        private Label _kpiPayLate = null!;

        private ComboBox _cboAttThang = null!;
        private ComboBox _cboAttNam = null!;
        private DataGridView _dgvAttendance = null!;
        private CartesianChart _chartCompany = null!;

        private List<EmployeeDto> _employees = new();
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
            ClientSize = new Size(1200, 700);
            MinimumSize = new Size(1000, 620);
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
                Text = "Quản lý nhân viên & Mức lương (MucLuong)  •  Tính & Chốt bảng lương toàn công ty  •  Thống kê chấm công",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            }, 0, 1);

            var closeWrap = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(8, 6, 0, 6)
            };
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
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                Padding = new Point(14, 6)
            };

            var tabEmployees = new TabPage("  👥 Nhân viên & Mức lương  ") { BackColor = UiTheme.Canvas, Padding = new Padding(14) };
            var tabPayroll = new TabPage("  💰 Bảng lương toàn công ty  ") { BackColor = UiTheme.Canvas, Padding = new Padding(14) };
            var tabAttendance = new TabPage("  📊 Chấm công toàn công ty  ") { BackColor = UiTheme.Canvas, Padding = new Padding(14) };

            BuildEmployeesTab(tabEmployees);
            BuildPayrollTab(tabPayroll);
            BuildAttendanceTab(tabAttendance);

            tabs.TabPages.Add(tabEmployees);
            tabs.TabPages.Add(tabPayroll);
            tabs.TabPages.Add(tabAttendance);

            Controls.Add(tabs);
            Controls.Add(header);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private void BuildEmployeesTab(TabPage tab)
        {
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var leftCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 12, 0),
                Padding = new Padding(14)
            };

            var searchBar = new Panel { Dock = DockStyle.Top, Height = 44 };
            _txtSearchEmp = new TextBox
            {
                Location = new Point(0, 6),
                Size = new Size(340, 29),
                Font = UiTheme.FontBody,
                PlaceholderText = "Tìm theo mã NV hoặc họ tên..."
            };
            _txtSearchEmp.TextChanged += (_, _) => RenderEmployeeGrid();

            var btnRefreshEmp = new ModernButton
            {
                Text = "⟳ Tải lại",
                Size = new Size(105, 32),
                Location = new Point(352, 4),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark,
                Font = UiTheme.FontSmallBold
            };
            btnRefreshEmp.Click += async (_, _) => await TaiDanhSachNhanVienAsync();

            var btnAddEmp = new ModernButton
            {
                Text = "+ Thêm NV",
                Size = new Size(105, 32),
                Location = new Point(465, 4),
                BaseColor = UiTheme.Emerald,
                HoverColor = UiTheme.EmeraldDark,
                Font = UiTheme.FontSmallBold
            };
            btnAddEmp.Click += async (_, _) =>
            {
                using var frm = new FormDangKy();
                if (frm.ShowDialog(this) == DialogResult.OK)
                    await TaiDanhSachNhanVienAsync();
            };

            searchBar.Controls.Add(btnAddEmp);
            searchBar.Controls.Add(btnRefreshEmp);
            searchBar.Controls.Add(_txtSearchEmp);

            _dgvEmployees = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvEmployees);
            _dgvEmployees.SelectionChanged += DgvEmployees_SelectionChanged;

            leftCard.Controls.Add(_dgvEmployees);
            leftCard.Controls.Add(searchBar);

            // Right edit card
            var rightCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18)
            };

            rightCard.Controls.Add(new Label
            {
                Text = "CHỈNH SỬA THÔNG TIN & MỨC LƯƠNG",
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(18, 16)
            });

            int y = 58;
            _txtEmpMa = AddInput(rightCard, "Mã nhân viên", ref y, readOnly: true);
            _txtEmpTen = AddInput(rightCard, "Họ và tên", ref y);

            rightCard.Controls.Add(new Label
            {
                Text = "Chức vụ",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(18, y)
            });
            _cboEmpRole = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(18, y + 23),
                Size = new Size(380, 30),
                Font = UiTheme.FontBody
            };
            _cboEmpRole.Items.AddRange(new object[] { "NhanVien", "Admin" });
            _cboEmpRole.SelectedIndex = 0;
            rightCard.Controls.Add(_cboEmpRole);
            y += 66;

            _txtEmpSalary = AddInput(rightCard, "Mức lương cơ bản (VNĐ/tháng)", ref y);

            var btnSaveEmp = new ModernButton
            {
                Text = "Lưu thay đổi nhân viên",
                Location = new Point(18, y + 4),
                Size = new Size(380, 42),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark
            };
            btnSaveEmp.Click += BtnSaveEmp_Click;
            rightCard.Controls.Add(btnSaveEmp);
            y += 64;

            rightCard.Controls.Add(new Label
            {
                Text = "Đặt lại mật khẩu cho nhân viên đang chọn",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextSecondary,
                AutoSize = true,
                Location = new Point(18, y)
            });

            _txtResetPass = new TextBox
            {
                Location = new Point(18, y + 24),
                Size = new Size(235, 29),
                Font = UiTheme.FontBody,
                Text = "123456"
            };

            var btnResetPass = new ModernButton
            {
                Text = "Đặt lại MK",
                Location = new Point(263, y + 22),
                Size = new Size(135, 34),
                BaseColor = UiTheme.Amber,
                HoverColor = Color.FromArgb(217, 119, 6),
                Font = UiTheme.FontSmallBold
            };
            btnResetPass.Click += BtnResetPass_Click;

            rightCard.Controls.Add(btnResetPass);
            rightCard.Controls.Add(_txtResetPass);

            split.Controls.Add(leftCard, 0, 0);
            split.Controls.Add(rightCard, 1, 0);
            tab.Controls.Add(split);
        }

        private void BuildPayrollTab(TabPage tab)
        {
            var topCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 62,
                Padding = new Padding(14, 11, 14, 11)
            };

            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
            flow.Controls.Add(new Label { Text = "Tháng:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });

            _cboPayThang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 85, Margin = new Padding(0, 6, 12, 0) };
            for (int m = 1; m <= 12; m++) _cboPayThang.Items.Add(m);
            _cboPayThang.SelectedItem = DateTime.Now.Month;

            flow.Controls.Add(_cboPayThang);
            flow.Controls.Add(new Label { Text = "Năm:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });

            _cboPayNam = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 95, Margin = new Padding(0, 6, 16, 0) };
            for (int y = DateTime.Now.Year - 2; y <= DateTime.Now.Year + 1; y++) _cboPayNam.Items.Add(y);
            _cboPayNam.SelectedItem = DateTime.Now.Year;
            flow.Controls.Add(_cboPayNam);

            var btnCalc = new ModernButton { Text = "⟳ Tính bảng lương", Size = new Size(155, 38), BaseColor = UiTheme.Primary, HoverColor = UiTheme.PrimaryDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 1, 10, 0) };
            btnCalc.Click += async (_, _) => await TaiBangLuongCongTyAsync();

            var btnSaveAll = new ModernButton { Text = "✓ Chốt & Lưu toàn bộ SQL", Size = new Size(195, 38), BaseColor = UiTheme.Emerald, HoverColor = UiTheme.EmeraldDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 1, 10, 0) };
            btnSaveAll.Click += BtnSaveAllPayroll_Click;

            var btnExportPay = new ModernButton { Text = "⬇ Xuất Excel Bảng Lương", Size = new Size(185, 38), BaseColor = UiTheme.Violet, HoverColor = Color.FromArgb(109, 40, 217), Font = UiTheme.FontSmallBold };
            btnExportPay.Click += BtnExportCompanyPayroll_Click;

            flow.Controls.Add(btnCalc);
            flow.Controls.Add(btnSaveAll);
            flow.Controls.Add(btnExportPay);
            topCard.Controls.Add(flow);

            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 94,
                ColumnCount = 4,
                RowCount = 1
            };
            for (int i = 0; i < 4; i++) kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _kpiPayEmp = AddKpi(kpiGrid, 0, "Tổng số nhân viên", "0", UiTheme.Primary);
            _kpiPayTotal = AddKpi(kpiGrid, 1, "Tổng quỹ lương thực lĩnh", "0 đ", UiTheme.Emerald);
            _kpiPayOt = AddKpi(kpiGrid, 2, "Tổng giờ tăng ca", "0h", UiTheme.Violet);
            _kpiPayLate = AddKpi(kpiGrid, 3, "Tổng lượt đi muộn", "0", UiTheme.Amber);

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

        private void BuildAttendanceTab(TabPage tab)
        {
            var topCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 62,
                Padding = new Padding(14, 11, 14, 11)
            };

            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
            flow.Controls.Add(new Label { Text = "Tháng:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });

            _cboAttThang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 85, Margin = new Padding(0, 6, 12, 0) };
            for (int m = 1; m <= 12; m++) _cboAttThang.Items.Add(m);
            _cboAttThang.SelectedItem = DateTime.Now.Month;
            flow.Controls.Add(_cboAttThang);

            flow.Controls.Add(new Label { Text = "Năm:", AutoSize = true, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 10, 6, 0) });
            _cboAttNam = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 95, Margin = new Padding(0, 6, 16, 0) };
            for (int y = DateTime.Now.Year - 2; y <= DateTime.Now.Year + 1; y++) _cboAttNam.Items.Add(y);
            _cboAttNam.SelectedItem = DateTime.Now.Year;
            flow.Controls.Add(_cboAttNam);

            var btnLoad = new ModernButton { Text = "⟳ Tải thống kê", Size = new Size(145, 38), BaseColor = UiTheme.Primary, HoverColor = UiTheme.PrimaryDark, Font = UiTheme.FontSmallBold, Margin = new Padding(0, 1, 10, 0) };
            btnLoad.Click += async (_, _) => await TaiChamCongCongTyAsync();

            var btnExport = new ModernButton { Text = "⬇ Xuất Excel Chấm Công", Size = new Size(185, 38), BaseColor = UiTheme.Emerald, HoverColor = UiTheme.EmeraldDark, Font = UiTheme.FontSmallBold };
            btnExport.Click += BtnExportCompanyAttendance_Click;

            flow.Controls.Add(btnLoad);
            flow.Controls.Add(btnExport);
            topCard.Controls.Add(flow);

            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var gridCard = new RoundedPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0), Padding = new Padding(14) };
            _dgvAttendance = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvAttendance);
            _dgvAttendance.CellFormatting += (_, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0)
                    return;

                if (_dgvAttendance.Columns[e.ColumnIndex].Name == "Trạng thái" && e.Value != null)
                {
                    string raw = e.Value.ToString() ?? "";
                    UiTheme.ApplyStatusCellStyle(e.CellStyle, raw);
                    e.Value = UiTheme.FormatStatusVietnamese(raw);
                    e.FormattingApplied = true;
                }
            };
            gridCard.Controls.Add(_dgvAttendance);

            var chartCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            chartCard.Controls.Add(new Label
            {
                Text = "TỔNG QUAN TRẠNG THÁI TOÀN CÔNG TY",
                Dock = DockStyle.Top,
                Height = 28,
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary
            });
            _chartCompany = new CartesianChart { Dock = DockStyle.Fill, BackColor = UiTheme.Surface };
            chartCard.Controls.Add(_chartCompany);
            _chartCompany.BringToFront();

            split.Controls.Add(gridCard, 0, 0);
            split.Controls.Add(chartCard, 1, 0);

            tab.Controls.Add(split);
            tab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            tab.Controls.Add(topCard);
        }

        private static TextBox AddInput(Control parent, string label, ref int y, bool readOnly = false)
        {
            parent.Controls.Add(new Label
            {
                Text = label,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(18, y)
            });

            var txt = new TextBox
            {
                Location = new Point(18, y + 23),
                Size = new Size(380, 29),
                Font = UiTheme.FontBody,
                ReadOnly = readOnly
            };
            parent.Controls.Add(txt);
            y += 66;
            return txt;
        }

        private static Label AddKpi(TableLayoutPanel grid, int col, string title, string val, Color accent)
        {
            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                AccentColor = accent,
                Padding = new Padding(14, 10, 10, 8),
                Margin = col == 3 ? new Padding(0) : new Padding(0, 0, 10, 0)
            };

            var inner = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
            inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            inner.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, Font = UiTheme.FontSmall, ForeColor = UiTheme.TextSecondary, UseMnemonic = false }, 0, 0);
            var lblVal = new Label
            {
                Text = val,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            };
            inner.Controls.Add(lblVal, 0, 1);
            card.Controls.Add(inner);
            grid.Controls.Add(card, col, 0);
            return lblVal;
        }

        private async void FormAdmin_Load(object? sender, EventArgs e)
        {
            UiTheme.ApplyDpiPolish(this);
            if (string.IsNullOrWhiteSpace(_sessionToken))
                return;

            await Task.WhenAll(
                TaiDanhSachNhanVienAsync(),
                TaiBangLuongCongTyAsync(),
                TaiChamCongCongTyAsync());
        }

        private async Task TaiDanhSachNhanVienAsync()
        {
            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetEmployees, _sessionToken, _adminMaNV);
            if (IsDisposed || !res.Success)
                return;

            _employees = res.DeserializeData<List<EmployeeDto>>() ?? new List<EmployeeDto>();
            RenderEmployeeGrid();
        }

        private void RenderEmployeeGrid()
        {
            string q = _txtSearchEmp.Text.Trim();
            var filtered = string.IsNullOrEmpty(q)
                ? _employees
                : _employees.Where(e =>
                    e.MaNV.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    e.Ten.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

            var dt = new DataTable();
            dt.Columns.Add("Mã NV");
            dt.Columns.Add("Họ và tên");
            dt.Columns.Add("Chức vụ");
            dt.Columns.Add("Mức lương cơ bản");

            foreach (EmployeeDto emp in filtered)
                dt.Rows.Add(emp.MaNV, emp.Ten, emp.ChucVu, UiTheme.FormatVnd(emp.MucLuong));

            _dgvEmployees.DataSource = dt;
        }

        private void DgvEmployees_SelectionChanged(object? sender, EventArgs e)
        {
            if (_dgvEmployees.CurrentRow == null)
                return;

            string? ma = _dgvEmployees.CurrentRow.Cells["Mã NV"].Value?.ToString();
            EmployeeDto? emp = _employees.FirstOrDefault(x => x.MaNV == ma);
            if (emp == null)
                return;

            _txtEmpMa.Text = emp.MaNV;
            _txtEmpTen.Text = emp.Ten;
            _cboEmpRole.SelectedItem = emp.ChucVu == "Admin" ? "Admin" : "NhanVien";
            _txtEmpSalary.Text = emp.MucLuong.ToString("0", CultureInfo.InvariantCulture);
        }

        private async void BtnSaveEmp_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtEmpMa.Text))
                return;

            string raw = _txtEmpSalary.Text.Replace(",", "").Replace(".", "").Trim();
            if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal mucLuong) || mucLuong < 0)
            {
                MessageBox.Show("Mức lương không hợp lệ.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                    MucLuong = mucLuong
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
            if (string.IsNullOrWhiteSpace(_txtEmpMa.Text))
                return;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                TcpActions.ResetPassword,
                _sessionToken,
                _adminMaNV,
                new ResetPasswordRequestData
                {
                    MaNV = _txtEmpMa.Text.Trim(),
                    MatKhauMoi = _txtResetPass.Text
                });

            MessageBox.Show(
                res.Success ? res.Message : res.FormatErrorDisplay("Đặt lại mật khẩu thất bại."),
                "Đặt lại mật khẩu",
                MessageBoxButtons.OK,
                res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        }

        private async Task TaiBangLuongCongTyAsync()
        {
            int thang = _cboPayThang.SelectedItem is int m ? m : DateTime.Now.Month;
            int nam = _cboPayNam.SelectedItem is int y ? y : DateTime.Now.Year;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                TcpActions.GetAllPayroll,
                _sessionToken,
                _adminMaNV,
                new PayrollRequestData { Thang = thang, Nam = nam });

            if (!IsDisposed && res.Success)
            {
                BindPayroll(_payrolls = res.DeserializeData<List<PayrollSummaryDto>>() ?? new List<PayrollSummaryDto>());
            }
        }

        private void BindPayroll(List<PayrollSummaryDto> list)
        {
            _payrolls = list;
            var dt = new DataTable();
            dt.Columns.Add("Mã NV");
            dt.Columns.Add("Họ tên");
            dt.Columns.Add("Lương cơ bản");
            dt.Columns.Add("Công");
            dt.Columns.Add("Tổng giờ");
            dt.Columns.Add("Tăng ca");
            dt.Columns.Add("Đi muộn");
            dt.Columns.Add("Lương ngày công");
            dt.Columns.Add("Tiền tăng ca");
            dt.Columns.Add("Phạt");
            dt.Columns.Add("Thực lĩnh");
            dt.Columns.Add("Trạng thái");

            decimal total = 0m;
            decimal totalOt = 0m;
            int totalLate = 0;

            foreach (PayrollSummaryDto p in list)
            {
                dt.Rows.Add(
                    p.MaNV,
                    p.TenNV,
                    UiTheme.FormatVnd(p.MucLuongCoBan),
                    p.SoNgayCong,
                    $"{p.TongGioLam:0.0}h",
                    $"{p.GioTangCa:0.0}h",
                    p.SoLanDiMuon,
                    UiTheme.FormatVnd(p.LuongNgayCong),
                    UiTheme.FormatVnd(p.TienTangCa),
                    UiTheme.FormatVnd(p.TienPhatDiMuon),
                    UiTheme.FormatVnd(p.ThucLinh),
                    p.DaChotLuong ? "Đã chốt" : "Tạm tính");

                total += p.ThucLinh;
                totalOt += p.GioTangCa;
                totalLate += p.SoLanDiMuon;
            }

            _dgvPayroll.DataSource = dt;
            _kpiPayEmp.Text = $"{list.Count} nhân viên";
            _kpiPayTotal.Text = UiTheme.FormatVnd(total);
            _kpiPayOt.Text = $"{totalOt:0.0} giờ";
            _kpiPayLate.Text = $"{totalLate} lần";
        }

        private async void BtnSaveAllPayroll_Click(object? sender, EventArgs e)
        {
            int thang = _cboPayThang.SelectedItem is int m ? m : DateTime.Now.Month;
            int nam = _cboPayNam.SelectedItem is int y ? y : DateTime.Now.Year;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                TcpActions.SaveAllPayroll,
                _sessionToken,
                _adminMaNV,
                new PayrollRequestData { Thang = thang, Nam = nam });

            if (!IsDisposed && res.Success)
            {
                BindPayroll(res.DeserializeData<List<PayrollSummaryDto>>() ?? new List<PayrollSummaryDto>());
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

            int thang = _cboPayThang.SelectedItem is int m ? m : DateTime.Now.Month;
            int nam = _cboPayNam.SelectedItem is int y ? y : DateTime.Now.Year;
            using var sfd = new SaveFileDialog
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"BangLuongCongTy_{nam}_{thang:00}.xlsx"
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                ExcelExportHelper.ExportCompanyPayroll(sfd.FileName, thang, nam, _payrolls);
                MessageBox.Show("Xuất Excel bảng lương thành công!", "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private async Task TaiChamCongCongTyAsync()
        {
            int thang = _cboAttThang.SelectedItem is int m ? m : DateTime.Now.Month;
            int nam = _cboAttNam.SelectedItem is int y ? y : DateTime.Now.Year;

            ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                TcpActions.GetAllAttendance,
                _sessionToken,
                _adminMaNV,
                new HistoryRequestData { Thang = thang, Nam = nam });

            if (!IsDisposed && res.Success)
            {
                BindAttendance(res.DeserializeData<List<HistoryItemDto>>() ?? new List<HistoryItemDto>());
            }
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
                else if (r.TrangThai == "DiMuon") diMuon++;
                if (string.IsNullOrWhiteSpace(r.GioRa)) chuaOut++;

                dt.Rows.Add(
                    r.MaNV,
                    r.TenNV,
                    r.NgayChamCong,
                    r.TenCa,
                    r.GioVao,
                    string.IsNullOrWhiteSpace(r.GioRa) ? "Chưa ra" : r.GioRa,
                    r.SoGioLam > 0 ? $"{r.SoGioLam:0.00}h" : "-",
                    r.TrangThai);
            }

            _dgvAttendance.DataSource = dt;

            _chartCompany.Series = new ISeries[]
            {
                new ColumnSeries<int>
                {
                    Name = "Lượt chấm công",
                    Values = new[] { dungGio, diMuon, chuaOut },
                    Fill = new SolidColorPaint(new SKColor(16, 185, 129)),
                    DataLabelsPaint = new SolidColorPaint(new SKColor(15, 23, 42)),
                    DataLabelsSize = 14
                }
            };
            _chartCompany.XAxes = new[]
            {
                new Axis { Labels = new[] { "Đúng giờ", "Đi muộn", "Chưa Check-Out" }, TextSize = 11 }
            };
        }

        private void BtnExportCompanyAttendance_Click(object? sender, EventArgs e)
        {
            if (_allAttendance.Count == 0)
            {
                MessageBox.Show("Chưa có dữ liệu chấm công để xuất.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int thang = _cboAttThang.SelectedItem is int m ? m : DateTime.Now.Month;
            int nam = _cboAttNam.SelectedItem is int y ? y : DateTime.Now.Year;
            using var sfd = new SaveFileDialog
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"ChamCongCongTy_{nam}_{thang:00}.xlsx"
            };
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
                new() { MaNV = "ADMIN", Ten = "Quản trị viên", ChucVu = "Admin", MucLuong = 18_000_000m },
                new() { MaNV = "NV001", Ten = "Nguyễn Văn An", ChucVu = "NhanVien", MucLuong = 10_400_000m },
                new() { MaNV = "NV002", Ten = "Trần Thị Bình", ChucVu = "NhanVien", MucLuong = 9_100_000m }
            };
            RenderEmployeeGrid();
            _txtEmpMa.Text = "NV001";
            _txtEmpTen.Text = "Nguyễn Văn An";
            _txtEmpSalary.Text = "10400000";

            BindPayroll(new List<PayrollSummaryDto>
            {
                new() { MaNV = "ADMIN", TenNV = "Quản trị viên", MucLuongCoBan = 18_000_000m, SoNgayCong = 5, TongGioLam = 40m, LuongNgayCong = 3_461_538m, ThucLinh = 3_461_538m, DaChotLuong = true },
                new() { MaNV = "NV001", TenNV = "Nguyễn Văn An", MucLuongCoBan = 10_400_000m, SoNgayCong = 4, TongGioLam = 39.05m, GioTangCa = 7.05m, SoLanDiMuon = 1, LuongNgayCong = 1_600_000m, TienTangCa = 528_750m, TienPhatDiMuon = 50_000m, ThucLinh = 2_078_750m, DaChotLuong = true },
                new() { MaNV = "NV002", TenNV = "Trần Thị Bình", MucLuongCoBan = 9_100_000m, SoNgayCong = 4, TongGioLam = 36m, LuongNgayCong = 1_400_000m, ThucLinh = 1_400_000m, DaChotLuong = false }
            });
        }
    }
}
