using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuanLyChamCong;
using QuanLyChamCong.UI;

namespace QuanLyChamCongServer
{
    public class Form1 : Form
    {
        private readonly ServerManager _server = new ServerManager(8888);

        private StatusPillLabel _pillStatus = null!;
        private Label _lblPortVal = null!;
        private Label _lblSqlVal = null!;
        private Label _lblSessionVal = null!;
        private Label _lblRequestVal = null!;
        private ModernButton _btnBatDau = null!;
        private ModernButton _btnDung = null!;
        private ModernButton _btnCheckSql = null!;
        private ModernButton _btnClearLog = null!;
        private CheckBox _chkIpFilter = null!;
        private TextBox _txtCidr = null!;
        private RichTextBox _rtbLog = null!;

        public Form1()
        {
            InitializeLayout();

            _server.CoNhatKy += Server_CoNhatKy;
            _server.TrangThaiThayDoi += Server_TrangThaiThayDoi;
            FormClosing += Form1_FormClosing;
            Shown += Form1_Shown;
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            Text = "QuanLyChamCong Server — Trung tâm điều khiển TCP/JSON";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1020, 640);
            MinimumSize = new Size(900, 560);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.FontBody;

            // Header Navy Bar
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 78,
                BackColor = UiTheme.Navy,
                Padding = new Padding(18, 10, 18, 10)
            };

            var headerGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54F));
            headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 186F));
            headerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var logo = new BrandLogoPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 10, 2)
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

            var lblTitle = new Label
            {
                Text = "SERVER QUẢN LÝ CHẤM CÔNG & TÍNH LƯƠNG",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.BottomLeft
            };

            var lblSub = new Label
            {
                Text = "Giao thức TCP/JSON (Line-Delimited)  •  SQL Server Engine  •  Cổng mặc định 8888",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.FontSmall,
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            };

            titleStack.Controls.Add(lblTitle, 0, 0);
            titleStack.Controls.Add(lblSub, 0, 1);

            var pillHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(8, 7, 0, 7)
            };

            _pillStatus = new StatusPillLabel
            {
                Dock = DockStyle.Fill
            };
            _pillStatus.SetState("● ĐANG DỪNG", UiTheme.RoseSoft, UiTheme.RoseText);
            pillHost.Controls.Add(_pillStatus);

            headerGrid.Controls.Add(logo, 0, 0);
            headerGrid.Controls.Add(titleStack, 1, 0);
            headerGrid.Controls.Add(pillHost, 2, 0);
            header.Controls.Add(headerGrid);

            // Body container
            var body = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 16, 20, 20),
                BackColor = UiTheme.Canvas
            };

            // 4 KPI cards
            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 104,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 12)
            };
            for (int i = 0; i < 4; i++)
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _lblPortVal = AddKpiCard(kpiGrid, 0, "Cổng lắng nghe TCP", "127.0.0.1 : 8888", UiTheme.Primary);
            _lblSqlVal = AddKpiCard(kpiGrid, 1, "Kết nối SQL Server", "Đang kiểm tra...", UiTheme.Emerald);
            _lblSessionVal = AddKpiCard(kpiGrid, 2, "Phiên đang hoạt động", "0 phiên", UiTheme.Violet);
            _lblRequestVal = AddKpiCard(kpiGrid, 3, "Tổng yêu cầu đã xử lý", "0 requests", UiTheme.Amber);

            // Control Bar Card
            var controlCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 82,
                Padding = new Padding(14, 14, 14, 14),
                Margin = new Padding(0, 10, 0, 12)
            };

            var controlFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            _btnBatDau = new ModernButton
            {
                Text = "▶  Bắt đầu Server",
                Size = new Size(165, 42),
                BaseColor = UiTheme.Emerald,
                HoverColor = UiTheme.EmeraldDark,
                Margin = new Padding(0, 2, 10, 0)
            };
            _btnBatDau.Click += btnBatDau_Click;

            _btnDung = new ModernButton
            {
                Text = "■  Dừng Server",
                Size = new Size(145, 42),
                BaseColor = UiTheme.Rose,
                HoverColor = UiTheme.RoseDark,
                Enabled = false,
                Margin = new Padding(0, 2, 10, 0)
            };
            _btnDung.Click += btnDung_Click;

            _btnCheckSql = new ModernButton
            {
                Text = "Kiểm tra SQL",
                Size = new Size(125, 42),
                BaseColor = UiTheme.Primary,
                HoverColor = UiTheme.PrimaryDark,
                Margin = new Padding(0, 2, 10, 0)
            };
            _btnCheckSql.Click += (_, _) => CheckSqlConnection();

            _btnClearLog = new ModernButton
            {
                Text = "Xóa nhật ký",
                Size = new Size(115, 42),
                BaseColor = UiTheme.SurfaceAlt,
                HoverColor = UiTheme.Border,
                ForeColor = UiTheme.TextPrimary,
                BorderColor = UiTheme.Border,
                Margin = new Padding(0, 2, 18, 0)
            };
            _btnClearLog.Click += (_, _) => _rtbLog.Clear();

            _chkIpFilter = new CheckBox
            {
                Text = "Bật lọc IP:",
                AutoSize = true,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextPrimary,
                Margin = new Padding(4, 13, 6, 0)
            };
            _chkIpFilter.CheckedChanged += ChkIpFilter_CheckedChanged;

            _txtCidr = new TextBox
            {
                Text = IPFilter.AllowedCidr,
                Width = 145,
                Font = UiTheme.FontBody,
                Margin = new Padding(0, 9, 0, 0)
            };
            _txtCidr.Leave += TxtCidr_Leave;

            controlFlow.Controls.Add(_btnBatDau);
            controlFlow.Controls.Add(_btnDung);
            controlFlow.Controls.Add(_btnCheckSql);
            controlFlow.Controls.Add(_btnClearLog);
            controlFlow.Controls.Add(_chkIpFilter);
            controlFlow.Controls.Add(_txtCidr);
            controlCard.Controls.Add(controlFlow);

            // Log Console Card
            var logCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 12, 14, 14)
            };

            var lblLogHeader = new Label
            {
                Text = "NHẬT KÝ HOẠT ĐỘNG SERVER REAL-TIME",
                Dock = DockStyle.Top,
                Height = 28,
                Font = UiTheme.FontSmallBold,
                ForeColor = UiTheme.TextSecondary
            };

            _rtbLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Consolas", 9.5F),
                WordWrap = false
            };

            logCard.Controls.Add(_rtbLog);
            logCard.Controls.Add(lblLogHeader);

            var spacer1 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = UiTheme.Canvas };
            var spacer2 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = UiTheme.Canvas };

            body.Controls.Add(logCard);
            body.Controls.Add(spacer2);
            body.Controls.Add(controlCard);
            body.Controls.Add(spacer1);
            body.Controls.Add(kpiGrid);

            Controls.Add(body);
            Controls.Add(header);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
        }

        private static Label AddKpiCard(TableLayoutPanel grid, int col, string title, string initialVal, Color accent)
        {
            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                AccentColor = accent,
                Padding = new Padding(16, 12, 12, 10),
                Margin = col == 3 ? new Padding(0) : new Padding(0, 0, 12, 0)
            };

            var inner = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
            inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var lblTitle = new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                Font = UiTheme.FontSmall,
                ForeColor = UiTheme.TextSecondary,
                UseMnemonic = false
            };

            var lblVal = new Label
            {
                Text = initialVal,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            };

            inner.Controls.Add(lblTitle, 0, 0);
            inner.Controls.Add(lblVal, 0, 1);
            card.Controls.Add(inner);
            grid.Controls.Add(card, col, 0);
            return lblVal;
        }

        private void Form1_Shown(object? sender, EventArgs e)
        {
            UiTheme.ApplyDpiPolish(this);
            CheckSqlConnection();
            AppendLog("INFO", "Sẵn sàng. Nhấn 'Bắt đầu Server' để mở cổng TCP 8888.");
        }

        private void CheckSqlConnection()
        {
            try
            {
                if (DatabaseHelper.TryAutoConfigureAndInitDatabase(out string status))
                {
                    _lblSqlVal.Text = $"Sẵn sàng ({DatabaseHelper.ActiveServerName})";
                    _lblSqlVal.ForeColor = UiTheme.EmeraldText;
                    AppendLog("OK", status);
                }
                else
                {
                    _lblSqlVal.Text = "Mất kết nối";
                    _lblSqlVal.ForeColor = UiTheme.RoseText;
                    AppendLog("ERR", status);
                }
            }
            catch (Exception ex)
            {
                _lblSqlVal.Text = "Lỗi SQL";
                _lblSqlVal.ForeColor = UiTheme.RoseText;
                AppendLog("ERR", ex.Message);
            }
        }

        private void ChkIpFilter_CheckedChanged(object? sender, EventArgs e)
        {
            if (_chkIpFilter.Checked)
            {
                if (!IPFilter.Configure(_txtCidr.Text, out string err))
                {
                    MessageBox.Show(err, "Bộ lọc IP", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _chkIpFilter.Checked = false;
                    return;
                }
                IPFilter.Enabled = true;
                AppendLog("INFO", $"Đã BẬT bộ lọc IP: cho phép localhost và {IPFilter.AllowedCidr}");
            }
            else
            {
                IPFilter.Enabled = false;
                AppendLog("INFO", "Đã TẮT bộ lọc IP (cho phép mọi IPv4/IPv6).");
            }
        }

        private void TxtCidr_Leave(object? sender, EventArgs e)
        {
            if (_chkIpFilter.Checked && !IPFilter.Configure(_txtCidr.Text, out string err))
            {
                MessageBox.Show(err, "Bộ lọc IP", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtCidr.Text = IPFilter.AllowedCidr;
            }
        }

        private async void btnBatDau_Click(object? sender, EventArgs e)
        {
            if (_server.DangChay)
                return;

            _btnBatDau.Enabled = false;
            _btnDung.Enabled = true;
            _pillStatus.SetState("● ĐANG HOẠT ĐỘNG", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
            AppendLog("INFO", "Đang khởi động Server...");

            try
            {
                await _server.BatDauAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể khởi động Server: " + ex.Message, "Lỗi Server", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    _btnBatDau.Enabled = true;
                    _btnDung.Enabled = false;
                    _pillStatus.SetState("● ĐANG DỪNG", UiTheme.RoseSoft, UiTheme.RoseText);
                }
            }
        }

        private void btnDung_Click(object? sender, EventArgs e)
        {
            _server.DungServer();
            _btnDung.Enabled = false;
            _btnBatDau.Enabled = true;
            _pillStatus.SetState("● ĐANG DỪNG", UiTheme.RoseSoft, UiTheme.RoseText);
        }

        private void Server_CoNhatKy(string level, string message)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => AppendLog(level, message)));
            }
            else
            {
                AppendLog(level, message);
            }
        }

        private void Server_TrangThaiThayDoi()
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            void UpdateMetrics()
            {
                if (IsDisposed) return;
                _lblSessionVal.Text = $"{_server.ActiveSessions} phiên";
                _lblRequestVal.Text = $"{_server.TotalRequests} requests";
                if (_server.DangChay)
                {
                    _pillStatus.SetState("● ĐANG HOẠT ĐỘNG", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
                    _btnBatDau.Enabled = false;
                    _btnDung.Enabled = true;
                }
                else
                {
                    _pillStatus.SetState("● ĐANG DỪNG", UiTheme.RoseSoft, UiTheme.RoseText);
                    _btnBatDau.Enabled = true;
                    _btnDung.Enabled = false;
                }
            }

            if (InvokeRequired)
                BeginInvoke(new Action(UpdateMetrics));
            else
                UpdateMetrics();
        }

        private void AppendLog(string level, string message)
        {
            if (IsDisposed)
                return;

            Color levelColor = level switch
            {
                "OK" => Color.FromArgb(74, 222, 128),
                "REQ" => Color.FromArgb(96, 165, 250),
                "WARN" => Color.FromArgb(251, 191, 36),
                "ERR" => Color.FromArgb(248, 113, 113),
                _ => Color.FromArgb(148, 163, 184)
            };

            _rtbLog.SelectionStart = _rtbLog.TextLength;
            _rtbLog.SelectionColor = Color.FromArgb(100, 116, 139);
            _rtbLog.AppendText($"[{DateTime.Now:HH:mm:ss}] ");

            _rtbLog.SelectionColor = levelColor;
            _rtbLog.AppendText($"[{level,-4}] ");

            _rtbLog.SelectionColor = Color.FromArgb(226, 232, 240);
            _rtbLog.AppendText(message + Environment.NewLine);
            _rtbLog.ScrollToCaret();
        }

        private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            _server.CoNhatKy -= Server_CoNhatKy;
            _server.TrangThaiThayDoi -= Server_TrangThaiThayDoi;
            _server.DungServer();
        }

        /// <summary>
        /// Tạo trạng thái hiển thị mẫu phục vụ chụp kiểm thử giao diện.
        /// </summary>
        public void ApplyDemoVisualState()
        {
            _pillStatus.SetState("● ĐANG HOẠT ĐỘNG", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
            _lblSqlVal.Text = "Sẵn sàng (localhost)";
            _lblSqlVal.ForeColor = UiTheme.EmeraldText;
            _lblSessionVal.Text = "3 phiên";
            _lblRequestVal.Text = "42 requests";
            _btnBatDau.Enabled = false;
            _btnDung.Enabled = true;
            AppendLog("OK", "Kết nối SQL Server & đồng bộ dữ liệu mẫu thành công.");
            AppendLog("INFO", "Server đang lắng nghe TCP cổng 8888 (JSON line-delimited).");
            AppendLog("REQ", "[127.0.0.1] LOGIN (MaNV=NV001)");
            AppendLog("OK", "CHECKIN: NV001 | Ca=HC | DungGio");
        }
    }
}
