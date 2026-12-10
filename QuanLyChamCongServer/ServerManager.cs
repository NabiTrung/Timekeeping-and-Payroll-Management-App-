using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using QuanLyChamCong;
using QuanLyChamCong.Models;

namespace QuanLyChamCongServer
{
    public class ServerManager
    {
        private readonly int _port;
        private TcpListener? _listener;
        private CancellationTokenSource? _cts;
        private long _totalRequests;

        public ServerManager(int port = 8888)
        {
            _port = port;
        }

        public int Port => _port;
        public bool DangChay { get; private set; }
        public long TotalRequests => Interlocked.Read(ref _totalRequests);
        public int ActiveSessions => SessionManager.ActiveSessionCount;

        public event Action<string, string>? CoNhatKy;
        public event Action? TrangThaiThayDoi;

        private void Log(string level, string message)
        {
            CoNhatKy?.Invoke(level, message);
        }

        public async Task BatDauAsync()
        {
            if (DangChay)
                return;

            try
            {
                try
                {
                    if (DatabaseHelper.TryAutoConfigureAndInitDatabase(out string dbStatus))
                    {
                        Log("OK", dbStatus);
                    }
                    else
                    {
                        Log("WARN", "Cảnh báo SQL Server khi khởi động: " + dbStatus);
                    }
                }
                catch (Exception sqlEx)
                {
                    Log("WARN", "Cảnh báo SQL Server khi khởi động: " + sqlEx.Message);
                }

                _cts = new CancellationTokenSource();
                _listener = new TcpListener(IPAddress.Any, _port);
                _listener.Start();

                DangChay = true;
                Log("INFO", $"Server đang lắng nghe TCP cổng {_port} (JSON line-delimited, tối đa 5 MB).");
                TrangThaiThayDoi?.Invoke();

                while (!_cts.Token.IsCancellationRequested)
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);

                    if (client.Client.RemoteEndPoint is IPEndPoint ep && !IPFilter.IsAllowed(ep.Address))
                    {
                        Log("WARN", $"Từ chối kết nối từ IP không hợp lệ: {ep.Address}");
                        client.Close();
                        continue;
                    }

                    _ = Task.Run(() => XuLyClientAsync(client, _cts.Token));
                }
            }
            catch (OperationCanceledException)
            {
                // Dừng Server bình thường.
            }
            catch (ObjectDisposedException)
            {
                // Listener đã đóng.
            }
            catch (SocketException ex)
            {
                if (DangChay)
                    Log("ERR", $"Lỗi socket: {ex.Message}");
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi Server: " + ex.Message);
            }
            finally
            {
                DangChay = false;
                Log("INFO", "Server đã dừng.");
                TrangThaiThayDoi?.Invoke();
            }
        }

        private async Task XuLyClientAsync(TcpClient client, CancellationToken serverToken)
        {
            string ip = "127.0.0.1";
            try
            {
                if (client.Client.RemoteEndPoint is IPEndPoint ep)
                {
                    IPAddress addr = ep.Address.IsIPv4MappedToIPv6 ? ep.Address.MapToIPv4() : ep.Address;
                    ip = addr.ToString();
                }

                using (client)
                using (NetworkStream stream = client.GetStream())
                {
                    using var readCts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
                    readCts.CancelAfter(TimeSpan.FromSeconds(30));

                    try
                    {
                        RequestPacket? request = await JsonTcpHelper.ReadRequestAsync(stream, readCts.Token).ConfigureAwait(false);
                        if (request == null)
                            return;

                        Interlocked.Increment(ref _totalRequests);
                        Log("REQ", $"[{ip}] {request.Action} (MaNV={request.MaNV ?? "-"})");

                        ResponsePacket response = XuLyRequest(request, ip);
                        await JsonTcpHelper.WriteResponseAsync(stream, response, readCts.Token).ConfigureAwait(false);

                        TrangThaiThayDoi?.Invoke();
                    }
                    catch (JsonException)
                    {
                        await JsonTcpHelper.WriteResponseAsync(
                            stream,
                            TaoResponse("", false, "INVALID_REQUEST", "JSON không hợp lệ."),
                            CancellationToken.None).ConfigureAwait(false);
                    }
                    catch (InvalidDataException ex)
                    {
                        await JsonTcpHelper.WriteResponseAsync(
                            stream,
                            TaoResponse("", false, "PAYLOAD_TOO_LARGE", ex.Message),
                            CancellationToken.None).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                Log("WARN", $"Quá thời gian chờ đọc dữ liệu từ {ip}.");
            }
            catch (Exception ex)
            {
                Log("ERR", $"Lỗi xử lý Client {ip}: {ex.Message}");
            }
        }

        private ResponsePacket XuLyRequest(RequestPacket request, string ip)
        {
            string requestId = request.RequestId ?? string.Empty;
            if (string.IsNullOrWhiteSpace(request.Action))
                return TaoResponse(requestId, false, "MISSING_FIELD", "Thiếu tên action.");

            string action = request.Action.Trim().ToUpperInvariant();

            switch (action)
            {
                case TcpActions.Ping:
                    return TaoResponse(requestId, true, "NONE", "Server đang hoạt động ổn định.");

                case TcpActions.Login:
                    return XuLyDangNhap(request);

                case TcpActions.Register:
                    return XuLyDangKy(request);

                case TcpActions.ForgotPassword:
                    return XuLyQuenMatKhau(request);

                case TcpActions.Logout:
                    return XuLyDangXuat(request);
            }

            // Các action còn lại yêu cầu SessionToken hợp lệ
            if (!TryXacThucSession(request, out SessionInfo session, out ResponsePacket? authError))
                return authError!;

            switch (action)
            {
                case TcpActions.ChangePassword:
                    return XuLyDoiMatKhau(request, session);

                case TcpActions.GetShifts:
                    return XuLyLayDanhSachCa(request);

                case TcpActions.GetTodayStatus:
                    return XuLyTrangThaiHomNay(request, session);

                case TcpActions.CheckIn:
                    return XuLyCheckIn(request, session, ip);

                case TcpActions.CheckOut:
                    return XuLyCheckOut(request, session);

                case TcpActions.GetHistory:
                case TcpActions.HistoryLegacy:
                    return XuLyLichSu(request, session);

                case TcpActions.GetPayroll:
                    return XuLyTinhLuong(request, session);

                case TcpActions.SavePayroll:
                    return XuLyChotLuong(request, session);
            }

            // Các action Admin yêu cầu quyền Admin
            if (!string.Equals(session.ChucVu, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return TaoResponse(requestId, false, "FORBIDDEN", "Bạn không có quyền quản trị (Admin) để thực hiện thao tác này.");
            }

            return action switch
            {
                TcpActions.GetEmployees => XuLyLayDanhSachNhanVien(request),
                TcpActions.UpdateEmployee => XuLyCapNhatNhanVien(request),
                TcpActions.ResetPassword => XuLyDatLaiMatKhau(request),
                TcpActions.GetAllAttendance => XuLyLayTatCaChamCong(request),
                TcpActions.GetAllPayroll => XuLyTinhLuongTatCa(request),
                TcpActions.SaveAllPayroll => XuLyChotLuongTatCa(request),
                _ => TaoResponse(requestId, false, "UNKNOWN_ACTION", $"Chức năng '{action}' chưa được hỗ trợ.")
            };
        }

        private bool TryXacThucSession(
            RequestPacket request,
            out SessionInfo session,
            out ResponsePacket? errorResponse)
        {
            string? token = !string.IsNullOrWhiteSpace(request.SessionToken)
                ? request.SessionToken
                : LayChuoi(request, "sessionToken");

            if (string.IsNullOrWhiteSpace(token))
            {
                session = null!;
                errorResponse = TaoResponse(request.RequestId, false, "UNAUTHORIZED", "Vui lòng đăng nhập để thực hiện thao tác này.");
                return false;
            }

            if (!SessionManager.KiemTraSession(token, out session))
            {
                errorResponse = TaoResponse(request.RequestId, false, "UNAUTHORIZED", "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.");
                return false;
            }

            errorResponse = null;
            return true;
        }

        private ResponsePacket XuLyDangNhap(RequestPacket request)
        {
            string? maNV = !string.IsNullOrWhiteSpace(request.MaNV) ? request.MaNV.Trim() : LayChuoi(request, "maNV");
            string? matKhau = LayChuoi(request, "matKhau");

            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(matKhau))
                return TaoResponse(request.RequestId, false, "MISSING_FIELD", "Vui lòng nhập mã nhân viên và mật khẩu.");

            try
            {
                var db = new DatabaseHelper();
                var result = db.DangNhap(maNV, matKhau);
                if (!result.Success)
                    return TaoResponse(request.RequestId, false, "INVALID_CREDENTIALS", result.ErrorMessage);

                string token = SessionManager.TaoSession(maNV, result.Ten, result.ChucVu);
                Log("OK", $"Đăng nhập thành công: {maNV} ({result.ChucVu})");
                TrangThaiThayDoi?.Invoke();

                return TaoResponse(request.RequestId, true, "NONE", "Đăng nhập thành công.", new LoginResponseData
                {
                    MaNV = maNV,
                    Ten = result.Ten,
                    TenNV = result.Ten,
                    ChucVu = result.ChucVu,
                    MucLuong = result.MucLuong,
                    SessionToken = token
                });
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi đăng nhập: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi hệ thống khi đăng nhập: " + ex.Message);
            }
        }

        private ResponsePacket XuLyDangKy(RequestPacket request)
        {
            string? maNV = !string.IsNullOrWhiteSpace(request.MaNV) ? request.MaNV.Trim() : LayChuoi(request, "maNV");
            string? ten = LayChuoi(request, "ten");
            string? matKhau = LayChuoi(request, "matKhau");
            decimal mucLuong = LaySoThapPhan(request, "mucLuong", 8_000_000m);

            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten) || string.IsNullOrWhiteSpace(matKhau))
                return TaoResponse(request.RequestId, false, "MISSING_FIELD", "Vui lòng nhập đầy đủ mã NV, họ tên và mật khẩu.");

            if (matKhau.Length < 6)
                return TaoResponse(request.RequestId, false, "WEAK_PASSWORD", "Mật khẩu phải có ít nhất 6 ký tự.");

            try
            {
                var db = new DatabaseHelper();
                string hash = PasswordHelper.BamMatKhau(matKhau);
                var res = db.DangKyNhanVien(maNV, ten, hash, mucLuong, "NhanVien");

                if (res.Success)
                    Log("OK", $"Đăng ký tài khoản mới: {maNV} - {ten} (Lương: {mucLuong:N0})");

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi đăng ký: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi hệ thống khi đăng ký: " + ex.Message);
            }
        }

        private ResponsePacket XuLyDangXuat(RequestPacket request)
        {
            string? token = !string.IsNullOrWhiteSpace(request.SessionToken)
                ? request.SessionToken
                : LayChuoi(request, "sessionToken");

            if (string.IsNullOrWhiteSpace(token))
                return TaoResponse(request.RequestId, false, "UNAUTHORIZED", "Session token không hợp lệ.");

            SessionManager.XoaSession(token);
            TrangThaiThayDoi?.Invoke();
            return TaoResponse(request.RequestId, true, "NONE", "Đăng xuất thành công.");
        }

        private ResponsePacket XuLyDoiMatKhau(RequestPacket request, SessionInfo session)
        {
            string? matKhauCu = LayChuoi(request, "matKhauCu");
            string? matKhauMoi = LayChuoi(request, "matKhauMoi");

            if (string.IsNullOrWhiteSpace(matKhauCu) || string.IsNullOrWhiteSpace(matKhauMoi))
                return TaoResponse(request.RequestId, false, "MISSING_FIELD", "Vui lòng nhập đầy đủ mật khẩu cũ và mới.");

            try
            {
                var db = new DatabaseHelper();
                var res = db.DoiMatKhau(session.MaNV, matKhauCu, matKhauMoi);
                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi đổi mật khẩu: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyQuenMatKhau(RequestPacket request)
        {
            string? maNV = LayChuoi(request, "maNV") ?? request.MaNV;
            string? ten = LayChuoi(request, "ten");
            string? matKhauMoi = LayChuoi(request, "matKhauMoi");

            if (string.IsNullOrWhiteSpace(maNV) ||
                string.IsNullOrWhiteSpace(ten) ||
                string.IsNullOrWhiteSpace(matKhauMoi))
            {
                return TaoResponse(
                    request.RequestId,
                    false,
                    "MISSING_FIELD",
                    "Vui lòng nhập đầy đủ mã nhân viên, họ tên đã đăng ký và mật khẩu mới.");
            }

            try
            {
                var db = new DatabaseHelper();
                var res = db.QuenMatKhau(maNV, ten, matKhauMoi);
                if (res.Success)
                {
                    SessionManager.XoaSessionTheoMaNV(maNV);
                    TrangThaiThayDoi?.Invoke();
                    Log("OK", $"Khôi phục mật khẩu thành công cho {maNV.Trim()}.");
                }
                else
                {
                    Log("WARN", $"Khôi phục mật khẩu thất bại cho {maNV.Trim()}: {res.ErrorCode}");
                }

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi khôi phục mật khẩu: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyLayDanhSachCa(RequestPacket request)
        {
            try
            {
                var db = new DatabaseHelper();
                List<ShiftDto> shifts = db.LayDanhSachCaLam();
                return TaoResponse(request.RequestId, true, "NONE", "Tải danh sách ca làm thành công.", shifts);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyTrangThaiHomNay(RequestPacket request, SessionInfo session)
        {
            try
            {
                var db = new DatabaseHelper();
                TodayStatusDto status = db.LayTrangThaiHomNay(session.MaNV);
                return TaoResponse(request.RequestId, true, "NONE", "OK", status);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyCheckIn(RequestPacket request, SessionInfo session, string ip)
        {
            try
            {
                string maCa = LayChuoi(request, "maCa") ?? "HC";
                string? imagePath = LayChuoi(request, "imagePath");
                string? imageBase64 = LayChuoi(request, "imageBase64");

                string? savedPath = LuuAnhCheckInTuBase64(session.MaNV, imagePath, imageBase64);

                var db = new DatabaseHelper();
                var res = db.CheckIn(session.MaNV, ip, maCa, savedPath);
                if (res.Success)
                    Log("OK", $"CHECKIN: {session.MaNV} | Ca={res.Data?.MaCa} | {res.Data?.TrangThai}");

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message, res.Data);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi CHECKIN: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi xử lý Check-In: " + ex.Message);
            }
        }

        private ResponsePacket XuLyCheckOut(RequestPacket request, SessionInfo session)
        {
            try
            {
                var db = new DatabaseHelper();
                var res = db.CheckOut(session.MaNV);
                if (res.Success)
                    Log("OK", $"CHECKOUT: {session.MaNV} | Giờ ra={res.Data?.GioRa} | Số giờ={res.Data?.SoGioLam}");

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message, res.Data);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi CHECKOUT: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi xử lý Check-Out: " + ex.Message);
            }
        }

        private ResponsePacket XuLyLichSu(RequestPacket request, SessionInfo session)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", 0);
                int nam = LaySoNguyen(request, "nam", 0);

                var db = new DatabaseHelper();
                List<HistoryItemDto> items = db.LayLichSuChamCong(session.MaNV, thang, nam);
                string msg = items.Count == 0 ? "Chưa có dữ liệu chấm công." : "Tải lịch sử chấm công thành công.";
                return TaoResponse(request.RequestId, true, "NONE", msg, items);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi GET_HISTORY: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi tải lịch sử: " + ex.Message);
            }
        }

        private ResponsePacket XuLyTinhLuong(RequestPacket request, SessionInfo session)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", DateTime.Now.Month);
                int nam = LaySoNguyen(request, "nam", DateTime.Now.Year);

                string targetMaNV = session.MaNV;
                string? requestedMaNV = LayChuoi(request, "maNV");
                if (!string.IsNullOrWhiteSpace(requestedMaNV) &&
                    string.Equals(session.ChucVu, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    targetMaNV = requestedMaNV.Trim();
                }

                var db = new DatabaseHelper();
                PayrollSummaryDto? summary = db.TinhLuongThang(targetMaNV, thang, nam);
                if (summary == null)
                    return TaoResponse(request.RequestId, false, "NOT_FOUND", "Không tìm thấy nhân viên.");

                return TaoResponse(request.RequestId, true, "NONE", "Tính lương thành công.", summary);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi GET_PAYROLL: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi tính lương: " + ex.Message);
            }
        }

        private ResponsePacket XuLyChotLuong(RequestPacket request, SessionInfo session)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", DateTime.Now.Month);
                int nam = LaySoNguyen(request, "nam", DateTime.Now.Year);

                string targetMaNV = session.MaNV;
                string? requestedMaNV = LayChuoi(request, "maNV");
                if (!string.IsNullOrWhiteSpace(requestedMaNV) &&
                    string.Equals(session.ChucVu, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    targetMaNV = requestedMaNV.Trim();
                }

                var db = new DatabaseHelper();
                PayrollSummaryDto? summary = db.TinhLuongThang(targetMaNV, thang, nam);
                if (summary == null)
                    return TaoResponse(request.RequestId, false, "NOT_FOUND", "Không tìm thấy nhân viên.");

                PayrollSummaryDto saved = db.LuuBangLuong(summary);
                Log("OK", $"Đã chốt lương {saved.MaNV} tháng {thang:00}/{nam}: {saved.ThucLinh:N0} đ");
                return TaoResponse(request.RequestId, true, "NONE", "Đã chốt và lưu bảng lương vào SQL Server.", saved);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi SAVE_PAYROLL: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi lưu bảng lương: " + ex.Message);
            }
        }

        private ResponsePacket XuLyLayDanhSachNhanVien(RequestPacket request)
        {
            try
            {
                var db = new DatabaseHelper();
                return TaoResponse(request.RequestId, true, "NONE", "OK", db.LayDanhSachNhanVien());
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyCapNhatNhanVien(RequestPacket request)
        {
            string? maNV = LayChuoi(request, "maNV");
            string? ten = LayChuoi(request, "ten");
            string chucVu = LayChuoi(request, "chucVu") ?? "NhanVien";
            decimal mucLuong = LaySoThapPhan(request, "mucLuong", -1m);

            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten) || mucLuong < 0)
                return TaoResponse(request.RequestId, false, "INVALID_DATA", "Thông tin nhân viên hoặc mức lương không hợp lệ.");

            try
            {
                var db = new DatabaseHelper();
                var res = db.CapNhatNhanVien(maNV, ten, chucVu, mucLuong);
                if (res.Success)
                    Log("OK", $"Admin cập nhật {maNV}: {ten} | {chucVu} | Lương {mucLuong:N0} đ");

                return TaoResponse(request.RequestId, res.Success, res.Success ? "NONE" : "NOT_FOUND", res.Message);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyDatLaiMatKhau(RequestPacket request)
        {
            string? maNV = LayChuoi(request, "maNV");
            string? matKhauMoi = LayChuoi(request, "matKhauMoi");

            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(matKhauMoi) || matKhauMoi.Length < 6)
                return TaoResponse(request.RequestId, false, "INVALID_DATA", "Mã NV không hợp lệ hoặc mật khẩu mới < 6 ký tự.");

            try
            {
                var db = new DatabaseHelper();
                bool ok = db.DatLaiMatKhau(maNV, matKhauMoi);
                if (ok)
                    Log("OK", $"Admin đặt lại mật khẩu cho {maNV}");

                return TaoResponse(
                    request.RequestId,
                    ok,
                    ok ? "NONE" : "NOT_FOUND",
                    ok ? $"Đã đặt lại mật khẩu cho {maNV}." : "Không tìm thấy nhân viên.");
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyLayTatCaChamCong(RequestPacket request)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", 0);
                int nam = LaySoNguyen(request, "nam", 0);
                string? maNV = LayChuoi(request, "maNV");

                var db = new DatabaseHelper();
                List<HistoryItemDto> items = db.LayLichSuChamCong(maNV, thang, nam);
                return TaoResponse(request.RequestId, true, "NONE", "OK", items);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyTinhLuongTatCa(RequestPacket request)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", DateTime.Now.Month);
                int nam = LaySoNguyen(request, "nam", DateTime.Now.Year);

                var db = new DatabaseHelper();
                List<PayrollSummaryDto> list = db.TinhLuongTatCa(thang, nam);
                return TaoResponse(request.RequestId, true, "NONE", "Tính bảng lương toàn công ty thành công.", list);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyChotLuongTatCa(RequestPacket request)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", DateTime.Now.Month);
                int nam = LaySoNguyen(request, "nam", DateTime.Now.Year);

                var db = new DatabaseHelper();
                List<PayrollSummaryDto> list = db.TinhLuongTatCa(thang, nam);
                for (int i = 0; i < list.Count; i++)
                {
                    list[i] = db.LuuBangLuong(list[i]);
                }

                Log("OK", $"Admin đã chốt bảng lương toàn công ty tháng {thang:00}/{nam} ({list.Count} nhân viên).");
                return TaoResponse(request.RequestId, true, "NONE", $"Đã chốt lương cho {list.Count} nhân viên.", list);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        public static string? LuuAnhCheckInTuBase64(string maNV, string? imagePathHint, string? imageBase64)
        {
            if (string.IsNullOrWhiteSpace(imageBase64))
                return string.IsNullOrWhiteSpace(imagePathHint) ? null : imagePathHint;

            byte[] imageBytes = Convert.FromBase64String(imageBase64);
            string baseFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ServerImages", "CheckIn");
            Directory.CreateDirectory(baseFolder);

            string? hintedFileName = string.IsNullOrWhiteSpace(imagePathHint)
                ? null
                : Path.GetFileName(imagePathHint);

            string fileName = !string.IsNullOrWhiteSpace(hintedFileName)
                ? hintedFileName
                : $"{maNV}_{DateTime.Now:yyyyMMdd_HHmmss}.jpg";

            foreach (char invalid in Path.GetInvalidFileNameChars())
                fileName = fileName.Replace(invalid, '_');

            string fullPath = Path.Combine(baseFolder, fileName);
            File.WriteAllBytes(fullPath, imageBytes);

            return $"ServerImages/CheckIn/{fileName}";
        }

        private static string? LayChuoi(RequestPacket request, string propName)
        {
            if (request.Data is not JsonElement data || data.ValueKind != JsonValueKind.Object)
                return null;

            foreach (JsonProperty p in data.EnumerateObject())
            {
                if (string.Equals(p.Name, propName, StringComparison.OrdinalIgnoreCase) &&
                    p.Value.ValueKind == JsonValueKind.String)
                {
                    return p.Value.GetString();
                }
            }

            return null;
        }

        private static int LaySoNguyen(RequestPacket request, string propName, int defaultValue)
        {
            if (request.Data is not JsonElement data || data.ValueKind != JsonValueKind.Object)
                return defaultValue;

            foreach (JsonProperty p in data.EnumerateObject())
            {
                if (string.Equals(p.Name, propName, StringComparison.OrdinalIgnoreCase) &&
                    p.Value.ValueKind == JsonValueKind.Number &&
                    p.Value.TryGetInt32(out int val))
                {
                    return val;
                }
            }

            return defaultValue;
        }

        private static decimal LaySoThapPhan(RequestPacket request, string propName, decimal defaultValue)
        {
            if (request.Data is not JsonElement data || data.ValueKind != JsonValueKind.Object)
                return defaultValue;

            foreach (JsonProperty p in data.EnumerateObject())
            {
                if (string.Equals(p.Name, propName, StringComparison.OrdinalIgnoreCase) &&
                    p.Value.ValueKind == JsonValueKind.Number &&
                    p.Value.TryGetDecimal(out decimal val))
                {
                    return val;
                }
            }

            return defaultValue;
        }

        private static ResponsePacket TaoResponse(
            string? requestId,
            bool success,
            string errorCode,
            string message,
            object? data = null)
        {
            return new ResponsePacket
            {
                RequestId = requestId ?? string.Empty,
                Success = success,
                ErrorCode = errorCode,
                Message = message,
                Data = data == null ? null : JsonSerializer.SerializeToElement(data)
            };
        }

        public void DungServer()
        {
            if (!DangChay)
                return;

            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); } catch { }

            DangChay = false;
            Log("INFO", "Đã gửi yêu cầu dừng Server.");
            TrangThaiThayDoi?.Invoke();
        }
    }
}
