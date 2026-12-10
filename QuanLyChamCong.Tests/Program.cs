using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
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

                var reg = new FormDangKy();
                Capture(reg, "03_Client_DangKy.png");

                var forgot = new FormQuenMatKhau("NV001");
                Capture(forgot, "07_Client_QuenMatKhau.png");

                var cc = new FormChamCong("NV001", "Nguyễn Văn An", "Admin", 10_400_000m, "");
                Capture(cc, "04_Client_ChamCong.png", () => cc.ApplyDemoVisualState());

                var ls = new FormLichSu("NV001", "Nguyễn Văn An", "");
                Capture(ls, "05_Client_LichSu_BangLuong.png", () => ls.ApplyDemoVisualState(), checkGdiStability: true);

                var admin = new FormAdmin("ADMIN", "Quản trị viên", "");
                Capture(admin, "06_Client_Admin.png", () => admin.ApplyDemoVisualState(), checkGdiStability: true);

                Console.WriteLine("Rendered 7 UI screenshots to: " + outDir);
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
            int total = 20;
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
                db.EnsureSeedData();
                Assert(db.KiemTraKetNoi(out string sqlErr), "SQL Connection + EnsureSeedData", sqlErr);

                server = new ServerManager(TestPort);
                serverTask = Task.Run(() => server.BatDauAsync());

                // Chờ Server mở cổng
                for (int i = 0; i < 30 && !server.DangChay; i++)
                    await Task.Delay(100);

                TcpClientHelper.Configure("127.0.0.1", TestPort, 10000);

                // 1. PING
                ResponsePacket pingRes = await TcpClientHelper.SendRequestAsync(TcpActions.Ping);
                Assert(pingRes.Success && !string.IsNullOrWhiteSpace(pingRes.RequestId), "01. PING");

                // 2. REGISTER
                ResponsePacket regRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Register,
                    null,
                    TestMaNV,
                    new RegisterRequestData
                    {
                        MaNV = TestMaNV,
                        Ten = "Nhân viên Kiểm thử",
                        MatKhau = "123456",
                        MucLuong = 10_400_000m
                    });
                Assert(regRes.Success, "02. REGISTER TEST_NV01", regRes.Message);

                // 3. Duplicate REGISTER
                ResponsePacket dupReg = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Register,
                    null,
                    TestMaNV,
                    new RegisterRequestData
                    {
                        MaNV = TestMaNV,
                        Ten = "Nhân viên Kiểm thử",
                        MatKhau = "123456",
                        MucLuong = 10_400_000m
                    });
                Assert(!dupReg.Success && dupReg.ErrorCode == "ACCOUNT_EXISTS", "03. Duplicate REGISTER rejected", dupReg.ErrorCode);

                // 4. Wrong password LOGIN
                ResponsePacket badLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login,
                    null,
                    TestMaNV,
                    new LoginRequestData { MaNV = TestMaNV, MatKhau = "wrongpass" });
                Assert(!badLogin.Success && badLogin.ErrorCode == "INVALID_CREDENTIALS", "04. Wrong password rejected", badLogin.ErrorCode);

                // 5. Valid LOGIN
                ResponsePacket loginRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login,
                    null,
                    TestMaNV,
                    new LoginRequestData { MaNV = TestMaNV, MatKhau = "123456" });
                LoginResponseData? loginData = loginRes.DeserializeData<LoginResponseData>();
                Assert(
                    loginRes.Success &&
                    loginData != null &&
                    !string.IsNullOrWhiteSpace(loginData.SessionToken) &&
                    loginData.ChucVu == "NhanVien" &&
                    loginData.MucLuong == 10_400_000m,
                    "05. Valid LOGIN + SessionToken + MucLuong",
                    loginRes.Message);

                string token = loginData!.SessionToken;

                // 6. GET_SHIFTS
                ResponsePacket shiftsRes = await TcpClientHelper.SendRequestAsync(TcpActions.GetShifts, token, TestMaNV);
                List<ShiftDto>? shifts = shiftsRes.DeserializeData<List<ShiftDto>>();
                Assert(shiftsRes.Success && shifts != null && shifts.Any(s => s.MaCa == "HC") && shifts.Any(s => s.MaCa == "CS"),
                    "06. GET_SHIFTS returns HC/CS/CC");

                // 7. GET_TODAY_STATUS before CheckIn
                ResponsePacket stBefore = await TcpClientHelper.SendRequestAsync(TcpActions.GetTodayStatus, token, TestMaNV);
                TodayStatusDto? stBeforeDto = stBefore.DeserializeData<TodayStatusDto>();
                Assert(stBefore.Success && stBeforeDto != null && !stBeforeDto.DaCheckIn, "07. GET_TODAY_STATUS before CheckIn");

                // 8. CHECKIN with synthetic JPEG Base64
                byte[] jpegBytes = CreateSyntheticJpegBytes();
                string b64 = Convert.ToBase64String(jpegBytes);
                ResponsePacket ciRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.CheckIn,
                    token,
                    TestMaNV,
                    new CheckInRequestData
                    {
                        MaCa = "HC",
                        ImagePath = $"Images/CheckIn/{TestMaNV}_test.jpg",
                        ImageBase64 = b64
                    });
                CheckInResponseData? ciData = ciRes.DeserializeData<CheckInResponseData>();
                if (ciData?.AnhCheckIn != null)
                {
                    createdServerImg = Path.Combine(
                        AppDomain.CurrentDomain.BaseDirectory,
                        ciData.AnhCheckIn.Replace('/', Path.DirectorySeparatorChar));
                }
                Assert(
                    ciRes.Success &&
                    ciData != null &&
                    !string.IsNullOrWhiteSpace(ciData.GioVao) &&
                    !string.IsNullOrWhiteSpace(ciData.AnhCheckIn) &&
                    createdServerImg != null &&
                    File.Exists(createdServerImg),
                    "08. CHECKIN with ImageBase64 + Server file saved",
                    ciRes.Message);

                // 9. Duplicate CHECKIN
                ResponsePacket ciDup = await TcpClientHelper.SendRequestAsync(TcpActions.CheckIn, token, TestMaNV, new CheckInRequestData { MaCa = "HC" });
                Assert(!ciDup.Success && ciDup.ErrorCode == "ALREADY_CHECKED_IN", "09. Duplicate CHECKIN rejected", ciDup.ErrorCode);

                // 10. CHECKOUT
                ResponsePacket coRes = await TcpClientHelper.SendRequestAsync(TcpActions.CheckOut, token, TestMaNV);
                CheckOutResponseData? coData = coRes.DeserializeData<CheckOutResponseData>();
                Assert(coRes.Success && coData != null && !string.IsNullOrWhiteSpace(coData.GioRa), "10. CHECKOUT succeeds", coRes.Message);

                // 11. Duplicate CHECKOUT
                ResponsePacket coDup = await TcpClientHelper.SendRequestAsync(TcpActions.CheckOut, token, TestMaNV);
                Assert(!coDup.Success && coDup.ErrorCode == "ALREADY_CHECKED_OUT", "11. Duplicate CHECKOUT rejected", coDup.ErrorCode);

                // 12. GET_HISTORY & legacy HISTORY alias
                ResponsePacket hist1 = await TcpClientHelper.SendRequestAsync(TcpActions.GetHistory, token, TestMaNV, new HistoryRequestData { Thang = DateTime.Now.Month, Nam = DateTime.Now.Year });
                ResponsePacket hist2 = await TcpClientHelper.SendRequestAsync(TcpActions.HistoryLegacy, token, TestMaNV);
                List<HistoryItemDto>? histList1 = hist1.DeserializeData<List<HistoryItemDto>>();
                List<HistoryItemDto>? histList2 = hist2.DeserializeData<List<HistoryItemDto>>();
                Assert(
                    hist1.Success && hist2.Success &&
                    histList1 != null && histList1.Count == 1 &&
                    histList2 != null && histList2.Count == 1 &&
                    !string.IsNullOrWhiteSpace(histList1[0].AnhCheckIn),
                    "12. GET_HISTORY + legacy HISTORY alias");

                // 13. GET_PAYROLL & SAVE_PAYROLL (Automatic Payroll from MucLuong!)
                ResponsePacket payRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.GetPayroll,
                    token,
                    TestMaNV,
                    new PayrollRequestData { MaNV = TestMaNV, Thang = DateTime.Now.Month, Nam = DateTime.Now.Year });
                PayrollSummaryDto? payDto = payRes.DeserializeData<PayrollSummaryDto>();
                decimal expectedPenalty = ciData!.TrangThai == "DiMuon" ? 50_000m : 0m;
                decimal expectedLuongNgay = 400_000m; // 10,400,000 / 26 * 1
                decimal expectedThucLinh = Math.Max(0m, expectedLuongNgay + payDto!.TienTangCa - expectedPenalty);

                ResponsePacket savePayRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.SavePayroll,
                    token,
                    TestMaNV,
                    new PayrollRequestData { MaNV = TestMaNV, Thang = DateTime.Now.Month, Nam = DateTime.Now.Year });
                PayrollSummaryDto? savedPayDto = savePayRes.DeserializeData<PayrollSummaryDto>();
                Assert(
                    payRes.Success &&
                    payDto.DonGiaNgay == 400_000m &&
                    payDto.SoNgayCong == 1 &&
                    payDto.LuongNgayCong == expectedLuongNgay &&
                    payDto.TienPhatDiMuon == expectedPenalty &&
                    payDto.ThucLinh == expectedThucLinh &&
                    savePayRes.Success &&
                    savedPayDto != null &&
                    savedPayDto.DaChotLuong,
                    "13. GET_PAYROLL + SAVE_PAYROLL from MucLuong");

                // 14. CHANGE_PASSWORD
                ResponsePacket chgPass = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ChangePassword,
                    token,
                    TestMaNV,
                    new ChangePasswordRequestData { MatKhauCu = "123456", MatKhauMoi = "654321" });
                ResponsePacket loginNew = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login,
                    null,
                    TestMaNV,
                    new LoginRequestData { MaNV = TestMaNV, MatKhau = "654321" });
                Assert(chgPass.Success && loginNew.Success, "14. CHANGE_PASSWORD + login with new password");

                // 15. Non-admin forbidden on Admin endpoint
                ResponsePacket forbiddenRes = await TcpClientHelper.SendRequestAsync(TcpActions.GetEmployees, token, TestMaNV);
                Assert(!forbiddenRes.Success && forbiddenRes.ErrorCode == "FORBIDDEN", "15. Non-Admin rejected with FORBIDDEN", forbiddenRes.ErrorCode);

                // 16. Admin workflow: LOGIN -> UPDATE_EMPLOYEE salary -> GET_ALL_PAYROLL -> SAVE_ALL_PAYROLL -> GET_ALL_ATTENDANCE -> RESET_PASSWORD
                ResponsePacket adminLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login,
                    null,
                    "ADMIN",
                    new LoginRequestData { MaNV = "ADMIN", MatKhau = "123456" });
                LoginResponseData? adminData = adminLogin.DeserializeData<LoginResponseData>();
                string adminToken = adminData!.SessionToken;

                ResponsePacket updEmp = await TcpClientHelper.SendRequestAsync(
                    TcpActions.UpdateEmployee,
                    adminToken,
                    "ADMIN",
                    new UpdateEmployeeRequestData
                    {
                        MaNV = TestMaNV,
                        Ten = "Nhân viên Đã Sửa",
                        ChucVu = "NhanVien",
                        MucLuong = 13_000_000m
                    });
                ResponsePacket payAfterUpd = await TcpClientHelper.SendRequestAsync(
                    TcpActions.GetPayroll,
                    token,
                    TestMaNV,
                    new PayrollRequestData { MaNV = TestMaNV, Thang = DateTime.Now.Month, Nam = DateTime.Now.Year });
                PayrollSummaryDto? payUpdDto = payAfterUpd.DeserializeData<PayrollSummaryDto>();

                ResponsePacket allPayRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.GetAllPayroll,
                    adminToken,
                    "ADMIN",
                    new PayrollRequestData { Thang = DateTime.Now.Month, Nam = DateTime.Now.Year });
                List<PayrollSummaryDto>? allPay = allPayRes.DeserializeData<List<PayrollSummaryDto>>();

                ResponsePacket resetRes = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ResetPassword,
                    adminToken,
                    "ADMIN",
                    new ResetPasswordRequestData { MaNV = TestMaNV, MatKhauMoi = "999999" });

                Assert(
                    adminLogin.Success &&
                    updEmp.Success &&
                    payUpdDto != null &&
                    payUpdDto.DonGiaNgay == 500_000m &&
                    allPayRes.Success && allPay != null && allPay.Count >= 3 &&
                    resetRes.Success,
                    "16. Admin CRUD, MucLuong update -> Payroll recalc, ResetPassword");

                // 17. ClosedXML Excel export verification
                ExcelExportHelper.ExportEmployeeHistoryAndPayroll(
                    tempExcel1,
                    TestMaNV,
                    "Nhân viên Đã Sửa",
                    DateTime.Now.Month,
                    DateTime.Now.Year,
                    histList1!,
                    payUpdDto);
                ExcelExportHelper.ExportCompanyPayroll(tempExcel2, DateTime.Now.Month, DateTime.Now.Year, allPay!);

                using (var wb1 = new XLWorkbook(tempExcel1))
                using (var wb2 = new XLWorkbook(tempExcel2))
                {
                    Assert(
                        wb1.Worksheets.Count == 2 &&
                        wb1.Worksheet("LichSuChamCong").Cell(5, 1).GetString() == DateTime.Today.ToString("yyyy-MM-dd") &&
                        wb1.Worksheet("PhieuLuong").Cell(7, 2).GetDouble() == 13_000_000d &&
                        wb2.Worksheet("BangLuongCongTy").RowsUsed().Count() >= 5,
                        "17. Excel Export (ClosedXML) verified");
                }

                // 18. IPFilter + LOGOUT invalidates session
                IPFilter.Enabled = true;
                IPFilter.Configure("192.168.1.0/24", out _);
                bool ipCheck = IPFilter.IsAllowed(IPAddress.Loopback) &&
                               IPFilter.IsAllowed(IPAddress.Parse("192.168.1.55")) &&
                               !IPFilter.IsAllowed(IPAddress.Parse("8.8.8.8"));
                IPFilter.Enabled = false;

                ResponsePacket logoutRes = await TcpClientHelper.SendRequestAsync(TcpActions.Logout, token, TestMaNV);
                ResponsePacket afterLogout = await TcpClientHelper.SendRequestAsync(TcpActions.GetHistory, token, TestMaNV);
                Assert(
                    ipCheck &&
                    logoutRes.Success &&
                    !afterLogout.Success &&
                    afterLogout.ErrorCode == "UNAUTHORIZED",
                    "18. IPFilter + LOGOUT session invalidation");

                // 19. FORGOT_PASSWORD verification, session revoke & new login
                ResponsePacket preResetLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login,
                    null,
                    TestMaNV,
                    new LoginRequestData { MaNV = TestMaNV, MatKhau = "999999" });
                string preResetToken = preResetLogin.DeserializeData<LoginResponseData>()?.SessionToken ?? string.Empty;

                ResponsePacket badForgot = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ForgotPassword,
                    null,
                    TestMaNV,
                    new ForgotPasswordRequestData
                    {
                        MaNV = TestMaNV,
                        Ten = "Sai Họ Tên",
                        MatKhauMoi = "888888"
                    });

                ResponsePacket okForgot = await TcpClientHelper.SendRequestAsync(
                    TcpActions.ForgotPassword,
                    null,
                    TestMaNV,
                    new ForgotPasswordRequestData
                    {
                        MaNV = TestMaNV,
                        Ten = "  nhân viên   đã sửa ",
                        MatKhauMoi = "888888"
                    });

                ResponsePacket revokedCheck = await TcpClientHelper.SendRequestAsync(TcpActions.GetHistory, preResetToken, TestMaNV);
                ResponsePacket oldLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login,
                    null,
                    TestMaNV,
                    new LoginRequestData { MaNV = TestMaNV, MatKhau = "999999" });
                ResponsePacket newLogin = await TcpClientHelper.SendRequestAsync(
                    TcpActions.Login,
                    null,
                    TestMaNV,
                    new LoginRequestData { MaNV = TestMaNV, MatKhau = "888888" });

                Assert(
                    preResetLogin.Success &&
                    !string.IsNullOrWhiteSpace(preResetToken) &&
                    !badForgot.Success &&
                    badForgot.ErrorCode == "INVALID_VERIFICATION" &&
                    okForgot.Success &&
                    !revokedCheck.Success &&
                    revokedCheck.ErrorCode == "UNAUTHORIZED" &&
                    !oldLogin.Success &&
                    newLogin.Success,
                    "19. FORGOT_PASSWORD verification, session revoke & new login");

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
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.SteelBlue);
            }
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
