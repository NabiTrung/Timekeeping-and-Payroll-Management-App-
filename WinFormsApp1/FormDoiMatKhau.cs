using System;
using System.Drawing;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;

namespace QuanLyChamCong
{
    public class FormDoiMatKhau : Form
    {
        private readonly string _maNV;
        private readonly string _sessionToken;
        private readonly bool _mandatory;

        private TextBox _txtCu = null!;
        private TextBox _txtMoi = null!;
        private TextBox _txtXacNhan = null!;
        private ModernButton _btnLuu = null!;

        public FormDoiMatKhau(string maNV, string sessionToken, bool mandatory = false)
        {
            _maNV = maNV;
            _sessionToken = sessionToken;
            _mandatory = mandatory;
            InitializeLayout();
            Load += (_, _) => UiTheme.ApplyDpiPolish(this);
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = _mandatory ? "Bắt buộc đổi mật khẩu mới" : "Đổi mật khẩu";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(460, _mandatory ? 460 : 410);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = UiTheme.Navy,
                Padding = new Padding(22, 16, 22, 12)
            };

            header.Controls.Add(new Label
            {
                Text = _mandatory ? $"BẮT BUỘC ĐỔI MẬT KHẨU ({_maNV})" : $"ĐỔI MẬT KHẨU ({_maNV})",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(22, 18)
            });

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20)
            };

            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22)
            };

            int y = 20;
            if (_mandatory)
            {
                var lblNotice = new Label
                {
                    Text = "Bạn đang đăng nhập bằng mật khẩu tạm do Admin cấp. Vui lòng đổi sang mật khẩu mới để tiếp tục.",
                    Font = UiTheme.FontSmallBold,
                    ForeColor = UiTheme.AmberText,
                    BackColor = UiTheme.AmberSoft,
                    Location = new Point(22, y),
                    Size = new Size(375, 42),
                    Padding = new Padding(8, 6, 8, 6)
                };
                card.Controls.Add(lblNotice);
                y += 52;
            }

            _txtCu = AddPassField(card, _mandatory ? "Mật khẩu tạm hiện tại" : "Mật khẩu hiện tại", ref y);
            _txtMoi = AddPassField(card, "Mật khẩu mới (tối thiểu 6 ký tự)", ref y);
            _txtXacNhan = AddPassField(card, "Xác nhận mật khẩu mới", ref y);

            var btnHuy = new ModernButton
            {
                Text = _mandatory ? "Đăng xuất / Hủy" : "Hủy",
                Location = new Point(22, y + 8),
                Size = new Size(135, 40),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border
            };
            btnHuy.Click += (_, _) => Close();

            _btnLuu = new ModernButton
            {
                Text = "Cập nhật mật khẩu",
                Location = new Point(169, y + 8),
                Size = new Size(228, 40),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark
            };
            _btnLuu.Click += BtnLuu_Click;

            card.Controls.Add(btnHuy);
            card.Controls.Add(_btnLuu);
            body.Controls.Add(card);

            Controls.Add(body);
            Controls.Add(header);
            AcceptButton = _btnLuu;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private static TextBox AddPassField(Control parent, string label, ref int y)
        {
            parent.Controls.Add(new Label
            {
                Text = label,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(22, y)
            });

            var txt = new TextBox
            {
                Location = new Point(22, y + 23),
                Size = new Size(375, 29),
                Font = new Font("Segoe UI", 10.5F),
                UseSystemPasswordChar = true
            };
            parent.Controls.Add(txt);
            y += 70;
            return txt;
        }

        private async void BtnLuu_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_txtCu.Text) || string.IsNullOrEmpty(_txtMoi.Text))
            {
                MessageBox.Show("Vui lòng nhập đầy đủ mật khẩu.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_txtMoi.Text.Length < 6)
            {
                MessageBox.Show("Mật khẩu mới phải có ít nhất 6 ký tự.", "Mật khẩu yếu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_txtMoi.Text != _txtXacNhan.Text)
            {
                MessageBox.Show("Mật khẩu xác nhận không khớp.", "Lỗi xác nhận", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _btnLuu.Enabled = false;
            try
            {
                ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ChangePassword,
                    _sessionToken,
                    _maNV,
                    new ChangePasswordRequestData
                    {
                        MatKhauCu = _txtCu.Text,
                        MatKhauMoi = _txtMoi.Text
                    });

                if (IsDisposed)
                    return;

                if (res.Success)
                {
                    MessageBox.Show(res.Message, "Đổi mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show(res.FormatErrorDisplay("Đổi mật khẩu thất bại."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                    _btnLuu.Enabled = true;
            }
        }
    }
}
