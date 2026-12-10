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
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string MaNV { get; set; } = string.Empty;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string TenNV { get; set; } = string.Empty;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string SessionToken { get; set; } = string.Empty;

        private ComboBox _cboThang = null!;
        private ComboBox _cboNam = null!;
        private ModernButton _btnTaiDuLieu = null!;
        private ModernButton _btnChotLuong = null!;
        private ModernButton _btnXuatExcel = null!;

        private Label _kpiNgayCong = null!;
        private Label _kpiGioLam = null!;
        private Label _kpiDungGioDiMuon = null!;
        private Label _kpiLuongCoBan = null!;
        private Label _kpiThucLinh = null!;

        private DataGridView _dgvLichSu = null!;
        private CartesianChart _chartChamCong = null!;

        private Label _lblSlipBase = null!;
        private Label _lblSlipRate = null!;
        private Label _lblSlipWork = null!;
        private Label _lblSlipOvertime = null!;
        private Label _lblSlipPenalty = null!;
        private Label _lblSlipTotal = null!;
        private StatusPillLabel _pillSlipStatus = null!;

        private List<HistoryItemDto> _currentHistory = new();
        private PayrollSummaryDto? _currentPayroll;
        private bool _isInitializing = true;

        public FormLichSu() : this("NV001", "Nhân viên", string.Empty)
        {
        }

        public FormLichSu(string maNV, string tenNV, string sessionToken)
        {
            MaNV = maNV;
            TenNV = tenNV;
            SessionToken = sessionToken;

            InitializeLayout();
            Load += FormLichSu_Load;
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = $"Lịch sử chấm công & Bảng lương tự động — {TenNV} ({MaNV})";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1180, 700);
            MinimumSize = new Size(1000, 620);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            // Top Toolbar Card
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

            var lblTitle = new Label
            {
                Text = $"LỊCH SỬ CHẤM CÔNG & PHIẾU LƯƠNG — {TenNV.ToUpperInvariant()} ({MaNV})",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            };

            var lblSub = new Label
            {
                Text = "Nhấp đúp vào dòng có đường dẫn ảnh để xem ảnh Check-In  •  Số liệu lương tính tự động từ MucLuong",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            };

            titleStack.Controls.Add(lblTitle, 0, 0);
            titleStack.Controls.Add(lblSub, 0, 1);

            var closeWrap = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(8, 6, 0, 6)
            };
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

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 14, 18, 18),
                BackColor = UiTheme.Canvas
            };

            // Filter & Actions Card
            var filterCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 62,
                Padding = new Padding(14, 11, 14, 11)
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
                Text = "Tháng:",
                AutoSize = true,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                Margin = new Padding(0, 10, 6, 0)
            });

            _cboThang = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 90,
                Font = UiTheme.FontBody,
                Margin = new Padding(0, 6, 12, 0)
            };
            for (int m = 1; m <= 12; m++)
                _cboThang.Items.Add(m);
            _cboThang.SelectedItem = DateTime.Now.Month;
            _cboThang.SelectedIndexChanged += async (_, _) =>
            {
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
                Width = 95,
                Font = UiTheme.FontBody,
                Margin = new Padding(0, 6, 18, 0)
            };
            int cy = DateTime.Now.Year;
            for (int y = cy - 2; y <= cy + 1; y++)
                _cboNam.Items.Add(y);
            _cboNam.SelectedItem = cy;
            _cboNam.SelectedIndexChanged += async (_, _) =>
            {
                if (!_isInitializing && !string.IsNullOrWhiteSpace(SessionToken))
                    await TaiDuLieuAsync();
            };

            _btnTaiDuLieu = new ModernButton
            {
                Text = "⟳  Tải dữ liệu",
                Size = new Size(135, 38),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark,
                Font = UiTheme.FontSmallBold,
                Margin = new Padding(0, 1, 10, 0)
            };
            _btnTaiDuLieu.Click += async (_, _) => await TaiDuLieuAsync();

            _btnChotLuong = new ModernButton
            {
                Text = "✓  Chốt & Lưu lương SQL",
                Size = new Size(185, 38),
                BaseColor = UiTheme.Emerald,
                HoverColor = UiTheme.EmeraldDark,
                Font = UiTheme.FontSmallBold,
                Margin = new Padding(0, 1, 10, 0)
            };
            _btnChotLuong.Click += BtnChotLuong_Click;

            _btnXuatExcel = new ModernButton
            {
                Text = "⬇  Xuất Excel (.xlsx)",
                Size = new Size(170, 38),
                BaseColor = UiTheme.Violet,
                HoverColor = Color.FromArgb(109, 40, 217),
                Font = UiTheme.FontSmallBold,
                Margin = new Padding(0, 1, 0, 0)
            };
            _btnXuatExcel.Click += btnXuatExcel_Click;

            filterFlow.Controls.Add(_cboNam);
            filterFlow.Controls.Add(_btnTaiDuLieu);
            filterFlow.Controls.Add(_btnChotLuong);
            filterFlow.Controls.Add(_btnXuatExcel);
            filterCard.Controls.Add(filterFlow);

            var spacer1 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = UiTheme.Canvas };

            // 5 KPI Cards Row
            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 96,
                ColumnCount = 5,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            for (int i = 0; i < 5; i++)
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _kpiNgayCong = AddKpiCard(kpiGrid, 0, "Ngày công thực tế", "0 / 26", UiTheme.Primary);
            _kpiGioLam = AddKpiCard(kpiGrid, 1, "Tổng giờ / Tăng ca", "0h / 0h", UiTheme.Emerald);
            _kpiDungGioDiMuon = AddKpiCard(kpiGrid, 2, "Đúng giờ / Đi muộn", "0 / 0", UiTheme.Amber);
            _kpiLuongCoBan = AddKpiCard(kpiGrid, 3, "Lương cơ bản (MucLuong)", "0 đ", UiTheme.NavyLight);
            _kpiThucLinh = AddKpiCard(kpiGrid, 4, "THỰC LĨNH THÁNG", "0 đ", UiTheme.Violet);

            var spacer2 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = UiTheme.Canvas };

            // Main 2-column split (zero overlap!)
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // Left: DataGridView
            var gridCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 12, 0),
                Padding = new Padding(14)
            };

            var lblGridTitle = new Label
            {
                Text = "BẢNG CHI TIẾT CHẤM CÔNG",
                Dock = DockStyle.Top,
                Height = 28,
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary
            };

            _dgvLichSu = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(_dgvLichSu);
            _dgvLichSu.CellFormatting += DgvLichSu_CellFormatting;
            _dgvLichSu.CellDoubleClick += DgvLichSu_CellDoubleClick;

            gridCard.Controls.Add(_dgvLichSu);
            gridCard.Controls.Add(lblGridTitle);

            // Right: Chart (top 48%) + Payroll Slip Breakdown (bottom 52%)
            var rightStack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            rightStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));
            rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 54F));

            var chartCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(14, 12, 14, 10)
            };

            var lblChartTitle = new Label
            {
                Text = "BIỂU ĐỒ CHẤM CÔNG TRONG THÁNG",
                Dock = DockStyle.Top,
                Height = 26,
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary
            };

            _chartChamCong = new CartesianChart
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Surface
            };
            UpdateChartSeries(0, 0, 0);

            chartCard.Controls.Add(_chartChamCong);
            chartCard.Controls.Add(lblChartTitle);

            // Payroll Breakdown Slip Card
            var slipCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 12, 16, 12)
            };

            var slipHeader = new Panel { Dock = DockStyle.Top, Height = 30 };
            var pillSlipWrap = new Panel
            {
                Dock = DockStyle.Right,
                Width = 115,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 2, 0, 2)
            };
            _pillSlipStatus = new StatusPillLabel { Dock = DockStyle.Fill };
            _pillSlipStatus.SetState("Tạm tính", UiTheme.InfoSoft, UiTheme.InfoText);
            pillSlipWrap.Controls.Add(_pillSlipStatus);

            slipHeader.Controls.Add(new Label
            {
                Text = "CHI TIẾT PHIẾU LƯƠNG TỰ ĐỘNG",
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            });
            slipHeader.Controls.Add(pillSlipWrap);

            var slipTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 6,
                Padding = new Padding(0, 6, 0, 0)
            };
            slipTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56F));
            slipTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44F));
            for (int r = 0; r < 6; r++)
                slipTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / 6F));

            _lblSlipBase = AddSlipRow(slipTable, 0, "Mức lương cơ bản:", "0 đ", UiTheme.TextPrimary, false);
            _lblSlipRate = AddSlipRow(slipTable, 1, "Đơn giá ngày (÷26) / giờ (÷8):", "0 đ / 0 đ", UiTheme.TextSecondary, false);
            _lblSlipWork = AddSlipRow(slipTable, 2, "Lương theo ngày công:", "0 đ", UiTheme.Primary, true);
            _lblSlipOvertime = AddSlipRow(slipTable, 3, "Tiền tăng ca (150%):", "+0 đ", UiTheme.EmeraldText, true);
            _lblSlipPenalty = AddSlipRow(slipTable, 4, "Phạt đi muộn (50.000đ/lần):", "-0 đ", UiTheme.RoseText, true);
            _lblSlipTotal = AddSlipRow(slipTable, 5, "TỔNG THỰC LĨNH:", "0 đ", UiTheme.EmeraldText, true, large: true);

            slipCard.Controls.Add(slipTable);
            slipCard.Controls.Add(slipHeader);

            rightStack.Controls.Add(chartCard, 0, 0);
            rightStack.Controls.Add(slipCard, 0, 1);

            split.Controls.Add(gridCard, 0, 0);
            split.Controls.Add(rightStack, 1, 0);

            body.Controls.Add(split);
            body.Controls.Add(spacer2);
            body.Controls.Add(kpiGrid);
            body.Controls.Add(spacer1);
            body.Controls.Add(filterCard);

            Controls.Add(body);
            Controls.Add(topBar);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private static Label AddKpiCard(TableLayoutPanel grid, int col, string title, string val, Color accent)
        {
            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                AccentColor = accent,
                Padding = new Padding(14, 10, 10, 8),
                Margin = col == 4 ? new Padding(0) : new Padding(0, 0, 10, 0)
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

            inner.Controls.Add(new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.TextSecondary,
                UseMnemonic = false
            }, 0, 0);

            var lblVal = new Label
            {
                Text = val,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            };
            inner.Controls.Add(lblVal, 0, 1);
            card.Controls.Add(inner);
            grid.Controls.Add(card, col, 0);
            return lblVal;
        }

        private static Label AddSlipRow(
            TableLayoutPanel table,
            int row,
            string label,
            string initialValue,
            Color valColor,
            bool bold,
            bool large = false)
        {
            var lblKey = new Label
            {
                Text = label,
                Dock = DockStyle.Fill,
                Font = large ? UiTheme.FontBodyBold : UiTheme.FontSmall,
                ForeColor = large ? UiTheme.TextPrimary : UiTheme.TextSecondary,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var lblVal = new Label
            {
                Text = initialValue,
                Dock = DockStyle.Fill,
                Font = large ? new Font("Segoe UI", 13F, FontStyle.Bold) : (bold ? UiTheme.FontBodyBold : UiTheme.FontSmall),
                ForeColor = valColor,
                TextAlign = ContentAlignment.MiddleRight
            };

            table.Controls.Add(lblKey, 0, row);
            table.Controls.Add(lblVal, 1, row);
            return lblVal;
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
            int thang = _cboThang.SelectedItem is int m ? m : DateTime.Now.Month;
            int nam = _cboNam.SelectedItem is int y ? y : DateTime.Now.Year;
            return (thang, nam);
        }

        private async Task TaiDuLieuAsync()
        {
            _btnTaiDuLieu.Enabled = false;
            (int thang, int nam) = GetSelectedPeriod();

            try
            {
                Task<ResponsePacket> histTask = TcpClientHelper.SendRequestAsync(
                    TcpActions.GetHistory,
                    SessionToken,
                    MaNV,
                    new HistoryRequestData { Thang = thang, Nam = nam });

                Task<ResponsePacket> payTask = TcpClientHelper.SendRequestAsync(
                    TcpActions.GetPayroll,
                    SessionToken,
                    MaNV,
                    new PayrollRequestData { MaNV = MaNV, Thang = thang, Nam = nam });

                await Task.WhenAll(histTask, payTask);
                if (IsDisposed)
                    return;

                ResponsePacket histRes = histTask.Result;
                if (!histRes.Success)
                {
                    MessageBox.Show(histRes.FormatErrorDisplay("Không thể tải lịch sử chấm công."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                List<HistoryItemDto> items = histRes.DeserializeData<List<HistoryItemDto>>() ?? new List<HistoryItemDto>();
                PayrollSummaryDto? payroll = payTask.Result.Success
                    ? payTask.Result.DeserializeData<PayrollSummaryDto>()
                    : null;

                BindData(items, payroll);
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

            int dungGio = 0;
            int diMuon = 0;
            int chuaOut = 0;

            foreach (HistoryItemDto item in items)
            {
                if (item.TrangThai == "DungGio") dungGio++;
                else if (item.TrangThai == "DiMuon") diMuon++;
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
            if (_dgvLichSu.Columns["Ngày"] is DataGridViewColumn colNgay)
                colNgay.FillWeight = 92;
            if (_dgvLichSu.Columns["Ca làm"] is DataGridViewColumn colCa)
                colCa.FillWeight = 110;
            if (_dgvLichSu.Columns["Giờ vào"] is DataGridViewColumn colVao)
                colVao.FillWeight = 78;
            if (_dgvLichSu.Columns["Giờ ra"] is DataGridViewColumn colRa)
                colRa.FillWeight = 78;
            if (_dgvLichSu.Columns["Số giờ"] is DataGridViewColumn colGio)
                colGio.FillWeight = 75;
            if (_dgvLichSu.Columns["Trạng thái"] is DataGridViewColumn colTrangThai)
                colTrangThai.FillWeight = 88;
            if (_dgvLichSu.Columns["Ảnh Check-In"] is DataGridViewColumn colAnh)
                colAnh.FillWeight = 95;

            UpdateChartSeries(dungGio, diMuon, chuaOut);

            if (payroll != null)
            {
                _kpiNgayCong.Text = $"{payroll.SoNgayCong} / {payroll.SoNgayCongChuan}";
                _kpiGioLam.Text = $"{payroll.TongGioLam:0.0}h / {payroll.GioTangCa:0.0}h";
                _kpiDungGioDiMuon.Text = $"{dungGio} / {payroll.SoLanDiMuon}";
                _kpiLuongCoBan.Text = UiTheme.FormatVnd(payroll.MucLuongCoBan);
                _kpiThucLinh.Text = UiTheme.FormatVnd(payroll.ThucLinh);

                _lblSlipBase.Text = UiTheme.FormatVnd(payroll.MucLuongCoBan);
                _lblSlipRate.Text = $"{UiTheme.FormatVnd(payroll.DonGiaNgay)} / {UiTheme.FormatVnd(payroll.DonGiaGio)}";
                _lblSlipWork.Text = $"{UiTheme.FormatVnd(payroll.LuongNgayCong)} ({payroll.SoNgayCong} công)";
                _lblSlipOvertime.Text = $"+{UiTheme.FormatVnd(payroll.TienTangCa)} ({payroll.GioTangCa:0.0}h)";
                _lblSlipPenalty.Text = $"-{UiTheme.FormatVnd(payroll.TienPhatDiMuon)} ({payroll.SoLanDiMuon} lần)";
                _lblSlipTotal.Text = UiTheme.FormatVnd(payroll.ThucLinh);

                if (payroll.DaChotLuong)
                    _pillSlipStatus.SetState("✓ Đã chốt SQL", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
                else
                    _pillSlipStatus.SetState("Tạm tính", UiTheme.InfoSoft, UiTheme.InfoText);
            }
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
                    Labels = new[] { "Đúng giờ", "Đi muộn", "Chưa Check-Out" },
                    LabelsPaint = new SolidColorPaint(new SKColor(71, 85, 105)),
                    TextSize = 12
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
            var pic = new PictureBox
            {
                Dock = DockStyle.Fill,
                ImageLocation = found,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Black
            };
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
                ExcelExportHelper.ExportEmployeeHistoryAndPayroll(
                    sfd.FileName,
                    MaNV,
                    TenNV,
                    thang,
                    nam,
                    _currentHistory,
                    _currentPayroll);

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
                new() { MaNV = MaNV, TenNV = TenNV, NgayChamCong = "2026-12-07", MaCa = "HC", TenCa = "Ca hành chính", GioVao = "07:52:00", GioRa = "17:15:00", SoGioLam = 9.38m, TrangThai = "DungGio", AnhCheckIn = "ServerImages/CheckIn/NV001_07.jpg" },
                new() { MaNV = MaNV, TenNV = TenNV, NgayChamCong = "2026-12-06", MaCa = "HC", TenCa = "Ca hành chính", GioVao = "08:12:00", GioRa = "17:30:00", SoGioLam = 9.30m, TrangThai = "DiMuon" },
                new() { MaNV = MaNV, TenNV = TenNV, NgayChamCong = "2026-12-05", MaCa = "HC", TenCa = "Ca hành chính", GioVao = "07:55:00", GioRa = "19:10:00", SoGioLam = 11.25m, TrangThai = "DungGio" },
                new() { MaNV = MaNV, TenNV = TenNV, NgayChamCong = "2026-12-04", MaCa = "HC", TenCa = "Ca hành chính", GioVao = "07:58:00", GioRa = "17:05:00", SoGioLam = 9.12m, TrangThai = "DungGio" }
            };

            var demoPay = new PayrollSummaryDto
            {
                MaNV = MaNV,
                TenNV = TenNV,
                ChucVu = "NhanVien",
                Thang = 12,
                Nam = 2026,
                MucLuongCoBan = 10_400_000m,
                SoNgayCongChuan = 26,
                SoNgayCong = 4,
                TongGioLam = 39.05m,
                SoLanDiMuon = 1,
                GioTangCa = 7.05m,
                DonGiaNgay = 400_000m,
                DonGiaGio = 50_000m,
                LuongNgayCong = 1_600_000m,
                TienTangCa = 528_750m,
                TienPhatDiMuon = 50_000m,
                ThucLinh = 2_078_750m,
                DaChotLuong = true,
                NgayTinhLuong = "2026-12-08 22:00:00"
            };

            BindData(demoHist, demoPay);
        }
    }
}
