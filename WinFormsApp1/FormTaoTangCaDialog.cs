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
    public class FormTaoTangCaDialog : Form
    {
        private readonly string _sessionToken;
        private readonly string _adminMaNV;
        private readonly List<EmployeeDto> _employees;

        private ComboBox _cboNhanVien = null!;
        private DateTimePicker _dtpNgay = null!;
        private TextBox _txtTuGio = null!;
        private TextBox _txtDenGio = null!;
        private NumericUpDown _numSoGio = null!;
        private NumericUpDown _numHeSo = null!;
        private TextBox _txtGhiChu = null!;
        private ModernButton _btnTao = null!;

        public FormTaoTangCaDialog(string sessionToken, string adminMaNV, List<EmployeeDto> employees)
        {
            _sessionToken = sessionToken;
            _adminMaNV = adminMaNV;
            _employees = employees;

            InitializeLayout();
        }

        private void InitializeLayout()
        {
            _cboNhanVien = Choices();
            foreach (var emp in _employees) _cboNhanVien.Items.Add($"{emp.MaNV} — {emp.Ten}");
            if (_cboNhanVien.Items.Count > 0) _cboNhanVien.SelectedIndex = 0;
            _dtpNgay = Day(DateTime.Today);
            _txtTuGio = Input(value: "17:30");
            _txtDenGio = Input(value: "19:30");
            _numSoGio = new NumericUpDown
            {
                Font = UiTheme.FontBody, DecimalPlaces = 2, Increment = 0.5m,
                Minimum = 0.5m, Maximum = 24m, Value = 2m
            };
            _numHeSo = new NumericUpDown
            {
                Font = UiTheme.FontBody, DecimalPlaces = 2, Increment = 0.25m,
                Minimum = 1m, Maximum = 5m, Value = 1.5m
            };
            _txtTuGio.TextChanged += (_, _) => RecalculateHoursFromRange();
            _txtDenGio.TextChanged += (_, _) => RecalculateHoursFromRange();
            _txtGhiChu = Notes("Nội dung công việc tăng ca");
            _btnTao = Primary("Phân công tăng ca", "add", BtnTao_Click);
            Dialog(this, "Phân công tăng ca", "Tiền tăng ca = số giờ × đơn giá giờ × hệ số lương.", _btnTao,
            [
                (Row(14, (Editor("Nhân viên", _cboNhanVien), -1), (Editor("Ngày tăng ca", _dtpNgay), 184)), 66),
                (Row(14, (Editor("Bắt đầu (HH:mm)", _txtTuGio), -1), (Editor("Kết thúc (HH:mm)", _txtDenGio), -1)), 66),
                (Row(14, (Editor("Số giờ tăng ca", _numSoGio), -1), (Editor("Hệ số lương", _numHeSo), -1)), 66),
                (UitStyle.Label("Hệ số gợi ý     Ngày thường ×1,5    ·    Cuối tuần ×2    ·    Ngày lễ ×3", UiTheme.FontSmall, UitStyle.Muted), 20),
                (Editor("Ghi chú", _txtGhiChu), 90)
            ], width: 604);
        }

        private void RecalculateHoursFromRange()
        {
            if (TimeSpan.TryParse(_txtTuGio.Text.Trim(), CultureInfo.InvariantCulture, out TimeSpan s) &&
                TimeSpan.TryParse(_txtDenGio.Text.Trim(), CultureInfo.InvariantCulture, out TimeSpan e) &&
                e > s)
            {
                decimal hrs = Math.Round((decimal)(e - s).TotalHours, 2, MidpointRounding.AwayFromZero);
                if (hrs >= _numSoGio.Minimum && hrs <= _numSoGio.Maximum)
                    _numSoGio.Value = hrs;
            }
        }

        private async void BtnTao_Click(object? sender, EventArgs e)
        {
            if (_cboNhanVien.SelectedIndex < 0 || _cboNhanVien.SelectedIndex >= _employees.Count)
            {
                MessageBox.Show("Vui lòng chọn nhân viên.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string maNV = _employees[_cboNhanVien.SelectedIndex].MaNV;
            _btnTao.Enabled = false;
            try
            {
                ResponsePacket res = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CreateOvertime,
                    _sessionToken,
                    _adminMaNV,
                    new CreateOvertimeRequestData
                    {
                        MaNV = maNV,
                        NgayTangCa = _dtpNgay.Value.ToString("yyyy-MM-dd"),
                        TuGio = _txtTuGio.Text.Trim(),
                        DenGio = _txtDenGio.Text.Trim(),
                        SoGio = _numSoGio.Value,
                        HeSoLuong = _numHeSo.Value,
                        GhiChu = _txtGhiChu.Text.Trim()
                    });

                if (IsDisposed)
                    return;

                if (res.Success)
                {
                    MessageBox.Show(res.Message, "Tăng ca", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show(res.FormatErrorDisplay("Không thể tạo tăng ca."), "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed)
                    _btnTao.Enabled = true;
            }
        }
    }
}
