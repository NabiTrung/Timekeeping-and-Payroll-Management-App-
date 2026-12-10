using System;
using System.Collections.Generic;
using QuanLyChamCong.Models;

namespace QuanLyChamCong.Services
{
    public sealed class AttendanceCalcInput
    {
        public DateTime NgayChamCong { get; init; }
        public DateTime? GioVao { get; init; }
        public DateTime? GioRa { get; init; }
        public string TrangThai { get; init; } = string.Empty;
        public decimal ShiftStandardHours { get; init; } = PayrollCalculator.DefaultShiftHours;
    }

    /// <summary>
    /// Bộ máy tính lương tự động từ trường NhanVien.MucLuong và dữ liệu chấm công theo tháng.
    /// </summary>
    public static class PayrollCalculator
    {
        public const int StandardWorkDaysPerMonth = 26;
        public const decimal DefaultShiftHours = 8.0m;
        public const decimal LatePenaltyPerOccurrence = 50_000m;
        public const decimal OvertimeMultiplier = 1.5m;

        public static decimal ComputeShiftStandardHours(TimeSpan start, TimeSpan end)
        {
            double totalHours = (end - start).TotalHours;
            if (totalHours <= 0)
                return DefaultShiftHours;

            // Ca nguyên ngày (>= 9 tiếng, ví dụ 08:00 - 17:00) trừ 1 giờ nghỉ trưa -> 8 giờ làm chuẩn.
            if (totalHours >= 9.0)
                totalHours -= 1.0;

            return Math.Round((decimal)totalHours, 2, MidpointRounding.AwayFromZero);
        }

        public static PayrollSummaryDto CalculateMonthlyPayroll(
            EmployeeDto employee,
            int thang,
            int nam,
            IEnumerable<AttendanceCalcInput> records,
            bool daChotLuong = false,
            string? ngayTinhLuong = null)
        {
            int soNgayCong = 0;
            int soNgayChuaCheckOut = 0;
            decimal tongGioLam = 0m;
            int soLanDiMuon = 0;
            decimal gioTangCa = 0m;

            foreach (AttendanceCalcInput rec in records)
            {
                if (rec.NgayChamCong.Month != thang || rec.NgayChamCong.Year != nam)
                    continue;

                if (string.Equals(rec.TrangThai, "DiMuon", StringComparison.OrdinalIgnoreCase))
                {
                    soLanDiMuon++;
                }

                if (rec.GioVao.HasValue && rec.GioRa.HasValue && rec.GioRa.Value >= rec.GioVao.Value)
                {
                    soNgayCong++;

                    decimal hours = Math.Round(
                        (decimal)(rec.GioRa.Value - rec.GioVao.Value).TotalHours,
                        2,
                        MidpointRounding.AwayFromZero);

                    tongGioLam += hours;

                    decimal shiftStd = rec.ShiftStandardHours > 0m
                        ? rec.ShiftStandardHours
                        : DefaultShiftHours;

                    if (hours > shiftStd)
                    {
                        gioTangCa += hours - shiftStd;
                    }
                }
                else if (rec.GioVao.HasValue && !rec.GioRa.HasValue)
                {
                    soNgayChuaCheckOut++;
                }
            }

            tongGioLam = Math.Round(tongGioLam, 2, MidpointRounding.AwayFromZero);
            gioTangCa = Math.Round(gioTangCa, 2, MidpointRounding.AwayFromZero);

            decimal mucLuong = Math.Max(0m, employee.MucLuong);
            decimal donGiaNgay = Math.Round(mucLuong / StandardWorkDaysPerMonth, 0, MidpointRounding.AwayFromZero);
            decimal donGiaGio = Math.Round(donGiaNgay / DefaultShiftHours, 0, MidpointRounding.AwayFromZero);

            decimal luongNgayCong = Math.Round(
                (mucLuong / StandardWorkDaysPerMonth) * soNgayCong,
                0,
                MidpointRounding.AwayFromZero);

            decimal tienTangCa = Math.Round(
                gioTangCa * (mucLuong / StandardWorkDaysPerMonth / DefaultShiftHours) * OvertimeMultiplier,
                0,
                MidpointRounding.AwayFromZero);

            decimal tienPhatDiMuon = soLanDiMuon * LatePenaltyPerOccurrence;
            decimal thucLinh = Math.Max(0m, luongNgayCong + tienTangCa - tienPhatDiMuon);

            return new PayrollSummaryDto
            {
                MaNV = employee.MaNV,
                TenNV = employee.Ten,
                ChucVu = employee.ChucVu,
                Thang = thang,
                Nam = nam,
                MucLuongCoBan = mucLuong,
                SoNgayCongChuan = StandardWorkDaysPerMonth,
                SoNgayCong = soNgayCong,
                SoNgayChuaCheckOut = soNgayChuaCheckOut,
                TongGioLam = tongGioLam,
                SoLanDiMuon = soLanDiMuon,
                GioTangCa = gioTangCa,
                DonGiaNgay = donGiaNgay,
                DonGiaGio = donGiaGio,
                LuongNgayCong = luongNgayCong,
                TienTangCa = tienTangCa,
                TienPhatDiMuon = tienPhatDiMuon,
                ThucLinh = thucLinh,
                DaChotLuong = daChotLuong,
                NgayTinhLuong = ngayTinhLuong
            };
        }
    }
}
