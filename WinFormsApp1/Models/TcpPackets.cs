using System;
using System.Collections.Generic;
using System.Text.Json;

namespace QuanLyChamCong.Models
{
    public static class TcpActions
    {
        public const string Ping = "PING";
        public const string Login = "LOGIN";
        public const string Register = "REGISTER";
        public const string Logout = "LOGOUT";
        public const string ChangePassword = "CHANGE_PASSWORD";
        public const string ForgotPassword = "FORGOT_PASSWORD";
        public const string GetShifts = "GET_SHIFTS";
        public const string GetTodayStatus = "GET_TODAY_STATUS";
        public const string CheckIn = "CHECKIN";
        public const string CheckOut = "CHECKOUT";
        public const string GetHistory = "GET_HISTORY";
        public const string HistoryLegacy = "HISTORY";
        public const string GetPayroll = "GET_PAYROLL";
        public const string SavePayroll = "SAVE_PAYROLL";
        public const string GetPayrollHistory = "GET_PAYROLL_HISTORY";
        public const string GetEmployees = "GET_EMPLOYEES";
        public const string UpdateEmployee = "UPDATE_EMPLOYEE";
        public const string DeleteEmployee = "DELETE_EMPLOYEE";
        public const string ResetPassword = "RESET_PASSWORD";
        public const string GetPasswordResetLogs = "GET_PASSWORD_RESET_LOGS";
        public const string ReviewPasswordReset = "REVIEW_PASSWORD_RESET";
        public const string GetMyLeaveData = "GET_MY_LEAVE_DATA";
        public const string CreateLeaveRequest = "CREATE_LEAVE_REQUEST";
        public const string GetAllLeaveRequests = "GET_ALL_LEAVE_REQUESTS";
        public const string ReviewLeaveRequest = "REVIEW_LEAVE_REQUEST";
        public const string CreateOvertime = "CREATE_OVERTIME";
        public const string GetMyOvertime = "GET_MY_OVERTIME";
        public const string GetAllOvertime = "GET_ALL_OVERTIME";
        public const string DeleteOvertime = "DELETE_OVERTIME";
        public const string EditAttendance = "EDIT_ATTENDANCE";
        public const string GetMyAttendanceEditLogs = "GET_MY_ATTENDANCE_EDIT_LOGS";
        public const string GetAllAttendanceEditLogs = "GET_ALL_ATTENDANCE_EDIT_LOGS";
        public const string GetAllAttendance = "GET_ALL_ATTENDANCE";
        public const string GetAllPayroll = "GET_ALL_PAYROLL";
        public const string SaveAllPayroll = "SAVE_ALL_PAYROLL";
    }

    public static class TcpErrorCodes
    {
        public const string ConnectionFailed = "ERR_CONNECTION_FAILED";
        public const string Timeout = "ERR_TIMEOUT";
        public const string Cancelled = "ERR_CANCELLED";
        public const string ServerDisconnected = "ERR_SERVER_DISCONNECTED";
        public const string InvalidResponse = "ERR_INVALID_RESPONSE";
        public const string RequestIdMismatch = "ERR_REQUEST_ID_MISMATCH";
        public const string ClientError = "ERR_CLIENT_ERROR";
    }

    public class RequestPacket
    {
        public string RequestId { get; set; } = Guid.NewGuid().ToString("N");
        public string Action { get; set; } = string.Empty;
        public string? SessionToken { get; set; }
        public string? MaNV { get; set; }
        public object? Data { get; set; }
    }

    public class ResponsePacket
    {
        private static readonly JsonSerializerOptions DefaultDeserializeOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public string RequestId { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string ErrorCode { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public JsonElement? Data { get; set; }

        public string FormatErrorDisplay(string fallbackMessage = "Thao tác thất bại.")
        {
            string message = string.IsNullOrWhiteSpace(Message) ? fallbackMessage : Message;
            if (!string.IsNullOrWhiteSpace(ErrorCode) &&
                !string.Equals(ErrorCode, "NONE", StringComparison.OrdinalIgnoreCase))
            {
                return $"[{ErrorCode}] {message}";
            }

            return message;
        }

        public T? DeserializeData<T>(JsonSerializerOptions? options = null)
        {
            if (!Data.HasValue ||
                Data.Value.ValueKind == JsonValueKind.Null ||
                Data.Value.ValueKind == JsonValueKind.Undefined)
            {
                return default;
            }

            return Data.Value.Deserialize<T>(options ?? DefaultDeserializeOptions);
        }
    }

    public class LoginRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string MatKhau { get; set; } = string.Empty;
    }

    public class LoginResponseData
    {
        public string MaNV { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string? TenNV { get; set; }
        public string ChucVu { get; set; } = "NhanVien";
        public decimal MucLuong { get; set; }
        public int SoNgayCongChuan { get; set; } = 26;
        public decimal SoNgayPhepConLai { get; set; } = 1.0m;
        public bool MustChangePassword { get; set; }
        public string SessionToken { get; set; } = string.Empty;
    }

    public class RegisterRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string MatKhau { get; set; } = string.Empty;
        public string ChucVu { get; set; } = "NhanVien";
        public decimal MucLuong { get; set; } = 8_000_000m;
        public int SoNgayCongChuan { get; set; } = 26;
    }

    public class ChangePasswordRequestData
    {
        public string MatKhauCu { get; set; } = string.Empty;
        public string MatKhauMoi { get; set; } = string.Empty;
    }

    public class ForgotPasswordRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string? ThongTinLienHe { get; set; }
        public string? LyDo { get; set; }
    }

    public class ShiftDto
    {
        public string MaCa { get; set; } = string.Empty;
        public string TenCa { get; set; } = string.Empty;
        public string GioBatDau { get; set; } = string.Empty;
        public string GioKetThuc { get; set; } = string.Empty;
        public decimal SoGioChuan { get; set; } = 8.0m;

        public override string ToString() => $"{TenCa} ({GioBatDau} - {GioKetThuc})";
    }

    public class CheckInRequestData
    {
        public string MaCa { get; set; } = "HC";
        public string? ImagePath { get; set; }
        public string? ImageBase64 { get; set; }
    }

    public class CheckInResponseData
    {
        public string NgayChamCong { get; set; } = string.Empty;
        public string GioVao { get; set; } = string.Empty;
        public string MaCa { get; set; } = "HC";
        public string TenCa { get; set; } = string.Empty;
        public string TrangThai { get; set; } = string.Empty;
        public string IP { get; set; } = string.Empty;
        public string? AnhCheckIn { get; set; }
    }

    public class CheckOutResponseData
    {
        public string NgayChamCong { get; set; } = string.Empty;
        public string GioVao { get; set; } = string.Empty;
        public string GioRa { get; set; } = string.Empty;
        public decimal SoGioLam { get; set; }
        public string TrangThai { get; set; } = string.Empty;
    }

    public class TodayStatusDto
    {
        public bool DaCheckIn { get; set; }
        public bool DaCheckOut { get; set; }
        public string? GioVao { get; set; }
        public string? GioRa { get; set; }
        public string? MaCa { get; set; }
        public string? TenCa { get; set; }
        public string? TrangThai { get; set; }
        public string? AnhCheckIn { get; set; }
    }

    public class HistoryRequestData
    {
        public int Thang { get; set; }
        public int Nam { get; set; }
    }

    public class HistoryItemDto
    {
        public int Id { get; set; }
        public string MaNV { get; set; } = string.Empty;
        public string TenNV { get; set; } = string.Empty;
        public string NgayChamCong { get; set; } = string.Empty;
        public string GioVao { get; set; } = string.Empty;
        public string GioRa { get; set; } = string.Empty;
        public decimal SoGioLam { get; set; }
        public string IP { get; set; } = string.Empty;
        public string MaCa { get; set; } = string.Empty;
        public string TenCa { get; set; } = string.Empty;
        public string TrangThai { get; set; } = string.Empty;
        public string? AnhCheckIn { get; set; }
    }

    public class DailyEarningsDto
    {
        public string Ngay { get; set; } = string.Empty;
        public bool DaCheckIn { get; set; }
        public bool DaCheckOut { get; set; }
        public string? GioVao { get; set; }
        public string? GioRa { get; set; }
        public string TrangThai { get; set; } = string.Empty;
        public string? MoTaNghiPhep { get; set; }
        public decimal SoCongHomNay { get; set; }
        public int PhutDiMuon { get; set; }
        public int PhutVeSom { get; set; }
        public decimal GioTangCa { get; set; }
        public decimal LuongCoBanHomNay { get; set; }
        public decimal TienTangCaHomNay { get; set; }
        public decimal TienTruDiMuonVeSom { get; set; }
        public decimal ThucNhanHomNay { get; set; }
    }

    public class PayrollRequestData
    {
        public string? MaNV { get; set; }
        public int Thang { get; set; }
        public int Nam { get; set; }
    }

    public class PayrollSummaryDto
    {
        public string MaNV { get; set; } = string.Empty;
        public string TenNV { get; set; } = string.Empty;
        public string ChucVu { get; set; } = "NhanVien";
        public int Thang { get; set; }
        public int Nam { get; set; }
        public string TuNgay { get; set; } = string.Empty;
        public string DenNgay { get; set; } = string.Empty;
        public string KyLuongLabel { get; set; } = string.Empty;
        public decimal MucLuongCoBan { get; set; }
        public int SoNgayCongChuan { get; set; } = 26;
        public decimal SoNgayCongLamViec { get; set; }
        public decimal SoNgayNghiCoLuong { get; set; }
        public decimal SoNgayNghiKhongLuong { get; set; }
        public decimal SoNgayCong { get; set; }
        public int SoNgayChuaCheckOut { get; set; }
        public decimal TongGioLam { get; set; }
        public int SoLanDiMuon { get; set; }
        public int TongPhutDiMuonVeSom { get; set; }
        public decimal GioTangCa { get; set; }
        public decimal DonGiaNgay { get; set; }
        public decimal DonGiaGio { get; set; }
        public decimal LuongNgayCong { get; set; }
        public decimal TienTangCa { get; set; }
        public decimal TienPhatDiMuon { get; set; }
        public decimal ThucLinh { get; set; }
        public bool DaChotLuong { get; set; }
        public bool IsAutoClosed { get; set; }
        public string? NgayTinhLuong { get; set; }
        public DailyEarningsDto? HomNay { get; set; }
    }

    public class EmployeeDto
    {
        public string MaNV { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string ChucVu { get; set; } = "NhanVien";
        public decimal MucLuong { get; set; }
        public int SoNgayCongChuan { get; set; } = 26;
        public decimal SoNgayPhepConLai { get; set; } = 1.0m;
        public bool MustChangePassword { get; set; }
    }

    public class UpdateEmployeeRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string ChucVu { get; set; } = "NhanVien";
        public decimal MucLuong { get; set; }
        public int SoNgayCongChuan { get; set; } = 26;
        public decimal SoNgayPhepConLai { get; set; } = 1.0m;
    }

    public class ResetPasswordRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string MatKhauMoi { get; set; } = string.Empty;
    }

    public class PasswordResetLogDto
    {
        public int ID { get; set; }
        public string MaNV { get; set; } = string.Empty;
        public string TenNV { get; set; } = string.Empty;
        public string? ThongTinLienHe { get; set; }
        public string? LyDo { get; set; }
        public string TrangThai { get; set; } = "ChoDuyet";
        public string? MatKhauTam { get; set; }
        public string? NguoiDuyet { get; set; }
        public string? LyDoTuChoi { get; set; }
        public string NgayTao { get; set; } = string.Empty;
        public string? NgayDuyet { get; set; }
    }

    public class ReviewPasswordResetRequestData
    {
        public int Id { get; set; }
        public bool Approve { get; set; }
        public string? MatKhauTam { get; set; }
        public string? LyDoTuChoi { get; set; }
    }

    public class LeaveRequestDto
    {
        public int ID { get; set; }
        public string MaNV { get; set; } = string.Empty;
        public string TenNV { get; set; } = string.Empty;
        public decimal SoNgayPhepConLai { get; set; }
        public string NgayNghi { get; set; } = string.Empty;
        public string ThoiLuong { get; set; } = "CaNgay";
        public decimal SoNgay { get; set; } = 1.0m;
        public string LoaiNghi { get; set; } = "CoLuong";
        public string LyDo { get; set; } = string.Empty;
        public string TrangThai { get; set; } = "ChoDuyet";
        public string? NguoiDuyet { get; set; }
        public string? LyDoTuChoi { get; set; }
        public string NgayTao { get; set; } = string.Empty;
        public string? NgayDuyet { get; set; }
    }

    public class MyLeaveDataResponseDto
    {
        public decimal SoNgayPhepConLai { get; set; }
        public string? ThangCongPhepGanNhat { get; set; }
        public List<LeaveRequestDto> DanhSachDon { get; set; } = new();
    }

    public class CreateLeaveRequestData
    {
        public string NgayNghi { get; set; } = string.Empty;
        public string ThoiLuong { get; set; } = "CaNgay";
        public string LoaiNghi { get; set; } = "CoLuong";
        public string LyDo { get; set; } = string.Empty;
    }

    public class ReviewLeaveRequestData
    {
        public int Id { get; set; }
        public bool Approve { get; set; }
        public string? LyDoTuChoi { get; set; }
    }

    public class OvertimeDto
    {
        public int ID { get; set; }
        public string MaNV { get; set; } = string.Empty;
        public string TenNV { get; set; } = string.Empty;
        public string NgayTangCa { get; set; } = string.Empty;
        public string? TuGio { get; set; }
        public string? DenGio { get; set; }
        public decimal SoGio { get; set; }
        public decimal HeSoLuong { get; set; } = 1.5m;
        public string? GhiChu { get; set; }
        public string NguoiTao { get; set; } = string.Empty;
        public string NgayTao { get; set; } = string.Empty;
    }

    public class CreateOvertimeRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string NgayTangCa { get; set; } = string.Empty;
        public string? TuGio { get; set; }
        public string? DenGio { get; set; }
        public decimal SoGio { get; set; }
        public decimal HeSoLuong { get; set; } = 1.5m;
        public string? GhiChu { get; set; }
    }

    public class EditAttendanceRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string NgayChamCong { get; set; } = string.Empty;
        public string? GioVao { get; set; }
        public string? GioRa { get; set; }
        public string MaCa { get; set; } = "HC";
        public string TrangThai { get; set; } = "DungGio";
        public string LyDo { get; set; } = string.Empty;
    }

    public class AttendanceEditLogDto
    {
        public int ID { get; set; }
        public string MaNV { get; set; } = string.Empty;
        public string TenNV { get; set; } = string.Empty;
        public string NgayChamCong { get; set; } = string.Empty;
        public string GioVaoCu { get; set; } = string.Empty;
        public string GioRaCu { get; set; } = string.Empty;
        public string TrangThaiCu { get; set; } = string.Empty;
        public string GioVaoMoi { get; set; } = string.Empty;
        public string GioRaMoi { get; set; } = string.Empty;
        public string TrangThaiMoi { get; set; } = string.Empty;
        public string NguoiSua { get; set; } = string.Empty;
        public string ThoiGianSua { get; set; } = string.Empty;
        public string LyDo { get; set; } = string.Empty;
    }
}
