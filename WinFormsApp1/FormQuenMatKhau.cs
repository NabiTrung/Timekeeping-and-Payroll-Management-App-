using System;
using System.Drawing;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;
using static QuanLyChamCong.UI.UitLayout;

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
        }

        private void InitializeLayout()
        {
            _txtMaNV = Input("Nhập mã nhân viên", _initialMaNV?.Trim() ?? "");
            _txtLienHe = Input("Email, số điện thoại hoặc họ tên");
            _txtLyDo = Notes("Mô tả ngắn gọn vấn đề bạn gặp phải");
            _btnGuiYeuCau = Primary("Gửi yêu cầu", "send", BtnGuiYeuCau_Click);
            var notice = UitStyle.Label("Sau khi quản trị viên duyệt yêu cầu, bạn sẽ nhận mật khẩu tạm. Hãy đổi mật khẩu này khi đăng nhập.",
                UiTheme.FontSmall, UitStyle.DeepBlue);
            notice.BackColor = UitStyle.LightBlue;
            notice.Padding = new Padding(12, 2, 12, 2);
            Dialog(this, "Khôi phục mật khẩu", "Gửi yêu cầu cấp lại mật khẩu cho quản trị viên.", _btnGuiYeuCau,
            [
                (notice, 56),
                (Editor("Mã nhân viên", _txtMaNV, "badge"), 66),
                (Editor("Thông tin liên hệ", _txtLienHe, "mail"), 66),
                (Editor("Lý do yêu cầu (không bắt buộc)", _txtLyDo), 96)
            ]);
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
