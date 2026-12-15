using System;
using System.Collections.Generic;
using System.Globalization;
using ClosedXML.Excel;
using QuanLyChamCong.Models;

namespace QuanLyChamCong.Services
{
    public static class ExcelExportHelper
    {
        public static void ExportEmployeeHistoryAndPayroll(
            string filePath,
            string maNV,
            string tenNV,
            int thang,
            int nam,
            IReadOnlyList<HistoryItemDto> history,
            PayrollSummaryDto? payroll)
        {
            using var workbook = new XLWorkbook();

            // Sheet 1: Lịch sử chấm công
            var ws1 = workbook.Worksheets.Add("LichSuChamCong");
            int colCount = 8;

            ws1.Cell(1, 1).Value = $"LỊCH SỬ CHẤM CÔNG - THÁNG {thang:00}/{nam}";
            ws1.Range(1, 1, 1, colCount).Merge();
            StyleTitleRow(ws1.Range(1, 1, 1, colCount));

            ws1.Cell(2, 1).Value = "Mã nhân viên:";
            ws1.Cell(2, 1).Style.Font.Bold = true;
            ws1.Cell(2, 2).Value = maNV;
            ws1.Cell(2, 3).Value = "Họ tên:";
            ws1.Cell(2, 3).Style.Font.Bold = true;
            ws1.Cell(2, 4).Value = tenNV;

            string[] headers =
            {
                "Ngày chấm công", "Ca làm", "Giờ vào", "Giờ ra",
                "Số giờ làm", "Trạng thái", "Địa chỉ IP", "Ảnh Check-In"
            };

            for (int c = 0; c < headers.Length; c++)
            {
                ws1.Cell(4, c + 1).Value = headers[c];
            }

            StyleTableHeader(ws1.Range(4, 1, 4, colCount));

            int row = 5;
            foreach (HistoryItemDto item in history)
            {
                ws1.Cell(row, 1).Value = item.NgayChamCong;
                ws1.Cell(row, 2).Value = string.IsNullOrWhiteSpace(item.TenCa) ? item.MaCa : item.TenCa;
                ws1.Cell(row, 3).Value = item.GioVao;
                ws1.Cell(row, 4).Value = item.GioRa;
                ws1.Cell(row, 5).Value = (double)item.SoGioLam;
                ws1.Cell(row, 5).Style.NumberFormat.Format = "0.00";
                ws1.Cell(row, 6).Value = item.TrangThai;
                ws1.Cell(row, 7).Value = item.IP;
                ws1.Cell(row, 8).Value = item.AnhCheckIn ?? string.Empty;
                row++;
            }

            int lastRow = Math.Max(4, row - 1);
            StyleDataBorder(ws1.Range(4, 1, lastRow, colCount));
            ws1.Columns().AdjustToContents();

            // Sheet 2: Phiếu lương tự động
            if (payroll != null)
            {
                var ws2 = workbook.Worksheets.Add("PhieuLuong");
                ws2.Cell(1, 1).Value = $"PHIẾU LƯƠNG TỰ ĐỘNG - THÁNG {payroll.Thang:00}/{payroll.Nam}";
                ws2.Range(1, 1, 1, 3).Merge();
                StyleTitleRow(ws2.Range(1, 1, 1, 3));

                var lines = new (string Label, object Value, bool IsCurrency, bool Highlight)[]
                {
                    ("Mã nhân viên", payroll.MaNV, false, false),
                    ("Họ và tên", payroll.TenNV, false, false),
                    ("Chức vụ", payroll.ChucVu, false, false),
                    ("Kỳ lương (chu kỳ 26 -> 25)", string.IsNullOrWhiteSpace(payroll.KyLuongLabel) ? $"{payroll.Thang:00}/{payroll.Nam}" : payroll.KyLuongLabel, false, false),
                    ("Mức lương cơ bản (MucLuong)", payroll.MucLuongCoBan, true, false),
                    ("Số ngày công chuẩn", payroll.SoNgayCongChuan, false, false),
                    ("Công làm việc thực tế", payroll.SoNgayCongLamViec, false, false),
                    ("Nghỉ phép có lương (tính công)", payroll.SoNgayNghiCoLuong, false, false),
                    ("Nghỉ không lương (không tính công)", payroll.SoNgayNghiKhongLuong, false, false),
                    ("Tổng ngày công tính lương", payroll.SoNgayCong, false, false),
                    ("Số ngày chưa Check-Out", payroll.SoNgayChuaCheckOut, false, false),
                    ("Tổng giờ làm việc", payroll.TongGioLam, false, false),
                    ("Số giờ tăng ca (Admin giao)", payroll.GioTangCa, false, false),
                    ("Số phút đi muộn / về sớm", payroll.TongPhutDiMuonVeSom, false, false),
                    ("Đơn giá 1 ngày công", payroll.DonGiaNgay, true, false),
                    ("Đơn giá 1 giờ làm (÷8)", payroll.DonGiaGio, true, false),
                    ("Lương theo ngày công & phép CL", payroll.LuongNgayCong, true, false),
                    ("Tiền tăng ca (OT)", payroll.TienTangCa, true, false),
                    ("Trừ đi muộn / về sớm", -payroll.TienPhatDiMuon, true, false),
                    ("THỰC LĨNH KỲ LƯƠNG", payroll.ThucLinh, true, true),
                    ("Trạng thái chốt lương", payroll.DaChotLuong ? $"Đã chốt ({payroll.NgayTinhLuong})" : "Tạm tính", false, false)
                };

                ws2.Cell(3, 1).Value = "Khoản mục";
                ws2.Cell(3, 2).Value = "Giá trị";
                ws2.Cell(3, 3).Value = "Ghi chú";
                StyleTableHeader(ws2.Range(3, 1, 3, 3));

                int r = 4;
                foreach (var line in lines)
                {
                    ws2.Cell(r, 1).Value = line.Label;
                    if (line.Value is decimal decVal)
                    {
                        ws2.Cell(r, 2).Value = (double)decVal;
                        if (line.IsCurrency)
                            ws2.Cell(r, 2).Style.NumberFormat.Format = "#,##0 \"VNĐ\"";
                        else
                            ws2.Cell(r, 2).Style.NumberFormat.Format = "0.00";
                    }
                    else if (line.Value is int intVal)
                    {
                        ws2.Cell(r, 2).Value = intVal;
                    }
                    else
                    {
                        ws2.Cell(r, 2).Value = line.Value?.ToString() ?? "";
                    }

                    if (line.Highlight)
                    {
                        var hl = ws2.Range(r, 1, r, 3);
                        hl.Style.Font.Bold = true;
                        hl.Style.Fill.BackgroundColor = XLColor.FromHtml("#DCFCE7");
                        hl.Style.Font.FontColor = XLColor.FromHtml("#166534");
                    }

                    r++;
                }

                StyleDataBorder(ws2.Range(3, 1, r - 1, 3));
                ws2.Columns().AdjustToContents();
            }

            workbook.SaveAs(filePath);
        }

        public static void ExportCompanyPayroll(
            string filePath,
            int thang,
            int nam,
            IReadOnlyList<PayrollSummaryDto> payrolls)
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("BangLuongCongTy");
            int colCount = 14;

            ws.Cell(1, 1).Value = $"BẢNG LƯƠNG CHU KỲ 26→25 TOÀN CÔNG TY - THÁNG {thang:00}/{nam}";
            ws.Range(1, 1, 1, colCount).Merge();
            StyleTitleRow(ws.Range(1, 1, 1, colCount));

            string[] headers =
            {
                "Mã NV", "Họ tên", "Chức vụ", "Mức lương CB", "Công làm + Phép CL",
                "Nghỉ có lương", "Nghỉ KL", "Tổng giờ", "Giờ OT", "Phút muộn/sớm",
                "Lương ngày công", "Tiền tăng ca", "Trừ muộn/sớm", "Thực lĩnh"
            };

            for (int c = 0; c < headers.Length; c++)
                ws.Cell(3, c + 1).Value = headers[c];

            StyleTableHeader(ws.Range(3, 1, 3, colCount));

            int r = 4;
            decimal totalPayroll = 0m;
            foreach (PayrollSummaryDto p in payrolls)
            {
                ws.Cell(r, 1).Value = p.MaNV;
                ws.Cell(r, 2).Value = p.TenNV;
                ws.Cell(r, 3).Value = p.ChucVu;
                ws.Cell(r, 4).Value = (double)p.MucLuongCoBan;
                ws.Cell(r, 5).Value = (double)p.SoNgayCong;
                ws.Cell(r, 6).Value = (double)p.SoNgayNghiCoLuong;
                ws.Cell(r, 7).Value = (double)p.SoNgayNghiKhongLuong;
                ws.Cell(r, 8).Value = (double)p.TongGioLam;
                ws.Cell(r, 9).Value = (double)p.GioTangCa;
                ws.Cell(r, 10).Value = p.TongPhutDiMuonVeSom;
                ws.Cell(r, 11).Value = (double)p.LuongNgayCong;
                ws.Cell(r, 12).Value = (double)p.TienTangCa;
                ws.Cell(r, 13).Value = (double)p.TienPhatDiMuon;
                ws.Cell(r, 14).Value = (double)p.ThucLinh;

                foreach (int col in new[] { 4, 11, 12, 13, 14 })
                    ws.Cell(r, col).Style.NumberFormat.Format = "#,##0";

                foreach (int col in new[] { 5, 6, 7, 8, 9 })
                    ws.Cell(r, col).Style.NumberFormat.Format = "0.00";

                totalPayroll += p.ThucLinh;
                r++;
            }

            ws.Cell(r, 1).Value = "TỔNG CỘNG QUỸ LƯƠNG";
            ws.Range(r, 1, r, 13).Merge();
            ws.Cell(r, 14).Value = (double)totalPayroll;
            ws.Cell(r, 14).Style.NumberFormat.Format = "#,##0 \"VNĐ\"";
            var totalRange = ws.Range(r, 1, r, colCount);
            totalRange.Style.Font.Bold = true;
            totalRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#E0F2FE");

            StyleDataBorder(ws.Range(3, 1, r, colCount));
            ws.Columns().AdjustToContents();
            workbook.SaveAs(filePath);
        }

        public static void ExportCompanyAttendance(
            string filePath,
            int thang,
            int nam,
            IReadOnlyList<HistoryItemDto> records)
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("ChamCongCongTy");
            int colCount = 10;

            ws.Cell(1, 1).Value = $"BÁO CÁO CHẤM CÔNG TOÀN CÔNG TY - THÁNG {thang:00}/{nam}";
            ws.Range(1, 1, 1, colCount).Merge();
            StyleTitleRow(ws.Range(1, 1, 1, colCount));

            string[] headers =
            {
                "Mã NV", "Họ tên", "Ngày", "Ca làm", "Giờ vào",
                "Giờ ra", "Số giờ", "Trạng thái", "IP", "Ảnh Check-In"
            };

            for (int c = 0; c < headers.Length; c++)
                ws.Cell(3, c + 1).Value = headers[c];

            StyleTableHeader(ws.Range(3, 1, 3, colCount));

            int r = 4;
            foreach (HistoryItemDto item in records)
            {
                ws.Cell(r, 1).Value = item.MaNV;
                ws.Cell(r, 2).Value = item.TenNV;
                ws.Cell(r, 3).Value = item.NgayChamCong;
                ws.Cell(r, 4).Value = string.IsNullOrWhiteSpace(item.TenCa) ? item.MaCa : item.TenCa;
                ws.Cell(r, 5).Value = item.GioVao;
                ws.Cell(r, 6).Value = item.GioRa;
                ws.Cell(r, 7).Value = (double)item.SoGioLam;
                ws.Cell(r, 7).Style.NumberFormat.Format = "0.00";
                ws.Cell(r, 8).Value = item.TrangThai;
                ws.Cell(r, 9).Value = item.IP;
                ws.Cell(r, 10).Value = item.AnhCheckIn ?? string.Empty;
                r++;
            }

            StyleDataBorder(ws.Range(3, 1, Math.Max(3, r - 1), colCount));
            ws.Columns().AdjustToContents();
            workbook.SaveAs(filePath);
        }

        private static void StyleTitleRow(IXLRange range)
        {
            range.Style.Font.Bold = true;
            range.Style.Font.FontSize = 14;
            range.Style.Font.FontColor = XLColor.FromHtml("#0F172A");
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }

        private static void StyleTableHeader(IXLRange range)
        {
            range.Style.Font.Bold = true;
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A8A");
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }

        private static void StyleDataBorder(IXLRange range)
        {
            range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
            range.Style.Border.InsideBorderColor = XLColor.FromHtml("#CBD5E1");
        }
    }
}
