using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;
using static QuanLyChamCong.UI.UitLayout;

namespace QuanLyChamCong
{
    public class FormSuaCongDialog : Form
    {
        private readonly string _sessionToken;
        private readonly string _adminMaNV;
        private readonly List<EmployeeDto> _employees;
        private readonly HistoryItemDto? _existing;

        private ComboBox _cboNhanVien = null!;
        private DateTimePicker _dtpNgay = null!;
        private ComboBox _cboCaLam = null!;
        private TextBox _txtGioVao = null!;
        private CheckBox _chkCoGioRa = null!;
        private TextBox _txtGioRa = null!;
        private ComboBox _cboTrangThai = null!;
        private TextBox _txtLyDo = null!;
        private ModernButton _btnLuu = null!;

        public FormSuaCongDialog(
            string sessionToken,
            string adminMaNV,
            List<EmployeeDto> employees,
            HistoryItemDto? existingRecord = null)
        {
            _sessionToken = sessionToken;
            _adminMaNV = adminMaNV;
            _employees = employees;
            _existing = existingRecord;

            InitializeLayout();
        }

        private void InitializeLayout()
        {
            _cboNhanVien = Choices();
            foreach (var emp in _employees) _cboNhanVien.Items.Add($"{emp.MaNV} — {emp.Ten}");
            if (_existing != null)
            {
                _cboNhanVien.SelectedIndex = _employees.FindIndex(e =>
                    string.Equals(e.MaNV, _existing.MaNV, StringComparison.OrdinalIgnoreCase));
                _cboNhanVien.Enabled = false;
            }
            else if (_employees.Count > 0) _cboNhanVien.SelectedIndex = 0;

            _dtpNgay = Day(_existing != null && DateTime.TryParse(_existing.NgayChamCong, out DateTime day)
                ? day : DateTime.Today);
            _dtpNgay.Enabled = _existing == null;
            _cboCaLam = Choices("HC", "CS", "CC");
            _cboCaLam.SelectedItem = _existing?.MaCa is "CS" or "CC" ? _existing.MaCa : "HC";
            _chkCoGioRa = new CheckBox
            {
                Text = "Có giờ ra (HH:mm:ss)", ForeColor = UitStyle.Ink, Font = UiTheme.FontSmallBold,
                Checked = _existing == null || !string.IsNullOrWhiteSpace(_existing.GioRa)
            };
            _txtGioVao = Input(value: !string.IsNullOrWhiteSpace(_existing?.GioVao) ? _existing.GioVao : "08:00:00");
            _txtGioRa = Input(value: !string.IsNullOrWhiteSpace(_existing?.GioRa) ? _existing.GioRa : "17:00:00");
            _txtGioRa.Enabled = _chkCoGioRa.Checked;
            _chkCoGioRa.CheckedChanged += (_, _) => _txtGioRa.Enabled = _chkCoGioRa.Checked;
            _cboTrangThai = Choices("DungGio", "DiMuon", "VeSom", "DiMuonVeSom", "ChuaCheckOut");
            _cboTrangThai.Format += (_, e) => e.Value = UiTheme.FormatStatusVietnamese(e.ListItem?.ToString());
            _cboTrangThai.SelectedItem = _existing?.TrangThai is "DiMuon" or "VeSom" or "DiMuonVeSom" or "ChuaCheckOut"
                ? _existing.TrangThai : "DungGio";
            _txtLyDo = Notes("Nhập lý do để lưu vào nhật ký chỉnh sửa");
            _btnLuu = Primary("Lưu chấm công", "save", BtnLuu_Click);
            Dialog(this, _existing == null ? "Bổ sung chấm công" : "Chỉnh sửa chấm công",
                "Mọi thay đổi đều được ghi vào nhật ký đối soát.", _btnLuu,
            [
                (Row(14, (Editor("Nhân viên", _cboNhanVien), -1), (Editor("Ngày công", _dtpNgay), 184)), 66),
                (Row(14, (Editor("Ca làm việc", _cboCaLam), -1), (Editor("Trạng thái", _cboTrangThai), -1)), 66),
                (Row(14, (Editor("Giờ vào (HH:mm:ss)", _txtGioVao), -1),
                    (Editor("Giờ ra", _txtGioRa, toggle: _chkCoGioRa), -1)), 66),
                (Editor("Lý do chỉnh sửa (bắt buộc)", _txtLyDo), 105)
            ], width: 608);
        }

        private async void BtnLuu_Click(object? sender, EventArgs e)
        {
            if (_cboNhanVien.SelectedIndex < 0 || _cboNhanVien.SelectedIndex >= _employees.Count)
            {
                MessageBox.Show("Vui lòng chọn nhân viên.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string maNV = _employees[_cboNhanVien.SelectedIndex].MaNV;
            string lyDo = _txtLyDo.Text.Trim();
            if (string.IsNullOrWhiteSpace(lyDo))
            {
                MessageBox.Show("Bắt buộc phải nhập lý do chỉnh sửa công để lưu Audit Log.", "Thiếu lý do", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!TimeSpan.TryParse(_txtGioVao.Text.Trim(), CultureInfo.InvariantCulture, out TimeSpan tIn))
            {
                MessageBox.Show("Giờ vào không đúng định dạng (HH:mm:ss).", "Sai định dạng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string? gioRaStr = null;
            if (_chkCoGioRa.Checked)
            {
                if (!TimeSpan.TryParse(_txtGioRa.Text.Trim(), CultureInfo.InvariantCulture, out TimeSpan tOut))
                {
                    MessageBox.Show("Giờ ra không đúng định dạng (HH:mm:ss).", "Sai định dạng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (tOut < tIn)
                {
                    MessageBox.Show("Giờ ra không được nhỏ hơn giờ vào.", "Dữ liệu không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                gioRaStr = tOut.ToString(@"hh\:mm\:ss");
            }

            _btnLuu.Enabled = false;
            try
            {
                ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                    TcpActions.EditAttendance,
                    _sessionToken,
                    _adminMaNV,
                    new EditAttendanceRequestData
                    {
                        MaNV = maNV,
                        NgayChamCong = _dtpNgay.Value.ToString("yyyy-MM-dd"),
                        GioVao = tIn.ToString(@"hh\:mm\:ss"),
                        GioRa = gioRaStr,
                        MaCa = _cboCaLam.SelectedItem?.ToString() ?? "HC",
                        TrangThai = _cboTrangThai.SelectedItem?.ToString() ?? "DungGio",
                        LyDo = lyDo
                    });

                if (IsDisposed)
                    return;

                if (res.Success)
                {
                    MessageBox.Show(res.Message, "Chỉnh sửa công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show(res.FormatErrorDisplay("Không thể chỉnh sửa công."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
