using System;
using System.Collections.Generic;
using System.Linq;
using QuanLyChamCong.Models;

namespace QuanLyChamCong.Services
{
    public sealed class AttendanceCalcInput
    {
        public DateTime NgayChamCong { get; init; }
        public DateTime? GioVao { get; init; }
        public DateTime? GioRa { get; init; }
        public string TrangThai { get; init; } = string.Empty;
        public TimeSpan ShiftStart { get; init; } = new TimeSpan(8, 0, 0);
        public TimeSpan ShiftEnd { get; init; } = new TimeSpan(17, 0, 0);
        public decimal ShiftStandardHours { get; init; } = PayrollCalculator.DefaultShiftHours;
    }

    public sealed class LeaveCalcInput
    {
        public DateTime NgayNghi { get; init; }
        public string ThoiLuong { get; init; } = "CaNgay";
        public decimal SoNgay { get; init; } = 1.0m;
        public string LoaiNghi { get; init; } = "CoLuong";
    }

    public sealed class OvertimeCalcInput
    {
        public DateTime NgayTangCa { get; init; }
        public decimal SoGio { get; init; }
        public decimal HeSoLuong { get; init; } = PayrollCalculator.DefaultOvertimeMultiplier;
    }

    /// <summary>
    /// Bộ máy tính lương theo ngày công (chuẩn 08:00-17:00 = 8h làm việc, trừ 1h nghỉ trưa),
    /// hỗ trợ phép năm có lương/không lương, tăng ca (OT), trừ phút đi muộn/về sớm và chu kỳ chốt ngày 25 (26/MM-1 -> 25/MM).
    /// </summary>
    public static class PayrollCalculator
    {
        public const int StandardWorkDaysPerMonth = 26;
        public const int PayrollCloseDay = 25;
        public const decimal DefaultShiftHours = 8.0m;
        public const decimal DefaultOvertimeMultiplier = 1.5m;

        private static readonly TimeSpan StandardStart = new(8, 0, 0);
        private static readonly TimeSpan StandardLunchStart = new(12, 0, 0);
        private static readonly TimeSpan StandardLunchEnd = new(13, 0, 0);
        private static readonly TimeSpan StandardEnd = new(17, 0, 0);

        public static (DateTime StartDate, DateTime EndDate) GetPayrollCycleDates(int thang, int nam)
        {
            int safeMonth = Math.Clamp(thang, 1, 12);
            int safeYear = Math.Clamp(nam, 2000, 2100);
            var endDate = new DateTime(safeYear, safeMonth, PayrollCloseDay);
            DateTime startDate = endDate.AddMonths(-1).AddDays(1);
            return (startDate, endDate);
        }

        public static (int Thang, int Nam) GetCurrentPayrollPeriod(DateTime referenceDate)
        {
            if (referenceDate.Day <= PayrollCloseDay)
                return (referenceDate.Month, referenceDate.Year);

            DateTime next = new DateTime(referenceDate.Year, referenceDate.Month, 1).AddMonths(1);
            return (next.Month, next.Year);
        }

        public static bool ShouldAutoClosePeriod(int thang, int nam, DateTime referenceDate)
        {
            (_, DateTime endDate) = GetPayrollCycleDates(thang, nam);
            return referenceDate.Date >= endDate.Date;
        }

        public static string FormatCycleLabel(int thang, int nam)
        {
            (DateTime start, DateTime end) = GetPayrollCycleDates(thang, nam);
            return $"Kỳ {thang:00}/{nam} ({start:dd/MM} → {end:dd/MM})";
        }

        public static decimal ComputeShiftStandardHours(TimeSpan start, TimeSpan end)
        {
            double totalHours = (end - start).TotalHours;
            if (totalHours <= 0)
                return DefaultShiftHours;

            if (totalHours >= 9.0)
                totalHours -= 1.0;

            return Math.Round((decimal)totalHours, 2, MidpointRounding.AwayFromZero);
        }

        public static decimal ComputeNetWorkedHours(DateTime gioVao, DateTime gioRa, bool deductLunchBreak)
        {
            if (gioRa <= gioVao)
                return 0m;

            double totalHours = (gioRa - gioVao).TotalHours;
            if (deductLunchBreak)
            {
                TimeSpan overlapStart = gioVao.TimeOfDay > StandardLunchStart ? gioVao.TimeOfDay : StandardLunchStart;
                TimeSpan overlapEnd = gioRa.TimeOfDay < StandardLunchEnd ? gioRa.TimeOfDay : StandardLunchEnd;
                if (overlapEnd > overlapStart)
                    totalHours -= (overlapEnd - overlapStart).TotalHours;
            }

            return Math.Max(0m, Math.Round((decimal)totalHours, 2, MidpointRounding.AwayFromZero));
        }

        public static string DetermineAttendanceStatus(
            TimeSpan checkInTime,
            TimeSpan? checkOutTime,
            TimeSpan shiftStart,
            TimeSpan shiftEnd,
            LeaveCalcInput? approvedLeave)
        {
            GetExpectedWindow(shiftStart, shiftEnd, approvedLeave, out TimeSpan expectedStart, out TimeSpan expectedEnd, out _, out bool isFullDayLeave);
            if (isFullDayLeave)
                return "DungGio";

            bool late = checkInTime > expectedStart;
            if (!checkOutTime.HasValue)
                return late ? "DiMuon" : "DungGio";

            bool early = checkOutTime.Value < expectedEnd;
            if (late && early) return "DiMuonVeSom";
            if (late) return "DiMuon";
            if (early) return "VeSom";
            return "DungGio";
        }

        private static void GetExpectedWindow(
            TimeSpan shiftStart,
            TimeSpan shiftEnd,
            LeaveCalcInput? approvedLeave,
            out TimeSpan expectedStart,
            out TimeSpan expectedEnd,
            out decimal expectedHours,
            out bool isFullDayLeave)
        {
            if (approvedLeave != null)
            {
                if (string.Equals(approvedLeave.ThoiLuong, "CaNgay", StringComparison.OrdinalIgnoreCase))
                {
                    expectedStart = shiftStart;
                    expectedEnd = shiftEnd;
                    expectedHours = 0m;
                    isFullDayLeave = true;
                    return;
                }

                if (string.Equals(approvedLeave.ThoiLuong, "NuaNgaySang", StringComparison.OrdinalIgnoreCase))
                {
                    expectedStart = StandardLunchEnd; // 13:00
                    expectedEnd = StandardEnd;        // 17:00
                    expectedHours = 4.0m;
                    isFullDayLeave = false;
                    return;
                }

                if (string.Equals(approvedLeave.ThoiLuong, "NuaNgayChieu", StringComparison.OrdinalIgnoreCase))
                {
                    expectedStart = StandardStart;      // 08:00
                    expectedEnd = StandardLunchStart; // 12:00
                    expectedHours = 4.0m;
                    isFullDayLeave = false;
                    return;
                }
            }

            expectedStart = shiftStart;
            expectedEnd = shiftEnd;
            expectedHours = ComputeShiftStandardHours(shiftStart, shiftEnd);
            isFullDayLeave = false;
        }

        public static DailyEarningsDto CalculateDayBreakdown(
            DateTime day,
            decimal exactDailyRate,
            decimal exactHourlyRate,
            AttendanceCalcInput? att,
            LeaveCalcInput? approvedLeave,
            IReadOnlyList<OvertimeCalcInput> dayOts,
            out decimal workCredit,
            out decimal paidLeaveCredit,
            out decimal unpaidLeaveCredit,
            out decimal workedHours,
            out bool isLate,
            out bool isUncheckedOut)
        {
            workCredit = 0m;
            paidLeaveCredit = 0m;
            unpaidLeaveCredit = 0m;
            workedHours = 0m;
            isLate = false;
            isUncheckedOut = false;

            string? moTaNghi = null;
            if (approvedLeave != null)
            {
                bool isPaid = string.Equals(approvedLeave.LoaiNghi, "CoLuong", StringComparison.OrdinalIgnoreCase);
                string tlLabel = approvedLeave.ThoiLuong switch
                {
                    "NuaNgaySang" => "Nửa ngày (Sáng)",
                    "NuaNgayChieu" => "Nửa ngày (Chiều)",
                    _ => "Cả ngày"
                };
                moTaNghi = $"{tlLabel} — {(isPaid ? "Có lương" : "Không lương")}";

                if (isPaid)
                    paidLeaveCredit = approvedLeave.SoNgay;
                else
                    unpaidLeaveCredit = approvedLeave.SoNgay;
            }

            TimeSpan baseStart = att?.ShiftStart ?? StandardStart;
            TimeSpan baseEnd = att?.ShiftEnd ?? StandardEnd;
            GetExpectedWindow(baseStart, baseEnd, approvedLeave, out TimeSpan expectedStart, out TimeSpan expectedEnd, out decimal expectedHours, out bool isFullDayLeave);

            int phutDiMuon = 0;
            int phutVeSom = 0;
            decimal tienTru = 0m;

            bool daCheckIn = att?.GioVao.HasValue ?? false;
            bool daCheckOut = att?.GioRa.HasValue ?? false;
            string trangThai = att?.TrangThai ?? (isFullDayLeave ? "Nghỉ phép" : "Chưa chấm công");

            if (!isFullDayLeave && att != null && att.GioVao.HasValue)
            {
                if (att.GioVao.Value.TimeOfDay > expectedStart)
                {
                    phutDiMuon = (int)Math.Ceiling((att.GioVao.Value.TimeOfDay - expectedStart).TotalMinutes);
                    isLate = true;
                }

                if (att.GioRa.HasValue && att.GioRa.Value >= att.GioVao.Value)
                {
                    bool deductLunch = approvedLeave == null && (baseEnd - baseStart).TotalHours >= 9.0;
                    workedHours = ComputeNetWorkedHours(att.GioVao.Value, att.GioRa.Value, deductLunch);

                    if (att.GioRa.Value.TimeOfDay < expectedEnd)
                        phutVeSom = (int)Math.Ceiling((expectedEnd - att.GioRa.Value.TimeOfDay).TotalMinutes);

                    decimal maxDayWorkCredit = approvedLeave != null ? 0.5m : 1.0m;
                    decimal ratio = expectedHours > 0m ? Math.Min(1.0m, workedHours / expectedHours) : 1.0m;
                    workCredit = approvedLeave != null ? maxDayWorkCredit : (ratio >= 0.99m ? 1.0m : maxDayWorkCredit);
                    // Quy chuẩn: Check-in & Check-out đủ ca trong ngày được ghi nhận công phần ca làm, trừ tiền theo số phút muộn/về sớm
                    workCredit = maxDayWorkCredit;

                    int maxMinutes = (int)Math.Round(expectedHours * 60m);
                    int cappedDeductMinutes = Math.Min(phutDiMuon + phutVeSom, Math.Max(0, maxMinutes));
                    tienTru = Math.Round((cappedDeductMinutes / 60m) * exactHourlyRate, 0, MidpointRounding.AwayFromZero);
                }
                else
                {
                    isUncheckedOut = true;
                }
            }

            decimal gioOt = 0m;
            decimal tienOt = 0m;
            if (dayOts != null)
            {
                foreach (OvertimeCalcInput ot in dayOts)
                {
                    if (ot.SoGio <= 0m) continue;
                    gioOt += ot.SoGio;
                    tienOt += Math.Round(ot.SoGio * exactHourlyRate * ot.HeSoLuong, 0, MidpointRounding.AwayFromZero);
                }
            }
            gioOt = Math.Round(gioOt, 2, MidpointRounding.AwayFromZero);

            decimal totalDayCredit = Math.Min(1.0m, workCredit + paidLeaveCredit);
            decimal luongCoBanHomNay = Math.Round(exactDailyRate * totalDayCredit, 0, MidpointRounding.AwayFromZero);
            decimal thucNhanHomNay = Math.Max(0m, luongCoBanHomNay + tienOt - tienTru);

            return new DailyEarningsDto
            {
                Ngay = day.ToString("yyyy-MM-dd"),
                DaCheckIn = daCheckIn,
                DaCheckOut = daCheckOut,
                GioVao = att?.GioVao?.ToString("HH:mm:ss"),
                GioRa = att?.GioRa?.ToString("HH:mm:ss"),
                TrangThai = trangThai,
                MoTaNghiPhep = moTaNghi,
                SoCongHomNay = totalDayCredit,
                PhutDiMuon = phutDiMuon,
                PhutVeSom = phutVeSom,
                GioTangCa = gioOt,
                LuongCoBanHomNay = luongCoBanHomNay,
                TienTangCaHomNay = tienOt,
                TienTruDiMuonVeSom = tienTru,
                ThucNhanHomNay = thucNhanHomNay
            };
        }

        public static PayrollSummaryDto CalculateMonthlyPayroll(
            EmployeeDto employee,
            int thang,
            int nam,
            IEnumerable<AttendanceCalcInput> attendances,
            IEnumerable<LeaveCalcInput> approvedLeaves,
            IEnumerable<OvertimeCalcInput> overtimes,
            DateTime referenceDate,
            bool daChotLuong = false,
            string? ngayTinhLuong = null,
            bool isAutoClosed = false)
        {
            (DateTime startDate, DateTime endDate) = GetPayrollCycleDates(thang, nam);
            int stdDays = employee.SoNgayCongChuan > 0 ? employee.SoNgayCongChuan : StandardWorkDaysPerMonth;

            decimal mucLuong = Math.Max(0m, employee.MucLuong);
            decimal exactDailyRate = mucLuong / stdDays;
            decimal exactHourlyRate = exactDailyRate / DefaultShiftHours;
            decimal donGiaNgay = Math.Round(exactDailyRate, 0, MidpointRounding.AwayFromZero);
            decimal donGiaGio = Math.Round(exactHourlyRate, 0, MidpointRounding.AwayFromZero);

            var attByDate = attendances
                .GroupBy(a => a.NgayChamCong.Date)
                .ToDictionary(g => g.Key, g => g.First());

            var leaveByDate = approvedLeaves
                .GroupBy(l => l.NgayNghi.Date)
                .ToDictionary(g => g.Key, g => g.First());

            var otByDate = overtimes
                .GroupBy(o => o.NgayTangCa.Date)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<OvertimeCalcInput>)g.ToList());

            var allCycleDates = new HashSet<DateTime>();
            foreach (DateTime d in attByDate.Keys)
                if (d >= startDate && d <= endDate) allCycleDates.Add(d);
            foreach (DateTime d in leaveByDate.Keys)
                if (d >= startDate && d <= endDate) allCycleDates.Add(d);
            foreach (DateTime d in otByDate.Keys)
                if (d >= startDate && d <= endDate) allCycleDates.Add(d);

            decimal totalWorkCredit = 0m;
            decimal totalPaidLeave = 0m;
            decimal totalUnpaidLeave = 0m;
            decimal totalHours = 0m;
            decimal totalOtHours = 0m;
            decimal totalOtMoney = 0m;
            decimal totalDeductionMoney = 0m;
            int totalLateOccurrences = 0;
            int totalLateEarlyMinutes = 0;
            int totalUncheckedOut = 0;

            DailyEarningsDto? homNay = null;
            DateTime todayDate = referenceDate.Date;

            foreach (DateTime day in allCycleDates.OrderBy(d => d))
            {
                attByDate.TryGetValue(day, out AttendanceCalcInput? att);
                leaveByDate.TryGetValue(day, out LeaveCalcInput? lv);
                otByDate.TryGetValue(day, out IReadOnlyList<OvertimeCalcInput>? dayOts);

                DailyEarningsDto daily = CalculateDayBreakdown(
                    day,
                    exactDailyRate,
                    exactHourlyRate,
                    att,
                    lv,
                    dayOts ?? Array.Empty<OvertimeCalcInput>(),
                    out decimal wCredit,
                    out decimal pLeave,
                    out decimal uLeave,
                    out decimal hrs,
                    out bool isLate,
                    out bool isUnchecked);

                totalWorkCredit += wCredit;
                totalPaidLeave += pLeave;
                totalUnpaidLeave += uLeave;
                totalHours += hrs;
                totalOtHours += daily.GioTangCa;
                totalOtMoney += daily.TienTangCaHomNay;
                totalDeductionMoney += daily.TienTruDiMuonVeSom;
                totalLateEarlyMinutes += daily.PhutDiMuon + daily.PhutVeSom;
                if (isLate) totalLateOccurrences++;
                if (isUnchecked) totalUncheckedOut++;

                if (day == todayDate)
                    homNay = daily;
            }

            if (homNay == null)
            {
                attByDate.TryGetValue(todayDate, out AttendanceCalcInput? attToday);
                leaveByDate.TryGetValue(todayDate, out LeaveCalcInput? lvToday);
                otByDate.TryGetValue(todayDate, out IReadOnlyList<OvertimeCalcInput>? otsToday);

                homNay = CalculateDayBreakdown(
                    todayDate,
                    exactDailyRate,
                    exactHourlyRate,
                    attToday,
                    lvToday,
                    otsToday ?? Array.Empty<OvertimeCalcInput>(),
                    out _, out _, out _, out _, out _, out _);
            }

            decimal totalDaysCredit = totalWorkCredit + totalPaidLeave;
            decimal luongNgayCong = Math.Round(exactDailyRate * totalDaysCredit, 0, MidpointRounding.AwayFromZero);
            decimal thucLinh = Math.Max(0m, luongNgayCong + totalOtMoney - totalDeductionMoney);

            return new PayrollSummaryDto
            {
                MaNV = employee.MaNV,
                TenNV = employee.Ten,
                ChucVu = employee.ChucVu,
                Thang = thang,
                Nam = nam,
                TuNgay = startDate.ToString("yyyy-MM-dd"),
                DenNgay = endDate.ToString("yyyy-MM-dd"),
                KyLuongLabel = FormatCycleLabel(thang, nam),
                MucLuongCoBan = mucLuong,
                SoNgayCongChuan = stdDays,
                SoNgayCongLamViec = Math.Round(totalWorkCredit, 2, MidpointRounding.AwayFromZero),
                SoNgayNghiCoLuong = Math.Round(totalPaidLeave, 2, MidpointRounding.AwayFromZero),
                SoNgayNghiKhongLuong = Math.Round(totalUnpaidLeave, 2, MidpointRounding.AwayFromZero),
                SoNgayCong = Math.Round(totalDaysCredit, 2, MidpointRounding.AwayFromZero),
                SoNgayChuaCheckOut = totalUncheckedOut,
                TongGioLam = Math.Round(totalHours, 2, MidpointRounding.AwayFromZero),
                SoLanDiMuon = totalLateOccurrences,
                TongPhutDiMuonVeSom = totalLateEarlyMinutes,
                GioTangCa = Math.Round(totalOtHours, 2, MidpointRounding.AwayFromZero),
                DonGiaNgay = donGiaNgay,
                DonGiaGio = donGiaGio,
                LuongNgayCong = luongNgayCong,
                TienTangCa = totalOtMoney,
                TienPhatDiMuon = totalDeductionMoney,
                ThucLinh = thucLinh,
                DaChotLuong = daChotLuong,
                IsAutoClosed = isAutoClosed,
                NgayTinhLuong = ngayTinhLuong,
                HomNay = homNay
            };
        }

        public static PayrollSummaryDto CalculateMonthlyPayroll(
            EmployeeDto employee,
            int thang,
            int nam,
            IEnumerable<AttendanceCalcInput> records,
            bool daChotLuong = false,
            string? ngayTinhLuong = null)
        {
            return CalculateMonthlyPayroll(
                employee,
                thang,
                nam,
                records,
                Array.Empty<LeaveCalcInput>(),
                Array.Empty<OvertimeCalcInput>(),
                DateTime.Today,
                daChotLuong,
                ngayTinhLuong,
                false);
        }
    }
}
