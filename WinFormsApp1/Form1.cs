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
        private LinkLabel _lnkQuenMatKhau = null!;
        private TextBox _txtHost = null!;
        private TextBox _txtPort = null!;
        private ModernButton _showPassword = null!;
        private ModernButton _btnDangNhap = null!;
        private ModernButton _btnKiemTra = null!;
        private Label _lblConnStatus = null!;

        public Form1()
        {
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = "Đăng nhập | Chấm công UIT";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(936, 584);
            BackColor = Color.White;
            Font = UiTheme.FontBody;

            var page = UitStyle.Page(this, 772, 486);
            var brand = CreateBrand();
            var login = CreateLoginPanel();
            page.Controls.AddRange(new Control[] { login, brand });
            page.Layout += (_, _) =>
            {
                int width = Math.Min(page.Height * 416 / 584, page.Width - page.LogicalToDeviceUnits(446));
                brand.SetBounds(0, 0, width, page.Height);
                login.SetBounds(width, 0, page.Width - width, page.Height);
            };
            AcceptButton = _btnDangNhap;
            Shown += (_, _) => _txtMaNV.Focus();
            UitStyle.FinishLayout(this);
        }

        private static Panel CreateBrand()
        {
            var panel = new Panel
            {
                BackgroundImage = UitStyle.Art("planner"), BackgroundImageLayout = ImageLayout.Stretch,
                BackColor = UitStyle.Canvas, TabStop = false
            };
            var logo = UitStyle.Logo();
            var title = UitStyle.Label("Quản lý chấm công", new Font("Segoe UI", 19f, FontStyle.Bold),
                UitStyle.DeepBlue, ContentAlignment.MiddleCenter);
            var detail = UitStyle.Label("Theo dõi giờ làm và thu nhập", UitStyle.Input,
                UitStyle.Muted, ContentAlignment.MiddleCenter);
            panel.Controls.AddRange(new Control[] { logo, title, detail });
            panel.Layout += (_, _) =>
            {
                int h = panel.Height;
                logo.SetBounds(0, h * 44 / 584, panel.Width, h * 136 / 584);
                title.SetBounds(0, h * 191 / 584, panel.Width, h * 47 / 584);
                detail.SetBounds(0, h * 239 / 584, panel.Width, h * 29 / 584);
            };
            return panel;
        }

        private Panel CreateLoginPanel()
        {
            var panel = new Panel { BackColor = Color.White, TabIndex = 0 };
            var title = UitStyle.Label("Đăng nhập", UiTheme.FontHero, UitStyle.Ink);
            var intro = UitStyle.Label("Nhập mã nhân viên và mật khẩu để tiếp tục.", UiTheme.FontBody, UitStyle.Muted);
            var employee = UitStyle.Label("Mã nhân viên", UiTheme.FontBodyBold, UitStyle.Ink);
            var password = UitStyle.Label("Mật khẩu", UiTheme.FontBodyBold, UitStyle.Ink);
            _txtMaNV = new TextBox
            {
                Font = UitStyle.Input, AccessibleName = employee.Text, PlaceholderText = "Nhập mã nhân viên"
            };
            _txtMatKhau = new TextBox
            {
                Font = UitStyle.Input, AccessibleName = password.Text, PlaceholderText = "Nhập mật khẩu",
                UseSystemPasswordChar = true
            };

            _showPassword = UitStyle.Button("", "eye", Color.White, UitStyle.Canvas, UitStyle.Muted);
            _showPassword.AccessibleName = "Hiện mật khẩu";
            _showPassword.Click += (_, _) => SetPasswordMask(!_txtMatKhau.UseSystemPasswordChar);
            var employeeField = UitStyle.Field(_txtMaNV, "user");
            var passwordField = UitStyle.Field(_txtMatKhau, "key", _showPassword);
            employeeField.TabIndex = 0;
            passwordField.TabIndex = 1;
            _lnkQuenMatKhau = new LinkLabel
            {
                Text = "Quên mật khẩu?", TabIndex = 2, TextAlign = ContentAlignment.MiddleRight,
                LinkBehavior = LinkBehavior.HoverUnderline, Font = UiTheme.FontSmallBold,
                LinkColor = UitStyle.Blue, ActiveLinkColor = UitStyle.DeepBlue, VisitedLinkColor = UitStyle.Blue
            };
            _lnkQuenMatKhau.LinkClicked += lnkQuenMatKhau_LinkClicked;
            _btnDangNhap = UitStyle.Button("Đăng nhập", "login", UitStyle.Blue, UitStyle.DeepBlue, Color.White);
            _btnDangNhap.TextImageRelation = TextImageRelation.TextBeforeImage;
            _btnDangNhap.Font = UitStyle.Action;
            _btnDangNhap.TabIndex = 3;
            _btnDangNhap.Click += btnDangNhap_Click;

            var rule = new Panel { BackColor = UitStyle.Line };
            var host = UitStyle.Label("Máy chủ TCP", UiTheme.FontSmallBold, UitStyle.Muted);
            var port = UitStyle.Label("Cổng", UiTheme.FontSmallBold, UitStyle.Muted);
            _txtHost = new TextBox { Text = TcpClientHelper.ServerHost, Font = UiTheme.FontBody, AccessibleName = host.Text };
            _txtPort = new TextBox { Text = TcpClientHelper.ServerPort.ToString(), Font = UiTheme.FontBody, AccessibleName = port.Text };
            var hostField = UitStyle.Field(_txtHost, "server");
            var portField = UitStyle.Field(_txtPort);
            hostField.TabIndex = 4;
            portField.TabIndex = 5;
            _btnKiemTra = UitStyle.Button("Kiểm tra", "connect", UitStyle.LightBlue, UitStyle.LightHover, UitStyle.DeepBlue);
            _btnKiemTra.AccessibleName = "Kiểm tra kết nối máy chủ";
            _btnKiemTra.TabIndex = 6;
            _btnKiemTra.Click += btnKiemTra_Click;
            _lblConnStatus = UitStyle.Label("Bạn có thể kiểm tra kết nối trước khi đăng nhập.",
                UiTheme.FontSmall, UitStyle.Muted, ContentAlignment.TopLeft);

            panel.Controls.AddRange(new Control[] { title, intro, employee, employeeField, password, passwordField,
                _lnkQuenMatKhau, _btnDangNhap, rule, host, port, hostField, portField, _btnKiemTra, _lblConnStatus });
            panel.Layout += (_, _) =>
            {
                int D(int n) => panel.LogicalToDeviceUnits(n);
                int Y(int n) => (int)Math.Round(n * panel.Height / 584.0);
                int w = Math.Min(D(408), panel.Width - D(52));
                int x = (panel.Width - w) / 2;
                int testX = x + w - D(114);
                int portX = testX - D(92);
                title.SetBounds(x, Y(49), w, Y(48));
                intro.SetBounds(x, Y(99), w, Y(26));
                employee.SetBounds(x, Y(152), w, Y(24));
                employeeField.SetBounds(x, Y(182), w, Y(47));
                password.SetBounds(x, Y(249), w / 2, Y(24));
                _lnkQuenMatKhau.SetBounds(x + w / 2, Y(249), w - w / 2, Y(24));
                passwordField.SetBounds(x, Y(279), w, Y(47));
                _btnDangNhap.SetBounds(x, Y(352), w, Y(49));
                rule.SetBounds(x, Y(430), w, D(1));
                int hostWidth = Math.Max(1, portX - x - D(10));
                host.SetBounds(x, Y(450), hostWidth, Y(23));
                port.SetBounds(portX, Y(450), D(82), Y(23));
                hostField.SetBounds(x, Y(478), hostWidth, Y(42));
                portField.SetBounds(portX, Y(478), D(82), Y(42));
                _btnKiemTra.SetBounds(testX, Y(478), D(114), Y(42));
                _lblConnStatus.SetBounds(x, Y(533), w, Y(49));
            };
            return panel;
        }

        private void SetPasswordMask(bool masked)
        {
            _txtMatKhau.UseSystemPasswordChar = masked;
            _showPassword.Image = UitStyle.Art(masked ? "eye" : "hide");
            _showPassword.AccessibleName = masked ? "Hiện mật khẩu" : "Ẩn mật khẩu";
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

                    if (loginData?.MustChangePassword == true)
                    {
                        using var changeDlg = new FormDoiMatKhau(maNVDangNhap, sessionToken, mandatory: true);
                        if (changeDlg.ShowDialog(this) != DialogResult.OK)
                        {
                            try { await TcpClientHelper.SendRequestAsync(TcpActions.Logout, sessionToken, maNVDangNhap); } catch { }
                            _lblConnStatus.ForeColor = UiTheme.AmberText;
                            _lblConnStatus.Text = "Bạn cần đổi mật khẩu mới từ mật khẩu tạm trước khi vào hệ thống.";
                            return;
                        }
                    }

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
                        SetPasswordMask(true);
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
                    _btnKiemTra.Enabled = true;
                    _lnkQuenMatKhau.Enabled = true;
                }
            }
        }

        private void lnkQuenMatKhau_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
        {
            if (!ApplyServerEndpointFromInputs())
                return;

            using var form = new FormQuenMatKhau(_txtMaNV.Text.Trim());
            if (form.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(form.RequestedMaNV))
            {
                _txtMaNV.Text = form.RequestedMaNV;
                _txtMatKhau.Clear();
                SetPasswordMask(true);
                _lblConnStatus.ForeColor = UiTheme.InfoText;
                _lblConnStatus.Text = $"✓ Đã gửi yêu cầu khôi phục mật khẩu cho '{form.RequestedMaNV}'. Chờ Admin duyệt.";
            }
        }
    }
}
