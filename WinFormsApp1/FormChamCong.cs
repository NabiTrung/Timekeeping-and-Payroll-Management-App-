using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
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
            Text = $"Chấm công UIT | {TenNV} ({MaNV})";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1152, 688);
            MinimumSize = new Size(848, 496);
            BackColor = UitStyle.Canvas;
            Font = UiTheme.FontBody;

            var page = UitStyle.Page(this, 948, 524);
            var sidebar = CreateSidebar();
            var header = CreateHeader();
            var summary = CreateSummary();
            var actions = CreateActions();
            var camera = CreateCamera();
            actions.TabIndex = 0;
            camera.TabIndex = 1;
            sidebar.TabIndex = 2;
            page.Controls.AddRange(new Control[] { sidebar, header, summary, actions, camera });

            page.Layout += (_, _) =>
            {
                int D(int n) => page.LogicalToDeviceUnits(n);
                bool compact = page.Height < D(625) || page.Width < D(1050);
                int side = D(compact ? 202 : 228);
                int pad = D(compact ? 14 : 22);
                int gap = D(compact ? 12 : 16);
                int x = side + pad;
                int w = page.Width - x - pad;
                int h = D(compact ? 80 : 106);
                int row = D(compact ? 74 : 94);
                int top = pad + h + row + gap * 2;
                int left = (w - gap) * 48 / 100;
                int body = Math.Max(1, page.Height - top - pad);
                sidebar.SetBounds(0, 0, side, page.Height);
                header.SetBounds(x, pad, w, h);
                summary.SetBounds(x, pad + h + gap, w, row);
                actions.SetBounds(x, top, left, body);
                camera.SetBounds(x + left + gap, top, w - gap - left, body);
            };

            _clockTimer.Tick += (_, _) =>
            {
                if (IsDisposed) return;
                DateTime now = DateTime.Now;
                _lblClock.Text = now.ToString("HH:mm:ss");
                _lblDateVi.Text = FormatVietnameseDate(now);
            };
            _clockTimer.Start();
            UitStyle.FinishLayout(this);
        }

        private Panel CreateSidebar()
        {
            var panel = new Panel { BackColor = Color.White };
            var logo = UitStyle.Logo();
            var rule = new Panel { BackColor = UitStyle.Line };
            bool admin = string.Equals(ChucVu, "Admin", StringComparison.OrdinalIgnoreCase);
            var links = new List<ModernButton>();
            void Link(string text, string icon, EventHandler? onClick)
            {
                bool current = onClick == null;
                var button = UitStyle.Button(text, icon, current ? UitStyle.Blue : Color.White,
                    current ? UitStyle.Blue : UitStyle.Canvas, current ? Color.White : UitStyle.Muted);
                button.TextAlign = ContentAlignment.MiddleLeft;
                button.Font = current ? UiTheme.FontBodyBold : UiTheme.FontBody;
                button.TabIndex = links.Count;
                button.TabStop = !current;
                if (onClick != null)
                    button.Click += onClick;
                else
                    button.Cursor = Cursors.Default;
                links.Add(button);
                panel.Controls.Add(button);
            }

            Link("Chấm công", "clock", null);
            Link("Lương và lịch sử", "history", btnLichSu_Click);
            Link("Xin nghỉ phép", "leave", BtnNavLeave_Click);
            if (admin)
                Link("Tạo tài khoản", "create", BtnNavCreateAcc_Click);
            else
                Link("Tạo tài khoản", "locked", (_, _) => MessageBox.Show(
                    "Chỉ Admin mới có quyền tạo tài khoản nhân viên.", "Không có quyền truy cập",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning));
            Link("Đổi mật khẩu", "password", BtnNavPass_Click);
            if (admin)
                Link("Quản trị", "admin", BtnNavAdmin_Click);

            var split = new Panel { BackColor = UitStyle.Line };
            var avatar = new PictureBox
            {
                Image = UitStyle.Art("person"), SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.White, TabStop = false
            };
            var name = UitStyle.Label(TenNV, UiTheme.FontBodyBold, UitStyle.Ink);
            string role = admin ? "Quản trị viên" : "Nhân viên";
            var id = UitStyle.Label($"{MaNV}  ·  {role}", UiTheme.FontSmall, UitStyle.Muted);
            _lblSidebarSalary = UitStyle.Label($"Lương CB: {UiTheme.FormatVnd(MucLuong)}", UiTheme.FontSmall, UitStyle.Muted);

            var logout = UitStyle.Button("Đăng xuất", "logout", Color.FromArgb(255, 244, 242),
                Color.FromArgb(255, 229, 223), Color.FromArgb(162, 46, 40));
            logout.TabIndex = links.Count;
            logout.Click += btnDangXuat_Click;
            panel.Controls.AddRange(new Control[] { logo, rule, split, avatar, name, id, _lblSidebarSalary, logout });
            panel.Layout += (_, _) =>
            {
                int D(int n) => panel.LogicalToDeviceUnits(n);
                bool compact = panel.Height < D(620);
                int x = D(14);
                int w = panel.Width - x * 2;
                int y = D(compact ? 94 : 136);
                logo.SetBounds(x, D(compact ? 6 : 10), w, y - D(compact ? 12 : 20));
                rule.SetBounds(x, y, w, D(1));
                y += D(compact ? 10 : 16);
                int step = D(compact ? 39 : 48);
                foreach (var b in links)
                {
                    b.SetBounds(x, y, w, step - D(5));
                    y += step;
                }

                int profile = panel.Height - D(compact ? 156 : 178);
                split.SetBounds(x, profile, w, D(1));
                int top = profile + D(compact ? 12 : 18);
                avatar.SetBounds(x, top + D(3), D(36), D(36));
                name.SetBounds(x + D(44), top, w - D(44), D(22));
                id.SetBounds(x + D(44), top + D(22), w - D(44), D(20));
                _lblSidebarSalary.SetBounds(x, top + D(48), w, D(22));
                logout.SetBounds(x, panel.Height - D(compact ? 54 : 64), w, D(41));
            };
            return panel;
        }

        private Panel CreateHeader()
        {
            var banner = new RoundedPanel { CornerRadius = 16, BorderThickness = 0 };
            Image background = UitStyle.Art("banner");
            banner.Paint += (_, e) =>
            {
                if (banner.Width < 2 || banner.Height < 2) return;
                using var path = RoundedPanel.CreateRoundedPath(banner.ClientRectangle, banner.LogicalToDeviceUnits(16));
                var saved = e.Graphics.Save();
                e.Graphics.SetClip(path, CombineMode.Intersect);
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(background, banner.ClientRectangle);
                e.Graphics.Restore(saved);
            };
            _lblGreeting = UitStyle.Label($"Xin chào, {TenNV}!", new Font("Segoe UI", 17f, FontStyle.Bold), Color.White);
            _lblDateVi = UitStyle.Label(FormatVietnameseDate(DateTime.Now), UiTheme.FontBody, Color.FromArgb(221, 238, 255));
            _lblClock = UitStyle.Label(DateTime.Now.ToString("HH:mm:ss"), UiTheme.FontHero, Color.White, ContentAlignment.MiddleRight);
            var dateIcon = new PictureBox { Image = UitStyle.Art("calendar"), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
            var timeIcon = new PictureBox { Image = UitStyle.Art("time"), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
            banner.Controls.AddRange(new Control[] { _lblGreeting, _lblDateVi, _lblClock, dateIcon, timeIcon });
            banner.Layout += (_, _) =>
            {
                int D(int n) => banner.LogicalToDeviceUnits(n);
                int x = D(24);
                int mid = banner.Height / 2;
                int w = banner.Width - D(239);
                _lblGreeting.SetBounds(x, mid - D(34), w, D(38));
                dateIcon.SetBounds(x + D(2), mid + D(12), D(17), D(17));
                _lblDateVi.SetBounds(x + D(26), mid + D(6), w - D(26), D(28));
                _lblClock.SetBounds(banner.Width - x - D(138), mid - D(26), D(138), D(52));
                timeIcon.SetBounds(banner.Width - x - D(165), mid - D(12), D(24), D(24));
            };
            return banner;
        }

        private static RoundedPanel Card() => new()
        {
            BorderColor = UitStyle.Line, CornerRadius = 15, CardColor = Color.White
        };

        private Panel CreateSummary()
        {
            var card = Card();
            var items = new List<Panel>();
            Label Metric(string title, string initial, string icon)
            {
                var slot = new Panel { BackColor = Color.White };
                var symbol = new PictureBox
                {
                    Image = UitStyle.Art(icon), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White
                };
                var label = UitStyle.Label(title, UiTheme.FontSmall, UitStyle.Muted);
                var value = UitStyle.Label(initial, UitStyle.Value, UitStyle.Ink);
                slot.Controls.AddRange(new Control[] { symbol, label, value });
                slot.Layout += (_, _) =>
                {
                    int D(int n) => slot.LogicalToDeviceUnits(n);
                    int mid = slot.Height / 2;
                    bool compact = slot.Width < D(180);
                    int x = D(compact ? 48 : 58);
                    int size = D(compact ? 30 : 36);
                    symbol.SetBounds(D(compact ? 9 : 12), mid - size / 2, size, size);
                    int w = slot.Width - x - D(5);
                    label.SetBounds(x, mid - D(26), w, D(21));
                    value.SetBounds(x, mid - D(4), w, D(31));
                    value.Font = w < D(140) && icon == "status" ? UiTheme.FontBodyBold : UitStyle.Value;
                };
                items.Add(slot);
                card.Controls.Add(slot);
                return value;
            }

            (int month, int year) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            _lblKpiIn = Metric("Giờ vào", "--:--:--", "timein");
            _lblKpiOut = Metric("Giờ ra", "--:--:--", "timeout");
            _lblKpiStatus = Metric("Trạng thái", "Chưa vào ca", "status");
            _lblKpiSalary = Metric($"Thực lĩnh {month:00}/{year}", "Đang tính…", "wallet");
            _lblKpiSalary.AccessibleDescription = "Kỳ lương từ ngày 26 tháng trước đến ngày 25 tháng này.";
            card.Layout += (_, _) =>
            {
                int inset = card.LogicalToDeviceUnits(6);
                int[] edges = { 0, 22, 44, 71, 100 };
                for (int i = 0; i < items.Count; i++)
                {
                    int start = (card.Width - 2 * inset) * edges[i] / 100;
                    int end = (card.Width - 2 * inset) * edges[i + 1] / 100;
                    items[i].SetBounds(inset + start + 1, inset, end - start - 2, card.Height - 2 * inset);
                }
            };
            card.Paint += (_, e) =>
            {
                using var pen = new Pen(UitStyle.Line);
                for (int i = 1; i < items.Count; i++)
                    e.Graphics.DrawLine(pen, items[i].Left - 1, card.Height / 4, items[i].Left - 1, card.Height * 3 / 4);
            };
            return card;
        }

        private Panel CreateActions()
        {
            var card = Card();
            var title = UitStyle.Label("Chấm công", UitStyle.Heading, UitStyle.Ink);
            _pillToday = new StatusPillLabel();
            _pillToday.SetState("Chưa vào ca", UitStyle.Canvas, UitStyle.Muted);
            var divider = new Panel { BackColor = UitStyle.Line };
            var label = UitStyle.Label("Ca làm việc", UiTheme.FontBodyBold, UitStyle.Ink);
            _cboCaLam = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                Font = UitStyle.Input, AccessibleName = label.Text
            };
            _cboCaLam.Items.Add(new ShiftDto
            {
                MaCa = "HC", TenCa = "Ca hành chính", GioBatDau = "08:00", GioKetThuc = "17:00", SoGioChuan = 8m
            });
            _cboCaLam.SelectedIndex = 0;
            var shift = UitStyle.Field(_cboCaLam);
            shift.TabIndex = 0;
            _btnCheckIn = UitStyle.Button("Chấm công vào", "in", UitStyle.Blue, UitStyle.DeepBlue, Color.White);
            _btnCheckIn.Font = UitStyle.Action;
            _btnCheckIn.TabIndex = 1;
            _btnCheckIn.Click += btnCheckIn_Click;
            _btnCheckOut = UitStyle.Button("Chấm công ra", "out", Color.FromArgb(255, 242, 231),
                Color.FromArgb(255, 228, 206), Color.FromArgb(167, 61, 5));
            _btnCheckOut.BorderColor = Color.FromArgb(255, 204, 163);
            _btnCheckOut.Font = UitStyle.Action;
            _btnCheckOut.TabIndex = 2;
            _btnCheckOut.Click += btnCheckOut_Click;

            card.Controls.AddRange(new Control[] { title, _pillToday, divider, label, shift, _btnCheckIn, _btnCheckOut });
            card.Layout += (_, _) =>
            {
                int D(int n) => card.LogicalToDeviceUnits(n);
                bool small = card.Height < D(370);
                int pad = D(small ? 18 : 24);
                int w = card.Width - pad * 2;
                int pillWidth = D(136);
                title.SetBounds(pad, pad - D(2), w - pillWidth, D(34));
                _pillToday.SetBounds(card.Width - pad - pillWidth, pad + D(1), pillWidth, D(29));
                divider.SetBounds(pad, pad + D(small ? 45 : 54), w, D(1));

                int body = Math.Min(D(428), card.Height);
                int start = (card.Height - body) / 2;
                int fieldTop = start + body * 34 / 100;
                label.SetBounds(pad, fieldTop - D(30), w, D(25));
                shift.SetBounds(pad, fieldTop, w, D(small ? 40 : 48));
                int buttonHeight = Math.Min(D(62), body * 16 / 100);
                int bottom = start + body - pad;
                _btnCheckIn.SetBounds(pad, bottom - buttonHeight * 2 - D(small ? 12 : 16), w, buttonHeight);
                _btnCheckOut.SetBounds(pad, bottom - buttonHeight, w, buttonHeight);
            };
            return card;
        }

        private Panel CreateCamera()
        {
            var card = Card();
            var title = UitStyle.Label("Ảnh xác thực", UitStyle.Heading, UitStyle.Ink);
            _cboCamera = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                Font = UiTheme.FontSmall, AccessibleName = "Chọn camera"
            };
            var devices = UitStyle.Field(_cboCamera);
            devices.Visible = false;
            _cboCamera.SelectedIndexChanged += (_, _) => devices.Visible = _cboCamera.SelectedIndex >= 0;
            _cboCamera.SelectedIndexChanged += cboCamera_SelectedIndexChanged;
            devices.TabIndex = 0;
            _btnBatTatCamera = UitStyle.Button("Bật camera", "camera", UitStyle.LightBlue, UitStyle.LightHover, UitStyle.DeepBlue);
            _btnBatTatCamera.TabIndex = 1;
            _btnBatTatCamera.Click += btnBatTatCamera_Click;
            _btnChonAnh = UitStyle.Button("Chọn ảnh", "image", Color.White, UitStyle.Canvas, UitStyle.Ink);
            _btnChonAnh.BorderColor = UitStyle.InputLine;
            _btnChonAnh.TabIndex = 2;
            _btnChonAnh.Click += BtnChonAnh_Click;
            _lblCameraStatus = UitStyle.Label("Đang tìm camera…", UiTheme.FontSmall, UitStyle.Muted, ContentAlignment.MiddleCenter);

            _picCamera = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom, BackColor = UitStyle.Canvas,
                AccessibleName = "Xem trước ảnh chấm công", TabStop = false
            };
            _picCamera.Paint += PicCamera_PaintPlaceholder;
            card.Controls.AddRange(new Control[] { title, devices, _picCamera, _lblCameraStatus, _btnBatTatCamera, _btnChonAnh });
            card.Layout += (_, _) =>
            {
                int D(int n) => card.LogicalToDeviceUnits(n);
                bool small = card.Height < D(370);
                int pad = D(small ? 18 : 24);
                int w = card.Width - pad * 2;
                int picker = Math.Max(1, Math.Min(D(218), w - D(150)));
                title.SetBounds(pad, pad - D(2), w - picker, D(36));
                devices.SetBounds(pad + w - picker, pad - D(3), picker, D(38));
                _cboCamera.DropDownWidth = Math.Max(picker, D(222));
                int top = pad + D(small ? 48 : 54);
                int buttonHeight = D(small ? 40 : 46);
                int y = card.Height - pad - buttonHeight;
                int gap = D(12);
                int half = (w - gap) / 2;
                int statusHeight = D(small ? 42 : 48);
                _picCamera.SetBounds(pad, top, w, Math.Max(1, y - statusHeight - top));
                _lblCameraStatus.SetBounds(pad, y - statusHeight, w, statusHeight);
                _btnBatTatCamera.SetBounds(pad, y, half, buttonHeight);
                _btnChonAnh.SetBounds(pad + half + gap, y, w - half - gap, buttonHeight);
            };
            return card;
        }

        private void PicCamera_PaintPlaceholder(object? sender, PaintEventArgs e)
        {
            if (_picCamera.Image != null) return;
            int D(int n) => _picCamera.LogicalToDeviceUnits(n);
            int w = _picCamera.ClientSize.Width, h = _picCamera.ClientSize.Height;
            if (w < D(80) || h < D(76)) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using var pen = new Pen(Color.FromArgb(156, 187, 224), D(2))
            {
                StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
            };
            int offset = D(15), edge = D(18);
            foreach (int dx in new[] { 1, -1 })
            foreach (int dy in new[] { 1, -1 })
            {
                int x = dx == 1 ? offset : w - offset;
                int y = dy == 1 ? offset : h - offset;
                g.DrawLines(pen, new[] { new Point(x + edge * dx, y), new Point(x, y), new Point(x, y + edge * dy) });
            }
            int size = D(42);
            g.DrawImage(UitStyle.Art("empty"), (w - size) / 2, h / 2 - D(36), size, size);
            TextRenderer.DrawText(g, "Xem trước ảnh chấm công", UiTheme.FontBody,
                new Rectangle(0, h / 2 + D(12), w, D(24)), UitStyle.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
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
                _lblCameraStatus.Text = "Chế độ xem trước giao diện.";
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
                _lblKpiStatus.Text = "Chưa vào ca";
                _pillToday.SetState("Chưa vào ca", UitStyle.Canvas, UitStyle.Muted);
                return;
            }

            _lblKpiIn.Text = string.IsNullOrWhiteSpace(status.GioVao) ? "--:--:--" : status.GioVao;
            _lblKpiOut.Text = string.IsNullOrWhiteSpace(status.GioRa) ? "--:--:--" : status.GioRa;
            _lblKpiStatus.Text = status.TrangThai == "DiMuonVeSom"
                ? "Đi muộn, về sớm"
                : UiTheme.FormatStatusVietnamese(status.TrangThai);

            if (status.DaCheckOut)
                _pillToday.SetState("Đã kết thúc ca", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
            else if (status.TrangThai == "DiMuon")
                _pillToday.SetState("Đã vào ca muộn", UiTheme.AmberSoft, UiTheme.AmberText);
            else
                _pillToday.SetState("Đang làm việc", UiTheme.InfoSoft, UiTheme.InfoText);
        }

        private async Task KhoiTaoCameraAsync()
        {
            _isInitializingCameras = true;
            _cboCamera.Enabled = false;
            _btnBatTatCamera.Enabled = false;
            _lblCameraStatus.Text = "Đang tìm camera…";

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
                    _lblCameraStatus.Text = "Không tìm thấy camera. Bạn vẫn có thể chọn ảnh.";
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
                _btnBatTatCamera.Text = "Bật camera";
                return false;
            }

            if (_cameraHelper.Start(selectedCamera.Index, _picCamera, out string errorMessage))
            {
                _selectedPhotoFilePath = null;
                _lblCameraStatus.Text = $"Đang dùng {selectedCamera.Name}";
                _btnBatTatCamera.Text = "Tắt camera";
                return true;
            }

            _lblCameraStatus.Text = "Camera: Không thể kết nối. " + errorMessage;
            _btnBatTatCamera.Text = "Bật camera";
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
                    _btnBatTatCamera.Text = "Bật camera";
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
                _lblCameraStatus.Text = "Đã tắt camera.";
                _btnBatTatCamera.Text = "Bật camera";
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
                _btnBatTatCamera.Text = _cboCamera.Items.Count == 0 ? "Quét lại" : "Bật camera";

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
            _lblKpiSalary.Text = UiTheme.FormatVnd(1_950_000m);
            _btnBatTatCamera.Text = "Quét lại";
            _lblCameraStatus.Text = "Không tìm thấy camera. Bạn vẫn có thể chọn ảnh.";
        }
    }
}
