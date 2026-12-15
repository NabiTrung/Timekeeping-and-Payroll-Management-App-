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
        private TextBox _txtLienHe = null!;
        private TextBox _txtLyDo = null!;
        private ModernButton _btnGuiYeuCau = null!;

        public string? RequestedMaNV { get; private set; }

        public FormQuenMatKhau(string? initialMaNV = null)
        {
            _initialMaNV = initialMaNV;
            InitializeLayout();
            Load += (_, _) => UiTheme.ApplyDpiPolish(this);
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = "Quên mật khẩu — Gửi yêu cầu Admin duyệt";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(490, 490);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 78,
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
                Text = "YÊU CẦU KHÔI PHỤC MẬT KHẨU",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            }, 0, 0);

            titleStack.Controls.Add(new Label
            {
                Text = "Gửi yêu cầu về Admin phê duyệt & cấp mật khẩu tạm an toàn",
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

            var infoBanner = new Label
            {
                Text = "Lưu ý: Mật khẩu không đổi ngay. Sau khi Admin duyệt trên hệ thống, bạn sẽ nhận mật khẩu tạm và phải đổi mật khẩu mới khi đăng nhập.",
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.InfoText,
                BackColor = UiTheme.InfoSoft,
                Location = new Point(22, 16),
                Size = new Size(406, 48),
                Padding = new Padding(10, 6, 10, 6),
                UseMnemonic = false
            };
            card.Controls.Add(infoBanner);

            int y = 78;
            _txtMaNV = AddField(card, "Mã nhân viên (Username) *", "Ví dụ: NV001", ref y);
            if (!string.IsNullOrWhiteSpace(_initialMaNV))
                _txtMaNV.Text = _initialMaNV.Trim();

            _txtLienHe = AddField(card, "Thông tin liên hệ (Email / SĐT / Họ tên)", "Ví dụ: 0909123456 hoặc Nguyễn Văn An", ref y);

            card.Controls.Add(new Label
            {
                Text = "Lý do yêu cầu (tùy chọn)",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(22, y),
                UseMnemonic = false
            });

            _txtLyDo = new TextBox
            {
                Location = new Point(22, y + 23),
                Size = new Size(406, 62),
                Font = UiTheme.FontBody,
                Multiline = true,
                PlaceholderText = "Ví dụ: Quên mật khẩu sau khi đổi máy..."
            };
            card.Controls.Add(_txtLyDo);

            int btnY = y + 98;
            var btnHuy = new ModernButton
            {
                Text = "Hủy",
                Location = new Point(22, btnY),
                Size = new Size(130, 42),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border
            };
            btnHuy.Click += (_, _) => Close();

            _btnGuiYeuCau = new ModernButton
            {
                Text = "Gửi yêu cầu tới Admin",
                Location = new Point(164, btnY),
                Size = new Size(264, 42),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark
            };
            _btnGuiYeuCau.Click += BtnGuiYeuCau_Click;

            card.Controls.Add(btnHuy);
            card.Controls.Add(_btnGuiYeuCau);
            body.Controls.Add(card);

            Controls.Add(body);
            Controls.Add(header);

            AcceptButton = _btnGuiYeuCau;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private static TextBox AddField(Control parent, string label, string placeholder, ref int y)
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
                Size = new Size(406, 29),
                Font = new Font("Segoe UI", 10.5F),
                PlaceholderText = placeholder
            };
            parent.Controls.Add(txt);
            y += 66;
            return txt;
        }

        private async void BtnGuiYeuCau_Click(object? sender, EventArgs e)
        {
            string maNV = _txtMaNV.Text.Trim();
            if (string.IsNullOrWhiteSpace(maNV))
            {
                MessageBox.Show("Vui lòng nhập mã nhân viên (Username).", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _btnGuiYeuCau.Enabled = false;
            try
            {
                ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ForgotPassword,
                    sessionToken: null,
                    maNV: maNV,
                    data: new ForgotPasswordRequestData
                    {
                        MaNV = maNV,
                        ThongTinLienHe = _txtLienHe.Text.Trim(),
                        LyDo = _txtLyDo.Text.Trim()
                    });

                if (IsDisposed)
                    return;

                if (res.Success)
                {
                    RequestedMaNV = maNV;
                    MessageBox.Show(res.Message, "Đã gửi yêu cầu", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show(res.FormatErrorDisplay("Không thể gửi yêu cầu."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                    _btnGuiYeuCau.Enabled = true;
            }
        }
    }
}
