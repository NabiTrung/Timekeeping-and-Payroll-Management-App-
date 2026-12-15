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
            SuspendLayout();
            Text = $"Phiếu lương hằng ngày & Lịch sử — {TenNV} ({MaNV})";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1240, 740);
            MinimumSize = new Size(1040, 640);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            // Header Navy
            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 78,
                BackColor = UiTheme.Navy,
                Padding = new Padding(20, 10, 20, 10)
            };

            var topGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106F));
            topGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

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
                Text = $"PHIẾU LƯƠNG HẰNG NGÀY & CHU KỲ NGÀY 25 — {TenNV.ToUpperInvariant()} ({MaNV})",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            }, 0, 0);

            titleStack.Controls.Add(new Label
            {
                Text = "Chu kỳ lương 26 tháng trước → 25 tháng này • Chốt tự động ngày 25 • Theo dõi tăng ca OT & vết chỉnh sửa công",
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

            topGrid.Controls.Add(titleStack, 0, 0);
            topGrid.Controls.Add(closeWrap, 1, 0);
            topBar.Controls.Add(topGrid);

            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                Padding = new Point(14, 6)
            };

            var tabCurrent = new TabPage("  💰 Phiếu lương hôm nay & Kỳ hiện tại  ") { BackColor = UiTheme.Canvas, Padding = new Padding(14) };
            var tabClosedHistory = new TabPage("  📜 Lịch sử phiếu lương đã chốt (Ngày 25)  ") { BackColor = UiTheme.Canvas, Padding = new Padding(14) };
            var tabOtAndAudit = new TabPage("  ⏱ Tăng ca (OT) & Vết sửa công  ") { BackColor = UiTheme.Canvas, Padding = new Padding(14) };

            BuildCurrentPayrollTab(tabCurrent);
            BuildClosedSlipsTab(tabClosedHistory);
            BuildOtAndAuditTab(tabOtAndAudit);

            tabs.TabPages.Add(tabCurrent);
            tabs.TabPages.Add(tabClosedHistory);
            tabs.TabPages.Add(tabOtAndAudit);

            Controls.Add(tabs);
            Controls.Add(topBar);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private void BuildCurrentPayrollTab(TabPage tab)
        {
            (int defMonth, int defYear) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);

            // Top Filter Card
            var filterCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 60,
                Padding = new Padding(14, 10, 14, 10)
            };

            var filterFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            filterFlow.Controls.Add(new Label
            {
                Text = "Kỳ lương tháng:",
                AutoSize = true,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                Margin = new Padding(0, 10, 6, 0)
            });

            _cboThang = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 76,
                Font = UiTheme.FontBody,
                Margin = new Padding(0, 5, 10, 0)
            };
            for (int m = 1; m <= 12; m++) _cboThang.Items.Add(m);
            _cboThang.SelectedItem = defMonth;
            _cboThang.SelectedIndexChanged += async (_, _) =>
            {
                UpdateCycleLabel();
                if (!_isInitializing && !string.IsNullOrWhiteSpace(SessionToken))
                    await TaiDuLieuAsync();
            };
            filterFlow.Controls.Add(_cboThang);

            filterFlow.Controls.Add(new Label
            {
                Text = "Năm:",
                AutoSize = true,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                Margin = new Padding(0, 10, 6, 0)
            });

            _cboNam = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 86,
                Font = UiTheme.FontBody,
                Margin = new Padding(0, 5, 12, 0)
            };
            for (int y = DateTime.Today.Year - 2; y <= DateTime.Today.Year + 1; y++) _cboNam.Items.Add(y);
            _cboNam.SelectedItem = defYear;
            _cboNam.SelectedIndexChanged += async (_, _) =>
            {
                UpdateCycleLabel();
                if (!_isInitializing && !string.IsNullOrWhiteSpace(SessionToken))
                    await TaiDuLieuAsync();
            };
            filterFlow.Controls.Add(_cboNam);

            _lblCycleRange = new Label
            {
                Text = "",
                AutoSize = true,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.Primary,
                Margin = new Padding(0, 10, 16, 0)
            };
            UpdateCycleLabel();
            filterFlow.Controls.Add(_lblCycleRange);

            _btnTaiDuLieu = new ModernButton
            {
                Text = "⟳  Tải dữ liệu",
                Size = new Size(130, 36),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark,
                Font = UiTheme.FontSmallBold,
                Margin = new Padding(0, 1, 8, 0)
            };
            _btnTaiDuLieu.Click += async (_, _) => await TaiDuLieuAsync();
            filterFlow.Controls.Add(_btnTaiDuLieu);

            _btnChotLuong = new ModernButton
            {
                Text = "✓  Chốt kỳ SQL",
                Size = new Size(135, 36),
                BaseColor = UiTheme.Emerald,
                HoverColor = UiTheme.EmeraldDark,
                Font = UiTheme.FontSmallBold,
                Margin = new Padding(0, 1, 8, 0),
                Visible = string.Equals(ChucVu, "Admin", StringComparison.OrdinalIgnoreCase)
            };
            _btnChotLuong.Click += BtnChotLuong_Click;
            filterFlow.Controls.Add(_btnChotLuong);

            _btnXuatExcel = new ModernButton
            {
                Text = "⬇  Xuất Excel (.xlsx)",
                Size = new Size(160, 36),
                BaseColor = UiTheme.Violet,
                HoverColor = Color.FromArgb(109, 40, 217),
                Font = UiTheme.FontSmallBold,
                Margin = new Padding(0, 1, 0, 0)
            };
            _btnXuatExcel.Click += btnXuatExcel_Click;
            filterFlow.Controls.Add(_btnXuatExcel);

            filterCard.Controls.Add(filterFlow);

            // 2 Prominent Hero Highlight Cards
            var heroSplit = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 205,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            heroSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            heroSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            heroSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // Card 1: Số tiền kiếm được hôm nay
            var todayCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                AccentColor = UiTheme.Emerald,
                Margin = new Padding(0, 0, 10, 0),
                Padding = new Padding(18, 12, 16, 10)
            };
            todayCard.Controls.Add(BuildHeroContent(
                out _lblTodayHeader,
                $"SỐ TIỀN KIẾM ĐƯỢC HÔM NAY ({DateTime.Today:dd/MM/yyyy})",
                out _lblTodayTotal,
                UiTheme.EmeraldText,
                out _pillTodayState,
                "Hôm nay",
                UiTheme.InfoSoft,
                UiTheme.InfoText,
                new[]
                {
                    ("Giờ vào / ra & Phép:", "--:-- / --:--"),
                    ("Công ghi nhận hôm nay:", "0.0 công"),
                    ("Lương công hôm nay:", "0 đ"),
                    ("Tăng ca (OT) hôm nay:", "+0 đ"),
                    ("Trừ đi muộn / về sớm:", "-0 đ (0 phút)")
                },
                out Label[] todayRows));
            _lblTodayTime = todayRows[0];
            _lblTodayCredit = todayRows[1];
            _lblTodayBase = todayRows[2];
            _lblTodayOt = todayRows[3];
            _lblTodayDeduct = todayRows[4];

            // Card 2: Số tiền kiếm được tháng này (Kỳ 26->25)
            var monthCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                AccentColor = UiTheme.Violet,
                Margin = new Padding(0),
                Padding = new Padding(18, 12, 16, 10)
            };
            monthCard.Controls.Add(BuildHeroContent(
                out _lblMonthHeader,
                "SỐ TIỀN KIẾM ĐƯỢC THÁNG NÀY (KỲ 26 → 25)",
                out _lblMonthTotal,
                UiTheme.Violet,
                out _pillSlipStatus,
                "Tạm tính",
                UiTheme.InfoSoft,
                UiTheme.InfoText,
                new[]
                {
                    ("Lương CB / Đơn giá ngày:", "0 đ / 0 đ"),
                    ("Công làm + Phép có lương:", "0.0 + 0.0 / 26"),
                    ("Nghỉ không lương:", "0.0 ngày"),
                    ("Tổng giờ & Tiền tăng ca (OT):", "0.0h (+0 đ)"),
                    ("Tổng trừ muộn / về sớm:", "-0 đ (0 phút)")
                },
                out Label[] monthRows));
            _lblMonthBase = monthRows[0];
            _lblMonthWork = monthRows[1];
            _lblMonthLeave = monthRows[2];
            _lblMonthOt = monthRows[3];
            _lblMonthDeduct = monthRows[4];

            heroSplit.Controls.Add(todayCard, 0, 0);
            heroSplit.Controls.Add(monthCard, 1, 0);

            // Bottom split: Attendance Grid (left 58%) + Chart (right 42%)
            var bottomSplit = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            bottomSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
            bottomSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            bottomSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var gridCard = new RoundedPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0), Padding = new Padding(14) };
            _dgvLichSu = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvLichSu);
            _dgvLichSu.CellFormatting += DgvLichSu_CellFormatting;
            _dgvLichSu.CellDoubleClick += DgvLichSu_CellDoubleClick;
            gridCard.Controls.Add(_dgvLichSu);
            gridCard.Controls.Add(new Label { Text = "BẢNG CHI TIẾT CHẤM CÔNG TRONG KỲ", Dock = DockStyle.Top, Height = 26, Font = UiTheme.FontSection, ForeColor = UiTheme.TextPrimary });

            var chartCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            _chartChamCong = new CartesianChart { Dock = DockStyle.Fill, BackColor = UiTheme.Surface };
            UpdateChartSeries(0, 0, 0);
            chartCard.Controls.Add(_chartChamCong);
            chartCard.Controls.Add(new Label { Text = "BIỂU ĐỒ CHẤM CÔNG TRONG KỲ", Dock = DockStyle.Top, Height = 26, Font = UiTheme.FontSection, ForeColor = UiTheme.TextPrimary });

            bottomSplit.Controls.Add(gridCard, 0, 0);
            bottomSplit.Controls.Add(chartCard, 1, 0);

            tab.Controls.Add(bottomSplit);
            tab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            tab.Controls.Add(heroSplit);
            tab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            tab.Controls.Add(filterCard);
        }

        private static Control BuildHeroContent(
            out Label lblTitle,
            string titleText,
            out Label lblBigTotal,
            Color totalColor,
            out StatusPillLabel pill,
            string initialPillText,
            Color pillBg,
            Color pillFg,
            (string Key, string Val)[] rows,
            out Label[] valueLabels)
        {
            var container = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.Transparent
            };
            container.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            container.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            container.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
            container.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var headRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
            headRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            headRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138F));
            headRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            lblTitle = new Label
            {
                Text = titleText,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextSecondary,
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft
            };

            pill = new StatusPillLabel { Dock = DockStyle.Fill, Margin = new Padding(4, 1, 0, 1) };
            pill.SetState(initialPillText, pillBg, pillFg);

            headRow.Controls.Add(lblTitle, 0, 0);
            headRow.Controls.Add(pill, 1, 0);

            lblBigTotal = new Label
            {
                Text = "0 đ",
                Font = FontHeroMoney,
                ForeColor = totalColor,
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = rows.Length,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));

            valueLabels = new Label[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / rows.Length));
                tbl.Controls.Add(new Label
                {
                    Text = rows[i].Key,
                    Font = UiTheme.FontSmall,
                    ForeColor = UiTheme.TextSecondary,
                    Dock = DockStyle.Fill,
                    UseMnemonic = false,
                    TextAlign = ContentAlignment.MiddleLeft
                }, 0, i);

                var lblV = new Label
                {
                    Text = rows[i].Val,
                    Font = UiTheme.FontSmallBold,
                    ForeColor = UiTheme.TextPrimary,
                    Dock = DockStyle.Fill,
                    UseMnemonic = false,
                    AutoEllipsis = true,
                    TextAlign = ContentAlignment.MiddleRight
                };
                valueLabels[i] = lblV;
                tbl.Controls.Add(lblV, 1, i);
            }

            container.Controls.Add(headRow, 0, 0);
            container.Controls.Add(lblBigTotal, 0, 1);
            container.Controls.Add(tbl, 0, 2);
            return container;
        }

        private void BuildClosedSlipsTab(TabPage tab)
        {
            var card = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
            card.Controls.Add(new Label
            {
                Text = "LỊCH SỬ PHIẾU LƯƠNG ĐÃ CHỐT CÁC KỲ TRƯỚC (TỰ ĐỘNG CHỐT NGÀY 25 HẰNG THÁNG)",
                Dock = DockStyle.Top,
                Height = 28,
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary
            });

            _dgvClosedSlips = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvClosedSlips);
            card.Controls.Add(_dgvClosedSlips);
            _dgvClosedSlips.BringToFront();
            tab.Controls.Add(card);
        }

        private void BuildOtAndAuditTab(TabPage tab)
        {
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));

            var otCard = new RoundedPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12), Padding = new Padding(16) };
            otCard.Controls.Add(new Label
            {
                Text = "LỊCH TĂNG CA (OT) ĐƯỢC ADMIN PHÂN CÔNG",
                Dock = DockStyle.Top,
                Height = 28,
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary
            });
            _dgvMyOvertime = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvMyOvertime);
            otCard.Controls.Add(_dgvMyOvertime);
            _dgvMyOvertime.BringToFront();

            var auditCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
            auditCard.Controls.Add(new Label
            {
                Text = "NHẬT KÝ CHỈNH SỬA CÔNG (ATTENDANCE AUDIT LOG) — MINH BẠCH ĐỐI SOÁT LƯƠNG",
                Dock = DockStyle.Top,
                Height = 28,
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary
            });
            _dgvMyAuditLogs = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvMyAuditLogs);
            auditCard.Controls.Add(_dgvMyAuditLogs);
            _dgvMyAuditLogs.BringToFront();

            split.Controls.Add(otCard, 0, 0);
            split.Controls.Add(auditCard, 0, 1);
            tab.Controls.Add(split);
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
            UiTheme.ApplyDpiPolish(this);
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
                string kyText = !string.IsNullOrWhiteSpace(payroll.KyLuongLabel)
                    ? payroll.KyLuongLabel.ToUpperInvariant()
                    : $"KỲ {payroll.Thang:00}/{payroll.Nam}";
                _lblMonthHeader.Text = $"SỐ TIỀN KIẾM ĐƯỢC THÁNG NÀY ({kyText})";
                _lblMonthTotal.Text = UiTheme.FormatVnd(payroll.ThucLinh);
                _lblMonthBase.Text = $"{UiTheme.FormatVnd(payroll.MucLuongCoBan)} / {UiTheme.FormatVnd(payroll.DonGiaNgay)}";
                _lblMonthWork.Text = $"{payroll.SoNgayCongLamViec:0.0} + {payroll.SoNgayNghiCoLuong:0.0} / {payroll.SoNgayCongChuan} công";
                _lblMonthLeave.Text = $"{payroll.SoNgayNghiKhongLuong:0.0} ngày (không tính công)";
                _lblMonthOt.Text = $"{payroll.GioTangCa:0.##}h (+{UiTheme.FormatVnd(payroll.TienTangCa)})";
                _lblMonthDeduct.Text = $"-{UiTheme.FormatVnd(payroll.TienPhatDiMuon)} ({payroll.TongPhutDiMuonVeSom} phút)";

                if (payroll.DaChotLuong)
                    _pillSlipStatus.SetState(payroll.IsAutoClosed ? "✓ Đã chốt ngày 25" : "✓ Đã chốt SQL", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
                else
                    _pillSlipStatus.SetState("Tạm tính kỳ mở", UiTheme.InfoSoft, UiTheme.InfoText);

                // Hero 1: Today
                DailyEarningsDto? d = payroll.HomNay;
                if (d != null)
                {
                    _lblTodayHeader.Text = $"SỐ TIỀN KIẾM ĐƯỢC HÔM NAY ({d.Ngay})";
                    _lblTodayTotal.Text = UiTheme.FormatVnd(d.ThucNhanHomNay);

                    string timeDesc = d.DaCheckIn
                        ? $"{d.GioVao} → {(d.DaCheckOut ? d.GioRa : "Chưa ra")}"
                        : "Chưa Check-In";
                    if (!string.IsNullOrWhiteSpace(d.MoTaNghiPhep))
                        timeDesc = d.MoTaNghiPhep + (d.DaCheckIn ? $" ({timeDesc})" : "");

                    _lblTodayTime.Text = timeDesc;
                    _lblTodayCredit.Text = $"{d.SoCongHomNay:0.0} công";
                    _lblTodayBase.Text = UiTheme.FormatVnd(d.LuongCoBanHomNay);
                    _lblTodayOt.Text = $"{d.GioTangCa:0.##}h (+{UiTheme.FormatVnd(d.TienTangCaHomNay)})";
                    _lblTodayDeduct.Text = $"-{UiTheme.FormatVnd(d.TienTruDiMuonVeSom)} ({d.PhutDiMuon + d.PhutVeSom} phút)";

                    if (d.DaCheckOut || d.SoCongHomNay >= 1.0m)
                        _pillTodayState.SetState(UiTheme.FormatStatusVietnamese(d.TrangThai), UiTheme.EmeraldSoft, UiTheme.EmeraldText);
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
                    $"-{UiTheme.FormatVnd(p.TienPhatDiMuon)}",
                    UiTheme.FormatVnd(p.ThucLinh),
                    p.NgayTinhLuong ?? "");
            }

            _dgvClosedSlips.DataSource = dt;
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
                    Fill = new SolidColorPaint(new SKColor(37, 99, 235)),
                    DataLabelsPaint = new SolidColorPaint(new SKColor(15, 23, 42)),
                    DataLabelsSize = 14
                }
            };

            _chartChamCong.XAxes = new[]
            {
                new Axis
                {
                    Labels = new[] { "Đúng giờ", "Muộn / Về sớm", "Chưa Check-Out" },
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

            string? path = _currentHistory[e.RowIndex].AnhCheckIn;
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

            using var preview = new Form
            {
                Text = $"Ảnh Check-In ({_currentHistory[e.RowIndex].NgayChamCong})",
                Size = new Size(560, 440),
                StartPosition = FormStartPosition.CenterParent
            };
            var pic = new PictureBox { Dock = DockStyle.Fill, ImageLocation = found, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
            preview.Controls.Add(pic);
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
