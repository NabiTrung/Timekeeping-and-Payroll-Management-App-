using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCong.UI;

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
            Load += (_, _) => UiTheme.ApplyDpiPolish(this);
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = "Tạo & Gán ca Tăng ca (Admin)";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(490, 560);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = UiTheme.Navy,
                Padding = new Padding(22, 10, 22, 10)
            };

            var titleStack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
            titleStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            titleStack.RowStyles.Add(new RowStyle(SizeType.Percent, 54F));
            titleStack.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));

            titleStack.Controls.Add(new Label
            {
                Text = "TẠO CA TĂNG CA (OVERTIME)",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            }, 0, 0);

            titleStack.Controls.Add(new Label
            {
                Text = "Chỉ Admin được gán tăng ca • Tiền OT = Số giờ × Đơn giá giờ × Hệ số lương",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            }, 0, 1);

            header.Controls.Add(titleStack);

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };
            var card = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(20) };

            int y = 16;
            card.Controls.Add(new Label { Text = "Chọn nhân viên", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            _cboNhanVien = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(20, y + 22),
                Size = new Size(408, 30),
                Font = UiTheme.FontBody
            };
            foreach (EmployeeDto emp in _employees)
                _cboNhanVien.Items.Add($"{emp.MaNV} — {emp.Ten}");
            if (_cboNhanVien.Items.Count > 0)
                _cboNhanVien.SelectedIndex = 0;
            card.Controls.Add(_cboNhanVien);
            y += 64;

            card.Controls.Add(new Label { Text = "Ngày tăng ca", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            _dtpNgay = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Location = new Point(20, y + 22),
                Size = new Size(408, 29),
                Font = UiTheme.FontBody,
                Value = DateTime.Today
            };
            card.Controls.Add(_dtpNgay);
            y += 64;

            // Tu gio - Den gio
            card.Controls.Add(new Label { Text = "Từ giờ (HH:mm)", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            card.Controls.Add(new Label { Text = "Đến giờ (HH:mm)", Font = UiTheme.FontSmallBold, Location = new Point(232, y), AutoSize = true });

            _txtTuGio = new TextBox { Location = new Point(20, y + 22), Size = new Size(196, 29), Font = UiTheme.FontBody, Text = "17:30" };
            _txtDenGio = new TextBox { Location = new Point(232, y + 22), Size = new Size(196, 29), Font = UiTheme.FontBody, Text = "19:30" };
            _txtTuGio.TextChanged += (_, _) => RecalculateHoursFromRange();
            _txtDenGio.TextChanged += (_, _) => RecalculateHoursFromRange();

            card.Controls.Add(_txtTuGio);
            card.Controls.Add(_txtDenGio);
            y += 64;

            // So gio & He so
            card.Controls.Add(new Label { Text = "Số giờ tăng ca", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            card.Controls.Add(new Label { Text = "Hệ số (1.5 thường / 2.0 T7-CN / 3.0 Lễ)", Font = UiTheme.FontSmallBold, Location = new Point(190, y), AutoSize = true });

            _numSoGio = new NumericUpDown
            {
                Location = new Point(20, y + 22),
                Size = new Size(154, 29),
                Font = UiTheme.FontBody,
                DecimalPlaces = 2,
                Increment = 0.5m,
                Minimum = 0.5m,
                Maximum = 24m,
                Value = 2.0m
            };

            _numHeSo = new NumericUpDown
            {
                Location = new Point(190, y + 22),
                Size = new Size(238, 29),
                Font = UiTheme.FontBody,
                DecimalPlaces = 2,
                Increment = 0.25m,
                Minimum = 1.0m,
                Maximum = 5.0m,
                Value = 1.5m
            };

            card.Controls.Add(_numSoGio);
            card.Controls.Add(_numHeSo);
            y += 64;

            card.Controls.Add(new Label { Text = "Ghi chú công việc tăng ca", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            _txtGhiChu = new TextBox
            {
                Location = new Point(20, y + 22),
                Size = new Size(408, 56),
                Multiline = true,
                Font = UiTheme.FontBody,
                PlaceholderText = "Ví dụ: Triển khai gấp đơn hàng / Bảo trì hệ thống..."
            };
            card.Controls.Add(_txtGhiChu);
            y += 92;

            var btnHuy = new ModernButton
            {
                Text = "Hủy",
                Location = new Point(20, y),
                Size = new Size(130, 42),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border
            };
            btnHuy.Click += (_, _) => Close();

            _btnTao = new ModernButton
            {
                Text = "✓  Gán ca tăng ca",
                Location = new Point(162, y),
                Size = new Size(266, 42),
                BaseColor = UiTheme.Emerald,
                HoverColor = UiTheme.EmeraldDark
            };
            _btnTao.Click += BtnTao_Click;

            card.Controls.Add(btnHuy);
            card.Controls.Add(_btnTao);
            body.Controls.Add(card);

            Controls.Add(body);
            Controls.Add(header);

            AcceptButton = _btnTao;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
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
