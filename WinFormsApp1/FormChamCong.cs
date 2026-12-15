using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;

namespace QuanLyChamCong
{
    public class FormChamCong : Form
    {
        private readonly CameraHelper _cameraHelper = new();
        private readonly System.Windows.Forms.Timer _clockTimer = new() { Interval = 1000 };
        private bool _isInitializingCameras;
        private bool _loggedOutSent;
        private string? _selectedPhotoFilePath;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string MaNV { get; set; } = string.Empty;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string TenNV { get; set; } = string.Empty;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string ChucVu { get; set; } = "NhanVien";

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public decimal MucLuong { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string SessionToken { get; set; } = string.Empty;

        private Label _lblGreeting = null!;
        private Label _lblDateVi = null!;
        private Label _lblClock = null!;
        private StatusPillLabel _pillToday = null!;

        private ComboBox _cboCaLam = null!;
        private ModernButton _btnCheckIn = null!;
        private ModernButton _btnCheckOut = null!;
        private Label _lblKpiIn = null!;
        private Label _lblKpiOut = null!;
        private Label _lblKpiStatus = null!;
        private Label _lblKpiSalary = null!;

        private ComboBox _cboCamera = null!;
        private ModernButton _btnBatTatCamera = null!;
        private ModernButton _btnChonAnh = null!;
        private PictureBox _picCamera = null!;
        private Label _lblCameraStatus = null!;

        private Label _lblSidebarSalary = null!;

        public FormChamCong()
            : this("NV001", "Nhân viên", "NhanVien", 10_400_000m, string.Empty)
        {
        }

        public FormChamCong(string maNV, string tenNV, string chucVu, decimal mucLuong, string sessionToken)
        {
            MaNV = maNV;
            TenNV = tenNV;
            ChucVu = chucVu;
            MucLuong = mucLuong;
            SessionToken = sessionToken;

            InitializeLayout();

            Load += FormChamCong_Load;
            FormClosing += FormChamCong_FormClosing;
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = $"Hệ thống Chấm công — {TenNV} ({MaNV})";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1140, 680);
            MinimumSize = new Size(980, 600);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            // Sidebar Navy
            var sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 248,
                BackColor = UiTheme.Navy,
                Padding = new Padding(18, 20, 18, 20)
            };

            var logo = new BrandLogoPanel
            {
                Size = new Size(44, 44),
                Location = new Point(18, 20)
            };

            var lblApp = new Label
            {
                Text = "CHẤM CÔNG",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(70, 22)
            };

            var lblAppSub = new Label
            {
                Text = "Client–Server Pro",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                AutoSize = true,
                Location = new Point(72, 46)
            };

            var profileCard = new RoundedPanel
            {
                Location = new Point(18, 86),
                Size = new Size(212, 134),
                CardColor = UiTheme.NavyLight,
                BorderColor = Color.FromArgb(51, 65, 85),
                Padding = new Padding(12)
            };

            var lblTen = new Label
            {
                Text = TenNV,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                Location = new Point(12, 12),
                Size = new Size(188, 24),
                AutoEllipsis = true
            };

            var lblMa = new Label
            {
                Text = $"Mã NV: {MaNV}",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                Location = new Point(12, 38),
                Size = new Size(188, 20)
            };

            var pillRole = new StatusPillLabel
            {
                Location = new Point(12, 66),
                Size = new Size(110, 24)
            };
            if (string.Equals(ChucVu, "Admin", StringComparison.OrdinalIgnoreCase))
                pillRole.SetState("Quản trị (Admin)", UiTheme.AmberSoft, UiTheme.AmberText);
            else
                pillRole.SetState("Nhân viên", UiTheme.InfoSoft, UiTheme.InfoText);

            _lblSidebarSalary = new Label
            {
                Text = $"Lương CB: {UiTheme.FormatVnd(MucLuong)}",
                ForeColor = Color.FromArgb(110, 231, 183),
                Font = UiTheme.FontSmallBold,
                Location = new Point(12, 100),
                Size = new Size(188, 20)
            };

            profileCard.Controls.Add(_lblSidebarSalary);
            profileCard.Controls.Add(pillRole);
            profileCard.Controls.Add(lblMa);
            profileCard.Controls.Add(lblTen);

            bool isAdmin = string.Equals(ChucVu, "Admin", StringComparison.OrdinalIgnoreCase);

            int navY = 236;
            var btnNavToday = CreateNavButton("⏱   Chấm công hôm nay", navY, active: true);
            navY += 46;

            var btnNavHistory = CreateNavButton("💰   Phiếu lương & Lịch sử", navY, active: false);
            btnNavHistory.Click += btnLichSu_Click;
            navY += 46;

            var btnNavLeave = CreateNavButton("📝   Xin nghỉ phép", navY, active: false);
            btnNavLeave.Click += BtnNavLeave_Click;
            navY += 46;

            ModernButton btnNavCreateAcc;
            if (isAdmin)
            {
                btnNavCreateAcc = CreateNavButton("➕   Tạo tài khoản NV", navY, active: false);
                btnNavCreateAcc.Click += BtnNavCreateAcc_Click;
            }
            else
            {
                btnNavCreateAcc = CreateNavButton("🔒   Tạo tài khoản NV", navY, active: false);
                btnNavCreateAcc.BaseColor = Color.FromArgb(24, 34, 52);
                btnNavCreateAcc.HoverColor = Color.FromArgb(40, 52, 74);
                btnNavCreateAcc.ForeColor = Color.FromArgb(148, 163, 184);
                btnNavCreateAcc.Click += (_, _) =>
                    MessageBox.Show(
                        "Chỉ Admin mới có quyền tạo tài khoản nhân viên.",
                        "Không có quyền truy cập",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
            }
            navY += 46;

            var btnNavPass = CreateNavButton("🔐   Đổi mật khẩu", navY, active: false);
            btnNavPass.Click += BtnNavPass_Click;
            navY += 46;

            if (isAdmin)
            {
                var btnNavAdmin = CreateNavButton("⚙   Quản trị (Admin)", navY, active: false);
                btnNavAdmin.BaseColor = Color.FromArgb(49, 46, 129);
                btnNavAdmin.HoverColor = Color.FromArgb(67, 56, 202);
                btnNavAdmin.Click += BtnNavAdmin_Click;
                sidebar.Controls.Add(btnNavAdmin);
            }

            var logoutWrap = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                BackColor = UiTheme.Navy,
                Padding = new Padding(0, 4, 0, 0)
            };

            var btnDangXuat = new ModernButton
            {
                Text = "Đăng xuất",
                Dock = DockStyle.Fill,
                BaseColor = Color.FromArgb(51, 65, 85),
                HoverColor = UiTheme.RoseDark,
                ForeColor = Color.White
            };
            btnDangXuat.Click += btnDangXuat_Click;
            logoutWrap.Controls.Add(btnDangXuat);

            sidebar.Controls.Add(logoutWrap);
            sidebar.Controls.Add(btnNavPass);
            sidebar.Controls.Add(btnNavCreateAcc);
            sidebar.Controls.Add(btnNavLeave);
            sidebar.Controls.Add(btnNavHistory);
            sidebar.Controls.Add(btnNavToday);
            sidebar.Controls.Add(profileCard);
            sidebar.Controls.Add(lblAppSub);
            sidebar.Controls.Add(lblApp);
            sidebar.Controls.Add(logo);

            // Main Dashboard Area
            var main = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22, 18, 22, 20),
                BackColor = UiTheme.Canvas
            };

            // Top Hero Banner
            var hero = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 104,
                Padding = new Padding(22, 14, 22, 14)
            };

            var heroTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            heroTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68F));
            heroTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            heroTable.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            heroTable.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));

            _lblGreeting = new Label
            {
                Text = $"Xin chào, {TenNV}!",
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.BottomLeft
            };

            _lblDateVi = new Label
            {
                Text = FormatVietnameseDate(DateTime.Now),
                Font = UiTheme.FontBody,
                ForeColor = UiTheme.TextSecondary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.TopLeft
            };

            _lblClock = new Label
            {
                Text = DateTime.Now.ToString("HH:mm:ss"),
                Font = new Font("Segoe UI", 22F, FontStyle.Bold),
                ForeColor = UiTheme.Primary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };

            var pillWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(36, 3, 0, 3) };
            _pillToday = new StatusPillLabel { Dock = DockStyle.Fill };
            _pillToday.SetState("Chưa chấm công hôm nay", UiTheme.SurfaceAlt, UiTheme.TextSecondary);
            pillWrap.Controls.Add(_pillToday);

            heroTable.Controls.Add(_lblGreeting, 0, 0);
            heroTable.Controls.Add(_lblClock, 1, 0);
            heroTable.Controls.Add(_lblDateVi, 0, 1);
            heroTable.Controls.Add(pillWrap, 1, 1);
            hero.Controls.Add(heroTable);

            var spacer = new Panel { Dock = DockStyle.Top, Height = 16, BackColor = UiTheme.Canvas };

            // 2-Column Content Split
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // Left Card: Attendance Actions & KPI
            var leftCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 14, 0),
                Padding = new Padding(22)
            };

            var lblActionTitle = new Label
            {
                Text = "THAO TÁC CHẤM CÔNG",
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary,
                Dock = DockStyle.Top,
                Height = 28
            };

            var actionGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(0, 6, 0, 0),
                BackColor = Color.Transparent
            };
            actionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var lblCa = new Label
            {
                Text = "Chọn ca làm việc:",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextSecondary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.BottomLeft
            };

            _cboCaLam = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 10.5F),
                Dock = DockStyle.Top,
                Margin = new Padding(0, 4, 0, 4)
            };
            _cboCaLam.Items.Add(new ShiftDto { MaCa = "HC", TenCa = "Ca hành chính", GioBatDau = "08:00", GioKetThuc = "17:00", SoGioChuan = 8m });
            _cboCaLam.SelectedIndex = 0;

            _btnCheckIn = new ModernButton
            {
                Text = "✓   CHẤM CÔNG VÀO (CHECK-IN)",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 6),
                BaseColor = UiTheme.Emerald,
                HoverColor = UiTheme.EmeraldDark,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold)
            };
            _btnCheckIn.Click += btnCheckIn_Click;

            _btnCheckOut = new ModernButton
            {
                Text = "→   CHẤM CÔNG RA (CHECK-OUT)",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 8),
                BaseColor = UiTheme.Rose,
                HoverColor = UiTheme.RoseDark,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold)
            };
            _btnCheckOut.Click += btnCheckOut_Click;

            var kpi2x2 = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 6, 0, 0),
                ColumnCount = 2,
                RowCount = 2
            };
            kpi2x2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            kpi2x2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            kpi2x2.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            kpi2x2.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

            (int cycThang, int cycNam) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            _lblKpiIn = AddMiniTile(kpi2x2, 0, 0, "Giờ vào hôm nay", "--:--:--", UiTheme.Emerald);
            _lblKpiOut = AddMiniTile(kpi2x2, 1, 0, "Giờ ra hôm nay", "--:--:--", UiTheme.Rose);
            _lblKpiStatus = AddMiniTile(kpi2x2, 0, 1, "Trạng thái hôm nay", "Chưa Check-In", UiTheme.Primary);
            _lblKpiSalary = AddMiniTile(kpi2x2, 1, 1, $"Thu nhập kỳ {cycThang:00}/{cycNam} (26→25)", "Đang tính...", UiTheme.Violet);

            actionGrid.Controls.Add(lblCa, 0, 0);
            actionGrid.Controls.Add(_cboCaLam, 0, 1);
            actionGrid.Controls.Add(_btnCheckIn, 0, 2);
            actionGrid.Controls.Add(_btnCheckOut, 0, 3);
            actionGrid.Controls.Add(kpi2x2, 0, 4);

            leftCard.Controls.Add(actionGrid);
            leftCard.Controls.Add(lblActionTitle);

            // Right Card: Camera Verification
            var rightCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22)
            };

            var lblCamTitle = new Label
            {
                Text = "XÁC THỰC CAMERA CHECK-IN",
                Font = UiTheme.FontSection,
                ForeColor = UiTheme.TextPrimary,
                Dock = DockStyle.Top,
                Height = 28
            };

            var camTopBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(0, 6, 0, 4)
            };
            camTopBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            camTopBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112F));
            camTopBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
            camTopBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _cboCamera = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 8, 0),
                Font = UiTheme.FontSmall
            };
            _cboCamera.SelectedIndexChanged += cboCamera_SelectedIndexChanged;

            _btnBatTatCamera = new ModernButton
            {
                Text = "Bật Camera",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 1, 8, 1),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark,
                Font = UiTheme.FontSmallBold
            };
            _btnBatTatCamera.Click += btnBatTatCamera_Click;

            _btnChonAnh = new ModernButton
            {
                Text = "Chọn ảnh",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 1, 0, 1),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border,
                Font = UiTheme.FontSmallBold
            };
            _btnChonAnh.Click += BtnChonAnh_Click;

            camTopBar.Controls.Add(_cboCamera, 0, 0);
            camTopBar.Controls.Add(_btnBatTatCamera, 1, 0);
            camTopBar.Controls.Add(_btnChonAnh, 2, 0);

            _lblCameraStatus = new Label
            {
                Text = "Camera: Đang quét thiết bị...",
                Dock = DockStyle.Bottom,
                Height = 38,
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.TextSecondary,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var picHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 8, 0, 8)
            };

            _picCamera = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 23, 42),
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom
            };
            _picCamera.Paint += PicCamera_PaintPlaceholder;

            picHost.Controls.Add(_picCamera);

            rightCard.Controls.Add(picHost);
            rightCard.Controls.Add(_lblCameraStatus);
            rightCard.Controls.Add(camTopBar);
            rightCard.Controls.Add(lblCamTitle);

            split.Controls.Add(leftCard, 0, 0);
            split.Controls.Add(rightCard, 1, 0);

            main.Controls.Add(split);
            main.Controls.Add(spacer);
            main.Controls.Add(hero);

            Controls.Add(main);
            Controls.Add(sidebar);

            _clockTimer.Tick += (_, _) =>
            {
                if (!IsDisposed)
                    _lblClock.Text = DateTime.Now.ToString("HH:mm:ss");
            };
            _clockTimer.Start();

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private static ModernButton CreateNavButton(string text, int y, bool active)
        {
            return new ModernButton
            {
                Text = text,
                Location = new Point(18, y),
                Size = new Size(212, 40),
                BaseColor = active ? UiTheme.Primary : UiTheme.NavyLight,
                HoverColor = active ? UiTheme.PrimaryDark : Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                Font = UiTheme.FontSmallBold
            };
        }

        private static Label AddMiniTile(TableLayoutPanel grid, int col, int row, string title, string initialVal, Color accent)
        {
            var tile = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                CardColor = UiTheme.SurfaceAlt,
                AccentColor = accent,
                Padding = new Padding(14, 10, 10, 8),
                Margin = new Padding(col == 0 ? 0 : 6, row == 0 ? 0 : 6, col == 0 ? 6 : 0, row == 0 ? 6 : 0)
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

            var lblTitle = new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.TextSecondary,
                UseMnemonic = false
            };

            var lblVal = new Label
            {
                Text = initialVal,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            };

            inner.Controls.Add(lblTitle, 0, 0);
            inner.Controls.Add(lblVal, 0, 1);
            tile.Controls.Add(inner);
            grid.Controls.Add(tile, col, row);
            return lblVal;
        }

        private void PicCamera_PaintPlaceholder(object? sender, PaintEventArgs e)
        {
            if (_picCamera.Image != null)
                return;

            TextRenderer.DrawText(
                e.Graphics,
                "Khung xem trước Camera\n(Bật Webcam hoặc nhấn 'Chọn ảnh' để đính kèm ảnh Check-In)",
                UiTheme.FontSmall,
                _picCamera.ClientRectangle,
                Color.FromArgb(148, 163, 184),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private static string FormatVietnameseDate(DateTime dt)
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            string dayName = vi.DateTimeFormat.GetDayName(dt.DayOfWeek);
            dayName = char.ToUpper(dayName[0], vi) + dayName[1..];
            return $"{dayName}, ngày {dt:dd} tháng {dt:MM} năm {dt:yyyy}";
        }

        private async void FormChamCong_Load(object? sender, EventArgs e)
        {
            UiTheme.ApplyDpiPolish(this);
            _cameraHelper.OnError += CameraHelper_OnError;

            if (!string.IsNullOrWhiteSpace(SessionToken))
            {
                await Task.WhenAll(
                    TaiDanhSachCaLamAsync(),
                    CapNhatTrangThaiVaLuongAsync(),
                    KhoiTaoCameraAsync());
            }
            else
            {
                _lblCameraStatus.Text = "Camera: Chế độ xem thử giao diện.";
            }
        }

        private async Task TaiDanhSachCaLamAsync()
        {
            ResponsePacket res = await TcpClientHelper.SendRequestAsync(TcpActions.GetShifts, SessionToken, MaNV);
            if (IsDisposed || !res.Success)
                return;

            List<ShiftDto>? shifts = res.DeserializeData<List<ShiftDto>>();
            if (shifts == null || shifts.Count == 0)
                return;

            _cboCaLam.Items.Clear();
            foreach (ShiftDto s in shifts)
                _cboCaLam.Items.Add(s);

            _cboCaLam.SelectedIndex = 0;
        }

        private async Task CapNhatTrangThaiVaLuongAsync()
        {
            ResponsePacket statusRes = await TcpClientHelper.SendRequestAsync(TcpActions.GetTodayStatus, SessionToken, MaNV);
            if (!IsDisposed && statusRes.Success)
            {
                TodayStatusDto? status = statusRes.DeserializeData<TodayStatusDto>();
                ApplyTodayStatusToUi(status);
            }

            (int cycThang, int cycNam) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            ResponsePacket payrollRes = await TcpClientHelper.SendRequestAsync(
                TcpActions.GetPayroll,
                SessionToken,
                MaNV,
                new PayrollRequestData { MaNV = MaNV, Thang = cycThang, Nam = cycNam });

            if (!IsDisposed && payrollRes.Success)
            {
                PayrollSummaryDto? p = payrollRes.DeserializeData<PayrollSummaryDto>();
                if (p != null)
                {
                    _lblKpiSalary.Text = UiTheme.FormatVnd(p.ThucLinh);
                    _lblSidebarSalary.Text = $"Lương CB: {UiTheme.FormatVnd(p.MucLuongCoBan)}";
                }
            }
        }

        private void ApplyTodayStatusToUi(TodayStatusDto? status)
        {
            if (status == null || !status.DaCheckIn)
            {
                _lblKpiIn.Text = "--:--:--";
                _lblKpiOut.Text = "--:--:--";
                _lblKpiStatus.Text = "Chưa Check-In";
                _pillToday.SetState("Chưa chấm công hôm nay", UiTheme.SurfaceAlt, UiTheme.TextSecondary);
                return;
            }

            _lblKpiIn.Text = string.IsNullOrWhiteSpace(status.GioVao) ? "--:--:--" : status.GioVao;
            _lblKpiOut.Text = string.IsNullOrWhiteSpace(status.GioRa) ? "Chưa Check-Out" : status.GioRa;
            _lblKpiStatus.Text = UiTheme.FormatStatusVietnamese(status.TrangThai);

            if (status.TrangThai == "DiMuon")
                _pillToday.SetState("● Đi muộn hôm nay", UiTheme.AmberSoft, UiTheme.AmberText);
            else if (status.DaCheckOut)
                _pillToday.SetState("✓ Đã hoàn tất hôm nay", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
            else
                _pillToday.SetState("● Đang làm việc (Đúng giờ)", UiTheme.InfoSoft, UiTheme.InfoText);
        }

        private async Task KhoiTaoCameraAsync()
        {
            _isInitializingCameras = true;
            _cboCamera.Enabled = false;
            _btnBatTatCamera.Enabled = false;
            _lblCameraStatus.Text = "Camera: Đang quét thiết bị...";

            try
            {
                List<CameraDeviceInfo> cameras = await Task.Run(() => CameraHelper.GetAvailableCameras());
                if (IsDisposed)
                    return;

                _cboCamera.Items.Clear();
                foreach (CameraDeviceInfo cam in cameras)
                    _cboCamera.Items.Add(cam);

                if (_cboCamera.Items.Count == 0)
                {
                    _lblCameraStatus.Text = "Không tìm thấy webcam. Có thể dùng 'Chọn ảnh' hoặc Check-In không ảnh.";
                    _btnBatTatCamera.Text = "Quét lại";
                    _btnBatTatCamera.Enabled = true;
                    return;
                }

                _cboCamera.SelectedIndex = 0;
                _cboCamera.Enabled = true;
                _btnBatTatCamera.Enabled = true;
                BatCameraDangChon();
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    _lblCameraStatus.Text = "Camera: Lỗi quét thiết bị (" + ex.Message + ")";
                    _btnBatTatCamera.Text = "Quét lại";
                    _btnBatTatCamera.Enabled = true;
                }
            }
            finally
            {
                _isInitializingCameras = false;
            }
        }

        private bool BatCameraDangChon()
        {
            if (_cboCamera.SelectedItem is not CameraDeviceInfo selectedCamera)
            {
                _lblCameraStatus.Text = "Camera: Chưa chọn thiết bị.";
                _btnBatTatCamera.Text = "Bật Camera";
                return false;
            }

            if (_cameraHelper.Start(selectedCamera.Index, _picCamera, out string errorMessage))
            {
                _selectedPhotoFilePath = null;
                _lblCameraStatus.Text = $"Camera: Đang bật ({selectedCamera.Name})";
                _btnBatTatCamera.Text = "Tắt Camera";
                return true;
            }

            _lblCameraStatus.Text = "Camera: Không thể kết nối. " + errorMessage;
            _btnBatTatCamera.Text = "Bật Camera";
            return false;
        }

        private void CameraHelper_OnError(string errorMessage)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed) return;
                    _lblCameraStatus.Text = "Camera: Đã dừng (" + errorMessage + ")";
                    _btnBatTatCamera.Text = "Bật Camera";
                }));
            }
            catch { }
        }

        private void cboCamera_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (!_isInitializingCameras)
                BatCameraDangChon();
        }

        private async void btnBatTatCamera_Click(object? sender, EventArgs e)
        {
            if (_cboCamera.Items.Count == 0)
            {
                await KhoiTaoCameraAsync();
                return;
            }

            if (_cameraHelper.IsRunning)
            {
                _cameraHelper.Stop();
                _lblCameraStatus.Text = "Camera: Đã tắt.";
                _btnBatTatCamera.Text = "Bật Camera";
            }
            else
            {
                BatCameraDangChon();
            }
        }

        private void BtnChonAnh_Click(object? sender, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Chọn ảnh xác thực Check-In",
                Filter = "Ảnh (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"
            };

            if (dlg.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                _cameraHelper.Stop();
                _btnBatTatCamera.Text = _cboCamera.Items.Count == 0 ? "Quét lại" : "Bật Camera";

                using var fs = new FileStream(dlg.FileName, FileMode.Open, FileAccess.Read);
                using var tempImg = Image.FromStream(fs);
                Image? old = _picCamera.Image;
                _picCamera.Image = new Bitmap(tempImg);
                old?.Dispose();

                _selectedPhotoFilePath = dlg.FileName;
                _lblCameraStatus.Text = "Đã chọn ảnh đính kèm: " + Path.GetFileName(dlg.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể đọc file ảnh: " + ex.Message, "Lỗi ảnh", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void btnCheckIn_Click(object? sender, EventArgs e)
        {
            _btnCheckIn.Enabled = false;
            _btnCheckOut.Enabled = false;

            try
            {
                CapturedImageResult? captured = null;

                if (_cameraHelper.IsRunning)
                {
                    try
                    {
                        captured = _cameraHelper.CaptureAndSave(MaNV);
                    }
                    catch (Exception ex)
                    {
                        if (MessageBox.Show(
                                $"Không thể chụp từ Camera ({ex.Message}). Tiếp tục Check-In không ảnh?",
                                "Cảnh báo Camera",
                                MessageBoxButtons.YesNo,
                                MessageBoxIcon.Warning) != DialogResult.Yes)
                            return;
                    }
                }
                else if (!string.IsNullOrWhiteSpace(_selectedPhotoFilePath) && File.Exists(_selectedPhotoFilePath))
                {
                    captured = CameraHelper.LoadAndEncodeImageFile(_selectedPhotoFilePath, MaNV);
                }
                else
                {
                    if (MessageBox.Show(
                            "Camera chưa bật và chưa chọn ảnh.\nBạn vẫn muốn tiếp tục Chấm công vào không kèm ảnh?",
                            "Xác nhận Check-In",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question) != DialogResult.Yes)
                        return;
                }

                string maCa = (_cboCaLam.SelectedItem as ShiftDto)?.MaCa ?? "HC";
                var payload = new CheckInRequestData
                {
                    MaCa = maCa,
                    ImagePath = captured?.RelativePath,
                    ImageBase64 = captured?.Base64String
                };

                ResponsePacket response = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CheckIn,
                    SessionToken,
                    MaNV,
                    payload);

                if (IsDisposed)
                    return;

                if (response.Success)
                {
                    CheckInResponseData? data = response.DeserializeData<CheckInResponseData>();
                    string detail = string.Empty;
                    if (data != null)
                    {
                        detail = $"\nCa làm: {data.TenCa} ({data.MaCa})" +
                                 $"\nGiờ vào: {data.GioVao}" +
                                 $"\nTrạng thái: {UiTheme.FormatStatusVietnamese(data.TrangThai)}";
                        if (!string.IsNullOrWhiteSpace(data.AnhCheckIn))
                            detail += $"\nẢnh Check-In: {data.AnhCheckIn}";
                    }

                    await CapNhatTrangThaiVaLuongAsync();

                    MessageBox.Show(
                        response.Message + detail,
                        "Chấm công vào",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(response.FormatErrorDisplay("Chấm công vào thất bại!"), "Chấm công vào", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                {
                    _btnCheckIn.Enabled = true;
                    _btnCheckOut.Enabled = true;
                }
            }
        }

        private async void btnCheckOut_Click(object? sender, EventArgs e)
        {
            _btnCheckIn.Enabled = false;
            _btnCheckOut.Enabled = false;

            try
            {
                ResponsePacket response = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CheckOut,
                    SessionToken,
                    MaNV);

                if (IsDisposed)
                    return;

                if (response.Success)
                {
                    CheckOutResponseData? data = response.DeserializeData<CheckOutResponseData>();
                    string detail = data == null
                        ? string.Empty
                        : $"\nGiờ ra: {data.GioRa}\nTổng giờ hôm nay: {data.SoGioLam:0.00} giờ\nTrạng thái: {UiTheme.FormatStatusVietnamese(data.TrangThai)}";

                    await CapNhatTrangThaiVaLuongAsync();

                    MessageBox.Show(
                        response.Message + detail,
                        "Chấm công ra",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(response.FormatErrorDisplay("Chấm công ra thất bại!"), "Chấm công ra", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                {
                    _btnCheckIn.Enabled = true;
                    _btnCheckOut.Enabled = true;
                }
            }
        }

        private async void btnLichSu_Click(object? sender, EventArgs e)
        {
            using var form = new FormLichSu(MaNV, TenNV, ChucVu, SessionToken);
            form.ShowDialog(this);
            if (!IsDisposed && !string.IsNullOrWhiteSpace(SessionToken))
                await CapNhatTrangThaiVaLuongAsync();
        }

        private async void BtnNavLeave_Click(object? sender, EventArgs e)
        {
            using var form = new FormXinNghiPhep(MaNV, TenNV, SessionToken);
            form.ShowDialog(this);
            if (!IsDisposed && !string.IsNullOrWhiteSpace(SessionToken))
                await CapNhatTrangThaiVaLuongAsync();
        }

        private void BtnNavCreateAcc_Click(object? sender, EventArgs e)
        {
            using var form = new FormDangKy(SessionToken, MaNV);
            form.ShowDialog(this);
        }

        private void BtnNavPass_Click(object? sender, EventArgs e)
        {
            using var form = new FormDoiMatKhau(MaNV, SessionToken);
            form.ShowDialog(this);
        }

        private async void BtnNavAdmin_Click(object? sender, EventArgs e)
        {
            using var form = new FormAdmin(MaNV, TenNV, SessionToken);
            form.ShowDialog(this);
            if (!IsDisposed && !string.IsNullOrWhiteSpace(SessionToken))
                await CapNhatTrangThaiVaLuongAsync();
        }

        private async void btnDangXuat_Click(object? sender, EventArgs e)
        {
            await SendLogoutOnceAsync();
            Close();
        }

        private async Task SendLogoutOnceAsync()
        {
            if (_loggedOutSent || string.IsNullOrWhiteSpace(SessionToken))
                return;

            _loggedOutSent = true;
            try
            {
                await TcpClientHelper.SendRequestAsync(TcpActions.Logout, SessionToken, MaNV);
            }
            catch
            {
            }
        }

        private void FormChamCong_FormClosing(object? sender, FormClosingEventArgs e)
        {
            _clockTimer.Stop();
            _clockTimer.Dispose();

            _cameraHelper.OnError -= CameraHelper_OnError;
            _cameraHelper.Dispose();

            if (_picCamera.Image != null)
            {
                _picCamera.Image.Dispose();
                _picCamera.Image = null;
            }

            if (!_loggedOutSent && !string.IsNullOrWhiteSpace(SessionToken))
            {
                _loggedOutSent = true;
                _ = TcpClientHelper.SendRequestAsync(TcpActions.Logout, SessionToken, MaNV);
            }
        }

        public void ApplyDemoVisualState()
        {
            ApplyTodayStatusToUi(new TodayStatusDto
            {
                DaCheckIn = true,
                DaCheckOut = false,
                GioVao = "07:54:18",
                MaCa = "HC",
                TenCa = "Ca hành chính",
                TrangThai = "DungGio"
            });
            _lblKpiSalary.Text = "1,950,000 đ";
            _lblCameraStatus.Text = "Camera: Không tìm thấy webcam. Sẵn sàng chọn ảnh hoặc Check-In.";
        }
    }
}
