using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;
using static QuanLyChamCong.UI.UitLayout;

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
        }

        private void InitializeLayout()
        {
            _txtMaNV = Input("Ví dụ NV003");
            _txtTen = Input("Nhập họ và tên");
            _cboChucVu = Roles();
            _txtNgayCongChuan = Input(value: "26");
            _txtMucLuong = Input(value: "8000000");
            _txtMatKhau = Input("Tối thiểu 6 ký tự", password: true);
            _txtXacNhan = Input("Nhập lại mật khẩu", password: true);
            _btnDangKy = Primary("Tạo tài khoản", "add", btnDangKy_Click);

            Dialog(this, "Tạo tài khoản nhân viên", "Thiết lập thông tin đăng nhập, vai trò và mức lương.", _btnDangKy,
            [
                (Row(14, (Editor("Mã nhân viên", _txtMaNV, "badge"), 188), (Editor("Họ và tên", _txtTen, "user"), -1)), 66),
                (Row(14, (Editor("Vai trò", _cboChucVu), 188), (Editor("Ngày công chuẩn mỗi kỳ", _txtNgayCongChuan), -1)), 66),
                (Editor("Lương cơ bản mỗi tháng (đồng)", _txtMucLuong, "pay"), 66),
                (Row(14, (Editor("Mật khẩu ban đầu", _txtMatKhau), -1),
                    (Editor("Xác nhận mật khẩu", _txtXacNhan), -1)), 66)
            ], width: 628);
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
