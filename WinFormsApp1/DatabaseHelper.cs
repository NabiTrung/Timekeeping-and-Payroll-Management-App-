using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;
using QuanLyChamCong.Models;
using QuanLyChamCong.Services;

namespace QuanLyChamCong
{
    public class DatabaseHelper
    {
        private static readonly object _initLock = new object();

        public static string DefaultConnectionString { get; set; } =
            @"Data Source=localhost;Initial Catalog=QuanLyChamCong;Integrated Security=True;TrustServerCertificate=True;";

        public static string ActiveServerName { get; private set; } = "localhost";

        private readonly string _connectionString;

        public DatabaseHelper(string? connectionString = null)
        {
            _connectionString = string.IsNullOrWhiteSpace(connectionString)
                ? DefaultConnectionString
                : connectionString;
        }

        public SqlConnection GetConnection() => new SqlConnection(_connectionString);

        public bool KiemTraKetNoi(out string errorMessage)
        {
            try
            {
                using SqlConnection conn = GetConnection();
                conn.Open();
                errorMessage = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        public bool KiemTraKetNoi() => KiemTraKetNoi(out _);

        /// <summary>
        /// Tự động dò instance SQL Server khả dụng (localhost, .\SQLEXPRESS, (localdb)\MSSQLLocalDB),
        /// tạo CSDL QuanLyChamCong, khởi tạo 4 bảng chuẩn và dữ liệu mẫu nếu chưa có.
        /// </summary>
        public static bool TryAutoConfigureAndInitDatabase(out string statusMessage)
        {
            lock (_initLock)
            {
                var baseBuilder = new SqlConnectionStringBuilder(DefaultConnectionString);
                string targetDb = string.IsNullOrWhiteSpace(baseBuilder.InitialCatalog)
                    ? "QuanLyChamCong"
                    : baseBuilder.InitialCatalog;

                // Thử kết nối trực tiếp trước nếu CSDL đã tồn tại ở Data Source hiện tại.
                try
                {
                    var fastBuilder = new SqlConnectionStringBuilder(DefaultConnectionString)
                    {
                        ConnectTimeout = 3
                    };
                    using var directConn = new SqlConnection(fastBuilder.ConnectionString);
                    directConn.Open();
                    EnsureSchemaCreated(directConn);
                    EnsureSeedData(directConn);
                    ActiveServerName = string.IsNullOrWhiteSpace(fastBuilder.DataSource)
                        ? "localhost"
                        : fastBuilder.DataSource;
                    statusMessage = $"SQL Server ({ActiveServerName}) & CSDL {targetDb} sẵn sàng.";
                    return true;
                }
                catch
                {
                    // Fallback sang dò từng SQL instance qua master để tự tạo CSDL nếu chưa có.
                }

                var candidates = new List<string>();
                void AddCandidate(string? server)
                {
                    if (string.IsNullOrWhiteSpace(server)) return;
                    if (!candidates.Exists(s => string.Equals(s, server, StringComparison.OrdinalIgnoreCase)))
                        candidates.Add(server);
                }

                AddCandidate(baseBuilder.DataSource);
                AddCandidate("localhost");
                AddCandidate(@".\SQLEXPRESS");
                AddCandidate(@"(localdb)\MSSQLLocalDB");
                AddCandidate(@"localhost\SQLEXPRESS");
                AddCandidate(".");

                string lastError = "Không tìm thấy SQL Server instance.";
                foreach (string server in candidates)
                {
                    try
                    {
                        var masterBuilder = new SqlConnectionStringBuilder
                        {
                            DataSource = server,
                            InitialCatalog = "master",
                            IntegratedSecurity = true,
                            TrustServerCertificate = true,
                            ConnectTimeout = 3
                        };

                        using (var masterConn = new SqlConnection(masterBuilder.ConnectionString))
                        {
                            masterConn.Open();
                            string safeDbIdent = targetDb.Replace("]", "]]");
                            string createDbSql = $@"
IF DB_ID(@DbName) IS NULL
BEGIN
    CREATE DATABASE [{safeDbIdent}];
END";
                            using var createCmd = new SqlCommand(createDbSql, masterConn);
                            createCmd.Parameters.AddWithValue("@DbName", targetDb);
                            createCmd.ExecuteNonQuery();
                        }

                        var appBuilder = new SqlConnectionStringBuilder
                        {
                            DataSource = server,
                            InitialCatalog = targetDb,
                            IntegratedSecurity = true,
                            TrustServerCertificate = true
                        };

                        using (var appConn = new SqlConnection(appBuilder.ConnectionString))
                        {
                            appConn.Open();
                            EnsureSchemaCreated(appConn);
                            EnsureSeedData(appConn);
                        }

                        DefaultConnectionString = appBuilder.ConnectionString;
                        ActiveServerName = server;
                        statusMessage = $"Đã tự động kết nối SQL Server ({server}) & đồng bộ CSDL {targetDb}.";
                        return true;
                    }
                    catch (Exception ex)
                    {
                        lastError = $"{server}: {ex.Message}";
                    }
                }

                statusMessage = $"Không thể kết nối SQL Server ({lastError}).";
                return false;
            }
        }

        private static void EnsureSchemaCreated(SqlConnection conn)
        {
            string[] ddlBatches =
            {
                @"
IF OBJECT_ID(N'dbo.CaLam', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CaLam
    (
        MaCa       VARCHAR(20)  PRIMARY KEY,
        TenCa      NVARCHAR(50) NOT NULL,
        GioBatDau  TIME         NOT NULL,
        GioKetThuc TIME         NOT NULL,
        CONSTRAINT CK_CaLam_Gio CHECK (GioKetThuc > GioBatDau)
    );
END",
                @"
IF OBJECT_ID(N'dbo.NhanVien', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NhanVien
    (
        MaNV        VARCHAR(20)    PRIMARY KEY,
        Ten         NVARCHAR(100)  NOT NULL,
        MatKhauHash VARCHAR(255)   NOT NULL,
        ChucVu      NVARCHAR(20)   NOT NULL CONSTRAINT DF_NhanVien_ChucVu DEFAULT N'NhanVien',
        MucLuong    DECIMAL(18, 2) NOT NULL CONSTRAINT DF_NhanVien_MucLuong DEFAULT 8000000,
        CONSTRAINT CK_NhanVien_ChucVu   CHECK (ChucVu IN (N'NhanVien', N'Admin')),
        CONSTRAINT CK_NhanVien_MucLuong CHECK (MucLuong >= 0)
    );
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.NhanVien', N'MucLuong') IS NULL
        ALTER TABLE dbo.NhanVien ADD MucLuong DECIMAL(18, 2) NOT NULL CONSTRAINT DF_NhanVien_MucLuong DEFAULT 8000000;
END",
                @"
IF OBJECT_ID(N'dbo.ChamCong', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ChamCong
    (
        ID           INT IDENTITY(1,1) PRIMARY KEY,
        MaNV         VARCHAR(20)       NOT NULL,
        NgayChamCong DATE              NOT NULL,
        GioVao       DATETIME2         NULL,
        GioRa        DATETIME2         NULL,
        IP           VARCHAR(45)       NULL,
        TrangThai    NVARCHAR(30)      NOT NULL CONSTRAINT DF_ChamCong_TrangThai DEFAULT N'DungGio',
        MaCa         VARCHAR(20)       NOT NULL CONSTRAINT DF_ChamCong_MaCa DEFAULT 'HC',
        AnhCheckIn   NVARCHAR(255)     NULL,
        CONSTRAINT FK_ChamCong_NhanVien  FOREIGN KEY (MaNV) REFERENCES dbo.NhanVien(MaNV),
        CONSTRAINT FK_ChamCong_CaLam     FOREIGN KEY (MaCa) REFERENCES dbo.CaLam(MaCa),
        CONSTRAINT UQ_ChamCong_MaNV_Ngay UNIQUE (MaNV, NgayChamCong),
        CONSTRAINT CK_ChamCong_TrangThai CHECK (TrangThai IN (N'DungGio', N'DiMuon', N'ChuaCheckOut'))
    );
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.ChamCong', N'MaCa') IS NULL
        ALTER TABLE dbo.ChamCong ADD MaCa VARCHAR(20) NOT NULL CONSTRAINT DF_ChamCong_MaCa_Upd DEFAULT 'HC';
    IF COL_LENGTH(N'dbo.ChamCong', N'AnhCheckIn') IS NULL
        ALTER TABLE dbo.ChamCong ADD AnhCheckIn NVARCHAR(255) NULL;
END",
                @"
IF OBJECT_ID(N'dbo.BangLuong', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BangLuong
    (
        ID               INT IDENTITY(1,1) PRIMARY KEY,
        MaNV             VARCHAR(20)       NOT NULL,
        Thang            INT               NOT NULL,
        Nam              INT               NOT NULL,
        MucLuongCoBan    DECIMAL(18, 2)    NOT NULL,
        SoNgayCongChuan  INT               NOT NULL CONSTRAINT DF_BangLuong_CongChuan DEFAULT 26,
        SoNgayCong       INT               NOT NULL CONSTRAINT DF_BangLuong_NgayCong DEFAULT 0,
        TongGioLam       DECIMAL(10, 2)    NOT NULL CONSTRAINT DF_BangLuong_TongGio DEFAULT 0,
        SoLanDiMuon      INT               NOT NULL CONSTRAINT DF_BangLuong_DiMuon DEFAULT 0,
        GioTangCa        DECIMAL(10, 2)    NOT NULL CONSTRAINT DF_BangLuong_TangCa DEFAULT 0,
        LuongNgayCong    DECIMAL(18, 2)    NOT NULL CONSTRAINT DF_BangLuong_LuongNgayCong DEFAULT 0,
        TienTangCa       DECIMAL(18, 2)    NOT NULL CONSTRAINT DF_BangLuong_TienTangCa DEFAULT 0,
        TienPhatDiMuon   DECIMAL(18, 2)    NOT NULL CONSTRAINT DF_BangLuong_TienPhat DEFAULT 0,
        ThucLinh         DECIMAL(18, 2)    NOT NULL CONSTRAINT DF_BangLuong_ThucLinh DEFAULT 0,
        NgayTinhLuong    DATETIME2         NOT NULL CONSTRAINT DF_BangLuong_NgayTinh DEFAULT SYSDATETIME(),
        CONSTRAINT FK_BangLuong_NhanVien     FOREIGN KEY (MaNV) REFERENCES dbo.NhanVien(MaNV),
        CONSTRAINT UQ_BangLuong_MaNV_Thang_Nam UNIQUE (MaNV, Thang, Nam),
        CONSTRAINT CK_BangLuong_Thang        CHECK (Thang BETWEEN 1 AND 12),
        CONSTRAINT CK_BangLuong_Nam          CHECK (Nam BETWEEN 2000 AND 2100)
    );
END"
            };

            foreach (string batch in ddlBatches)
            {
                using var cmd = new SqlCommand(batch, conn);
                cmd.ExecuteNonQuery();
            }
        }

        public void EnsureSeedData()
        {
            using SqlConnection conn = GetConnection();
            conn.Open();
            EnsureSeedData(conn);
        }

        private static void EnsureSeedData(SqlConnection conn)
        {
            EnsureShift(conn, "HC", "Ca hành chính", new TimeSpan(8, 0, 0), new TimeSpan(17, 0, 0));
            EnsureShift(conn, "CS", "Ca sáng", new TimeSpan(7, 30, 0), new TimeSpan(11, 30, 0));
            EnsureShift(conn, "CC", "Ca chiều", new TimeSpan(13, 0, 0), new TimeSpan(17, 30, 0));

            EnsureEmployee(conn, "ADMIN", "Quản trị viên", "123456", "Admin", 18_000_000m);
            EnsureEmployee(conn, "NV001", "Nguyễn Văn An", "123456", "NhanVien", 10_400_000m);
            EnsureEmployee(conn, "NV002", "Trần Thị Bình", "123456", "NhanVien", 9_100_000m);

            SeedSampleAttendanceForEmployee(conn, "NV001");
            SeedSampleAttendanceForEmployee(conn, "NV002");
        }

        private static void EnsureShift(
            SqlConnection conn,
            string maCa,
            string tenCa,
            TimeSpan start,
            TimeSpan end)
        {
            const string sql = @"
IF EXISTS (SELECT 1 FROM dbo.CaLam WHERE MaCa = @MaCa)
    UPDATE dbo.CaLam SET TenCa = @TenCa, GioBatDau = @Start, GioKetThuc = @End WHERE MaCa = @MaCa;
ELSE
    INSERT INTO dbo.CaLam (MaCa, TenCa, GioBatDau, GioKetThuc) VALUES (@MaCa, @TenCa, @Start, @End);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaCa", maCa);
            cmd.Parameters.AddWithValue("@TenCa", tenCa);
            cmd.Parameters.AddWithValue("@Start", start);
            cmd.Parameters.AddWithValue("@End", end);
            cmd.ExecuteNonQuery();
        }

        private static void EnsureEmployee(
            SqlConnection conn,
            string maNV,
            string ten,
            string plainPassword,
            string chucVu,
            decimal mucLuong)
        {
            const string checkSql = "SELECT COUNT(1) FROM dbo.NhanVien WHERE MaNV = @MaNV";
            using (var checkCmd = new SqlCommand(checkSql, conn))
            {
                checkCmd.Parameters.AddWithValue("@MaNV", maNV);
                int exists = Convert.ToInt32(checkCmd.ExecuteScalar());
                if (exists > 0)
                    return;
            }

            string hash = PasswordHelper.BamMatKhau(plainPassword);
            const string insertSql = @"
INSERT INTO dbo.NhanVien (MaNV, Ten, MatKhauHash, ChucVu, MucLuong)
VALUES (@MaNV, @Ten, @MatKhauHash, @ChucVu, @MucLuong);";

            using var cmd = new SqlCommand(insertSql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV);
            cmd.Parameters.AddWithValue("@Ten", ten);
            cmd.Parameters.AddWithValue("@MatKhauHash", hash);
            cmd.Parameters.AddWithValue("@ChucVu", chucVu);
            cmd.Parameters.AddWithValue("@MucLuong", mucLuong);
            cmd.ExecuteNonQuery();
        }

        private static void SeedSampleAttendanceForEmployee(SqlConnection conn, string maNV)
        {
            const string countSql = "SELECT COUNT(1) FROM dbo.ChamCong WHERE MaNV = @MaNV";
            using (var checkCmd = new SqlCommand(countSql, conn))
            {
                checkCmd.Parameters.AddWithValue("@MaNV", maNV);
                if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
                    return;
            }

            DateTime today = DateTime.Today;
            var samples = new List<(int DaysAgo, TimeSpan InTime, TimeSpan OutTime, string Status)>
            {
                (1, new TimeSpan(7, 52, 0), new TimeSpan(17, 15, 0), "DungGio"),
                (2, new TimeSpan(8, 12, 0), new TimeSpan(17, 30, 0), "DiMuon"),
                (3, new TimeSpan(7, 55, 0), new TimeSpan(19, 10, 0), "DungGio"),
                (4, new TimeSpan(7, 58, 0), new TimeSpan(17, 5, 0), "DungGio")
            };

            const string insertSql = @"
INSERT INTO dbo.ChamCong (MaNV, NgayChamCong, GioVao, GioRa, IP, TrangThai, MaCa, AnhCheckIn)
VALUES (@MaNV, @Ngay, @GioVao, @GioRa, @IP, @TrangThai, 'HC', NULL);";

            foreach (var s in samples)
            {
                DateTime day = today.AddDays(-s.DaysAgo);
                if (day.Month != today.Month || day >= today)
                    continue;

                using var cmd = new SqlCommand(insertSql, conn);
                cmd.Parameters.AddWithValue("@MaNV", maNV);
                cmd.Parameters.AddWithValue("@Ngay", day);
                cmd.Parameters.AddWithValue("@GioVao", day.Add(s.InTime));
                cmd.Parameters.AddWithValue("@GioRa", day.Add(s.OutTime));
                cmd.Parameters.AddWithValue("@IP", "127.0.0.1");
                cmd.Parameters.AddWithValue("@TrangThai", s.Status);
                cmd.ExecuteNonQuery();
            }
        }

        public (bool Success, string ErrorCode, string Message) DangKyNhanVien(
            string maNV,
            string ten,
            string matKhauHash,
            decimal mucLuong = 8_000_000m,
            string chucVu = "NhanVien")
        {
            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten) || string.IsNullOrWhiteSpace(matKhauHash))
                return (false, "MISSING_FIELD", "Vui lòng nhập đầy đủ thông tin.");

            if (mucLuong < 0)
                return (false, "INVALID_SALARY", "Mức lương không được âm.");

            string normalizedRole = string.Equals(chucVu, "Admin", StringComparison.OrdinalIgnoreCase)
                ? "Admin"
                : "NhanVien";

            using SqlConnection conn = GetConnection();
            conn.Open();

            const string existsSql = "SELECT COUNT(1) FROM dbo.NhanVien WHERE MaNV = @MaNV";
            using (var checkCmd = new SqlCommand(existsSql, conn))
            {
                checkCmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
                if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
                {
                    return (false, "ACCOUNT_EXISTS", $"Mã nhân viên '{maNV.Trim()}' đã tồn tại.");
                }
            }

            const string sql = @"
INSERT INTO dbo.NhanVien (MaNV, Ten, MatKhauHash, ChucVu, MucLuong)
VALUES (@MaNV, @Ten, @MatKhauHash, @ChucVu, @MucLuong);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
            cmd.Parameters.AddWithValue("@Ten", ten.Trim());
            cmd.Parameters.AddWithValue("@MatKhauHash", matKhauHash);
            cmd.Parameters.AddWithValue("@ChucVu", normalizedRole);
            cmd.Parameters.AddWithValue("@MucLuong", mucLuong);

            int rows = cmd.ExecuteNonQuery();
            return rows > 0
                ? (true, "NONE", "Đăng ký tài khoản thành công.")
                : (false, "REGISTER_FAILED", "Không thể tạo tài khoản.");
        }

        public bool DangKyNhanVien(string maNV, string ten, string matKhauHash)
            => DangKyNhanVien(maNV, ten, matKhauHash, 8_000_000m, "NhanVien").Success;

        public (bool Success, string Ten, string ChucVu, decimal MucLuong, string ErrorMessage) DangNhap(
            string maNV,
            string matKhau)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
SELECT Ten, MatKhauHash, ChucVu, ISNULL(MucLuong, 8000000) AS MucLuong
FROM dbo.NhanVien
WHERE MaNV = @MaNV;";

            string ten = string.Empty;
            string chucVu = "NhanVien";
            decimal mucLuong = 8_000_000m;
            string matKhauDaBam = string.Empty;

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
                using SqlDataReader reader = cmd.ExecuteReader();
                if (!reader.Read())
                    return (false, "", "", 0m, "Sai mã nhân viên hoặc mật khẩu.");

                ten = reader["Ten"]?.ToString() ?? string.Empty;
                chucVu = reader["ChucVu"]?.ToString() ?? "NhanVien";
                mucLuong = Convert.ToDecimal(reader["MucLuong"]);
                matKhauDaBam = reader["MatKhauHash"]?.ToString() ?? string.Empty;
            }

            if (!PasswordHelper.KiemTraMatKhau(matKhau, matKhauDaBam))
                return (false, "", "", 0m, "Sai mã nhân viên hoặc mật khẩu.");

            if (PasswordHelper.CanNangCap(matKhauDaBam))
            {
                string hashMoi = PasswordHelper.BamMatKhau(matKhau);
                const string updateSql = @"
UPDATE dbo.NhanVien
SET MatKhauHash = @MatKhauMoi
WHERE MaNV = @MaNV AND MatKhauHash = @MatKhauCu;";

                using var cmdUpdate = new SqlCommand(updateSql, conn);
                cmdUpdate.Parameters.AddWithValue("@MatKhauMoi", hashMoi);
                cmdUpdate.Parameters.AddWithValue("@MaNV", maNV.Trim());
                cmdUpdate.Parameters.AddWithValue("@MatKhauCu", matKhauDaBam);
                cmdUpdate.ExecuteNonQuery();
            }

            return (true, ten, chucVu, mucLuong, string.Empty);
        }

        public bool DangNhap(string maNV, string matKhau, out string ten, out string chucVu)
        {
            var result = DangNhap(maNV, matKhau);
            ten = result.Ten;
            chucVu = result.ChucVu;
            return result.Success;
        }

        public (bool Success, string ErrorCode, string Message) DoiMatKhau(
            string maNV,
            string matKhauCu,
            string matKhauMoi)
        {
            if (string.IsNullOrWhiteSpace(matKhauMoi) || matKhauMoi.Length < 6)
                return (false, "WEAK_PASSWORD", "Mật khẩu mới phải có ít nhất 6 ký tự.");

            using SqlConnection conn = GetConnection();
            conn.Open();

            string currentHash;
            const string selectSql = "SELECT MatKhauHash FROM dbo.NhanVien WHERE MaNV = @MaNV";
            using (var cmdSelect = new SqlCommand(selectSql, conn))
            {
                cmdSelect.Parameters.AddWithValue("@MaNV", maNV.Trim());
                object? val = cmdSelect.ExecuteScalar();
                if (val == null || val == DBNull.Value)
                    return (false, "NOT_FOUND", "Không tìm thấy tài khoản.");

                currentHash = val.ToString() ?? string.Empty;
            }

            if (!PasswordHelper.KiemTraMatKhau(matKhauCu, currentHash))
                return (false, "INVALID_CREDENTIALS", "Mật khẩu hiện tại không đúng.");

            string newHash = PasswordHelper.BamMatKhau(matKhauMoi);
            const string updateSql = "UPDATE dbo.NhanVien SET MatKhauHash = @Hash WHERE MaNV = @MaNV";
            using var cmdUpdate = new SqlCommand(updateSql, conn);
            cmdUpdate.Parameters.AddWithValue("@Hash", newHash);
            cmdUpdate.Parameters.AddWithValue("@MaNV", maNV.Trim());
            cmdUpdate.ExecuteNonQuery();

            return (true, "NONE", "Đổi mật khẩu thành công.");
        }

        public (bool Success, string ErrorCode, string Message) QuenMatKhau(
            string maNV,
            string ten,
            string matKhauMoi)
        {
            static string NormalizeName(string value)
            {
                string[] parts = value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                return string.Join(" ", parts).Normalize(NormalizationForm.FormC);
            }

            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten))
                return (false, "MISSING_FIELD", "Vui lòng nhập đầy đủ mã nhân viên và họ tên đã đăng ký.");

            if (string.IsNullOrWhiteSpace(matKhauMoi) || matKhauMoi.Length < 6)
                return (false, "WEAK_PASSWORD", "Mật khẩu mới phải có ít nhất 6 ký tự.");

            string cleanMaNV = maNV.Trim();

            using SqlConnection conn = GetConnection();
            conn.Open();

            string? dbTen;
            const string selectSql = "SELECT Ten FROM dbo.NhanVien WHERE MaNV = @MaNV";
            using (var cmdSelect = new SqlCommand(selectSql, conn))
            {
                cmdSelect.Parameters.AddWithValue("@MaNV", cleanMaNV);
                object? val = cmdSelect.ExecuteScalar();
                dbTen = val == null || val == DBNull.Value ? null : val.ToString();
            }

            if (string.IsNullOrWhiteSpace(dbTen) ||
                !string.Equals(NormalizeName(dbTen), NormalizeName(ten), StringComparison.OrdinalIgnoreCase))
            {
                return (false, "INVALID_VERIFICATION", "Mã nhân viên hoặc họ tên đã đăng ký không chính xác.");
            }

            string newHash = PasswordHelper.BamMatKhau(matKhauMoi);
            const string updateSql = "UPDATE dbo.NhanVien SET MatKhauHash = @Hash WHERE MaNV = @MaNV";
            using var cmdUpdate = new SqlCommand(updateSql, conn);
            cmdUpdate.Parameters.AddWithValue("@Hash", newHash);
            cmdUpdate.Parameters.AddWithValue("@MaNV", cleanMaNV);
            cmdUpdate.ExecuteNonQuery();

            return (true, "NONE", "Khôi phục mật khẩu thành công! Bạn có thể đăng nhập bằng mật khẩu mới.");
        }

        public bool DatLaiMatKhau(string maNV, string matKhauMoi)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
UPDATE dbo.NhanVien
SET MatKhauHash = @MatKhauHash
WHERE MaNV = @MaNV;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MatKhauHash", PasswordHelper.BamMatKhau(matKhauMoi));
            cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
            return cmd.ExecuteNonQuery() > 0;
        }

        public List<ShiftDto> LayDanhSachCaLam()
        {
            var result = new List<ShiftDto>();
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
SELECT MaCa, TenCa, GioBatDau, GioKetThuc
FROM dbo.CaLam
ORDER BY GioBatDau;";

            using var cmd = new SqlCommand(sql, conn);
            using SqlDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                TimeSpan start = (TimeSpan)reader["GioBatDau"];
                TimeSpan end = (TimeSpan)reader["GioKetThuc"];

                result.Add(new ShiftDto
                {
                    MaCa = reader["MaCa"].ToString() ?? "HC",
                    TenCa = reader["TenCa"].ToString() ?? "Ca hành chính",
                    GioBatDau = start.ToString(@"hh\:mm"),
                    GioKetThuc = end.ToString(@"hh\:mm"),
                    SoGioChuan = PayrollCalculator.ComputeShiftStandardHours(start, end)
                });
            }

            return result;
        }

        public (bool Success, string ErrorCode, string Message, CheckInResponseData? Data) CheckIn(
            string maNV,
            string ip,
            string maCa = "HC",
            string? anhCheckIn = null)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string checkSql = @"
SELECT COUNT(1)
FROM dbo.ChamCong
WHERE MaNV = @MaNV AND NgayChamCong = @NgayChamCong;";

            using (var checkCmd = new SqlCommand(checkSql, conn))
            {
                checkCmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
                checkCmd.Parameters.AddWithValue("@NgayChamCong", DateTime.Today);
                if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
                {
                    return (false, "ALREADY_CHECKED_IN", "Nhân viên đã chấm công vào hôm nay.", null);
                }
            }

            string effectiveMaCa = string.IsNullOrWhiteSpace(maCa) ? "HC" : maCa.Trim();
            string tenCa = "Ca hành chính";
            TimeSpan gioBatDau = new TimeSpan(8, 0, 0);

            const string shiftSql = "SELECT TenCa, GioBatDau FROM dbo.CaLam WHERE MaCa = @MaCa;";
            using (var shiftCmd = new SqlCommand(shiftSql, conn))
            {
                shiftCmd.Parameters.AddWithValue("@MaCa", effectiveMaCa);
                using SqlDataReader r = shiftCmd.ExecuteReader();
                if (r.Read())
                {
                    tenCa = r["TenCa"].ToString() ?? tenCa;
                    gioBatDau = (TimeSpan)r["GioBatDau"];
                }
                else
                {
                    effectiveMaCa = "HC";
                }
            }

            DateTime gioVao = DateTime.Now;
            string trangThai = gioVao.TimeOfDay > gioBatDau ? "DiMuon" : "DungGio";

            const string insertSql = @"
INSERT INTO dbo.ChamCong (MaNV, NgayChamCong, GioVao, IP, TrangThai, MaCa, AnhCheckIn)
VALUES (@MaNV, @NgayChamCong, @GioVao, @IP, @TrangThai, @MaCa, @AnhCheckIn);";

            using (var insertCmd = new SqlCommand(insertSql, conn))
            {
                insertCmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
                insertCmd.Parameters.AddWithValue("@NgayChamCong", DateTime.Today);
                insertCmd.Parameters.AddWithValue("@GioVao", gioVao);
                insertCmd.Parameters.AddWithValue("@IP", string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip);
                insertCmd.Parameters.AddWithValue("@TrangThai", trangThai);
                insertCmd.Parameters.AddWithValue("@MaCa", effectiveMaCa);
                insertCmd.Parameters.AddWithValue(
                    "@AnhCheckIn",
                    string.IsNullOrWhiteSpace(anhCheckIn) ? (object)DBNull.Value : anhCheckIn);

                if (insertCmd.ExecuteNonQuery() <= 0)
                {
                    return (false, "CHECKIN_FAILED", "Không thể lưu bản ghi chấm công.", null);
                }
            }

            return (true, "NONE", "Chấm công vào thành công.", new CheckInResponseData
            {
                NgayChamCong = DateTime.Today.ToString("yyyy-MM-dd"),
                GioVao = gioVao.ToString("HH:mm:ss"),
                MaCa = effectiveMaCa,
                TenCa = tenCa,
                TrangThai = trangThai,
                IP = ip,
                AnhCheckIn = anhCheckIn
            });
        }

        public (bool Success, string ErrorCode, string Message, CheckOutResponseData? Data) CheckOut(string maNV)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string selectSql = @"
SELECT cc.ID, cc.GioVao, cc.GioRa, cc.TrangThai, ISNULL(cl.GioBatDau, CAST('08:00:00' AS TIME)) AS GioBatDau
FROM dbo.ChamCong cc
LEFT JOIN dbo.CaLam cl ON cc.MaCa = cl.MaCa
WHERE cc.MaNV = @MaNV AND cc.NgayChamCong = @NgayChamCong;";

            int recordId;
            DateTime? gioVao;
            DateTime? gioRaHienTai;
            string trangThai;
            TimeSpan gioBatDauCa;

            using (var cmd = new SqlCommand(selectSql, conn))
            {
                cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
                cmd.Parameters.AddWithValue("@NgayChamCong", DateTime.Today);
                using SqlDataReader r = cmd.ExecuteReader();
                if (!r.Read())
                {
                    return (false, "NOT_CHECKED_IN", "Bạn chưa chấm công vào hôm nay.", null);
                }

                recordId = Convert.ToInt32(r["ID"]);
                gioVao = r["GioVao"] == DBNull.Value ? null : Convert.ToDateTime(r["GioVao"]);
                gioRaHienTai = r["GioRa"] == DBNull.Value ? null : Convert.ToDateTime(r["GioRa"]);
                trangThai = r["TrangThai"].ToString() ?? "DungGio";
                gioBatDauCa = (TimeSpan)r["GioBatDau"];
            }

            if (!gioVao.HasValue)
            {
                return (false, "NOT_CHECKED_IN", "Chưa có dữ liệu giờ vào hôm nay.", null);
            }

            if (gioRaHienTai.HasValue)
            {
                return (false, "ALREADY_CHECKED_OUT", "Bạn đã chấm công ra hôm nay rồi.", null);
            }

            DateTime gioRa = DateTime.Now;
            if (string.Equals(trangThai, "ChuaCheckOut", StringComparison.OrdinalIgnoreCase))
            {
                trangThai = gioVao.Value.TimeOfDay > gioBatDauCa ? "DiMuon" : "DungGio";
            }

            const string updateSql = @"
UPDATE dbo.ChamCong
SET GioRa = @GioRa, TrangThai = @TrangThai
WHERE ID = @ID AND GioRa IS NULL;";

            using (var updateCmd = new SqlCommand(updateSql, conn))
            {
                updateCmd.Parameters.AddWithValue("@GioRa", gioRa);
                updateCmd.Parameters.AddWithValue("@TrangThai", trangThai);
                updateCmd.Parameters.AddWithValue("@ID", recordId);
                if (updateCmd.ExecuteNonQuery() <= 0)
                {
                    return (false, "CHECKOUT_FAILED", "Không thể cập nhật giờ ra.", null);
                }
            }

            decimal soGioLam = Math.Round((decimal)(gioRa - gioVao.Value).TotalHours, 2, MidpointRounding.AwayFromZero);

            return (true, "NONE", "Chấm công ra thành công.", new CheckOutResponseData
            {
                NgayChamCong = DateTime.Today.ToString("yyyy-MM-dd"),
                GioVao = gioVao.Value.ToString("HH:mm:ss"),
                GioRa = gioRa.ToString("HH:mm:ss"),
                SoGioLam = soGioLam,
                TrangThai = trangThai
            });
        }

        public TodayStatusDto LayTrangThaiHomNay(string maNV)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
SELECT cc.GioVao, cc.GioRa, cc.MaCa, ISNULL(cl.TenCa, N'Ca hành chính') AS TenCa, cc.TrangThai, cc.AnhCheckIn
FROM dbo.ChamCong cc
LEFT JOIN dbo.CaLam cl ON cc.MaCa = cl.MaCa
WHERE cc.MaNV = @MaNV AND cc.NgayChamCong = @NgayChamCong;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
            cmd.Parameters.AddWithValue("@NgayChamCong", DateTime.Today);
            using SqlDataReader r = cmd.ExecuteReader();

            if (!r.Read())
                return new TodayStatusDto();

            DateTime? gioVao = r["GioVao"] == DBNull.Value ? null : Convert.ToDateTime(r["GioVao"]);
            DateTime? gioRa = r["GioRa"] == DBNull.Value ? null : Convert.ToDateTime(r["GioRa"]);

            return new TodayStatusDto
            {
                DaCheckIn = gioVao.HasValue,
                DaCheckOut = gioRa.HasValue,
                GioVao = gioVao?.ToString("HH:mm:ss"),
                GioRa = gioRa?.ToString("HH:mm:ss"),
                MaCa = r["MaCa"]?.ToString(),
                TenCa = r["TenCa"]?.ToString(),
                TrangThai = r["TrangThai"]?.ToString(),
                AnhCheckIn = r["AnhCheckIn"] == DBNull.Value ? null : r["AnhCheckIn"].ToString()
            };
        }

        public List<HistoryItemDto> LayLichSuChamCong(string? maNV, int thang = 0, int nam = 0)
        {
            var list = new List<HistoryItemDto>();
            using SqlConnection conn = GetConnection();
            conn.Open();

            string sql = @"
SELECT
    cc.MaNV,
    nv.Ten AS TenNV,
    cc.NgayChamCong,
    cc.GioVao,
    cc.GioRa,
    cc.IP,
    cc.TrangThai,
    cc.MaCa,
    ISNULL(cl.TenCa, N'Ca hành chính') AS TenCa,
    cc.AnhCheckIn
FROM dbo.ChamCong cc
INNER JOIN dbo.NhanVien nv ON cc.MaNV = nv.MaNV
LEFT JOIN dbo.CaLam cl ON cc.MaCa = cl.MaCa
WHERE (@MaNV IS NULL OR cc.MaNV = @MaNV)
  AND (@Thang = 0 OR MONTH(cc.NgayChamCong) = @Thang)
  AND (@Nam = 0 OR YEAR(cc.NgayChamCong) = @Nam)
ORDER BY cc.NgayChamCong DESC, cc.MaNV ASC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", string.IsNullOrWhiteSpace(maNV) ? (object)DBNull.Value : maNV.Trim());
            cmd.Parameters.AddWithValue("@Thang", thang);
            cmd.Parameters.AddWithValue("@Nam", nam);

            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                DateTime? gioVao = r["GioVao"] == DBNull.Value ? null : Convert.ToDateTime(r["GioVao"]);
                DateTime? gioRa = r["GioRa"] == DBNull.Value ? null : Convert.ToDateTime(r["GioRa"]);
                decimal soGio = (gioVao.HasValue && gioRa.HasValue && gioRa.Value >= gioVao.Value)
                    ? Math.Round((decimal)(gioRa.Value - gioVao.Value).TotalHours, 2, MidpointRounding.AwayFromZero)
                    : 0m;

                list.Add(new HistoryItemDto
                {
                    MaNV = r["MaNV"].ToString() ?? string.Empty,
                    TenNV = r["TenNV"].ToString() ?? string.Empty,
                    NgayChamCong = Convert.ToDateTime(r["NgayChamCong"]).ToString("yyyy-MM-dd"),
                    GioVao = gioVao?.ToString("HH:mm:ss") ?? string.Empty,
                    GioRa = gioRa?.ToString("HH:mm:ss") ?? string.Empty,
                    SoGioLam = soGio,
                    IP = r["IP"] == DBNull.Value ? string.Empty : r["IP"].ToString() ?? string.Empty,
                    TrangThai = r["TrangThai"].ToString() ?? string.Empty,
                    MaCa = r["MaCa"].ToString() ?? "HC",
                    TenCa = r["TenCa"].ToString() ?? string.Empty,
                    AnhCheckIn = r["AnhCheckIn"] == DBNull.Value ? null : r["AnhCheckIn"].ToString()
                });
            }

            return list;
        }

        public List<EmployeeDto> LayDanhSachNhanVien()
        {
            var list = new List<EmployeeDto>();
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
SELECT MaNV, Ten, ChucVu, ISNULL(MucLuong, 8000000) AS MucLuong
FROM dbo.NhanVien
ORDER BY CASE WHEN ChucVu = N'Admin' THEN 0 ELSE 1 END, MaNV;";

            using var cmd = new SqlCommand(sql, conn);
            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new EmployeeDto
                {
                    MaNV = r["MaNV"].ToString() ?? string.Empty,
                    Ten = r["Ten"].ToString() ?? string.Empty,
                    ChucVu = r["ChucVu"].ToString() ?? "NhanVien",
                    MucLuong = Convert.ToDecimal(r["MucLuong"])
                });
            }

            return list;
        }

        public EmployeeDto? LayNhanVien(string maNV)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
SELECT MaNV, Ten, ChucVu, ISNULL(MucLuong, 8000000) AS MucLuong
FROM dbo.NhanVien
WHERE MaNV = @MaNV;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
            using SqlDataReader r = cmd.ExecuteReader();
            if (!r.Read())
                return null;

            return new EmployeeDto
            {
                MaNV = r["MaNV"].ToString() ?? string.Empty,
                Ten = r["Ten"].ToString() ?? string.Empty,
                ChucVu = r["ChucVu"].ToString() ?? "NhanVien",
                MucLuong = Convert.ToDecimal(r["MucLuong"])
            };
        }

        public (bool Success, string Message) CapNhatNhanVien(
            string maNV,
            string ten,
            string chucVu,
            decimal mucLuong)
        {
            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten))
                return (false, "Mã nhân viên và họ tên không được để trống.");

            if (mucLuong < 0)
                return (false, "Mức lương không được âm.");

            string normalizedRole = string.Equals(chucVu, "Admin", StringComparison.OrdinalIgnoreCase)
                ? "Admin"
                : "NhanVien";

            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
UPDATE dbo.NhanVien
SET Ten = @Ten, ChucVu = @ChucVu, MucLuong = @MucLuong
WHERE MaNV = @MaNV;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
            cmd.Parameters.AddWithValue("@Ten", ten.Trim());
            cmd.Parameters.AddWithValue("@ChucVu", normalizedRole);
            cmd.Parameters.AddWithValue("@MucLuong", mucLuong);

            int rows = cmd.ExecuteNonQuery();
            return rows > 0
                ? (true, "Cập nhật thông tin nhân viên thành công.")
                : (false, "Không tìm thấy nhân viên cần cập nhật.");
        }

        public PayrollSummaryDto? TinhLuongThang(string maNV, int thang, int nam)
        {
            EmployeeDto? emp = LayNhanVien(maNV);
            if (emp == null)
                return null;

            using SqlConnection conn = GetConnection();
            conn.Open();

            List<AttendanceCalcInput> inputs = LayAttendanceInputs(conn, emp.MaNV, thang, nam);
            (bool daChot, string? ngayTinh) = LayTrangThaiChotLuong(conn, emp.MaNV, thang, nam);

            return PayrollCalculator.CalculateMonthlyPayroll(emp, thang, nam, inputs, daChot, ngayTinh);
        }

        public List<PayrollSummaryDto> TinhLuongTatCa(int thang, int nam)
        {
            List<EmployeeDto> employees = LayDanhSachNhanVien();
            var result = new List<PayrollSummaryDto>(employees.Count);

            using SqlConnection conn = GetConnection();
            conn.Open();

            foreach (EmployeeDto emp in employees)
            {
                List<AttendanceCalcInput> inputs = LayAttendanceInputs(conn, emp.MaNV, thang, nam);
                (bool daChot, string? ngayTinh) = LayTrangThaiChotLuong(conn, emp.MaNV, thang, nam);
                result.Add(PayrollCalculator.CalculateMonthlyPayroll(emp, thang, nam, inputs, daChot, ngayTinh));
            }

            return result;
        }

        public PayrollSummaryDto LuuBangLuong(PayrollSummaryDto p)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            DateTime now = DateTime.Now;
            const string sql = @"
MERGE dbo.BangLuong AS target
USING (SELECT @MaNV AS MaNV, @Thang AS Thang, @Nam AS Nam) AS src
ON target.MaNV = src.MaNV AND target.Thang = src.Thang AND target.Nam = src.Nam
WHEN MATCHED THEN
    UPDATE SET
        MucLuongCoBan   = @MucLuongCoBan,
        SoNgayCongChuan = @SoNgayCongChuan,
        SoNgayCong      = @SoNgayCong,
        TongGioLam      = @TongGioLam,
        SoLanDiMuon     = @SoLanDiMuon,
        GioTangCa       = @GioTangCa,
        LuongNgayCong   = @LuongNgayCong,
        TienTangCa      = @TienTangCa,
        TienPhatDiMuon  = @TienPhatDiMuon,
        ThucLinh        = @ThucLinh,
        NgayTinhLuong   = @NgayTinhLuong
WHEN NOT MATCHED THEN
    INSERT (MaNV, Thang, Nam, MucLuongCoBan, SoNgayCongChuan, SoNgayCong, TongGioLam,
            SoLanDiMuon, GioTangCa, LuongNgayCong, TienTangCa, TienPhatDiMuon, ThucLinh, NgayTinhLuong)
    VALUES (@MaNV, @Thang, @Nam, @MucLuongCoBan, @SoNgayCongChuan, @SoNgayCong, @TongGioLam,
            @SoLanDiMuon, @GioTangCa, @LuongNgayCong, @TienTangCa, @TienPhatDiMuon, @ThucLinh, @NgayTinhLuong);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", p.MaNV);
            cmd.Parameters.AddWithValue("@Thang", p.Thang);
            cmd.Parameters.AddWithValue("@Nam", p.Nam);
            cmd.Parameters.AddWithValue("@MucLuongCoBan", p.MucLuongCoBan);
            cmd.Parameters.AddWithValue("@SoNgayCongChuan", p.SoNgayCongChuan);
            cmd.Parameters.AddWithValue("@SoNgayCong", p.SoNgayCong);
            cmd.Parameters.AddWithValue("@TongGioLam", p.TongGioLam);
            cmd.Parameters.AddWithValue("@SoLanDiMuon", p.SoLanDiMuon);
            cmd.Parameters.AddWithValue("@GioTangCa", p.GioTangCa);
            cmd.Parameters.AddWithValue("@LuongNgayCong", p.LuongNgayCong);
            cmd.Parameters.AddWithValue("@TienTangCa", p.TienTangCa);
            cmd.Parameters.AddWithValue("@TienPhatDiMuon", p.TienPhatDiMuon);
            cmd.Parameters.AddWithValue("@ThucLinh", p.ThucLinh);
            cmd.Parameters.AddWithValue("@NgayTinhLuong", now);
            cmd.ExecuteNonQuery();

            p.DaChotLuong = true;
            p.NgayTinhLuong = now.ToString("yyyy-MM-dd HH:mm:ss");
            return p;
        }

        private static List<AttendanceCalcInput> LayAttendanceInputs(
            SqlConnection conn,
            string maNV,
            int thang,
            int nam)
        {
            var list = new List<AttendanceCalcInput>();
            const string sql = @"
SELECT
    cc.NgayChamCong,
    cc.GioVao,
    cc.GioRa,
    cc.TrangThai,
    cl.GioBatDau,
    cl.GioKetThuc
FROM dbo.ChamCong cc
LEFT JOIN dbo.CaLam cl ON cc.MaCa = cl.MaCa
WHERE cc.MaNV = @MaNV
  AND MONTH(cc.NgayChamCong) = @Thang
  AND YEAR(cc.NgayChamCong) = @Nam;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV);
            cmd.Parameters.AddWithValue("@Thang", thang);
            cmd.Parameters.AddWithValue("@Nam", nam);

            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                decimal stdHours = PayrollCalculator.DefaultShiftHours;
                if (r["GioBatDau"] != DBNull.Value && r["GioKetThuc"] != DBNull.Value)
                {
                    stdHours = PayrollCalculator.ComputeShiftStandardHours(
                        (TimeSpan)r["GioBatDau"],
                        (TimeSpan)r["GioKetThuc"]);
                }

                list.Add(new AttendanceCalcInput
                {
                    NgayChamCong = Convert.ToDateTime(r["NgayChamCong"]),
                    GioVao = r["GioVao"] == DBNull.Value ? null : Convert.ToDateTime(r["GioVao"]),
                    GioRa = r["GioRa"] == DBNull.Value ? null : Convert.ToDateTime(r["GioRa"]),
                    TrangThai = r["TrangThai"].ToString() ?? string.Empty,
                    ShiftStandardHours = stdHours
                });
            }

            return list;
        }

        private static (bool DaChot, string? NgayTinh) LayTrangThaiChotLuong(
            SqlConnection conn,
            string maNV,
            int thang,
            int nam)
        {
            const string sql = @"
SELECT NgayTinhLuong
FROM dbo.BangLuong
WHERE MaNV = @MaNV AND Thang = @Thang AND Nam = @Nam;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV);
            cmd.Parameters.AddWithValue("@Thang", thang);
            cmd.Parameters.AddWithValue("@Nam", nam);

            object? val = cmd.ExecuteScalar();
            if (val == null || val == DBNull.Value)
                return (false, null);

            return (true, Convert.ToDateTime(val).ToString("yyyy-MM-dd HH:mm:ss"));
        }
    }
}
