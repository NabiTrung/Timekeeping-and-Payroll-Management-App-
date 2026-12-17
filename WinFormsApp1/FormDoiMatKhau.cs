using System;
using System.Drawing;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;
using static QuanLyChamCong.UI.UitLayout;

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
        }

        private void InitializeLayout()
        {
            _txtCu = Input(_mandatory ? "Nhập mật khẩu tạm" : "Nhập mật khẩu hiện tại", password: true);
            _txtMoi = Input("Tối thiểu 6 ký tự", password: true);
            _txtXacNhan = Input("Nhập lại mật khẩu mới", password: true);
            _btnLuu = Primary("Cập nhật mật khẩu", "ok", BtnLuu_Click);
            string subtitle = _mandatory
                ? "Bạn cần đổi mật khẩu tạm để tiếp tục đăng nhập."
                : $"Tài khoản nhân viên  ·  {_maNV}";
            Dialog(this, _mandatory ? "Đổi mật khẩu tạm" : "Đổi mật khẩu", subtitle, _btnLuu,
            [
                (Editor(_mandatory ? $"Mật khẩu tạm của {_maNV}" : "Mật khẩu hiện tại", _txtCu, "key"), 68),
                (Editor("Mật khẩu mới", _txtMoi, "key"), 68),
                (Editor("Xác nhận mật khẩu mới", _txtXacNhan, "key"), 68)
            ], _mandatory ? "Đăng xuất" : "Hủy", 512);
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
