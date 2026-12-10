using System;
using System.Drawing;
using System.Windows.Forms;
using QuanLyChamCong;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;

namespace WinFormsApp1
{
    public class Form1 : Form
    {
        private TextBox _txtMaNV = null!;
        private TextBox _txtMatKhau = null!;
        private CheckBox _chkShowPass = null!;
        private LinkLabel _lnkQuenMatKhau = null!;
        private TextBox _txtHost = null!;
        private TextBox _txtPort = null!;
        private ModernButton _btnDangNhap = null!;
        private ModernButton _btnMoDangKy = null!;
        private ModernButton _btnKiemTra = null!;
        private Label _lblConnStatus = null!;

        public Form1()
        {
            InitializeLayout();
            Load += (_, _) => UiTheme.ApplyDpiPolish(this);
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = "Đăng nhập — Hệ thống Quản lý Chấm công";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(920, 580);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            // Left Brand Panel
            var leftPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 365,
                BackColor = UiTheme.Navy,
                Padding = new Padding(32, 34, 28, 26)
            };

            var logo = new BrandLogoPanel
            {
                Size = new Size(68, 68),
                Location = new Point(32, 36)
            };

            var lblBrand = new Label
            {
                Text = "QUẢN LÝ\nCHẤM CÔNG",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 21F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(30, 120)
            };

            var lblTagline = new Label
            {
                Text = "Nền tảng chấm công Client–Server thông minh, xác thực Camera và tự động hóa bảng lương.",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 9.8F),
                Size = new Size(300, 56),
                Location = new Point(32, 212)
            };

            var features = new Label
            {
                Text = "✓  Chấm công Check-In / Check-Out theo ca\n\n" +
                       "✓  Chụp ảnh xác thực qua Webcam / Ảnh\n\n" +
                       "✓  Tính lương tự động từ Mức lương (MucLuong)\n\n" +
                       "✓  Thống kê biểu đồ trực quan & Xuất Excel",
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Segoe UI", 9.8F),
                UseMnemonic = false,
                Size = new Size(305, 195),
                Location = new Point(32, 282)
            };

            var lblDemoHint = new Label
            {
                Text = "Bảo mật mật khẩu BCrypt  •  Kết nối TCP/JSON",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmallBold,
                AutoSize = true,
                Location = new Point(32, 526)
            };

            leftPanel.Controls.Add(logo);
            leftPanel.Controls.Add(lblBrand);
            leftPanel.Controls.Add(lblTagline);
            leftPanel.Controls.Add(features);
            leftPanel.Controls.Add(lblDemoHint);

            // Right Form Area
            var rightArea = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Canvas,
                Padding = new Padding(36, 30, 36, 30)
            };

            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(32, 26, 32, 24)
            };

            var lblWelcome = new Label
            {
                Text = "Chào mừng trở lại",
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(32, 26)
            };

            var lblPrompt = new Label
            {
                Text = "Đăng nhập bằng mã nhân viên để bắt đầu ca làm việc",
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.TextSecondary,
                AutoSize = true,
                Location = new Point(34, 62)
            };

            var lblMaNV = new Label
            {
                Text = "Mã nhân viên",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(32, 100)
            };

            _txtMaNV = new TextBox
            {
                Location = new Point(32, 124),
                Size = new Size(418, 30),
                Font = new Font("Segoe UI", 11F),
                PlaceholderText = "Nhập mã nhân viên..."
            };

            var lblMatKhau = new Label
            {
                Text = "Mật khẩu",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(32, 168)
            };

            _txtMatKhau = new TextBox
            {
                Location = new Point(32, 192),
                Size = new Size(418, 30),
                Font = new Font("Segoe UI", 11F),
                UseSystemPasswordChar = true,
                PlaceholderText = "Nhập mật khẩu..."
            };

            _chkShowPass = new CheckBox
            {
                Text = "Hiện mật khẩu",
                AutoSize = true,
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.TextSecondary,
                Location = new Point(32, 230)
            };
            _chkShowPass.CheckedChanged += (_, _) => _txtMatKhau.UseSystemPasswordChar = !_chkShowPass.Checked;

            _lnkQuenMatKhau = new LinkLabel
            {
                Text = "Quên mật khẩu?",
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                Font = UiTheme.FontSmallBold,
                LinkColor = UiTheme.Primary,
                ActiveLinkColor = UiTheme.PrimaryDark,
                VisitedLinkColor = UiTheme.Primary,
                LinkBehavior = LinkBehavior.HoverUnderline,
                BackColor = Color.Transparent,
                Location = new Point(280, 227),
                Size = new Size(170, 24)
            };
            _lnkQuenMatKhau.LinkClicked += lnkQuenMatKhau_LinkClicked;

            // Server endpoint config row
            var lblEndpoint = new Label
            {
                Text = "Máy chủ TCP:",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextSecondary,
                AutoSize = true,
                Location = new Point(32, 268)
            };

            _txtHost = new TextBox
            {
                Text = TcpClientHelper.ServerHost,
                Location = new Point(132, 264),
                Size = new Size(218, 27),
                Font = UiTheme.FontSmall
            };

            _txtPort = new TextBox
            {
                Text = TcpClientHelper.ServerPort.ToString(),
                Location = new Point(358, 264),
                Size = new Size(92, 27),
                Font = UiTheme.FontSmall
            };

            _btnDangNhap = new ModernButton
            {
                Text = "ĐĂNG NHẬP",
                Location = new Point(32, 312),
                Size = new Size(418, 46),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold)
            };
            _btnDangNhap.Click += btnDangNhap_Click;

            _btnMoDangKy = new ModernButton
            {
                Text = "Đăng ký tài khoản mới",
                Location = new Point(32, 370),
                Size = new Size(202, 40),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border,
                Font = UiTheme.FontSmallBold
            };
            _btnMoDangKy.Click += btnMoDangKy_Click;

            _btnKiemTra = new ModernButton
            {
                Text = "Kiểm tra kết nối",
                Location = new Point(248, 370),
                Size = new Size(202, 40),
                BaseColor = UiTheme.EmeraldSoft,
                HoverColor = Color.FromArgb(187, 247, 208),
                ForeColor = UiTheme.EmeraldText,
                BorderColor = Color.FromArgb(134, 239, 172),
                Font = UiTheme.FontSmallBold
            };
            _btnKiemTra.Click += btnKiemTra_Click;

            _lblConnStatus = new Label
            {
                Text = "Nhấn 'Kiểm tra kết nối' để xác nhận Server đang chạy.",
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.TextSecondary,
                Location = new Point(32, 426),
                Size = new Size(418, 42)
            };

            card.Controls.Add(_lblConnStatus);
            card.Controls.Add(_btnKiemTra);
            card.Controls.Add(_btnMoDangKy);
            card.Controls.Add(_btnDangNhap);
            card.Controls.Add(_txtPort);
            card.Controls.Add(_txtHost);
            card.Controls.Add(lblEndpoint);
            card.Controls.Add(_lnkQuenMatKhau);
            card.Controls.Add(_chkShowPass);
            card.Controls.Add(_txtMatKhau);
            card.Controls.Add(lblMatKhau);
            card.Controls.Add(_txtMaNV);
            card.Controls.Add(lblMaNV);
            card.Controls.Add(lblPrompt);
            card.Controls.Add(lblWelcome);

            rightArea.Controls.Add(card);

            Controls.Add(rightArea);
            Controls.Add(leftPanel);

            AcceptButton = _btnDangNhap;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private bool ApplyServerEndpointFromInputs()
        {
            string host = _txtHost.Text.Trim();
            if (!int.TryParse(_txtPort.Text.Trim(), out int port) || port <= 0 || port > 65535)
            {
                MessageBox.Show("Cổng Server phải là số từ 1 đến 65535.", "Cấu hình kết nối", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (string.IsNullOrWhiteSpace(host))
            {
                MessageBox.Show("Địa chỉ IP Server không được để trống.", "Cấu hình kết nối", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            TcpClientHelper.Configure(host, port, 10000);
            return true;
        }

        private async void btnKiemTra_Click(object? sender, EventArgs e)
        {
            if (!ApplyServerEndpointFromInputs())
                return;

            _btnKiemTra.Enabled = false;
            _lblConnStatus.ForeColor = UiTheme.TextSecondary;
            _lblConnStatus.Text = "Đang kiểm tra kết nối tới Server...";

            try
            {
                ResponsePacket response = await TcpClientHelper.SendRequestAsync(TcpActions.Ping);
                if (IsDisposed)
                    return;

                if (response.Success)
                {
                    _lblConnStatus.ForeColor = UiTheme.EmeraldText;
                    _lblConnStatus.Text = "✓ " + (string.IsNullOrWhiteSpace(response.Message) ? "Kết nối Server thành công!" : response.Message);
                }
                else
                {
                    _lblConnStatus.ForeColor = UiTheme.RoseText;
                    _lblConnStatus.Text = "✕ " + response.FormatErrorDisplay("Không thể kết nối Server.");
                }
            }
            finally
            {
                if (!IsDisposed)
                    _btnKiemTra.Enabled = true;
            }
        }

        private async void btnDangNhap_Click(object? sender, EventArgs e)
        {
            if (!ApplyServerEndpointFromInputs())
                return;

            string maNV = _txtMaNV.Text.Trim();
            string matKhau = _txtMatKhau.Text;

            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrEmpty(matKhau))
            {
                MessageBox.Show("Vui lòng nhập mã nhân viên và mật khẩu!", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _btnDangNhap.Enabled = false;
            _btnMoDangKy.Enabled = false;
            _btnKiemTra.Enabled = false;
            _lnkQuenMatKhau.Enabled = false;
            _lblConnStatus.ForeColor = UiTheme.TextSecondary;
            _lblConnStatus.Text = "Đang xác thực tài khoản...";

            try
            {
                var payload = new LoginRequestData
                {
                    MaNV = maNV,
                    MatKhau = matKhau
                };

                ResponsePacket response = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login,
                    sessionToken: null,
                    maNV: maNV,
                    data: payload);

                if (IsDisposed)
                    return;

                if (response.Success)
                {
                    LoginResponseData? loginData = response.DeserializeData<LoginResponseData>();
                    string maNVDangNhap = !string.IsNullOrWhiteSpace(loginData?.MaNV) ? loginData.MaNV : maNV;
                    string tenNV = !string.IsNullOrWhiteSpace(loginData?.Ten)
                        ? loginData.Ten
                        : (!string.IsNullOrWhiteSpace(loginData?.TenNV) ? loginData.TenNV : maNVDangNhap);
                    string chucVu = !string.IsNullOrWhiteSpace(loginData?.ChucVu) ? loginData.ChucVu : "NhanVien";
                    decimal mucLuong = loginData?.MucLuong ?? 8_000_000m;
                    string sessionToken = loginData?.SessionToken ?? string.Empty;

                    _lblConnStatus.ForeColor = UiTheme.EmeraldText;
                    _lblConnStatus.Text = $"✓ Đăng nhập thành công: {tenNV} ({chucVu})";

                    using (var form = new FormChamCong(maNVDangNhap, tenNV, chucVu, mucLuong, sessionToken))
                    {
                        Hide();
                        form.ShowDialog();
                    }

                    if (!IsDisposed)
                    {
                        _txtMatKhau.Clear();
                        _lblConnStatus.ForeColor = UiTheme.TextSecondary;
                        _lblConnStatus.Text = "Đã đăng xuất. Sẵn sàng cho phiên làm việc mới.";
                        Show();
                    }
                }
                else
                {
                    _lblConnStatus.ForeColor = UiTheme.RoseText;
                    _lblConnStatus.Text = "✕ " + response.FormatErrorDisplay("Đăng nhập thất bại!");
                    MessageBox.Show(response.FormatErrorDisplay("Đăng nhập thất bại!"), "Đăng nhập thất bại", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                {
                    _btnDangNhap.Enabled = true;
                    _btnMoDangKy.Enabled = true;
                    _btnKiemTra.Enabled = true;
                    _lnkQuenMatKhau.Enabled = true;
                }
            }
        }

        private void btnMoDangKy_Click(object? sender, EventArgs e)
        {
            if (!ApplyServerEndpointFromInputs())
                return;

            using var form = new FormDangKy();
            if (form.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(form.RegisteredMaNV))
            {
                _txtMaNV.Text = form.RegisteredMaNV;
                _txtMatKhau.Focus();
            }
        }

        private void lnkQuenMatKhau_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
        {
            if (!ApplyServerEndpointFromInputs())
                return;

            using var form = new FormQuenMatKhau(_txtMaNV.Text.Trim());
            if (form.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(form.ResetMaNV))
            {
                _txtMaNV.Text = form.ResetMaNV;
                _txtMatKhau.Clear();
                _txtMatKhau.Focus();
                _lblConnStatus.ForeColor = UiTheme.EmeraldText;
                _lblConnStatus.Text = "✓ Đã khôi phục mật khẩu. Vui lòng đăng nhập bằng mật khẩu mới.";
            }
        }
    }
}
