using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuanLyChamCong;
using QuanLyChamCong.UI;
using static QuanLyChamCong.UI.UitLayout;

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
            _pillStatus = new StatusPillLabel();
            _pillStatus.SetState("Đã dừng", UiTheme.RoseSoft, UiTheme.RoseText);
            var body = Workspace(this, "Máy chủ chấm công", "Quản lý kết nối TCP/JSON và cơ sở dữ liệu SQL Server",
                1100, 650, 916, 512, status: _pillStatus);

            var network = Metric("Cổng TCP", "8888", "network", out _lblPortVal);
            var database = Metric("SQL Server", "Đang kiểm tra…", "database", out _lblSqlVal);
            var sessions = Metric("Phiên hoạt động", "0 phiên", "people", out _lblSessionVal);
            var requests = Metric("Yêu cầu đã xử lý", "0 yêu cầu", "activity", out _lblRequestVal);
            var summary = Sheet(15, 0, (Row(12, (network, -19), (database, -35), (sessions, -22), (requests, -24)), -1));

            _btnBatDau = Primary("Khởi động", "run", btnBatDau_Click);
            _btnDung = Warning("Dừng", "stop", btnDung_Click, true);
            _btnDung.Enabled = false;
            _btnCheckSql = Secondary("Kiểm tra SQL", "checkdb", (_, _) => CheckSqlConnection());
            _chkIpFilter = new CheckBox
            {
                Text = "Lọc IP", Font = UiTheme.FontBodyBold, ForeColor = UitStyle.Ink,
                Checked = IPFilter.Enabled, BackColor = Color.White
            };
            _txtCidr = Input("Dải IP (CIDR)", IPFilter.AllowedCidr);
            _txtCidr.Leave += TxtCidr_Leave;
            _chkIpFilter.CheckedChanged += ChkIpFilter_CheckedChanged;
            var toolbar = Row(10, (_btnBatDau, 142), (_btnDung, 110), (_btnCheckSql, 156),
                (new Panel(), -1), (_chkIpFilter, 77), (Framed(_txtCidr, "Dải địa chỉ IP (CIDR)", "server"), 219));
            var control = Sheet(14, 0, (toolbar, -1));

            _rtbLog = new RichTextBox
            {
                ReadOnly = true, BorderStyle = BorderStyle.None, DetectUrls = false,
                BackColor = Color.FromArgb(16, 38, 71), ForeColor = Color.FromArgb(227, 238, 251),
                Font = new Font("Consolas", 10f), WordWrap = false, AccessibleName = "Nhật ký máy chủ"
            };
            _btnClearLog = Secondary("Xóa nhật ký", "clear", (_, _) => _rtbLog.Clear());
            var console = new RoundedPanel { CornerRadius = 10, CardColor = _rtbLog.BackColor, BorderThickness = 0 };
            Arrange(console, false, 14, 0, (_rtbLog, -1));
            var logs = Sheet(16, 12,
                (Row(12, (Heading("Nhật ký hoạt động"), -1), (_btnClearLog, 148)), 36), (console, -1));
            Arrange(body, false, 0, 14, (summary, 84), (control, 70), (logs, -1));
            UitStyle.FinishLayout(this);
        }

        private void Form1_Shown(object? sender, EventArgs e)
        {
            CheckSqlConnection();
            AppendLog("INFO", "Sẵn sàng. Nhấn “Khởi động” để mở cổng TCP 8888.");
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
            _pillStatus.SetState("Đang hoạt động", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
            AppendLog("INFO", "Đang khởi động máy chủ…");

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
                    _pillStatus.SetState("Đã dừng", UiTheme.RoseSoft, UiTheme.RoseText);
                }
            }
        }

        private void btnDung_Click(object? sender, EventArgs e)
        {
            _server.DungServer();
            _btnDung.Enabled = false;
            _btnBatDau.Enabled = true;
            _pillStatus.SetState("Đã dừng", UiTheme.RoseSoft, UiTheme.RoseText);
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
                _lblRequestVal.Text = $"{_server.TotalRequests} yêu cầu";
                if (_server.DangChay)
                {
                    _pillStatus.SetState("Đang hoạt động", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
                    _btnBatDau.Enabled = false;
                    _btnDung.Enabled = true;
                }
                else
                {
                    _pillStatus.SetState("Đã dừng", UiTheme.RoseSoft, UiTheme.RoseText);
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
            _rtbLog.SelectionColor = Color.FromArgb(155, 180, 211);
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
            _pillStatus.SetState("Đang hoạt động", UiTheme.EmeraldSoft, UiTheme.EmeraldText);
            _lblSqlVal.Text = "Sẵn sàng (localhost)";
            _lblSqlVal.ForeColor = UiTheme.EmeraldText;
            _lblSessionVal.Text = "3 phiên";
            _lblRequestVal.Text = "42 yêu cầu";
            _btnBatDau.Enabled = false;
            _btnDung.Enabled = true;
            AppendLog("OK", "Kết nối SQL Server & đồng bộ dữ liệu mẫu thành công.");
            AppendLog("INFO", "Server đang lắng nghe TCP cổng 8888 (JSON line-delimited).");
            AppendLog("REQ", "[127.0.0.1] LOGIN (MaNV=NV001)");
            AppendLog("OK", "CHECKIN: NV001 | Ca=HC | DungGio");
        }
    }
}
