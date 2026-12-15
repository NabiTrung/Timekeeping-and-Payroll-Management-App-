using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClosedXML.Excel;
using Microsoft.Data.SqlClient;
using QuanLyChamCong;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;
using QuanLyChamCongServer;

namespace QuanLyChamCong.Tests
{
    internal static class Program
    {
        private const int TestPort = 18888;
        private const string TestMaNV = "TEST_NV01";

        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && string.Equals(args[0], "--render-ui", StringComparison.OrdinalIgnoreCase))
            {
                string outDir = args.Length > 1
                    ? args[1]
                    : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui_previews");
                return RenderUiScreenshots(outDir);
            }

            return RunEndToEndTestsAsync().GetAwaiter().GetResult();
        }

        private static int RenderUiScreenshots(string outDir)
        {
            ApplicationConfiguration.Initialize();
            Directory.CreateDirectory(outDir);
            IntPtr procHandle = Process.GetCurrentProcess().Handle;

            void Capture(Form form, string fileName, Action? prep = null, bool checkGdiStability = false)
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-32000, -32000);
                form.ShowInTaskbar = false;
                form.Show();
                prep?.Invoke();
                form.PerformLayout();
                Application.DoEvents();
                Thread.Sleep(150);
                Application.DoEvents();

                if (checkGdiStability)
                {
                    uint gdiBefore = GetGuiResources(procHandle, 0);
                    var sw = Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < 1500)
                    {
                        Application.DoEvents();
                        Thread.Sleep(25);
                    }
                    uint gdiAfter = GetGuiResources(procHandle, 0);
                    long delta = (long)gdiAfter - (long)gdiBefore;
                    Console.WriteLine($"GDI stability [{fileName}]: before={gdiBefore}, after={gdiAfter}, delta={delta}");
                    if (delta >= 30)
                        throw new Exception($"GDI handle leak detected on {fileName}: delta={delta}");
                }

                using var bmp = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                bmp.Save(Path.Combine(outDir, fileName), ImageFormat.Png);
                form.Close();
                form.Dispose();
            }

            try
            {
                var srv = new QuanLyChamCongServer.Form1();
                Capture(srv, "01_Server_Form1.png", () => srv.ApplyDemoVisualState());

                var login = new WinFormsApp1.Form1();
                Capture(login, "02_Client_Login.png");

                var reg = new FormDangKy("", "ADMIN");
                Capture(reg, "03_Client_DangKy_Admin.png");

                var forgot = new FormQuenMatKhau("NV001");
                Capture(forgot, "07_Client_QuenMatKhau.png");

                var leave = new FormXinNghiPhep("NV001", "Nguyễn Văn An", "");
                Capture(leave, "08_Client_XinNghiPhep.png", () => leave.ApplyDemoVisualState());

                var ccClient = new FormChamCong("NV001", "Nguyễn Văn An", "NhanVien", 10_400_000m, "");
                Capture(ccClient, "04_Client_ChamCong_ClientLocked.png", () => ccClient.ApplyDemoVisualState());

                var ls = new FormLichSu("NV001", "Nguyễn Văn An", "NhanVien", "");
                Capture(ls, "05_Client_LichSu_BangLuong.png", () => ls.ApplyDemoVisualState(), checkGdiStability: true);

                var admin = new FormAdmin("ADMIN", "Quản trị viên", "");
                Capture(admin, "06_Client_Admin.png", () => admin.ApplyDemoVisualState(), checkGdiStability: true);

                Console.WriteLine("Rendered 8 UI screenshots to: " + outDir);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("UI render error: " + ex);
                return 1;
            }
        }

        private static async Task<int> RunEndToEndTestsAsync()
        {
            int passed = 0;
            int total = 16;
            ServerManager? server = null;
            Task? serverTask = null;
            string tempExcel1 = Path.Combine(Path.GetTempPath(), $"test_emp_{Guid.NewGuid():N}.xlsx");
            string tempExcel2 = Path.Combine(Path.GetTempPath(), $"test_company_{Guid.NewGuid():N}.xlsx");
            string? createdServerImg = null;

            void Assert(bool cond, string name, string? detail = null)
            {
                if (!cond)
                    throw new Exception($"FAILED [{name}]: {detail ?? "Assertion failed"}");
                passed++;
                Console.WriteLine($"[PASS {passed:00}/{total}] {name}");
            }

            try
            {
                CleanupTestEmployee();

                var db = new DatabaseHelper();
                Assert(DatabaseHelper.TryAutoConfigureAndInitDatabase(out string sqlInit), "01. SQL Auto-Migration + EnsureSeedData", sqlInit);

                server = new ServerManager(TestPort);
                serverTask = server.BatDauAsync();
                await Task.Delay(350);

                TcpClientHelper.Configure("127.0.0.1", TestPort, 10000);

                // 2. PING
                ResponsePacket ping = await TcpClientHelper.SendRequestAsync(TcpActions.Ping);
                Assert(ping.Success, "02. PING", ping.Message);

                // 3. RBAC: Unauthenticated REGISTER must fail UNAUTHORIZED; Admin LOGIN then REGISTER TestMaNV
                ResponsePacket unauthReg = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Register,
                    null,
                    TestMaNV,
                    new RegisterRequestData { MaNV = TestMaNV, Ten = "Nhân viên Test", MatKhau = "123456" });

                ResponsePacket adminLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login,
                    null,
                    "ADMIN",
                    new LoginRequestData { MaNV = "ADMIN", MatKhau = "123456" });
                string adminToken = adminLogin.DeserializeData<LoginResponseData>()?.SessionToken ?? string.Empty;

                ResponsePacket regRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Register,
                    adminToken,
                    "ADMIN",
                    new RegisterRequestData
                    {
                        MaNV = TestMaNV,
                        Ten = "Nhân viên Kiểm Thử",
                        MatKhau = "123456",
                        ChucVu = "NhanVien",
                        MucLuong = 10_400_000m,
                        SoNgayCongChuan = 26
                    });
                ResponsePacket dupReg = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Register,
                    adminToken,
                    "ADMIN",
                    new RegisterRequestData { MaNV = TestMaNV, Ten = "Nhân viên Kiểm Thử", MatKhau = "123456" });

                Assert(
                    !unauthReg.Success && unauthReg.ErrorCode == "UNAUTHORIZED" &&
                    adminLogin.Success && !string.IsNullOrWhiteSpace(adminToken) &&
                    regRes.Success &&
                    !dupReg.Success && dupReg.ErrorCode == "ACCOUNT_EXISTS",
                    "03. RBAC Register (Unauth blocked, Admin creates + duplicate rejected)");

                // 4. Client Login + Non-Admin blocked from Register
                ResponsePacket badLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login, null, TestMaNV, new LoginRequestData { MaNV = TestMaNV, MatKhau = "wrongpass" });
                ResponsePacket loginRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login, null, TestMaNV, new LoginRequestData { MaNV = TestMaNV, MatKhau = "123456" });
                LoginResponseData? loginData = loginRes.DeserializeData<LoginResponseData>();
                string token = loginData?.SessionToken ?? string.Empty;

                ResponsePacket clientRegAttempt = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Register, token, TestMaNV, new RegisterRequestData { MaNV = "TMP_X", Ten = "X", MatKhau = "123456" });

                Assert(
                    !badLogin.Success && badLogin.ErrorCode == "INVALID_CREDENTIALS" &&
                    loginRes.Success && loginData != null && !loginData.MustChangePassword &&
                    loginData.SoNgayCongChuan == 26 && loginData.SoNgayPhepConLai == 1.0m &&
                    !clientRegAttempt.Success && clientRegAttempt.ErrorCode == "FORBIDDEN",
                    "04. Client LOGIN (leave=1.0, std=26) + Client REGISTER rejected FORBIDDEN");

                // 5. Leave Accrual idempotency + Leave Management (Paid 1.0 & Unpaid 0.5)
                ResponsePacket lv1 = await TcpClientHelper.SendRequestAsync(TcpActions.GetMyLeaveData, token, TestMaNV);
                ResponsePacket lv2 = await TcpClientHelper.SendRequestAsync(TcpActions.GetMyLeaveData, token, TestMaNV);
                MyLeaveDataResponseDto? lvDto1 = lv1.DeserializeData<MyLeaveDataResponseDto>();
                MyLeaveDataResponseDto? lvDto2 = lv2.DeserializeData<MyLeaveDataResponseDto>();

                DateTime today = DateTime.Today;
                (int cycThang, int cycNam) = PayrollCalculator.GetCurrentPayrollPeriod(today);
                (DateTime cycStart, _) = PayrollCalculator.GetPayrollCycleDates(cycThang, cycNam);
                DateTime paidLeaveDate = cycStart != today && cycStart.AddDays(1) != today ? cycStart : today.AddDays(1);
                DateTime unpaidLeaveDate = paidLeaveDate.AddDays(1) != today ? paidLeaveDate.AddDays(1) : today.AddDays(2);

                ResponsePacket createPaid = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CreateLeaveRequest, token, TestMaNV,
                    new CreateLeaveRequestData { NgayNghi = paidLeaveDate.ToString("yyyy-MM-dd"), ThoiLuong = "CaNgay", LoaiNghi = "CoLuong", LyDo = "Nghỉ phép năm 1 ngày" });
                ResponsePacket allLeaves1 = await TcpClientHelper.SendRequestAsync(TcpActions.GetAllLeaveRequests, adminToken, "ADMIN", new { trangThai = "ChoDuyet" });
                int paidLeaveId = allLeaves1.DeserializeData<List<LeaveRequestDto>>()!.First(x => x.MaNV == TestMaNV).ID;
                ResponsePacket approvePaid = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ReviewLeaveRequest, adminToken, "ADMIN", new ReviewLeaveRequestData { Id = paidLeaveId, Approve = true });

                ResponsePacket lvAfterPaid = await TcpClientHelper.SendRequestAsync(TcpActions.GetMyLeaveData, token, TestMaNV);
                decimal balAfterPaid = lvAfterPaid.DeserializeData<MyLeaveDataResponseDto>()!.SoNgayPhepConLai;

                ResponsePacket overPaid = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CreateLeaveRequest, token, TestMaNV,
                    new CreateLeaveRequestData { NgayNghi = unpaidLeaveDate.ToString("yyyy-MM-dd"), ThoiLuong = "NuaNgaySang", LoaiNghi = "CoLuong", LyDo = "Hết phép thử gửi" });

                ResponsePacket createUnpaid = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CreateLeaveRequest, token, TestMaNV,
                    new CreateLeaveRequestData { NgayNghi = unpaidLeaveDate.ToString("yyyy-MM-dd"), ThoiLuong = "NuaNgaySang", LoaiNghi = "KhongLuong", LyDo = "Nghỉ không lương buổi sáng" });
                ResponsePacket allLeaves2 = await TcpClientHelper.SendRequestAsync(TcpActions.GetAllLeaveRequests, adminToken, "ADMIN", new { trangThai = "ChoDuyet" });
                int unpaidLeaveId = allLeaves2.DeserializeData<List<LeaveRequestDto>>()!.First(x => x.MaNV == TestMaNV).ID;
                ResponsePacket approveUnpaid = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ReviewLeaveRequest, adminToken, "ADMIN", new ReviewLeaveRequestData { Id = unpaidLeaveId, Approve = true });

                Assert(
                    lvDto1?.SoNgayPhepConLai == 1.0m && lvDto2?.SoNgayPhepConLai == 1.0m &&
                    createPaid.Success && approvePaid.Success && balAfterPaid == 0.0m &&
                    !overPaid.Success && overPaid.ErrorCode == "INSUFFICIENT_LEAVE" &&
                    createUnpaid.Success && approveUnpaid.Success,
                    "05. Leave Accrual idempotent + Paid (1.0 deducted) & Unpaid (0.5) Leave workflow");

                // 6. Overtime RBAC & Admin creation
                ResponsePacket clientOtAttempt = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CreateOvertime, token, TestMaNV,
                    new CreateOvertimeRequestData { MaNV = TestMaNV, NgayTangCa = today.ToString("yyyy-MM-dd"), SoGio = 2.0m, HeSoLuong = 1.5m });
                ResponsePacket adminCreateOt = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CreateOvertime, adminToken, "ADMIN",
                    new CreateOvertimeRequestData { MaNV = TestMaNV, NgayTangCa = today.ToString("yyyy-MM-dd"), TuGio = "17:30", DenGio = "19:30", SoGio = 2.0m, HeSoLuong = 1.5m, GhiChu = "Test OT" });
                ResponsePacket myOt = await TcpClientHelper.SendRequestAsync(TcpActions.GetMyOvertime, token, TestMaNV, new HistoryRequestData { Thang = cycThang, Nam = cycNam });
                List<OvertimeDto>? myOts = myOt.DeserializeData<List<OvertimeDto>>();

                Assert(
                    !clientOtAttempt.Success && clientOtAttempt.ErrorCode == "FORBIDDEN" &&
                    adminCreateOt.Success &&
                    myOt.Success && myOts != null && myOts.Count == 1 && myOts[0].SoGio == 2.0m,
                    "06. Overtime RBAC + Admin creation & Employee read");

                // 7. GET_SHIFTS + CheckIn + CheckOut
                ResponsePacket shiftsRes = await TcpClientHelper.SendRequestAsync(TcpActions.GetShifts, token, TestMaNV);
                byte[] jpegBytes = CreateSyntheticJpegBytes();
                ResponsePacket ciRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CheckIn, token, TestMaNV,
                    new CheckInRequestData { MaCa = "HC", ImagePath = $"Images/CheckIn/{TestMaNV}_test.jpg", ImageBase64 = Convert.ToBase64String(jpegBytes) });
                CheckInResponseData? ciData = ciRes.DeserializeData<CheckInResponseData>();
                if (ciData?.AnhCheckIn != null)
                    createdServerImg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ciData.AnhCheckIn.Replace('/', Path.DirectorySeparatorChar));
                ResponsePacket ciDup = await TcpClientHelper.SendRequestAsync(TcpActions.CheckIn, token, TestMaNV, new CheckInRequestData { MaCa = "HC" });
                ResponsePacket coRes = await TcpClientHelper.SendRequestAsync(TcpActions.CheckOut, token, TestMaNV);
                ResponsePacket coDup = await TcpClientHelper.SendRequestAsync(TcpActions.CheckOut, token, TestMaNV);

                Assert(
                    shiftsRes.Success && ciRes.Success && createdServerImg != null && File.Exists(createdServerImg) &&
                    !ciDup.Success && ciDup.ErrorCode == "ALREADY_CHECKED_IN" &&
                    coRes.Success && !coDup.Success && coDup.ErrorCode == "ALREADY_CHECKED_OUT",
                    "07. Check-In (ImageBase64 saved) + Check-Out + Duplicate protections");

                // 8. Attendance Correction RBAC & Mandatory Audit Log (set 08:30 -> 16:30 => 60m penalty)
                ResponsePacket clientEditAtt = await TcpClientHelper.SendRequestAsync(
                    TcpActions.EditAttendance, token, TestMaNV,
                    new EditAttendanceRequestData { MaNV = TestMaNV, NgayChamCong = today.ToString("yyyy-MM-dd"), GioVao = "08:00:00", GioRa = "17:00:00", TrangThai = "DungGio", LyDo = "Hack" });
                ResponsePacket noReasonEdit = await TcpClientHelper.SendRequestAsync(
                    TcpActions.EditAttendance, adminToken, "ADMIN",
                    new EditAttendanceRequestData { MaNV = TestMaNV, NgayChamCong = today.ToString("yyyy-MM-dd"), GioVao = "08:30:00", GioRa = "16:30:00", TrangThai = "DiMuonVeSom", LyDo = "" });
                ResponsePacket validEdit = await TcpClientHelper.SendRequestAsync(
                    TcpActions.EditAttendance, adminToken, "ADMIN",
                    new EditAttendanceRequestData { MaNV = TestMaNV, NgayChamCong = today.ToString("yyyy-MM-dd"), GioVao = "08:30:00", GioRa = "16:30:00", TrangThai = "DiMuonVeSom", LyDo = "Đối soát thực tế đi muộn 30p, về sớm 30p" });
                ResponsePacket myLogs = await TcpClientHelper.SendRequestAsync(TcpActions.GetMyAttendanceEditLogs, token, TestMaNV, new HistoryRequestData { Thang = cycThang, Nam = cycNam });
                List<AttendanceEditLogDto>? logList = myLogs.DeserializeData<List<AttendanceEditLogDto>>();

                Assert(
                    !clientEditAtt.Success && clientEditAtt.ErrorCode == "FORBIDDEN" &&
                    !noReasonEdit.Success && noReasonEdit.ErrorCode == "MISSING_REASON" &&
                    validEdit.Success &&
                    myLogs.Success && logList != null && logList.Count == 1 &&
                    logList[0].GioVaoMoi == "08:30:00" && logList[0].GioRaMoi == "16:30:00" && logList[0].NguoiSua == "ADMIN",
                    "08. Attendance Correction RBAC + Mandatory Audit Log");

                // 9. Daily Earnings + Cycle 26->25 Payroll + Save + Payroll History
                ResponsePacket payRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.GetPayroll, token, TestMaNV, new PayrollRequestData { MaNV = TestMaNV, Thang = cycThang, Nam = cycNam });
                PayrollSummaryDto? payDto = payRes.DeserializeData<PayrollSummaryDto>();
                ResponsePacket savePayRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.SavePayroll, token, TestMaNV, new PayrollRequestData { MaNV = TestMaNV, Thang = cycThang, Nam = cycNam });
                ResponsePacket payHistRes = await TcpClientHelper.SendRequestAsync(TcpActions.GetPayrollHistory, token, TestMaNV);
                List<PayrollSummaryDto>? closedList = payHistRes.DeserializeData<List<PayrollSummaryDto>>();

                // Verify exact math:
                // MucLuong = 10,400,000 / 26 = 400,000/day = 50,000/hr
                // Today (08:30-16:30): 1.0 work + 2.0h*1.5 OT (150k) - 60min (50k) = 500,000
                // Cycle: 1.0 work + 1.0 paid leave = 2.0 days (800k) + 0.5 unpaid + 150k OT - 50k deduction = 900,000
                Assert(
                    payRes.Success && payDto != null &&
                    payDto.HomNay != null &&
                    payDto.HomNay.PhutDiMuon == 30 && payDto.HomNay.PhutVeSom == 30 &&
                    payDto.HomNay.ThucNhanHomNay == 500_000m &&
                    payDto.SoNgayCongLamViec == 1.0m &&
                    payDto.SoNgayNghiCoLuong == 1.0m &&
                    payDto.SoNgayNghiKhongLuong == 0.5m &&
                    payDto.SoNgayCong == 2.0m &&
                    payDto.TienTangCa == 150_000m &&
                    payDto.TienPhatDiMuon == 50_000m &&
                    payDto.ThucLinh == 900_000m &&
                    savePayRes.Success &&
                    payHistRes.Success && closedList != null && closedList.Any(x => x.Thang == cycThang && x.Nam == cycNam && x.DaChotLuong),
                    "09. Daily Earnings (500k) + Cycle 26->25 Payroll (900k) + History");

                // 10. Password Reset Cách B (Pending log -> still cannot bypass old password -> Admin Approve Temp Pass -> MustChangePassword -> Change Password)
                ResponsePacket forgotReq = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ForgotPassword, null, TestMaNV,
                    new ForgotPasswordRequestData { MaNV = TestMaNV, ThongTinLienHe = "0909123456", LyDo = "Quên mật khẩu test" });
                ResponsePacket stillOldLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login, null, TestMaNV, new LoginRequestData { MaNV = TestMaNV, MatKhau = "123456" });
                ResponsePacket pwdLogsRes = await TcpClientHelper.SendRequestAsync(TcpActions.GetPasswordResetLogs, adminToken, "ADMIN", new { trangThai = "ChoDuyet" });
                int pwdLogId = pwdLogsRes.DeserializeData<List<PasswordResetLogDto>>()!.First(x => x.MaNV == TestMaNV).ID;
                ResponsePacket approvePwd = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ReviewPasswordReset, adminToken, "ADMIN",
                    new ReviewPasswordResetRequestData { Id = pwdLogId, Approve = true, MatKhauTam = "Temp999" });

                ResponsePacket oldSessionAfterApprove = await TcpClientHelper.SendRequestAsync(TcpActions.GetHistory, token, TestMaNV);
                ResponsePacket tempLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login, null, TestMaNV, new LoginRequestData { MaNV = TestMaNV, MatKhau = "Temp999" });
                LoginResponseData? tempLoginData = tempLogin.DeserializeData<LoginResponseData>();
                string tempToken = tempLoginData?.SessionToken ?? string.Empty;

                ResponsePacket chgPass = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ChangePassword, tempToken, TestMaNV,
                    new ChangePasswordRequestData { MatKhauCu = "Temp999", MatKhauMoi = "NewPass888" });
                ResponsePacket finalLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login, null, TestMaNV, new LoginRequestData { MaNV = TestMaNV, MatKhau = "NewPass888" });
                LoginResponseData? finalLoginData = finalLogin.DeserializeData<LoginResponseData>();
                token = finalLoginData?.SessionToken ?? string.Empty;

                Assert(
                    forgotReq.Success && stillOldLogin.Success &&
                    approvePwd.Success &&
                    !oldSessionAfterApprove.Success && oldSessionAfterApprove.ErrorCode == "UNAUTHORIZED" &&
                    tempLogin.Success && tempLoginData?.MustChangePassword == true &&
                    chgPass.Success &&
                    finalLogin.Success && finalLoginData?.MustChangePassword == false,
                    "10. Forgot Password (Cách B Admin approval + Temp Pass + MustChangePassword)");

                // 11. Non-Admin forbidden checks across admin endpoints
                ResponsePacket f1 = await TcpClientHelper.SendRequestAsync(TcpActions.GetEmployees, token, TestMaNV);
                ResponsePacket f2 = await TcpClientHelper.SendRequestAsync(TcpActions.GetPasswordResetLogs, token, TestMaNV);
                ResponsePacket f3 = await TcpClientHelper.SendRequestAsync(TcpActions.GetAllLeaveRequests, token, TestMaNV);
                Assert(
                    !f1.Success && f1.ErrorCode == "FORBIDDEN" &&
                    !f2.Success && f2.ErrorCode == "FORBIDDEN" &&
                    !f3.Success && f3.ErrorCode == "FORBIDDEN",
                    "11. Non-Admin blocked from Admin endpoints (FORBIDDEN)");

                // 12. Admin CRUD + Company Payroll & Force Recalc
                ResponsePacket updEmp = await TcpClientHelper.SendRequestAsync(
                    TcpActions.UpdateEmployee, adminToken, "ADMIN",
                    new UpdateEmployeeRequestData { MaNV = TestMaNV, Ten = "Nhân viên Đã Sửa", ChucVu = "NhanVien", MucLuong = 13_000_000m, SoNgayCongChuan = 26, SoNgayPhepConLai = 2.0m });
                ResponsePacket saveAllRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.SaveAllPayroll, adminToken, "ADMIN", new PayrollRequestData { Thang = cycThang, Nam = cycNam });
                List<PayrollSummaryDto>? allPay = saveAllRes.DeserializeData<List<PayrollSummaryDto>>();
                PayrollSummaryDto? testPayAfter = allPay?.FirstOrDefault(x => x.MaNV == TestMaNV);

                Assert(
                    updEmp.Success && saveAllRes.Success &&
                    testPayAfter != null && testPayAfter.DonGiaNgay == 500_000m,
                    "12. Admin UpdateEmployee & SaveAllPayroll recalc");

                // 13. ClosedXML Excel Export verification
                List<HistoryItemDto> histItems = (await TcpClientHelper.SendRequestAsync(TcpActions.GetHistory, token, TestMaNV, new HistoryRequestData { Thang = cycThang, Nam = cycNam }))
                    .DeserializeData<List<HistoryItemDto>>()!;
                ExcelExportHelper.ExportEmployeeHistoryAndPayroll(tempExcel1, TestMaNV, "Nhân viên Đã Sửa", cycThang, cycNam, histItems, testPayAfter);
                ExcelExportHelper.ExportCompanyPayroll(tempExcel2, cycThang, cycNam, allPay!);
                using (var wb1 = new XLWorkbook(tempExcel1))
                using (var wb2 = new XLWorkbook(tempExcel2))
                {
                    Assert(wb1.Worksheets.Count == 2 && wb2.Worksheet("BangLuongCongTy").RowsUsed().Count() >= 5, "13. Excel Export (ClosedXML) verified");
                }

                // 14. Auto-Close Day-25 Verification (unit test of ShouldAutoClosePeriod & Cycle Dates)
                (DateTime decS, DateTime decE) = PayrollCalculator.GetPayrollCycleDates(12, 2026);
                (int pM1, int pY1) = PayrollCalculator.GetCurrentPayrollPeriod(new DateTime(2026, 12, 25));
                (int pM2, int pY2) = PayrollCalculator.GetCurrentPayrollPeriod(new DateTime(2026, 12, 26));
                Assert(
                    decS == new DateTime(2026, 11, 26) && decE == new DateTime(2026, 12, 25) &&
                    pM1 == 12 && pY1 == 2026 &&
                    pM2 == 1 && pY2 == 2027 &&
                    PayrollCalculator.ShouldAutoClosePeriod(12, 2026, new DateTime(2026, 12, 25)),
                    "14. Cycle 26->25 boundaries & Day-25 roll-over verified");

                // 15. IPFilter + LOGOUT session invalidation
                IPFilter.Enabled = true;
                IPFilter.Configure("192.168.1.0/24", out _);
                bool ipCheck = IPFilter.IsAllowed(IPAddress.Loopback) && IPFilter.IsAllowed(IPAddress.Parse("192.168.1.55")) && !IPFilter.IsAllowed(IPAddress.Parse("8.8.8.8"));
                IPFilter.Enabled = false;

                ResponsePacket logoutRes = await TcpClientHelper.SendRequestAsync(TcpActions.Logout, token, TestMaNV);
                ResponsePacket afterLogout = await TcpClientHelper.SendRequestAsync(TcpActions.GetHistory, token, TestMaNV);
                Assert(ipCheck && logoutRes.Success && !afterLogout.Success && afterLogout.ErrorCode == "UNAUTHORIZED", "15. IPFilter + LOGOUT session invalidation");

                // 16. Admin Delete Employee (RBAC + Root/Self protection + Cascade delete + Session revocation)
                ResponsePacket reLoginRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login, null, TestMaNV, new LoginRequestData { MaNV = TestMaNV, MatKhau = "NewPass888" });
                string liveToken = reLoginRes.DeserializeData<LoginResponseData>()?.SessionToken ?? string.Empty;

                ResponsePacket clientDelAttempt = await TcpClientHelper.SendRequestAsync(
                    TcpActions.DeleteEmployee, liveToken, TestMaNV, new { maNV = "NV002" });
                ResponsePacket selfDelAttempt = await TcpClientHelper.SendRequestAsync(
                    TcpActions.DeleteEmployee, adminToken, "ADMIN", new { maNV = "ADMIN" });
                ResponsePacket validDelRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.DeleteEmployee, adminToken, "ADMIN", new { maNV = TestMaNV });
                ResponsePacket sessionAfterDel = await TcpClientHelper.SendRequestAsync(
                    TcpActions.GetHistory, liveToken, TestMaNV);
                ResponsePacket loginAfterDel = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login, null, TestMaNV, new LoginRequestData { MaNV = TestMaNV, MatKhau = "NewPass888" });

                Assert(
                    reLoginRes.Success && !string.IsNullOrWhiteSpace(liveToken) &&
                    !clientDelAttempt.Success && clientDelAttempt.ErrorCode == "FORBIDDEN" &&
                    !selfDelAttempt.Success && selfDelAttempt.ErrorCode == "CANNOT_DELETE_SELF" &&
                    validDelRes.Success &&
                    !sessionAfterDel.Success && sessionAfterDel.ErrorCode == "UNAUTHORIZED" &&
                    !loginAfterDel.Success,
                    "16. Admin Delete Employee (RBAC, self-protect, cascade & session revoke)");

                Console.WriteLine();
                Console.WriteLine($"ALL {passed}/{total} END-TO-END TESTS PASSED!");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
            finally
            {
                server?.DungServer();
                if (serverTask != null)
                {
                    try { await serverTask.WaitAsync(TimeSpan.FromSeconds(2)); } catch { }
                }

                CleanupTestEmployee();
                try { if (File.Exists(tempExcel1)) File.Delete(tempExcel1); } catch { }
                try { if (File.Exists(tempExcel2)) File.Delete(tempExcel2); } catch { }
                try { if (createdServerImg != null && File.Exists(createdServerImg)) File.Delete(createdServerImg); } catch { }
            }
        }

        private static byte[] CreateSyntheticJpegBytes()
        {
            using var bmp = new Bitmap(64, 64);
            using (Graphics g = Graphics.FromImage(bmp)) { g.Clear(Color.SteelBlue); }
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Jpeg);
            return ms.ToArray();
        }

        private static void CleanupTestEmployee()
        {
            try
            {
                var db = new DatabaseHelper();
                using SqlConnection conn = db.GetConnection();
                conn.Open();

                using var cmd = new SqlCommand(@"
DELETE FROM dbo.BangLuong WHERE MaNV = @MaNV;
DELETE FROM dbo.ChamCong WHERE MaNV = @MaNV;
DELETE FROM dbo.DonNghiPhep WHERE MaNV = @MaNV;
DELETE FROM dbo.LichSuCongPhep WHERE MaNV = @MaNV;
DELETE FROM dbo.TangCa WHERE MaNV = @MaNV;
DELETE FROM dbo.AttendanceEditLogs WHERE MaNV = @MaNV;
DELETE FROM dbo.PasswordResetLogs WHERE MaNV = @MaNV;
DELETE FROM dbo.NhanVien WHERE MaNV = @MaNV;", conn);
                cmd.Parameters.AddWithValue("@MaNV", TestMaNV);
                cmd.ExecuteNonQuery();
            }
            catch
            {
            }
        }
    }
}
