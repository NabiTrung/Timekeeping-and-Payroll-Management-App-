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
        private readonly string _sessionToken;
        private readonly string _adminMaNV;

        private TextBox _txtMaNV = null!;
        private TextBox _txtTen = null!;
        private ComboBox _cboChucVu = null!;
        private TextBox _txtMucLuong = null!;
        private TextBox _txtNgayCongChuan = null!;
        private TextBox _txtMatKhau = null!;
        private TextBox _txtXacNhan = null!;
        private ModernButton _btnDangKy = null!;
        private ModernButton _btnHuy = null!;

        public string RegisteredMaNV { get; private set; } = string.Empty;

        public FormDangKy()
            : this(string.Empty, "ADMIN")
        {
        }

        public FormDangKy(string sessionToken, string adminMaNV)
        {
            _sessionToken = sessionToken;
            _adminMaNV = adminMaNV;
            InitializeLayout();
            Load += (_, _) => UiTheme.ApplyDpiPolish(this);
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = "Cấp tài khoản nhân viên (Admin)";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(510, 665);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = UiTheme.Navy,
                Padding = new Padding(22, 10, 22, 10)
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
                Text = "TẠO TÀI KHOẢN NHÂN VIÊN MỚI",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            }, 0, 0);

            titleStack.Controls.Add(new Label
            {
                Text = "Chỉ Quản trị viên (Admin) được cấp tài khoản, vai trò, mức lương & ngày công chuẩn",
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
                Padding = new Padding(22, 16, 22, 20)
            };

            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22, 18, 22, 18)
            };

            int y = 18;
            _txtMaNV = AddField(card, "Mã nhân viên *", "Ví dụ: NV003", ref y);
            _txtTen = AddField(card, "Họ và tên *", "Ví dụ: Lê Văn Minh", ref y);

            // Role + Standard workdays side-by-side
            card.Controls.Add(new Label
            {
                Text = "Vai trò (Role)",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(22, y)
            });
            card.Controls.Add(new Label
            {
                Text = "Ngày công chuẩn / kỳ",
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(236, y)
            });

            _cboChucVu = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(22, y + 23),
                Size = new Size(198, 29),
                Font = UiTheme.FontBody
            };
            _cboChucVu.Items.AddRange(new object[] { "NhanVien", "Admin" });
            _cboChucVu.SelectedIndex = 0;

            _txtNgayCongChuan = new TextBox
            {
                Location = new Point(236, y + 23),
                Size = new Size(202, 29),
                Font = new Font("Segoe UI", 10.5F),
                Text = "26"
            };

            card.Controls.Add(_cboChucVu);
            card.Controls.Add(_txtNgayCongChuan);
            y += 66;

            _txtMucLuong = AddField(card, "Mức lương cơ bản (VNĐ/tháng)", "8000000", ref y);
            _txtMucLuong.Text = "8000000";

            _txtMatKhau = AddField(card, "Mật khẩu khởi tạo (tối thiểu 6 ký tự) *", "Nhập mật khẩu...", ref y, isPassword: true);
            _txtXacNhan = AddField(card, "Xác nhận mật khẩu *", "Nhập lại mật khẩu...", ref y, isPassword: true);

            _btnHuy = new ModernButton
            {
                Text = "Hủy bỏ",
                Location = new Point(22, y + 8),
                Size = new Size(140, 42),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border
            };
            _btnHuy.Click += (_, _) => Close();

            _btnDangKy = new ModernButton
            {
                Text = "Tạo tài khoản nhân viên",
                Location = new Point(174, y + 8),
                Size = new Size(264, 42),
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
                Location = new Point(22, y),
                UseMnemonic = false
            };

            var txt = new TextBox
            {
                Location = new Point(22, y + 23),
                Size = new Size(416, 29),
                Font = new Font("Segoe UI", 10.5F),
                PlaceholderText = placeholder,
                UseSystemPasswordChar = isPassword
            };

            parent.Controls.Add(lbl);
            parent.Controls.Add(txt);
            y += 66;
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

            if (!int.TryParse(_txtNgayCongChuan.Text.Trim(), out int stdDays) || stdDays < 1 || stdDays > 31)
            {
                MessageBox.Show("Số ngày công chuẩn phải từ 1 đến 31.", "Dữ liệu không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                    ChucVu = _cboChucVu.SelectedItem?.ToString() ?? "NhanVien",
                    MucLuong = mucLuong,
                    SoNgayCongChuan = stdDays
                };

                ResponsePacket response = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Register,
                    sessionToken: _sessionToken,
                    maNV: _adminMaNV,
                    data: payload);

                if (IsDisposed)
                    return;

                if (response.Success)
                {
                    RegisteredMaNV = maNV;
                    MessageBox.Show(
                        string.IsNullOrWhiteSpace(response.Message) ? "Tạo tài khoản nhân viên thành công!" : response.Message,
                        "Tạo tài khoản",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show(response.FormatErrorDisplay("Không thể tạo tài khoản!"), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
