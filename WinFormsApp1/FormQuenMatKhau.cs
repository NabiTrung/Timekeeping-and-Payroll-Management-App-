using System;
using System.Drawing;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;

namespace QuanLyChamCong
{
    public class FormQuenMatKhau : Form
    {
        private readonly string? _initialMaNV;

        private TextBox _txtMaNV = null!;
        private TextBox _txtTen = null!;
        private TextBox _txtMatKhauMoi = null!;
        private TextBox _txtXacNhan = null!;
        private CheckBox _chkShowPass = null!;
        private ModernButton _btnXacNhan = null!;

        public string? ResetMaNV { get; private set; }

        public FormQuenMatKhau(string? initialMaNV = null)
        {
            _initialMaNV = initialMaNV;
            InitializeLayout();
            Load += (_, _) => UiTheme.ApplyDpiPolish(this);
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = "Quên mật khẩu — Khôi phục tài khoản";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(470, 520);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = UiTheme.Navy,
                Padding = new Padding(20, 10, 20, 10)
            };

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
                Text = "KHÔI PHỤC MẬT KHẨU",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            }, 0, 0);

            titleStack.Controls.Add(new Label
            {
                Text = "Xác thực bằng Mã nhân viên & Họ tên đã đăng ký qua Server",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            }, 0, 1);

            header.Controls.Add(titleStack);

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20),
                BackColor = UiTheme.Canvas
            };

            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22)
            };

            int y = 18;
            _txtMaNV = AddField(card, "Mã nhân viên", "Ví dụ: NV001", false, ref y);
            if (!string.IsNullOrWhiteSpace(_initialMaNV))
                _txtMaNV.Text = _initialMaNV.Trim();

            _txtTen = AddField(card, "Họ và tên đã đăng ký", "Nhập đúng họ tên đã đăng ký...", false, ref y);
            _txtMatKhauMoi = AddField(card, "Mật khẩu mới (tối thiểu 6 ký tự)", "Nhập mật khẩu mới...", true, ref y);
            _txtXacNhan = AddField(card, "Xác nhận mật khẩu mới", "Nhập lại mật khẩu mới...", true, ref y);

            _chkShowPass = new CheckBox
            {
                Text = "Hiện mật khẩu",
                AutoSize = true,
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.TextSecondary,
                Location = new Point(22, y + 2)
            };
            _chkShowPass.CheckedChanged += (_, _) =>
            {
                bool hide = !_chkShowPass.Checked;
                _txtMatKhauMoi.UseSystemPasswordChar = hide;
                _txtXacNhan.UseSystemPasswordChar = hide;
            };

            int btnY = y + 40;
            var btnHuy = new ModernButton
            {
                Text = "Hủy",
                Location = new Point(22, btnY),
                Size = new Size(125, 40),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border
            };
            btnHuy.Click += (_, _) => Close();

            _btnXacNhan = new ModernButton
            {
                Text = "Đặt lại mật khẩu",
                Location = new Point(159, btnY),
                Size = new Size(249, 40),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark
            };
            _btnXacNhan.Click += BtnXacNhan_Click;

            card.Controls.Add(_chkShowPass);
            card.Controls.Add(btnHuy);
            card.Controls.Add(_btnXacNhan);
            body.Controls.Add(card);

            Controls.Add(body);
            Controls.Add(header);

            AcceptButton = _btnXacNhan;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private static TextBox AddField(
            Control parent,
            string label,
            string placeholder,
            bool isPassword,
            ref int y)
        {
            parent.Controls.Add(new Label
            {
                Text = label,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(22, y),
                UseMnemonic = false
            });

            var txt = new TextBox
            {
                Location = new Point(22, y + 23),
                Size = new Size(386, 29),
                Font = new Font("Segoe UI", 10.5F),
                PlaceholderText = placeholder,
                UseSystemPasswordChar = isPassword
            };
            parent.Controls.Add(txt);
            y += 66;
            return txt;
        }

        private async void BtnXacNhan_Click(object? sender, EventArgs e)
        {
            string maNV = _txtMaNV.Text.Trim();
            string ten = _txtTen.Text.Trim();
            string matKhauMoi = _txtMatKhauMoi.Text;
            string xacNhan = _txtXacNhan.Text;

            if (string.IsNullOrWhiteSpace(maNV) ||
                string.IsNullOrWhiteSpace(ten) ||
                string.IsNullOrEmpty(matKhauMoi))
            {
                MessageBox.Show(
                    "Vui lòng nhập đầy đủ mã nhân viên, họ tên đã đăng ký và mật khẩu mới.",
                    "Thiếu thông tin",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (matKhauMoi.Length < 6)
            {
                MessageBox.Show(
                    "Mật khẩu mới phải có ít nhất 6 ký tự.",
                    "Mật khẩu yếu",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (matKhauMoi != xacNhan)
            {
                MessageBox.Show(
                    "Mật khẩu xác nhận không khớp.",
                    "Lỗi xác nhận",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            _btnXacNhan.Enabled = false;
            try
            {
                ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ForgotPassword,
                    sessionToken: null,
                    maNV: maNV,
                    data: new ForgotPasswordRequestData
                    {
                        MaNV = maNV,
                        Ten = ten,
                        MatKhauMoi = matKhauMoi
                    });

                if (IsDisposed)
                    return;

                if (res.Success)
                {
                    ResetMaNV = maNV;
                    MessageBox.Show(
                        res.Message,
                        "Khôi phục mật khẩu",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show(
                        res.FormatErrorDisplay("Khôi phục mật khẩu thất bại."),
                        "Lỗi khôi phục",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                    _btnXacNhan.Enabled = true;
            }
        }
    }
}
