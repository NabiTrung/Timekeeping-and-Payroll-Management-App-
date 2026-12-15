using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using QuanLyChamCong;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;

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

                case TcpActions.GetPayrollHistory:
                    return XuLyLichSuPhieuLuong(request, session);

                case TcpActions.GetMyLeaveData:
                    return XuLyLayNghiPhepCuaToi(request, session);

                case TcpActions.CreateLeaveRequest:
                    return XuLyTaoDonNghiPhep(request, session);

                case TcpActions.GetMyOvertime:
                    return XuLyLayTangCaCuaToi(request, session);

                case TcpActions.GetMyAttendanceEditLogs:
                    return XuLyLayNhatKySuaCongCuaToi(request, session);
            }

            // Các action Admin yêu cầu quyền Admin
            if (!string.Equals(session.ChucVu, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return TaoResponse(requestId, false, "FORBIDDEN", "Bạn không có quyền quản trị (Admin) để thực hiện thao tác này.");
            }

            return action switch
            {
                TcpActions.Register => XuLyDangKy(request, session),
                TcpActions.GetEmployees => XuLyLayDanhSachNhanVien(request),
                TcpActions.UpdateEmployee => XuLyCapNhatNhanVien(request),
                TcpActions.DeleteEmployee => XuLyXoaNhanVien(request, session),
                TcpActions.ResetPassword => XuLyDatLaiMatKhau(request),
                TcpActions.GetPasswordResetLogs => XuLyLayYeuCauQuenMatKhau(request),
                TcpActions.ReviewPasswordReset => XuLyDuyetYeuCauQuenMatKhau(request, session),
                TcpActions.GetAllLeaveRequests => XuLyLayTatCaDonNghiPhep(request),
                TcpActions.ReviewLeaveRequest => XuLyDuyetDonNghiPhep(request, session),
                TcpActions.CreateOvertime => XuLyTaoTangCa(request, session),
                TcpActions.GetAllOvertime => XuLyLayTatCaTangCa(request),
                TcpActions.DeleteOvertime => XuLyXoaTangCa(request, session),
                TcpActions.EditAttendance => XuLyChinhSuaCong(request, session),
                TcpActions.GetAllAttendanceEditLogs => XuLyLayTatCaNhatKySuaCong(request),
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
                    SoNgayCongChuan = result.SoNgayCongChuan,
                    SoNgayPhepConLai = result.SoNgayPhepConLai,
                    MustChangePassword = result.MustChangePassword,
                    SessionToken = token
                });
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi đăng nhập: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi hệ thống khi đăng nhập: " + ex.Message);
            }
        }

        private ResponsePacket XuLyDangKy(RequestPacket request, SessionInfo adminSession)
        {
            string? maNV = LayChuoi(request, "maNV") ?? request.MaNV;
            string? ten = LayChuoi(request, "ten");
            string? matKhau = LayChuoi(request, "matKhau");
            string chucVu = LayChuoi(request, "chucVu") ?? "NhanVien";
            decimal mucLuong = LaySoThapPhan(request, "mucLuong", 8_000_000m);
            int soNgayCongChuan = LaySoNguyen(request, "soNgayCongChuan", 26);

            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten) || string.IsNullOrWhiteSpace(matKhau))
                return TaoResponse(request.RequestId, false, "MISSING_FIELD", "Vui lòng nhập đầy đủ mã NV, họ tên và mật khẩu.");

            if (matKhau.Length < 6)
                return TaoResponse(request.RequestId, false, "WEAK_PASSWORD", "Mật khẩu phải có ít nhất 6 ký tự.");

            try
            {
                var db = new DatabaseHelper();
                string hash = PasswordHelper.BamMatKhau(matKhau);
                var res = db.DangKyNhanVien(maNV, ten, hash, mucLuong, chucVu, soNgayCongChuan);

                if (res.Success)
                    Log("OK", $"Admin {adminSession.MaNV} tạo tài khoản: {maNV} ({chucVu}) - {ten}");

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi tạo tài khoản: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi hệ thống khi tạo tài khoản: " + ex.Message);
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
            string? lienHe = LayChuoi(request, "thongTinLienHe");
            string? lyDo = LayChuoi(request, "lyDo");

            if (string.IsNullOrWhiteSpace(maNV))
                return TaoResponse(request.RequestId, false, "MISSING_FIELD", "Vui lòng nhập mã nhân viên (Username).");

            try
            {
                var db = new DatabaseHelper();
                var res = db.TaoYeuCauQuenMatKhau(maNV, lienHe, lyDo);
                if (res.Success)
                    Log("INFO", $"Yêu cầu quên mật khẩu mới từ {maNV.Trim()} đang chờ Admin duyệt.");
                else
                    Log("WARN", $"Yêu cầu quên mật khẩu thất bại ({maNV.Trim()}): {res.ErrorCode}");

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi tạo yêu cầu quên mật khẩu: " + ex.Message);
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
                (int defThang, int defNam) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
                int thang = LaySoNguyen(request, "thang", defThang);
                int nam = LaySoNguyen(request, "nam", defNam);
                if (thang < 1 || thang > 12) thang = defThang;
                if (nam < 2000) nam = defNam;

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
                (int defThang, int defNam) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
                int thang = LaySoNguyen(request, "thang", defThang);
                int nam = LaySoNguyen(request, "nam", defNam);
                if (thang < 1 || thang > 12) thang = defThang;
                if (nam < 2000) nam = defNam;

                string targetMaNV = session.MaNV;
                string? requestedMaNV = LayChuoi(request, "maNV");
                if (!string.IsNullOrWhiteSpace(requestedMaNV) &&
                    string.Equals(session.ChucVu, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    targetMaNV = requestedMaNV.Trim();
                }

                var db = new DatabaseHelper();
                PayrollSummaryDto? summary = db.TinhLuongThang(targetMaNV, thang, nam, forceRecalculate: true);
                if (summary == null)
                    return TaoResponse(request.RequestId, false, "NOT_FOUND", "Không tìm thấy nhân viên.");

                PayrollSummaryDto saved = db.LuuBangLuong(summary, isAutoClosed: false);
                Log("OK", $"Đã chốt lương {saved.MaNV} kỳ {thang:00}/{nam}: {saved.ThucLinh:N0} đ");
                return TaoResponse(request.RequestId, true, "NONE", "Đã chốt và lưu bảng lương vào SQL Server.", saved);
            }
            catch (Exception ex)
            {
                Log("ERR", "Lỗi SAVE_PAYROLL: " + ex.Message);
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", "Lỗi lưu bảng lương: " + ex.Message);
            }
        }

        private ResponsePacket XuLyLichSuPhieuLuong(RequestPacket request, SessionInfo session)
        {
            try
            {
                string targetMaNV = session.MaNV;
                string? requestedMaNV = LayChuoi(request, "maNV");
                if (!string.IsNullOrWhiteSpace(requestedMaNV) &&
                    string.Equals(session.ChucVu, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    targetMaNV = requestedMaNV.Trim();
                }

                var db = new DatabaseHelper();
                return TaoResponse(request.RequestId, true, "NONE", "OK", db.LayLichSuPhieuLuongDaChot(targetMaNV));
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyLayNghiPhepCuaToi(RequestPacket request, SessionInfo session)
        {
            try
            {
                var db = new DatabaseHelper();
                return TaoResponse(request.RequestId, true, "NONE", "OK", db.LayDuLieuNghiPhepCuaNhanVien(session.MaNV));
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyTaoDonNghiPhep(RequestPacket request, SessionInfo session)
        {
            string? ngayStr = LayChuoi(request, "ngayNghi");
            string thoiLuong = LayChuoi(request, "thoiLuong") ?? "CaNgay";
            string loaiNghi = LayChuoi(request, "loaiNghi") ?? "CoLuong";
            string? lyDo = LayChuoi(request, "lyDo");

            if (!DateTime.TryParseExact(ngayStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime ngayNghi))
                return TaoResponse(request.RequestId, false, "INVALID_DATA", "Ngày nghỉ không hợp lệ (định dạng yyyy-MM-dd).");

            try
            {
                var db = new DatabaseHelper();
                var res = db.TaoDonNghiPhep(session.MaNV, ngayNghi, thoiLuong, loaiNghi, lyDo ?? string.Empty);
                if (res.Success)
                    Log("INFO", $"{session.MaNV} gửi đơn nghỉ phép ({loaiNghi}/{thoiLuong}) ngày {ngayNghi:dd/MM/yyyy}.");

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message, new { SoNgayPhepConLai = res.NewLeaveBalance });
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyLayTangCaCuaToi(RequestPacket request, SessionInfo session)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", 0);
                int nam = LaySoNguyen(request, "nam", 0);
                var db = new DatabaseHelper();
                return TaoResponse(request.RequestId, true, "NONE", "OK", db.LayDanhSachTangCa(session.MaNV, thang, nam));
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyLayNhatKySuaCongCuaToi(RequestPacket request, SessionInfo session)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", 0);
                int nam = LaySoNguyen(request, "nam", 0);
                var db = new DatabaseHelper();
                return TaoResponse(request.RequestId, true, "NONE", "OK", db.LayNhatKySuaCong(session.MaNV, thang, nam));
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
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
            int soNgayCongChuan = LaySoNguyen(request, "soNgayCongChuan", 26);
            decimal soNgayPhep = LaySoThapPhan(request, "soNgayPhepConLai", -1m);

            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten) || mucLuong < 0)
                return TaoResponse(request.RequestId, false, "INVALID_DATA", "Thông tin nhân viên hoặc mức lương không hợp lệ.");

            try
            {
                var db = new DatabaseHelper();
                var res = db.CapNhatNhanVien(maNV, ten, chucVu, mucLuong, soNgayCongChuan, soNgayPhep >= 0m ? soNgayPhep : null);
                if (res.Success)
                    Log("OK", $"Admin cập nhật {maNV}: {ten} | {chucVu} | Lương {mucLuong:N0} đ | Công chuẩn {soNgayCongChuan}");

                return TaoResponse(request.RequestId, res.Success, res.Success ? "NONE" : "NOT_FOUND", res.Message);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyXoaNhanVien(RequestPacket request, SessionInfo adminSession)
        {
            string? maNV = LayChuoi(request, "maNV");
            try
            {
                var db = new DatabaseHelper();
                var res = db.XoaNhanVien(maNV ?? string.Empty, adminSession.MaNV);
                if (res.Success)
                {
                    SessionManager.XoaSessionTheoMaNV(maNV);
                    TrangThaiThayDoi?.Invoke();
                    Log("OK", $"Admin {adminSession.MaNV} đã xóa tài khoản {maNV?.Trim()}.");
                }
                else
                {
                    Log("WARN", $"Admin {adminSession.MaNV} xóa tài khoản {maNV?.Trim()} thất bại: {res.ErrorCode}");
                }

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message);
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
                bool ok = db.DatLaiMatKhau(maNV, matKhauMoi, mustChangePassword: false);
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

        private ResponsePacket XuLyLayYeuCauQuenMatKhau(RequestPacket request)
        {
            try
            {
                string? trangThai = LayChuoi(request, "trangThai");
                var db = new DatabaseHelper();
                return TaoResponse(request.RequestId, true, "NONE", "OK", db.LayDanhSachYeuCauQuenMatKhau(trangThai));
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyDuyetYeuCauQuenMatKhau(RequestPacket request, SessionInfo adminSession)
        {
            int id = LaySoNguyen(request, "id", 0);
            bool approve = LayBool(request, "approve", false);
            string? matKhauTam = LayChuoi(request, "matKhauTam");
            string? lyDoTuChoi = LayChuoi(request, "lyDoTuChoi");

            if (id <= 0)
                return TaoResponse(request.RequestId, false, "INVALID_DATA", "ID yêu cầu không hợp lệ.");

            try
            {
                var db = new DatabaseHelper();
                var res = db.DuyetYeuCauQuenMatKhau(id, adminSession.MaNV, approve, matKhauTam, lyDoTuChoi);
                if (res.Success && approve && !string.IsNullOrWhiteSpace(res.TargetMaNV))
                {
                    SessionManager.XoaSessionTheoMaNV(res.TargetMaNV);
                    TrangThaiThayDoi?.Invoke();
                    Log("OK", $"Admin {adminSession.MaNV} duyệt cấp MK tạm cho {res.TargetMaNV}.");
                }
                else if (res.Success && !approve)
                {
                    Log("INFO", $"Admin {adminSession.MaNV} từ chối yêu cầu reset MK #{id}.");
                }

                return TaoResponse(
                    request.RequestId,
                    res.Success,
                    res.ErrorCode,
                    res.Message,
                    res.Success ? new { res.MatKhauTam, res.TargetMaNV } : null);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyLayTatCaDonNghiPhep(RequestPacket request)
        {
            try
            {
                string? trangThai = LayChuoi(request, "trangThai");
                var db = new DatabaseHelper();
                return TaoResponse(request.RequestId, true, "NONE", "OK", db.LayTatCaDonNghiPhep(trangThai));
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyDuyetDonNghiPhep(RequestPacket request, SessionInfo adminSession)
        {
            int id = LaySoNguyen(request, "id", 0);
            bool approve = LayBool(request, "approve", false);
            string? lyDoTuChoi = LayChuoi(request, "lyDoTuChoi");

            if (id <= 0)
                return TaoResponse(request.RequestId, false, "INVALID_DATA", "ID đơn không hợp lệ.");

            try
            {
                var db = new DatabaseHelper();
                var res = db.DuyetDonNghiPhep(id, adminSession.MaNV, approve, lyDoTuChoi);
                if (res.Success)
                    Log("OK", $"Admin {adminSession.MaNV}: {res.Message}");

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyTaoTangCa(RequestPacket request, SessionInfo adminSession)
        {
            string? maNV = LayChuoi(request, "maNV");
            string? ngayStr = LayChuoi(request, "ngayTangCa");
            string? tuStr = LayChuoi(request, "tuGio");
            string? denStr = LayChuoi(request, "denGio");
            decimal soGio = LaySoThapPhan(request, "soGio", 0m);
            decimal heSo = LaySoThapPhan(request, "heSoLuong", 1.5m);
            string? ghiChu = LayChuoi(request, "ghiChu");

            if (!DateTime.TryParseExact(ngayStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime ngayOt))
                return TaoResponse(request.RequestId, false, "INVALID_DATA", "Ngày tăng ca không hợp lệ (yyyy-MM-dd).");

            TimeSpan? tuGio = TimeSpan.TryParse(tuStr, out TimeSpan ts1) ? ts1 : null;
            TimeSpan? denGio = TimeSpan.TryParse(denStr, out TimeSpan ts2) ? ts2 : null;

            try
            {
                var db = new DatabaseHelper();
                var res = db.TaoTangCa(maNV ?? string.Empty, ngayOt, tuGio, denGio, soGio, heSo, ghiChu, adminSession.MaNV);
                if (res.Success)
                    Log("OK", $"Admin {adminSession.MaNV}: {res.Message}");

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyLayTatCaTangCa(RequestPacket request)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", 0);
                int nam = LaySoNguyen(request, "nam", 0);
                string? maNV = LayChuoi(request, "maNV");
                var db = new DatabaseHelper();
                return TaoResponse(request.RequestId, true, "NONE", "OK", db.LayDanhSachTangCa(maNV, thang, nam));
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyXoaTangCa(RequestPacket request, SessionInfo adminSession)
        {
            int id = LaySoNguyen(request, "id", 0);
            if (id <= 0)
                return TaoResponse(request.RequestId, false, "INVALID_DATA", "ID tăng ca không hợp lệ.");

            try
            {
                var db = new DatabaseHelper();
                bool ok = db.XoaTangCa(id);
                if (ok)
                    Log("INFO", $"Admin {adminSession.MaNV} đã xóa bản ghi tăng ca #{id}.");
                return TaoResponse(request.RequestId, ok, ok ? "NONE" : "NOT_FOUND", ok ? "Đã xóa bản ghi tăng ca." : "Không tìm thấy bản ghi tăng ca.");
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyChinhSuaCong(RequestPacket request, SessionInfo adminSession)
        {
            string? maNV = LayChuoi(request, "maNV");
            string? ngayStr = LayChuoi(request, "ngayChamCong");
            string? vaoStr = LayChuoi(request, "gioVao");
            string? raStr = LayChuoi(request, "gioRa");
            string maCa = LayChuoi(request, "maCa") ?? "HC";
            string trangThai = LayChuoi(request, "trangThai") ?? "DungGio";
            string? lyDo = LayChuoi(request, "lyDo");

            if (!DateTime.TryParseExact(ngayStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime ngay))
                return TaoResponse(request.RequestId, false, "INVALID_DATA", "Ngày chấm công không hợp lệ (yyyy-MM-dd).");

            DateTime? gioVao = TimeSpan.TryParse(vaoStr, out TimeSpan tIn) ? ngay.Date.Add(tIn) : null;
            DateTime? gioRa = TimeSpan.TryParse(raStr, out TimeSpan tOut) ? ngay.Date.Add(tOut) : null;

            try
            {
                var db = new DatabaseHelper();
                var res = db.ChinhSuaCong(maNV ?? string.Empty, ngay, gioVao, gioRa, maCa, trangThai, lyDo ?? string.Empty, adminSession.MaNV);
                if (res.Success)
                    Log("OK", $"Admin {adminSession.MaNV}: {res.Message}");

                return TaoResponse(request.RequestId, res.Success, res.ErrorCode, res.Message);
            }
            catch (Exception ex)
            {
                return TaoResponse(request.RequestId, false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private ResponsePacket XuLyLayTatCaNhatKySuaCong(RequestPacket request)
        {
            try
            {
                int thang = LaySoNguyen(request, "thang", 0);
                int nam = LaySoNguyen(request, "nam", 0);
                string? maNV = LayChuoi(request, "maNV");
                var db = new DatabaseHelper();
                return TaoResponse(request.RequestId, true, "NONE", "OK", db.LayNhatKySuaCong(maNV, thang, nam));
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
                (int defThang, int defNam) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
                int thang = LaySoNguyen(request, "thang", defThang);
                int nam = LaySoNguyen(request, "nam", defNam);
                if (thang < 1 || thang > 12) thang = defThang;
                if (nam < 2000) nam = defNam;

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
                (int defThang, int defNam) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
                int thang = LaySoNguyen(request, "thang", defThang);
                int nam = LaySoNguyen(request, "nam", defNam);
                if (thang < 1 || thang > 12) thang = defThang;
                if (nam < 2000) nam = defNam;

                var db = new DatabaseHelper();
                List<PayrollSummaryDto> list = db.TinhLuongTatCa(thang, nam, forceRecalculate: true);
                for (int i = 0; i < list.Count; i++)
                {
                    list[i] = db.LuuBangLuong(list[i], isAutoClosed: false);
                }

                Log("OK", $"Admin đã chốt bảng lương toàn công ty kỳ {thang:00}/{nam} ({list.Count} nhân viên).");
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

        private static bool LayBool(RequestPacket request, string propName, bool defaultValue)
        {
            if (request.Data is not JsonElement data || data.ValueKind != JsonValueKind.Object)
                return defaultValue;

            foreach (JsonProperty p in data.EnumerateObject())
            {
                if (string.Equals(p.Name, propName, StringComparison.OrdinalIgnoreCase))
                {
                    if (p.Value.ValueKind == JsonValueKind.True) return true;
                    if (p.Value.ValueKind == JsonValueKind.False) return false;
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
