using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;

namespace QuanLyChamCong
{
    public class FormDangKy : Form
    {
        private TextBox _txtMaNV = null!;
        private TextBox _txtTen = null!;
        private TextBox _txtMucLuong = null!;
        private TextBox _txtMatKhau = null!;
        private TextBox _txtXacNhan = null!;
        private ModernButton _btnDangKy = null!;
        private ModernButton _btnHuy = null!;

        public string RegisteredMaNV { get; private set; } = string.Empty;

        public FormDangKy()
        {
            InitializeLayout();
            Load += (_, _) => UiTheme.ApplyDpiPolish(this);
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = "Đăng ký tài khoản nhân viên";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(500, 590);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = UiTheme.Navy,
                Padding = new Padding(24, 14, 24, 12)
            };

            var lblTitle = new Label
            {
                Text = "ĐĂNG KÝ NHÂN VIÊN MỚI",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(24, 12)
            };

            var lblSub = new Label
            {
                Text = "Tài khoản mới được thiết lập mức lương cơ bản để tính lương tự động",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                AutoSize = true,
                Location = new Point(24, 40)
            };

            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSub);

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 18, 24, 22)
            };

            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 20, 24, 20)
            };

            int y = 20;
            _txtMaNV = AddField(card, "Mã nhân viên", "Ví dụ: NV003", ref y);
            _txtTen = AddField(card, "Họ và tên", "Ví dụ: Lê Văn Minh", ref y);
            _txtMucLuong = AddField(card, "Mức lương cơ bản (VNĐ/tháng)", "8000000", ref y);
            _txtMucLuong.Text = "8000000";

            _txtMatKhau = AddField(card, "Mật khẩu (tối thiểu 6 ký tự)", "Nhập mật khẩu...", ref y, isPassword: true);
            _txtXacNhan = AddField(card, "Xác nhận mật khẩu", "Nhập lại mật khẩu...", ref y, isPassword: true);

            _btnHuy = new ModernButton
            {
                Text = "Hủy bỏ",
                Location = new Point(24, y + 10),
                Size = new Size(135, 42),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border
            };
            _btnHuy.Click += (_, _) => Close();

            _btnDangKy = new ModernButton
            {
                Text = "Hoàn tất đăng ký",
                Location = new Point(171, y + 10),
                Size = new Size(257, 42),
                BaseColor = UiTheme.Emerald,
                HoverColor = UiTheme.EmeraldDark
            };
            _btnDangKy.Click += btnDangKy_Click;

            card.Controls.Add(_btnHuy);
            card.Controls.Add(_btnDangKy);
            body.Controls.Add(card);

            Controls.Add(body);
            Controls.Add(header);

            AcceptButton = _btnDangKy;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private static TextBox AddField(Control parent, string label, string placeholder, ref int y, bool isPassword = false)
        {
            var lbl = new Label
            {
                Text = label,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(24, y)
            };

            var txt = new TextBox
            {
                Location = new Point(24, y + 24),
                Size = new Size(404, 29),
                Font = new Font("Segoe UI", 10.5F),
                PlaceholderText = placeholder,
                UseSystemPasswordChar = isPassword
            };

            parent.Controls.Add(lbl);
            parent.Controls.Add(txt);
            y += 72;
            return txt;
        }

        private async void btnDangKy_Click(object? sender, EventArgs e)
        {
            string maNV = _txtMaNV.Text.Trim();
            string ten = _txtTen.Text.Trim();
            string matKhau = _txtMatKhau.Text;
            string xacNhan = _txtXacNhan.Text;

            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten) ||
                string.IsNullOrEmpty(matKhau) || string.IsNullOrEmpty(xacNhan))
            {
                MessageBox.Show("Vui lòng nhập đầy đủ thông tin!", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (matKhau.Length < 6)
            {
                MessageBox.Show("Mật khẩu phải có ít nhất 6 ký tự.", "Mật khẩu yếu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (matKhau != xacNhan)
            {
                MessageBox.Show("Mật khẩu xác nhận không khớp!", "Lỗi xác nhận", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string rawSalary = _txtMucLuong.Text.Replace(",", "").Replace(".", "").Trim();
            if (!decimal.TryParse(rawSalary, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal mucLuong) || mucLuong < 0)
            {
                MessageBox.Show("Mức lương cơ bản không hợp lệ.", "Dữ liệu không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _btnDangKy.Enabled = false;
            try
            {
                var payload = new RegisterRequestData
                {
                    MaNV = maNV,
                    Ten = ten,
                    MatKhau = matKhau,
                    MucLuong = mucLuong
                };

                ResponsePacket response = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Register,
                    sessionToken: null,
                    maNV: maNV,
                    data: payload);

                if (IsDisposed)
                    return;

                if (response.Success)
                {
                    RegisteredMaNV = maNV;
                    MessageBox.Show(
                        string.IsNullOrWhiteSpace(response.Message) ? "Đăng ký thành công!" : response.Message,
                        "Đăng ký",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show(response.FormatErrorDisplay("Đăng ký thất bại!"), "Đăng ký thất bại", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                    _btnDangKy.Enabled = true;
            }
        }
    }
}
