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
        public const string GetEmployees = "GET_EMPLOYEES";
        public const string UpdateEmployee = "UPDATE_EMPLOYEE";
        public const string ResetPassword = "RESET_PASSWORD";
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
        public string SessionToken { get; set; } = string.Empty;
    }

    public class RegisterRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string MatKhau { get; set; } = string.Empty;
        public decimal MucLuong { get; set; } = 8_000_000m;
    }

    public class ChangePasswordRequestData
    {
        public string MatKhauCu { get; set; } = string.Empty;
        public string MatKhauMoi { get; set; } = string.Empty;
    }

    public class ForgotPasswordRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string MatKhauMoi { get; set; } = string.Empty;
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
        public decimal MucLuongCoBan { get; set; }
        public int SoNgayCongChuan { get; set; } = 26;
        public int SoNgayCong { get; set; }
        public int SoNgayChuaCheckOut { get; set; }
        public decimal TongGioLam { get; set; }
        public int SoLanDiMuon { get; set; }
        public decimal GioTangCa { get; set; }
        public decimal DonGiaNgay { get; set; }
        public decimal DonGiaGio { get; set; }
        public decimal LuongNgayCong { get; set; }
        public decimal TienTangCa { get; set; }
        public decimal TienPhatDiMuon { get; set; }
        public decimal ThucLinh { get; set; }
        public bool DaChotLuong { get; set; }
        public string? NgayTinhLuong { get; set; }
    }

    public class EmployeeDto
    {
        public string MaNV { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string ChucVu { get; set; } = "NhanVien";
        public decimal MucLuong { get; set; }
    }

    public class UpdateEmployeeRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public string ChucVu { get; set; } = "NhanVien";
        public decimal MucLuong { get; set; }
    }

    public class ResetPasswordRequestData
    {
        public string MaNV { get; set; } = string.Empty;
        public string MatKhauMoi { get; set; } = string.Empty;
    }
}
