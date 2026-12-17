using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WinForms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;
using System.Globalization;
using static QuanLyChamCong.UI.UitLayout;
using SkiaSharp;

namespace QuanLyChamCong
{
    public class FormLichSu : Form
    {
        private bool _isInitializing = true;
        private List<HistoryItemDto> _currentHistory = new();
        private PayrollSummaryDto? _currentPayroll;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string MaNV { get; set; } = string.Empty;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string TenNV { get; set; } = string.Empty;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string ChucVu { get; set; } = "NhanVien";

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string SessionToken { get; set; } = string.Empty;

        private ComboBox _cboThang = null!;
        private ComboBox _cboNam = null!;
        private Label _lblCycleRange = null!;
        private ModernButton _btnTaiDuLieu = null!;
        private ModernButton _btnChotLuong = null!;
        private ModernButton _btnXuatExcel = null!;

        // Hero Card 1: Hôm nay
        private Label _lblTodayHeader = null!;
        private Label _lblTodayTotal = null!;
        private StatusPillLabel _pillTodayState = null!;
        private Label _lblTodayTime = null!;
        private Label _lblTodayCredit = null!;
        private Label _lblTodayBase = null!;
        private Label _lblTodayOt = null!;
        private Label _lblTodayDeduct = null!;

        // Hero Card 2: Kỳ tháng này (26 -> 25)
        private Label _lblMonthHeader = null!;
        private Label _lblMonthTotal = null!;
        private StatusPillLabel _pillSlipStatus = null!;
        private Label _lblMonthBase = null!;
        private Label _lblMonthWork = null!;
        private Label _lblMonthLeave = null!;
        private Label _lblMonthOt = null!;
        private Label _lblMonthDeduct = null!;

        private DataGridView _dgvLichSu = null!;
        private CartesianChart _chartChamCong = null!;
        private DataGridView _dgvClosedSlips = null!;
        private DataGridView _dgvMyOvertime = null!;
        private DataGridView _dgvMyAuditLogs = null!;

        private static readonly Font FontHeroMoney = new("Segoe UI", 17F, FontStyle.Bold);

        public FormLichSu()
            : this("NV001", "Nguyễn Văn An", "NhanVien", string.Empty)
        {
        }

        public FormLichSu(string maNV, string tenNV, string sessionToken)
            : this(maNV, tenNV, "NhanVien", sessionToken)
        {
        }

        public FormLichSu(string maNV, string tenNV, string chucVu, string sessionToken)
        {
            MaNV = maNV;
            TenNV = tenNV;
            ChucVu = chucVu;
            SessionToken = sessionToken;

            InitializeLayout();
            Load += FormLichSu_Load;
        }

        private void InitializeLayout()
        {
            var body = Workspace(this, "Lương và lịch sử", $"{TenNV}  ·  {MaNV}", 1240, 756, 986, 666);
            Sections(this, body,
                ("Thu nhập và chấm công", "receipt", BuildCurrentPayrollTab()),
                ("Phiếu lương đã chốt", "archive", BuildClosedSlipsTab()),
                ("Tăng ca và sửa công", "audit", BuildOtAndAuditTab()));
            UitStyle.FinishLayout(this);
        }

        private Panel BuildCurrentPayrollTab()
        {
            var period = Period(out _cboThang, out _cboNam);
            _lblCycleRange = UitStyle.Label("", UiTheme.FontSmallBold, UitStyle.DeepBlue);
            UpdateCycleLabel();
            async void PeriodChanged(object? sender, EventArgs args)
            {
                UpdateCycleLabel();
                if (!_isInitializing && !string.IsNullOrWhiteSpace(SessionToken))
                    await TaiDuLieuAsync();
            }
            _cboThang.SelectedIndexChanged += PeriodChanged;
            _cboNam.SelectedIndexChanged += PeriodChanged;
            _btnTaiDuLieu = Secondary("Tải lại", "refresh", async (_, _) => await TaiDuLieuAsync());
            _btnChotLuong = Primary("Chốt lương", "ok", BtnChotLuong_Click);
            _btnXuatExcel = Secondary("Xuất Excel", "download", btnXuatExcel_Click);
            bool admin = string.Equals(ChucVu, "Admin", StringComparison.OrdinalIgnoreCase);
            _btnChotLuong.Visible = admin;
            var top = admin
                ? Row(10, (period, 290), (_lblCycleRange, -1), (_btnTaiDuLieu, 114), (_btnXuatExcel, 138), (_btnChotLuong, 145))
                : Row(10, (period, 290), (_lblCycleRange, -1), (_btnTaiDuLieu, 114), (_btnXuatExcel, 138));

            var today = Earnings("Hôm nay", UiTheme.EmeraldText, out _lblTodayHeader, out _lblTodayTotal,
                out _pillTodayState, out var dayValues,
                "Giờ làm hoặc nghỉ phép", "Công ghi nhận", "Lương ngày công", "Tăng ca", "Trừ đi muộn, về sớm");
            _lblTodayTime = dayValues[0];
            _lblTodayCredit = dayValues[1];
            _lblTodayBase = dayValues[2];
            _lblTodayOt = dayValues[3];
            _lblTodayDeduct = dayValues[4];

            var month = Earnings("Thực lĩnh trong kỳ", UitStyle.Blue, out _lblMonthHeader, out _lblMonthTotal,
                out _pillSlipStatus, out var periodValues,
                "Lương tháng / ngày", "Công làm + phép hưởng lương", "Nghỉ không lương", "Tăng ca", "Trừ đi muộn, về sớm");
            _lblMonthBase = periodValues[0];
            _lblMonthWork = periodValues[1];
            _lblMonthLeave = periodValues[2];
            _lblMonthOt = periodValues[3];
            _lblMonthDeduct = periodValues[4];

            _dgvLichSu = Grid("Lịch sử chấm công trong kỳ");
            _dgvLichSu.CellFormatting += DgvLichSu_CellFormatting;
            _dgvLichSu.CellDoubleClick += DgvLichSu_CellDoubleClick;
            var tableHeader = Row(10, (Heading("Chi tiết chấm công"), -1),
                (UitStyle.Label("Nhấp đúp vào dòng để xem ảnh", UiTheme.FontSmall, UitStyle.Muted, ContentAlignment.MiddleRight), 214));
            var details = Sheet(14, 7, (tableHeader, 24), (_dgvLichSu, -1));
            _chartChamCong = new CartesianChart { BackColor = Color.White };
            var chart = Sheet(14, 7, (Heading("Thống kê trong kỳ"), 24), (_chartChamCong, -1));
            return Split(false, 12, (Sheet(12, 0, (top, -1)), 64),
                (Split(true, 14, (today, -1), (month, -1)), 212),
                (Split(true, 14, (details, -69), (chart, -31)), -1));
        }

        private static Panel Earnings(string title, Color accent, out Label header, out Label total,
            out StatusPillLabel state, out Label[] values, params string[] fields)
        {
            header = UitStyle.Label(title, UiTheme.FontBodyBold, UitStyle.Ink);
            total = UitStyle.Label("—", FontHeroMoney, accent);
            state = new StatusPillLabel();
            state.SetState("Chưa có dữ liệu", UitStyle.Canvas, UitStyle.Muted);
            var rows = new List<(Control, int)>
            {
                (Row(8, (header, -1), (state, 158)), 26),
                (total, 35),
                (Rule(), 1)
            };
            values = new Label[fields.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                var key = UitStyle.Label(fields[i], UiTheme.FontSmall, UitStyle.Muted);
                values[i] = UitStyle.Label("—", UiTheme.FontSmallBold, UitStyle.Ink, ContentAlignment.MiddleRight);
                rows.Add((Row(6, (key, -43), (values[i], -57)), -1));
            }
            return Sheet(14, 3, rows.ToArray());
        }

        private Panel BuildClosedSlipsTab()
        {
            _dgvClosedSlips = Grid("Phiếu lương đã chốt");
            return Sheet(18, 12, (Heading("Lịch sử phiếu lương đã chốt"), 30), (_dgvClosedSlips, -1));
        }

        private Panel BuildOtAndAuditTab()
        {
            _dgvMyOvertime = Grid("Lịch tăng ca");
            _dgvMyAuditLogs = Grid("Nhật ký chỉnh sửa công");
            return Split(false, 14,
                (Sheet(16, 10, (Heading("Lịch tăng ca được phân công"), 28), (_dgvMyOvertime, -1)), -1),
                (Sheet(16, 10, (Heading("Nhật ký chỉnh sửa công"), 28), (_dgvMyAuditLogs, -1)), -1));
        }

        private void UpdateCycleLabel()
        {
            if (_cboThang == null || _cboNam == null || _lblCycleRange == null)
                return;

            (int thang, int nam) = GetSelectedPeriod();
            (DateTime s, DateTime e) = PayrollCalculator.GetPayrollCycleDates(thang, nam);
            _lblCycleRange.Text = $"({s:dd/MM/yyyy} → {e:dd/MM/yyyy})";
        }

        private async void FormLichSu_Load(object? sender, EventArgs e)
        {
            _isInitializing = false;

            if (!string.IsNullOrWhiteSpace(SessionToken))
                await TaiDuLieuAsync();
        }

        private (int Thang, int Nam) GetSelectedPeriod()
        {
            (int defM, int defY) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            int thang = _cboThang.SelectedItem is int m ? m : defM;
            int nam = _cboNam.SelectedItem is int y ? y : defY;
            return (thang, nam);
        }

        private async Task TaiDuLieuAsync()
        {
            (int thang, int nam) = GetSelectedPeriod();
            _btnTaiDuLieu.Enabled = false;

            try
            {
                var histTask = TcpClientHelper.SendRequestAsync(TcpActions.GetHistory, SessionToken, MaNV, new HistoryRequestData { Thang = thang, Nam = nam });
                var payTask = TcpClientHelper.SendRequestAsync(TcpActions.GetPayroll, SessionToken, MaNV, new PayrollRequestData { MaNV = MaNV, Thang = thang, Nam = nam });
                var closedTask = TcpClientHelper.SendRequestAsync(TcpActions.GetPayrollHistory, SessionToken, MaNV);
                var otTask = TcpClientHelper.SendRequestAsync(TcpActions.GetMyOvertime, SessionToken, MaNV, new HistoryRequestData { Thang = thang, Nam = nam });
                var auditTask = TcpClientHelper.SendRequestAsync(TcpActions.GetMyAttendanceEditLogs, SessionToken, MaNV, new HistoryRequestData { Thang = thang, Nam = nam });

                await Task.WhenAll(histTask, payTask, closedTask, otTask, auditTask);
                if (IsDisposed)
                    return;

                if (!histTask.Result.Success)
                {
                    MessageBox.Show(histTask.Result.FormatErrorDisplay("Không thể tải lịch sử chấm công."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                List<HistoryItemDto> items = histTask.Result.DeserializeData<List<HistoryItemDto>>() ?? new();
                PayrollSummaryDto? payroll = payTask.Result.Success ? payTask.Result.DeserializeData<PayrollSummaryDto>() : null;
                List<PayrollSummaryDto> closedSlips = closedTask.Result.Success ? closedTask.Result.DeserializeData<List<PayrollSummaryDto>>() ?? new() : new();
                List<OvertimeDto> ots = otTask.Result.Success ? otTask.Result.DeserializeData<List<OvertimeDto>>() ?? new() : new();
                List<AttendanceEditLogDto> audits = auditTask.Result.Success ? auditTask.Result.DeserializeData<List<AttendanceEditLogDto>>() ?? new() : new();

                BindData(items, payroll);
                BindClosedSlips(closedSlips);
                BindOtAndAudit(ots, audits);
            }
            finally
            {
                if (!IsDisposed)
                    _btnTaiDuLieu.Enabled = true;
            }
        }

        public void BindData(List<HistoryItemDto> items, PayrollSummaryDto? payroll)
        {
            _currentHistory = items;
            _currentPayroll = payroll;

            var dt = new DataTable();
            dt.Columns.Add("Ngày");
            dt.Columns.Add("Ca làm");
            dt.Columns.Add("Giờ vào");
            dt.Columns.Add("Giờ ra");
            dt.Columns.Add("Số giờ");
            dt.Columns.Add("Trạng thái");
            dt.Columns.Add("Ảnh Check-In");

            int dungGio = 0, diMuon = 0, chuaOut = 0;
            foreach (HistoryItemDto item in items)
            {
                if (item.TrangThai == "DungGio") dungGio++;
                else if (item.TrangThai is "DiMuon" or "VeSom" or "DiMuonVeSom") diMuon++;
                if (string.IsNullOrWhiteSpace(item.GioRa)) chuaOut++;

                dt.Rows.Add(
                    item.NgayChamCong,
                    string.IsNullOrWhiteSpace(item.TenCa) ? item.MaCa : item.TenCa,
                    item.GioVao,
                    string.IsNullOrWhiteSpace(item.GioRa) ? "Chưa ra" : item.GioRa,
                    !string.IsNullOrWhiteSpace(item.GioRa) ? $"{item.SoGioLam:0.00}h" : "-",
                    item.TrangThai,
                    item.AnhCheckIn ?? "");
            }

            _dgvLichSu.DataSource = dt;
            UpdateChartSeries(dungGio, diMuon, chuaOut);

            if (payroll != null)
            {
                // Hero 2: Monthly cycle 26->25
                _lblMonthHeader.Text = $"Thực lĩnh kỳ {payroll.Thang:00}/{payroll.Nam}";
                _lblMonthTotal.Text = UiTheme.FormatVnd(payroll.ThucLinh);
                _lblMonthBase.Text = $"{UiTheme.FormatVnd(payroll.MucLuongCoBan)} / {UiTheme.FormatVnd(payroll.DonGiaNgay)}";
                _lblMonthWork.Text = $"{payroll.SoNgayCongLamViec:0.0} + {payroll.SoNgayNghiCoLuong:0.0} / {payroll.SoNgayCongChuan} công";
                _lblMonthLeave.Text = $"{payroll.SoNgayNghiKhongLuong:0.0} ngày";
                _lblMonthOt.Text = $"{payroll.GioTangCa:0.##}h (+{UiTheme.FormatVnd(payroll.TienTangCa)})";
                _lblMonthDeduct.Text = $"{UiTheme.FormatVnd(-payroll.TienPhatDiMuon)} ({payroll.TongPhutDiMuonVeSom} phút)";

                if (payroll.DaChotLuong)
                    _pillSlipStatus.SetState(payroll.IsAutoClosed ? "Đã chốt ngày 25" : "Đã chốt", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
                else
                    _pillSlipStatus.SetState("Tạm tính", UiTheme.InfoSoft, UiTheme.InfoText);

                // Hero 1: Today
                DailyEarningsDto? d = payroll.HomNay;
                if (d != null)
                {
                    _lblTodayHeader.Text = DateTime.TryParse(d.Ngay, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                        ? $"Thu nhập ngày {date:dd/MM/yyyy}" : $"Thu nhập ngày {d.Ngay}";
                    _lblTodayTotal.Text = UiTheme.FormatVnd(d.ThucNhanHomNay);

                    string timeDesc = d.DaCheckIn
                        ? $"{d.GioVao} → {(d.DaCheckOut ? d.GioRa : "Chưa ra")}"
                        : "Chưa vào ca";
                    if (!string.IsNullOrWhiteSpace(d.MoTaNghiPhep))
                        timeDesc = d.MoTaNghiPhep + (d.DaCheckIn ? $" ({timeDesc})" : "");

                    _lblTodayTime.Text = timeDesc;
                    _lblTodayCredit.Text = $"{d.SoCongHomNay:0.0} công";
                    _lblTodayBase.Text = UiTheme.FormatVnd(d.LuongCoBanHomNay);
                    _lblTodayOt.Text = $"{d.GioTangCa:0.##}h (+{UiTheme.FormatVnd(d.TienTangCaHomNay)})";
                    _lblTodayDeduct.Text = $"{UiTheme.FormatVnd(-d.TienTruDiMuonVeSom)} ({d.PhutDiMuon + d.PhutVeSom} phút)";

                    if (d.DaCheckOut || d.SoCongHomNay >= 1.0m)
                    {
                        var colors = UiTheme.StatusColors(d.TrangThai);
                        _pillTodayState.SetState(UiTheme.FormatStatusVietnamese(d.TrangThai), colors.Background, colors.Text);
                    }
                    else if (d.DaCheckIn)
                        _pillTodayState.SetState("Đang làm việc", UiTheme.InfoSoft, UiTheme.InfoText);
                    else
                        _pillTodayState.SetState("Chưa chấm công", UiTheme.SurfaceAlt, UiTheme.TextSecondary);
                }
            }
        }

        private void BindClosedSlips(List<PayrollSummaryDto> slips)
        {
            var dt = new DataTable();
            dt.Columns.Add("Kỳ lương");
            dt.Columns.Add("Chu kỳ (Từ → Đến)");
            dt.Columns.Add("Lương CB");
            dt.Columns.Add("Tổng công");
            dt.Columns.Add("Phép có lương");
            dt.Columns.Add("Nghỉ KL");
            dt.Columns.Add("Giờ OT");
            dt.Columns.Add("Trừ muộn/sớm");
            dt.Columns.Add("Thực lĩnh");
            dt.Columns.Add("Ngày chốt");

            foreach (PayrollSummaryDto p in slips)
            {
                dt.Rows.Add(
                    $"{p.Thang:00}/{p.Nam}",
                    $"{p.TuNgay} → {p.DenNgay}",
                    UiTheme.FormatVnd(p.MucLuongCoBan),
                    $"{p.SoNgayCong:0.0} / {p.SoNgayCongChuan}",
                    $"{p.SoNgayNghiCoLuong:0.0}",
                    $"{p.SoNgayNghiKhongLuong:0.0}",
                    $"{p.GioTangCa:0.##}h",
                    UiTheme.FormatVnd(-p.TienPhatDiMuon),
                    UiTheme.FormatVnd(p.ThucLinh),
                    p.NgayTinhLuong ?? "");
            }

            _dgvClosedSlips.DataSource = dt;
            if (_dgvClosedSlips.Columns.Contains("Thực lĩnh")) _dgvClosedSlips.Columns["Thực lĩnh"]!.DisplayIndex = 1;
        }

        private void BindOtAndAudit(List<OvertimeDto> ots, List<AttendanceEditLogDto> audits)
        {
            var dtOt = new DataTable();
            dtOt.Columns.Add("Ngày OT");
            dtOt.Columns.Add("Từ giờ");
            dtOt.Columns.Add("Đến giờ");
            dtOt.Columns.Add("Số giờ");
            dtOt.Columns.Add("Hệ số");
            dtOt.Columns.Add("Ghi chú");
            dtOt.Columns.Add("Admin tạo");
            foreach (OvertimeDto o in ots)
                dtOt.Rows.Add(o.NgayTangCa, o.TuGio ?? "-", o.DenGio ?? "-", $"{o.SoGio:0.##}h", $"x{o.HeSoLuong:0.##}", o.GhiChu ?? "", o.NguoiTao);
            _dgvMyOvertime.DataSource = dtOt;

            var dtAudit = new DataTable();
            dtAudit.Columns.Add("Ngày công");
            dtAudit.Columns.Add("Giờ vào cũ → mới");
            dtAudit.Columns.Add("Giờ ra cũ → mới");
            dtAudit.Columns.Add("Trạng thái cũ → mới");
            dtAudit.Columns.Add("Người sửa");
            dtAudit.Columns.Add("Thời gian sửa");
            dtAudit.Columns.Add("Lý do chỉnh sửa");
            foreach (AttendanceEditLogDto a in audits)
            {
                dtAudit.Rows.Add(
                    a.NgayChamCong,
                    $"{a.GioVaoCu} → {a.GioVaoMoi}",
                    $"{a.GioRaCu} → {a.GioRaMoi}",
                    $"{UiTheme.FormatStatusVietnamese(a.TrangThaiCu)} → {UiTheme.FormatStatusVietnamese(a.TrangThaiMoi)}",
                    a.NguoiSua,
                    a.ThoiGianSua,
                    a.LyDo);
            }
            _dgvMyAuditLogs.DataSource = dtAudit;
        }

        private void UpdateChartSeries(int dungGio, int diMuon, int chuaOut)
        {
            _chartChamCong.Series = new ISeries[]
            {
                new ColumnSeries<int>
                {
                    Name = "Số ngày",
                    Values = new[] { dungGio, diMuon, chuaOut },
                    Fill = new SolidColorPaint(new SKColor(22, 87, 181)),
                    DataLabelsPaint = new SolidColorPaint(new SKColor(20, 43, 76)),
                    DataLabelsSize = 14
                }
            };

            _chartChamCong.XAxes = new[]
            {
                new Axis
                {
                    Labels = new[] { "Đúng giờ", "Muộn / sớm", "Chưa ra ca" },
                    LabelsPaint = new SolidColorPaint(new SKColor(71, 85, 105)),
                    TextSize = 11
                }
            };

            _chartChamCong.YAxes = new[]
            {
                new Axis
                {
                    MinLimit = 0,
                    MinStep = 1,
                    LabelsPaint = new SolidColorPaint(new SKColor(71, 85, 105)),
                    TextSize = 11
                }
            };
        }

        private void DgvLichSu_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (_dgvLichSu.Columns[e.ColumnIndex].Name == "Ảnh Check-In")
            {
                bool hasPhoto = !string.IsNullOrWhiteSpace(e.Value?.ToString());
                e.Value = hasPhoto ? "Xem ảnh" : "—";
                if (hasPhoto && e.CellStyle != null) e.CellStyle.ForeColor = UitStyle.Blue;
                e.FormattingApplied = true;
                return;
            }

            if (_dgvLichSu.Columns[e.ColumnIndex].Name == "Trạng thái" && e.Value != null)
            {
                string raw = e.Value.ToString() ?? "";
                UiTheme.ApplyStatusCellStyle(e.CellStyle, raw);
                e.Value = UiTheme.FormatStatusVietnamese(raw);
                e.FormattingApplied = true;
            }
        }

        private void DgvLichSu_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _currentHistory.Count)
                return;

            // The displayed order may differ from the response after sorting a column.
            var row = _dgvLichSu.Rows[e.RowIndex];
            string? path = row.Cells["Ảnh Check-In"].Value?.ToString();
            if (string.IsNullOrWhiteSpace(path))
                return;

            string[] candidates =
            {
                path,
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path.Replace('/', Path.DirectorySeparatorChar))
            };

            string? found = null;
            foreach (string c in candidates)
            {
                if (File.Exists(c))
                {
                    found = c;
                    break;
                }
            }

            if (found == null)
            {
                MessageBox.Show($"Ảnh được lưu tại máy chủ: {path}", "Thông tin ảnh Check-In", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var preview = new Form();
            var content = Workspace(preview, "Ảnh chấm công", $"{TenNV}  ·  {row.Cells["Ngày"].Value}",
                760, 568, 520, 380);
            var pic = new PictureBox
            {
                ImageLocation = found, SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = UitStyle.Canvas, AccessibleName = "Ảnh chấm công vào"
            };
            Arrange(content, false, 0, 0, (Sheet(12, 0, (pic, -1)), -1));
            UitStyle.FinishLayout(preview);
            preview.ShowDialog(this);
        }

        private async void BtnChotLuong_Click(object? sender, EventArgs e)
        {
            _btnChotLuong.Enabled = false;
            (int thang, int nam) = GetSelectedPeriod();

            try
            {
                ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                    TcpActions.SavePayroll,
                    SessionToken,
                    MaNV,
                    new PayrollRequestData { MaNV = MaNV, Thang = thang, Nam = nam });

                if (IsDisposed)
                    return;

                if (res.Success)
                {
                    PayrollSummaryDto? saved = res.DeserializeData<PayrollSummaryDto>();
                    BindData(_currentHistory, saved ?? _currentPayroll);
                    MessageBox.Show(res.Message, "Chốt bảng lương", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(res.FormatErrorDisplay("Không thể chốt bảng lương."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                    _btnChotLuong.Enabled = true;
            }
        }

        private void btnXuatExcel_Click(object? sender, EventArgs e)
        {
            if (_currentHistory.Count == 0 && _currentPayroll == null)
            {
                MessageBox.Show("Chưa có dữ liệu để xuất Excel!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            (int thang, int nam) = GetSelectedPeriod();
            using var sfd = new SaveFileDialog
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"ChamCong_Luong_{MaNV}_{nam}_{thang:00}.xlsx"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                ExcelExportHelper.ExportEmployeeHistoryAndPayroll(sfd.FileName, MaNV, TenNV, thang, nam, _currentHistory, _currentPayroll);
                MessageBox.Show("Xuất file Excel (Lịch sử + Phiếu lương) thành công!", "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi xuất Excel: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void ApplyDemoVisualState()
        {
            var demoHist = new List<HistoryItemDto>
            {
                new() { Id = 1, MaNV = MaNV, TenNV = TenNV, NgayChamCong = "2026-12-15", MaCa = "HC", TenCa = "Ca hành chính", GioVao = "07:55:00", GioRa = "17:05:00", SoGioLam = 8.17m, TrangThai = "DungGio", AnhCheckIn = "ServerImages/CheckIn/NV001_15.jpg" },
                new() { Id = 2, MaNV = MaNV, TenNV = TenNV, NgayChamCong = "2026-12-14", MaCa = "HC", TenCa = "Ca hành chính", GioVao = "08:15:00", GioRa = "17:00:00", SoGioLam = 7.75m, TrangThai = "DiMuon" },
                new() { Id = 3, MaNV = MaNV, TenNV = TenNV, NgayChamCong = "2026-12-12", MaCa = "HC", TenCa = "Ca hành chính", GioVao = "07:52:00", GioRa = "17:10:00", SoGioLam = 8.30m, TrangThai = "DungGio" }
            };

            var demoPay = new PayrollSummaryDto
            {
                MaNV = MaNV,
                TenNV = TenNV,
                ChucVu = "NhanVien",
                Thang = 12,
                Nam = 2026,
                TuNgay = "2026-11-26",
                DenNgay = "2026-12-25",
                KyLuongLabel = "Kỳ 12/2026 (26/11 → 25/12)",
                MucLuongCoBan = 10_400_000m,
                SoNgayCongChuan = 26,
                SoNgayCongLamViec = 3.0m,
                SoNgayNghiCoLuong = 1.0m,
                SoNgayNghiKhongLuong = 0.0m,
                SoNgayCong = 4.0m,
                TongGioLam = 24.22m,
                SoLanDiMuon = 1,
                TongPhutDiMuonVeSom = 15,
                GioTangCa = 2.0m,
                DonGiaNgay = 400_000m,
                DonGiaGio = 50_000m,
                LuongNgayCong = 1_600_000m,
                TienTangCa = 150_000m,
                TienPhatDiMuon = 12_500m,
                ThucLinh = 1_737_500m,
                DaChotLuong = false,
                HomNay = new DailyEarningsDto
                {
                    Ngay = DateTime.Today.ToString("yyyy-MM-dd"),
                    DaCheckIn = true,
                    DaCheckOut = true,
                    GioVao = "07:55:00",
                    GioRa = "17:05:00",
                    TrangThai = "DungGio",
                    SoCongHomNay = 1.0m,
                    GioTangCa = 2.0m,
                    LuongCoBanHomNay = 400_000m,
                    TienTangCaHomNay = 150_000m,
                    TienTruDiMuonVeSom = 0m,
                    ThucNhanHomNay = 550_000m
                }
            };

            BindData(demoHist, demoPay);
            BindClosedSlips(new List<PayrollSummaryDto>
            {
                new() { MaNV = MaNV, TenNV = TenNV, Thang = 11, Nam = 2026, TuNgay = "2026-10-26", DenNgay = "2026-11-25", MucLuongCoBan = 10_400_000m, SoNgayCongChuan = 26, SoNgayCong = 25.0m, SoNgayNghiCoLuong = 1.0m, GioTangCa = 4.0m, TienPhatDiMuon = 0m, ThucLinh = 10_300_000m, DaChotLuong = true, IsAutoClosed = true, NgayTinhLuong = "2026-11-25 23:59:00" }
            });
            BindOtAndAudit(
                new List<OvertimeDto> { new() { NgayTangCa = "2026-12-15", TuGio = "17:30", DenGio = "19:30", SoGio = 2.0m, HeSoLuong = 1.5m, GhiChu = "Xử lý đơn hàng gấp", NguoiTao = "ADMIN" } },
                new List<AttendanceEditLogDto> { new() { NgayChamCong = "2026-12-12", GioVaoCu = "08:05:00", GioRaCu = "17:10:00", TrangThaiCu = "DiMuon", GioVaoMoi = "07:52:00", GioRaMoi = "17:10:00", TrangThaiMoi = "DungGio", NguoiSua = "ADMIN", ThoiGianSua = "2026-12-13 09:00:00", LyDo = "Máy chấm công mất mạng tạm thời" } });
        }
    }
}
