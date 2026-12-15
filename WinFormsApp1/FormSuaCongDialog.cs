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
            Load += (_, _) => UiTheme.ApplyDpiPolish(this);
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = _existing == null ? "Bổ sung / Chỉnh sửa công nhân viên" : $"Chỉnh sửa công — {_existing.MaNV} ({_existing.NgayChamCong})";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(510, 625);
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
                Text = "CHỈNH SỬA CHẤM CÔNG & AUDIT LOG",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            }, 0, 0);

            titleStack.Controls.Add(new Label
            {
                Text = "Mọi chỉnh sửa đều bắt buộc nhập lý do và ghi nhận công khai vào nhật ký đối soát",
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
            card.Controls.Add(new Label { Text = "Nhân viên", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            _cboNhanVien = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(20, y + 22),
                Size = new Size(428, 30),
                Font = UiTheme.FontBody
            };
            foreach (EmployeeDto emp in _employees)
                _cboNhanVien.Items.Add($"{emp.MaNV} — {emp.Ten}");
            if (_existing != null)
            {
                int idx = _employees.FindIndex(e => string.Equals(e.MaNV, _existing.MaNV, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _cboNhanVien.SelectedIndex = idx;
                _cboNhanVien.Enabled = false;
            }
            else if (_cboNhanVien.Items.Count > 0)
            {
                _cboNhanVien.SelectedIndex = 0;
            }
            card.Controls.Add(_cboNhanVien);
            y += 64;

            // Date + Shift side-by-side
            card.Controls.Add(new Label { Text = "Ngày công", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            card.Controls.Add(new Label { Text = "Ca làm việc", Font = UiTheme.FontSmallBold, Location = new Point(236, y), AutoSize = true });

            _dtpNgay = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Location = new Point(20, y + 22),
                Size = new Size(202, 29),
                Font = UiTheme.FontBody,
                Value = _existing != null && DateTime.TryParse(_existing.NgayChamCong, out DateTime parsedDt)
                    ? parsedDt
                    : DateTime.Today
            };
            if (_existing != null) _dtpNgay.Enabled = false;

            _cboCaLam = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(236, y + 22),
                Size = new Size(212, 30),
                Font = UiTheme.FontBody
            };
            _cboCaLam.Items.AddRange(new object[] { "HC", "CS", "CC" });
            _cboCaLam.SelectedItem = _existing?.MaCa is "CS" or "CC" ? _existing.MaCa : "HC";

            card.Controls.Add(_dtpNgay);
            card.Controls.Add(_cboCaLam);
            y += 64;

            // GioVao + GioRa
            card.Controls.Add(new Label { Text = "Giờ vào (HH:mm:ss)", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            _chkCoGioRa = new CheckBox
            {
                Text = "Đã Check-Out (HH:mm:ss)",
                Font = UiTheme.FontSmallBold,
                Location = new Point(236, y - 2),
                AutoSize = true,
                Checked = _existing == null || !string.IsNullOrWhiteSpace(_existing.GioRa)
            };
            _chkCoGioRa.CheckedChanged += (_, _) => _txtGioRa.Enabled = _chkCoGioRa.Checked;

            _txtGioVao = new TextBox
            {
                Location = new Point(20, y + 24),
                Size = new Size(202, 29),
                Font = UiTheme.FontBody,
                Text = !string.IsNullOrWhiteSpace(_existing?.GioVao) ? _existing.GioVao : "08:00:00"
            };

            _txtGioRa = new TextBox
            {
                Location = new Point(236, y + 24),
                Size = new Size(212, 29),
                Font = UiTheme.FontBody,
                Text = !string.IsNullOrWhiteSpace(_existing?.GioRa) ? _existing.GioRa : "17:00:00",
                Enabled = _chkCoGioRa.Checked
            };

            card.Controls.Add(_chkCoGioRa);
            card.Controls.Add(_txtGioVao);
            card.Controls.Add(_txtGioRa);
            y += 66;

            card.Controls.Add(new Label { Text = "Trạng thái công", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            _cboTrangThai = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(20, y + 22),
                Size = new Size(428, 30),
                Font = UiTheme.FontBody
            };
            _cboTrangThai.Items.AddRange(new object[] { "DungGio", "DiMuon", "VeSom", "DiMuonVeSom", "ChuaCheckOut" });
            _cboTrangThai.SelectedItem = _existing?.TrangThai is "DiMuon" or "VeSom" or "DiMuonVeSom" or "ChuaCheckOut"
                ? _existing.TrangThai
                : "DungGio";
            card.Controls.Add(_cboTrangThai);
            y += 64;

            card.Controls.Add(new Label { Text = "Lý do chỉnh sửa công (Bắt buộc lưu Audit Log) *", Font = UiTheme.FontSmallBold, Location = new Point(20, y), AutoSize = true });
            _txtLyDo = new TextBox
            {
                Location = new Point(20, y + 22),
                Size = new Size(428, 70),
                Multiline = true,
                Font = UiTheme.FontBody,
                PlaceholderText = "Ví dụ: Nhân viên quên Check-out cuối ca, đã xác nhận với trưởng nhóm..."
            };
            card.Controls.Add(_txtLyDo);
            y += 106;

            var btnHuy = new ModernButton
            {
                Text = "Hủy",
                Location = new Point(20, y),
                Size = new Size(140, 42),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border
            };
            btnHuy.Click += (_, _) => Close();

            _btnLuu = new ModernButton
            {
                Text = "✓  Lưu & Ghi Audit Log",
                Location = new Point(172, y),
                Size = new Size(276, 42),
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
