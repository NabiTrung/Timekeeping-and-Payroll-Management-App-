using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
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
        MaNV                 VARCHAR(20)    PRIMARY KEY,
        Ten                  NVARCHAR(100)  NOT NULL,
        MatKhauHash          VARCHAR(255)   NOT NULL,
        ChucVu               NVARCHAR(20)   NOT NULL CONSTRAINT DF_NhanVien_ChucVu DEFAULT N'NhanVien',
        MucLuong             DECIMAL(18, 2) NOT NULL CONSTRAINT DF_NhanVien_MucLuong DEFAULT 8000000,
        SoNgayCongChuan      INT            NOT NULL CONSTRAINT DF_NhanVien_CongChuan DEFAULT 26,
        MustChangePassword   BIT            NOT NULL CONSTRAINT DF_NhanVien_MustChangePass DEFAULT 0,
        SoNgayPhepConLai     DECIMAL(5, 2)  NOT NULL CONSTRAINT DF_NhanVien_PhepConLai DEFAULT 1.00,
        ThangCongPhepGanNhat VARCHAR(7)     NULL,
        CONSTRAINT CK_NhanVien_ChucVu     CHECK (ChucVu IN (N'NhanVien', N'Admin')),
        CONSTRAINT CK_NhanVien_MucLuong   CHECK (MucLuong >= 0),
        CONSTRAINT CK_NhanVien_CongChuan  CHECK (SoNgayCongChuan BETWEEN 1 AND 31),
        CONSTRAINT CK_NhanVien_PhepConLai CHECK (SoNgayPhepConLai >= 0)
    );
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.NhanVien', N'MucLuong') IS NULL
        ALTER TABLE dbo.NhanVien ADD MucLuong DECIMAL(18, 2) NOT NULL CONSTRAINT DF_NhanVien_MucLuong DEFAULT 8000000;
    IF COL_LENGTH(N'dbo.NhanVien', N'SoNgayCongChuan') IS NULL
        ALTER TABLE dbo.NhanVien ADD SoNgayCongChuan INT NOT NULL CONSTRAINT DF_NhanVien_CongChuan DEFAULT 26;
    IF COL_LENGTH(N'dbo.NhanVien', N'MustChangePassword') IS NULL
        ALTER TABLE dbo.NhanVien ADD MustChangePassword BIT NOT NULL CONSTRAINT DF_NhanVien_MustChangePass DEFAULT 0;
    IF COL_LENGTH(N'dbo.NhanVien', N'SoNgayPhepConLai') IS NULL
        ALTER TABLE dbo.NhanVien ADD SoNgayPhepConLai DECIMAL(5, 2) NOT NULL CONSTRAINT DF_NhanVien_PhepConLai DEFAULT 1.00;
    IF COL_LENGTH(N'dbo.NhanVien', N'ThangCongPhepGanNhat') IS NULL
        ALTER TABLE dbo.NhanVien ADD ThangCongPhepGanNhat VARCHAR(7) NULL;
END",
                @"
IF OBJECT_ID(N'dbo.NhanVien', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_NhanVien_CongChuan' AND parent_object_id = OBJECT_ID(N'dbo.NhanVien'))
        ALTER TABLE dbo.NhanVien ADD CONSTRAINT CK_NhanVien_CongChuan CHECK (SoNgayCongChuan BETWEEN 1 AND 31);
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_NhanVien_PhepConLai' AND parent_object_id = OBJECT_ID(N'dbo.NhanVien'))
        ALTER TABLE dbo.NhanVien ADD CONSTRAINT CK_NhanVien_PhepConLai CHECK (SoNgayPhepConLai >= 0);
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
        CONSTRAINT CK_ChamCong_TrangThai CHECK (TrangThai IN (N'DungGio', N'DiMuon', N'VeSom', N'DiMuonVeSom', N'ChuaCheckOut'))
    );
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.ChamCong', N'MaCa') IS NULL
        ALTER TABLE dbo.ChamCong ADD MaCa VARCHAR(20) NOT NULL CONSTRAINT DF_ChamCong_MaCa_Upd DEFAULT 'HC';
    IF COL_LENGTH(N'dbo.ChamCong', N'AnhCheckIn') IS NULL
        ALTER TABLE dbo.ChamCong ADD AnhCheckIn NVARCHAR(255) NULL;
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ChamCong_TrangThai' AND parent_object_id = OBJECT_ID(N'dbo.ChamCong'))
        ALTER TABLE dbo.ChamCong DROP CONSTRAINT CK_ChamCong_TrangThai;
    ALTER TABLE dbo.ChamCong ADD CONSTRAINT CK_ChamCong_TrangThai CHECK (TrangThai IN (N'DungGio', N'DiMuon', N'VeSom', N'DiMuonVeSom', N'ChuaCheckOut'));
END",
                @"
IF OBJECT_ID(N'dbo.BangLuong', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BangLuong
    (
        ID                    INT IDENTITY(1,1) PRIMARY KEY,
        MaNV                  VARCHAR(20)       NOT NULL,
        Thang                 INT               NOT NULL,
        Nam                   INT               NOT NULL,
        TuNgay                DATE              NULL,
        DenNgay               DATE              NULL,
        MucLuongCoBan         DECIMAL(18, 2)    NOT NULL,
        SoNgayCongChuan       INT               NOT NULL CONSTRAINT DF_BangLuong_CongChuan DEFAULT 26,
        SoNgayCong            DECIMAL(6, 2)     NOT NULL CONSTRAINT DF_BangLuong_NgayCong DEFAULT 0,
        SoNgayNghiCoLuong     DECIMAL(5, 2)     NOT NULL CONSTRAINT DF_BangLuong_NghiCoLuong DEFAULT 0,
        SoNgayNghiKhongLuong  DECIMAL(5, 2)     NOT NULL CONSTRAINT DF_BangLuong_NghiKhongLuong DEFAULT 0,
        TongGioLam            DECIMAL(10, 2)    NOT NULL CONSTRAINT DF_BangLuong_TongGio DEFAULT 0,
        SoLanDiMuon           INT               NOT NULL CONSTRAINT DF_BangLuong_DiMuon DEFAULT 0,
        TongPhutDiMuonVeSom   INT               NOT NULL CONSTRAINT DF_BangLuong_PhutMuonSom DEFAULT 0,
        GioTangCa             DECIMAL(10, 2)    NOT NULL CONSTRAINT DF_BangLuong_TangCa DEFAULT 0,
        LuongNgayCong         DECIMAL(18, 2)    NOT NULL CONSTRAINT DF_BangLuong_LuongNgayCong DEFAULT 0,
        TienTangCa            DECIMAL(18, 2)    NOT NULL CONSTRAINT DF_BangLuong_TienTangCa DEFAULT 0,
        TienPhatDiMuon        DECIMAL(18, 2)    NOT NULL CONSTRAINT DF_BangLuong_TienPhat DEFAULT 0,
        ThucLinh              DECIMAL(18, 2)    NOT NULL CONSTRAINT DF_BangLuong_ThucLinh DEFAULT 0,
        IsAutoClosed          BIT               NOT NULL CONSTRAINT DF_BangLuong_AutoClosed DEFAULT 0,
        NgayTinhLuong         DATETIME2         NOT NULL CONSTRAINT DF_BangLuong_NgayTinh DEFAULT SYSDATETIME(),
        CONSTRAINT FK_BangLuong_NhanVien     FOREIGN KEY (MaNV) REFERENCES dbo.NhanVien(MaNV),
        CONSTRAINT UQ_BangLuong_MaNV_Thang_Nam UNIQUE (MaNV, Thang, Nam),
        CONSTRAINT CK_BangLuong_Thang        CHECK (Thang BETWEEN 1 AND 12),
        CONSTRAINT CK_BangLuong_Nam          CHECK (Nam BETWEEN 2000 AND 2100)
    );
END
ELSE
BEGIN
    IF EXISTS (
        SELECT 1 FROM sys.columns c
        INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'dbo.BangLuong') AND c.name = N'SoNgayCong' AND t.name = N'int'
    )
    BEGIN
        DECLARE @dfName NVARCHAR(128);
        SELECT @dfName = dc.name FROM sys.default_constraints dc
        INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
        WHERE dc.parent_object_id = OBJECT_ID(N'dbo.BangLuong') AND c.name = N'SoNgayCong';
        IF @dfName IS NOT NULL
            EXEC(N'ALTER TABLE dbo.BangLuong DROP CONSTRAINT [' + @dfName + N']');
        ALTER TABLE dbo.BangLuong ALTER COLUMN SoNgayCong DECIMAL(6, 2) NOT NULL;
        ALTER TABLE dbo.BangLuong ADD CONSTRAINT DF_BangLuong_NgayCong DEFAULT 0 FOR SoNgayCong;
    END
    IF COL_LENGTH(N'dbo.BangLuong', N'TuNgay') IS NULL
        ALTER TABLE dbo.BangLuong ADD TuNgay DATE NULL;
    IF COL_LENGTH(N'dbo.BangLuong', N'DenNgay') IS NULL
        ALTER TABLE dbo.BangLuong ADD DenNgay DATE NULL;
    IF COL_LENGTH(N'dbo.BangLuong', N'SoNgayNghiCoLuong') IS NULL
        ALTER TABLE dbo.BangLuong ADD SoNgayNghiCoLuong DECIMAL(5, 2) NOT NULL CONSTRAINT DF_BangLuong_NghiCoLuong DEFAULT 0;
    IF COL_LENGTH(N'dbo.BangLuong', N'SoNgayNghiKhongLuong') IS NULL
        ALTER TABLE dbo.BangLuong ADD SoNgayNghiKhongLuong DECIMAL(5, 2) NOT NULL CONSTRAINT DF_BangLuong_NghiKhongLuong DEFAULT 0;
    IF COL_LENGTH(N'dbo.BangLuong', N'TongPhutDiMuonVeSom') IS NULL
        ALTER TABLE dbo.BangLuong ADD TongPhutDiMuonVeSom INT NOT NULL CONSTRAINT DF_BangLuong_PhutMuonSom DEFAULT 0;
    IF COL_LENGTH(N'dbo.BangLuong', N'IsAutoClosed') IS NULL
        ALTER TABLE dbo.BangLuong ADD IsAutoClosed BIT NOT NULL CONSTRAINT DF_BangLuong_AutoClosed DEFAULT 0;
END",
                @"
IF OBJECT_ID(N'dbo.PasswordResetLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PasswordResetLogs
    (
        ID             INT IDENTITY(1,1) PRIMARY KEY,
        MaNV           VARCHAR(20)       NOT NULL,
        ThongTinLienHe NVARCHAR(150)     NULL,
        LyDo           NVARCHAR(300)     NULL,
        TrangThai      NVARCHAR(20)      NOT NULL CONSTRAINT DF_PwdReset_TrangThai DEFAULT N'ChoDuyet',
        MatKhauTam     NVARCHAR(100)     NULL,
        NguoiDuyet     VARCHAR(20)       NULL,
        LyDoTuChoi     NVARCHAR(300)     NULL,
        NgayTao        DATETIME2         NOT NULL CONSTRAINT DF_PwdReset_NgayTao DEFAULT SYSDATETIME(),
        NgayDuyet      DATETIME2         NULL,
        CONSTRAINT FK_PwdReset_NhanVien  FOREIGN KEY (MaNV) REFERENCES dbo.NhanVien(MaNV),
        CONSTRAINT CK_PwdReset_TrangThai CHECK (TrangThai IN (N'ChoDuyet', N'DaDuyet', N'TuChoi'))
    );
END",
                @"
IF OBJECT_ID(N'dbo.DonNghiPhep', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DonNghiPhep
    (
        ID          INT IDENTITY(1,1) PRIMARY KEY,
        MaNV        VARCHAR(20)       NOT NULL,
        NgayNghi    DATE              NOT NULL,
        ThoiLuong   NVARCHAR(20)      NOT NULL,
        SoNgay      DECIMAL(3, 1)     NOT NULL,
        LoaiNghi    NVARCHAR(20)      NOT NULL,
        LyDo        NVARCHAR(400)     NOT NULL,
        TrangThai   NVARCHAR(20)      NOT NULL CONSTRAINT DF_DonNghiPhep_TrangThai DEFAULT N'ChoDuyet',
        NguoiDuyet  VARCHAR(20)       NULL,
        LyDoTuChoi  NVARCHAR(300)     NULL,
        NgayTao     DATETIME2         NOT NULL CONSTRAINT DF_DonNghiPhep_NgayTao DEFAULT SYSDATETIME(),
        NgayDuyet   DATETIME2         NULL,
        CONSTRAINT FK_DonNghiPhep_NhanVien  FOREIGN KEY (MaNV) REFERENCES dbo.NhanVien(MaNV),
        CONSTRAINT CK_DonNghiPhep_ThoiLuong CHECK (ThoiLuong IN (N'CaNgay', N'NuaNgaySang', N'NuaNgayChieu')),
        CONSTRAINT CK_DonNghiPhep_SoNgay    CHECK (SoNgay IN (0.5, 1.0)),
        CONSTRAINT CK_DonNghiPhep_LoaiNghi  CHECK (LoaiNghi IN (N'CoLuong', N'KhongLuong')),
        CONSTRAINT CK_DonNghiPhep_TrangThai CHECK (TrangThai IN (N'ChoDuyet', N'DaDuyet', N'TuChoi'))
    );
END",
                @"
IF OBJECT_ID(N'dbo.LichSuCongPhep', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LichSuCongPhep
    (
        ID         INT IDENTITY(1,1) PRIMARY KEY,
        MaNV       VARCHAR(20)       NOT NULL,
        KyThang    VARCHAR(7)        NOT NULL,
        SoNgayCong DECIMAL(4, 2)     NOT NULL CONSTRAINT DF_LeaveAccrual_SoNgay DEFAULT 1.0,
        NgayCong   DATETIME2         NOT NULL CONSTRAINT DF_LeaveAccrual_Ngay DEFAULT SYSDATETIME(),
        GhiChu     NVARCHAR(200)     NULL,
        CONSTRAINT FK_LeaveAccrual_NhanVien FOREIGN KEY (MaNV) REFERENCES dbo.NhanVien(MaNV),
        CONSTRAINT UQ_LeaveAccrual_MaNV_Ky  UNIQUE (MaNV, KyThang)
    );
END",
                @"
IF OBJECT_ID(N'dbo.TangCa', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TangCa
    (
        ID          INT IDENTITY(1,1) PRIMARY KEY,
        MaNV        VARCHAR(20)       NOT NULL,
        NgayTangCa  DATE              NOT NULL,
        TuGio       TIME              NULL,
        DenGio      TIME              NULL,
        SoGio       DECIMAL(5, 2)     NOT NULL,
        HeSoLuong   DECIMAL(4, 2)     NOT NULL CONSTRAINT DF_TangCa_HeSo DEFAULT 1.50,
        GhiChu      NVARCHAR(300)     NULL,
        NguoiTao    VARCHAR(20)       NOT NULL,
        NgayTao     DATETIME2         NOT NULL CONSTRAINT DF_TangCa_NgayTao DEFAULT SYSDATETIME(),
        CONSTRAINT FK_TangCa_NhanVien FOREIGN KEY (MaNV) REFERENCES dbo.NhanVien(MaNV),
        CONSTRAINT CK_TangCa_SoGio    CHECK (SoGio > 0 AND SoGio <= 24),
        CONSTRAINT CK_TangCa_HeSo     CHECK (HeSoLuong >= 1.0 AND HeSoLuong <= 5.0)
    );
END",
                @"
IF OBJECT_ID(N'dbo.AttendanceEditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AttendanceEditLogs
    (
        ID           INT IDENTITY(1,1) PRIMARY KEY,
        MaNV         VARCHAR(20)       NOT NULL,
        NgayChamCong DATE              NOT NULL,
        GioVaoCu     DATETIME2         NULL,
        GioRaCu      DATETIME2         NULL,
        TrangThaiCu  NVARCHAR(30)      NULL,
        GioVaoMoi    DATETIME2         NULL,
        GioRaMoi     DATETIME2         NULL,
        TrangThaiMoi NVARCHAR(30)      NOT NULL,
        NguoiSua     VARCHAR(20)       NOT NULL,
        ThoiGianSua  DATETIME2         NOT NULL CONSTRAINT DF_AttEditLog_ThoiGian DEFAULT SYSDATETIME(),
        LyDo         NVARCHAR(400)     NOT NULL,
        CONSTRAINT FK_AttEditLog_NhanVien FOREIGN KEY (MaNV) REFERENCES dbo.NhanVien(MaNV)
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

            EnsureMonthlyLeaveAccrual(conn, "ADMIN");
            EnsureMonthlyLeaveAccrual(conn, "NV001");
            EnsureMonthlyLeaveAccrual(conn, "NV002");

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

            string monthKey = DateTime.Today.ToString("yyyy-MM");
            string hash = PasswordHelper.BamMatKhau(plainPassword);
            const string insertSql = @"
INSERT INTO dbo.NhanVien (MaNV, Ten, MatKhauHash, ChucVu, MucLuong, SoNgayCongChuan, MustChangePassword, SoNgayPhepConLai, ThangCongPhepGanNhat)
VALUES (@MaNV, @Ten, @MatKhauHash, @ChucVu, @MucLuong, 26, 0, 1.00, @KyThang);";

            using (var cmd = new SqlCommand(insertSql, conn))
            {
                cmd.Parameters.AddWithValue("@MaNV", maNV);
                cmd.Parameters.AddWithValue("@Ten", ten);
                cmd.Parameters.AddWithValue("@MatKhauHash", hash);
                cmd.Parameters.AddWithValue("@ChucVu", chucVu);
                cmd.Parameters.AddWithValue("@MucLuong", mucLuong);
                cmd.Parameters.AddWithValue("@KyThang", monthKey);
                cmd.ExecuteNonQuery();
            }

            const string accrualSql = @"
IF NOT EXISTS (SELECT 1 FROM dbo.LichSuCongPhep WHERE MaNV = @MaNV AND KyThang = @KyThang)
    INSERT INTO dbo.LichSuCongPhep (MaNV, KyThang, SoNgayCong, GhiChu)
    VALUES (@MaNV, @KyThang, 1.00, N'Khởi tạo quỹ phép tháng đầu');";
            using var accCmd = new SqlCommand(accrualSql, conn);
            accCmd.Parameters.AddWithValue("@MaNV", maNV);
            accCmd.Parameters.AddWithValue("@KyThang", monthKey);
            accCmd.ExecuteNonQuery();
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
            (int cycMonth, int cycYear) = PayrollCalculator.GetCurrentPayrollPeriod(today);
            (DateTime cycleStart, DateTime cycleEnd) = PayrollCalculator.GetPayrollCycleDates(cycMonth, cycYear);

            var samples = new List<(int DaysAgo, TimeSpan InTime, TimeSpan OutTime, string Status)>
            {
                (1, new TimeSpan(7, 52, 0), new TimeSpan(17, 15, 0), "DungGio"),
                (2, new TimeSpan(8, 12, 0), new TimeSpan(17, 5, 0), "DiMuon"),
                (3, new TimeSpan(7, 55, 0), new TimeSpan(17, 10, 0), "DungGio"),
                (4, new TimeSpan(7, 58, 0), new TimeSpan(17, 5, 0), "DungGio")
            };

            const string insertSql = @"
INSERT INTO dbo.ChamCong (MaNV, NgayChamCong, GioVao, GioRa, IP, TrangThai, MaCa, AnhCheckIn)
VALUES (@MaNV, @Ngay, @GioVao, @GioRa, @IP, @TrangThai, 'HC', NULL);";

            foreach (var s in samples)
            {
                DateTime day = today.AddDays(-s.DaysAgo);
                if (day < cycleStart || day > cycleEnd || day >= today)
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

            if (string.Equals(maNV, "NV001", StringComparison.OrdinalIgnoreCase))
            {
                DateTime otDay = today.AddDays(-2);
                if (otDay >= cycleStart && otDay < today)
                {
                    const string otSql = @"
IF NOT EXISTS (SELECT 1 FROM dbo.TangCa WHERE MaNV = @MaNV)
    INSERT INTO dbo.TangCa (MaNV, NgayTangCa, TuGio, DenGio, SoGio, HeSoLuong, GhiChu, NguoiTao)
    VALUES (@MaNV, @Ngay, '17:30:00', '19:30:00', 2.00, 1.50, N'Tăng ca xử lý tồn đọng cuối tuần', 'ADMIN');";
                    using var otCmd = new SqlCommand(otSql, conn);
                    otCmd.Parameters.AddWithValue("@MaNV", maNV);
                    otCmd.Parameters.AddWithValue("@Ngay", otDay);
                    otCmd.ExecuteNonQuery();
                }
            }
        }

        public static decimal EnsureMonthlyLeaveAccrual(SqlConnection conn, string maNV, DateTime? asOfDate = null)
        {
            if (string.IsNullOrWhiteSpace(maNV))
                return 0m;

            DateTime refDate = (asOfDate ?? DateTime.Today).Date;
            string currentMonthKey = refDate.ToString("yyyy-MM");
            string cleanMaNV = maNV.Trim();

            const string selectSql = @"
SELECT ISNULL(SoNgayPhepConLai, 1.00) AS SoNgayPhepConLai, ThangCongPhepGanNhat
FROM dbo.NhanVien
WHERE MaNV = @MaNV;";

            decimal currentBalance;
            string? lastMonthKey;
            using (var cmd = new SqlCommand(selectSql, conn))
            {
                cmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                using SqlDataReader r = cmd.ExecuteReader();
                if (!r.Read())
                    return 0m;

                currentBalance = Convert.ToDecimal(r["SoNgayPhepConLai"]);
                lastMonthKey = r["ThangCongPhepGanNhat"] == DBNull.Value ? null : r["ThangCongPhepGanNhat"].ToString();
            }

            const string existsSql = "SELECT COUNT(1) FROM dbo.LichSuCongPhep WHERE MaNV = @MaNV AND KyThang = @KyThang;";
            using (var existsCmd = new SqlCommand(existsSql, conn))
            {
                existsCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                existsCmd.Parameters.AddWithValue("@KyThang", currentMonthKey);
                if (Convert.ToInt32(existsCmd.ExecuteScalar()) > 0)
                    return currentBalance;
            }

            decimal daysToAdd = 0m;
            if (!string.IsNullOrWhiteSpace(lastMonthKey) &&
                DateTime.TryParseExact(lastMonthKey, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime lastMonthDt))
            {
                int diffMonths = ((refDate.Year - lastMonthDt.Year) * 12) + (refDate.Month - lastMonthDt.Month);
                if (diffMonths > 0)
                    daysToAdd = diffMonths * 1.0m;
            }
            else if (currentBalance <= 0m)
            {
                daysToAdd = 1.0m;
            }

            decimal newBalance = Math.Round(currentBalance + daysToAdd, 2, MidpointRounding.AwayFromZero);

            using SqlTransaction tx = conn.BeginTransaction();
            try
            {
                const string insertLogSql = @"
INSERT INTO dbo.LichSuCongPhep (MaNV, KyThang, SoNgayCong, GhiChu)
VALUES (@MaNV, @KyThang, @SoNgayCong, @GhiChu);";
                using (var logCmd = new SqlCommand(insertLogSql, conn, tx))
                {
                    logCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                    logCmd.Parameters.AddWithValue("@KyThang", currentMonthKey);
                    logCmd.Parameters.AddWithValue("@SoNgayCong", daysToAdd > 0m ? daysToAdd : 1.0m);
                    logCmd.Parameters.AddWithValue("@GhiChu", daysToAdd > 0m
                        ? $"Cộng phép tự động tháng {currentMonthKey}"
                        : $"Đồng bộ mốc phép tháng {currentMonthKey}");
                    logCmd.ExecuteNonQuery();
                }

                const string updSql = @"
UPDATE dbo.NhanVien
SET SoNgayPhepConLai = @Balance, ThangCongPhepGanNhat = @KyThang
WHERE MaNV = @MaNV;";
                using (var updCmd = new SqlCommand(updSql, conn, tx))
                {
                    updCmd.Parameters.AddWithValue("@Balance", newBalance);
                    updCmd.Parameters.AddWithValue("@KyThang", currentMonthKey);
                    updCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                    updCmd.ExecuteNonQuery();
                }

                tx.Commit();
                return newBalance;
            }
            catch
            {
                try { tx.Rollback(); } catch { }
                return currentBalance;
            }
        }

        public (bool Success, string ErrorCode, string Message) DangKyNhanVien(
            string maNV,
            string ten,
            string matKhauHash,
            decimal mucLuong = 8_000_000m,
            string chucVu = "NhanVien",
            int soNgayCongChuan = 26)
        {
            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten) || string.IsNullOrWhiteSpace(matKhauHash))
                return (false, "MISSING_FIELD", "Vui lòng nhập đầy đủ thông tin.");

            if (mucLuong < 0)
                return (false, "INVALID_SALARY", "Mức lương không được âm.");

            if (soNgayCongChuan < 1 || soNgayCongChuan > 31)
                soNgayCongChuan = 26;

            string normalizedRole = string.Equals(chucVu, "Admin", StringComparison.OrdinalIgnoreCase)
                ? "Admin"
                : "NhanVien";

            string cleanMaNV = maNV.Trim();
            string monthKey = DateTime.Today.ToString("yyyy-MM");

            using SqlConnection conn = GetConnection();
            conn.Open();

            const string existsSql = "SELECT COUNT(1) FROM dbo.NhanVien WHERE MaNV = @MaNV";
            using (var checkCmd = new SqlCommand(existsSql, conn))
            {
                checkCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
                    return (false, "ACCOUNT_EXISTS", $"Mã nhân viên '{cleanMaNV}' đã tồn tại.");
            }

            const string sql = @"
INSERT INTO dbo.NhanVien (MaNV, Ten, MatKhauHash, ChucVu, MucLuong, SoNgayCongChuan, MustChangePassword, SoNgayPhepConLai, ThangCongPhepGanNhat)
VALUES (@MaNV, @Ten, @MatKhauHash, @ChucVu, @MucLuong, @SoNgayCongChuan, 0, 1.00, @KyThang);";

            int rows;
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                cmd.Parameters.AddWithValue("@Ten", ten.Trim());
                cmd.Parameters.AddWithValue("@MatKhauHash", matKhauHash);
                cmd.Parameters.AddWithValue("@ChucVu", normalizedRole);
                cmd.Parameters.AddWithValue("@MucLuong", mucLuong);
                cmd.Parameters.AddWithValue("@SoNgayCongChuan", soNgayCongChuan);
                cmd.Parameters.AddWithValue("@KyThang", monthKey);
                rows = cmd.ExecuteNonQuery();
            }

            if (rows > 0)
            {
                const string accrualSql = @"
IF NOT EXISTS (SELECT 1 FROM dbo.LichSuCongPhep WHERE MaNV = @MaNV AND KyThang = @KyThang)
    INSERT INTO dbo.LichSuCongPhep (MaNV, KyThang, SoNgayCong, GhiChu)
    VALUES (@MaNV, @KyThang, 1.00, N'Khởi tạo quỹ phép tháng đầu');";
                using var accCmd = new SqlCommand(accrualSql, conn);
                accCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                accCmd.Parameters.AddWithValue("@KyThang", monthKey);
                accCmd.ExecuteNonQuery();
                return (true, "NONE", $"Tạo tài khoản nhân viên '{cleanMaNV}' ({normalizedRole}) thành công.");
            }

            return (false, "REGISTER_FAILED", "Không thể tạo tài khoản.");
        }

        public bool DangKyNhanVien(string maNV, string ten, string matKhauHash)
            => DangKyNhanVien(maNV, ten, matKhauHash, 8_000_000m, "NhanVien", 26).Success;

        public (bool Success, string Ten, string ChucVu, decimal MucLuong, int SoNgayCongChuan, decimal SoNgayPhepConLai, bool MustChangePassword, string ErrorMessage) DangNhap(
            string maNV,
            string matKhau)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
SELECT Ten, MatKhauHash, ChucVu,
       ISNULL(MucLuong, 8000000) AS MucLuong,
       ISNULL(SoNgayCongChuan, 26) AS SoNgayCongChuan,
       ISNULL(SoNgayPhepConLai, 1.00) AS SoNgayPhepConLai,
       ISNULL(MustChangePassword, 0) AS MustChangePassword
FROM dbo.NhanVien
WHERE MaNV = @MaNV;";

            string ten = string.Empty;
            string chucVu = "NhanVien";
            decimal mucLuong = 8_000_000m;
            int soNgayCongChuan = 26;
            decimal soNgayPhep = 1.0m;
            bool mustChangePassword = false;
            string matKhauDaBam = string.Empty;

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
                using SqlDataReader reader = cmd.ExecuteReader();
                if (!reader.Read())
                    return (false, "", "", 0m, 26, 0m, false, "Sai mã nhân viên hoặc mật khẩu.");

                ten = reader["Ten"]?.ToString() ?? string.Empty;
                chucVu = reader["ChucVu"]?.ToString() ?? "NhanVien";
                mucLuong = Convert.ToDecimal(reader["MucLuong"]);
                soNgayCongChuan = Convert.ToInt32(reader["SoNgayCongChuan"]);
                soNgayPhep = Convert.ToDecimal(reader["SoNgayPhepConLai"]);
                mustChangePassword = Convert.ToBoolean(reader["MustChangePassword"]);
                matKhauDaBam = reader["MatKhauHash"]?.ToString() ?? string.Empty;
            }

            if (!PasswordHelper.KiemTraMatKhau(matKhau, matKhauDaBam))
                return (false, "", "", 0m, 26, 0m, false, "Sai mã nhân viên hoặc mật khẩu.");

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

            soNgayPhep = EnsureMonthlyLeaveAccrual(conn, maNV.Trim());
            return (true, ten, chucVu, mucLuong, soNgayCongChuan, soNgayPhep, mustChangePassword, string.Empty);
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
            const string updateSql = "UPDATE dbo.NhanVien SET MatKhauHash = @Hash, MustChangePassword = 0 WHERE MaNV = @MaNV";
            using var cmdUpdate = new SqlCommand(updateSql, conn);
            cmdUpdate.Parameters.AddWithValue("@Hash", newHash);
            cmdUpdate.Parameters.AddWithValue("@MaNV", maNV.Trim());
            cmdUpdate.ExecuteNonQuery();

            return (true, "NONE", "Đổi mật khẩu thành công.");
        }

        public (bool Success, string ErrorCode, string Message) TaoYeuCauQuenMatKhau(
            string maNV,
            string? thongTinLienHe,
            string? lyDo)
        {
            if (string.IsNullOrWhiteSpace(maNV))
                return (false, "MISSING_FIELD", "Vui lòng nhập mã nhân viên (Username).");

            string cleanMaNV = maNV.Trim();
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string empSql = "SELECT COUNT(1) FROM dbo.NhanVien WHERE MaNV = @MaNV;";
            using (var empCmd = new SqlCommand(empSql, conn))
            {
                empCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                if (Convert.ToInt32(empCmd.ExecuteScalar()) == 0)
                    return (false, "NOT_FOUND", $"Không tìm thấy tài khoản '{cleanMaNV}'.");
            }

            const string pendingSql = "SELECT COUNT(1) FROM dbo.PasswordResetLogs WHERE MaNV = @MaNV AND TrangThai = N'ChoDuyet';";
            using (var pendCmd = new SqlCommand(pendingSql, conn))
            {
                pendCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                if (Convert.ToInt32(pendCmd.ExecuteScalar()) > 0)
                    return (false, "ALREADY_PENDING", $"Tài khoản '{cleanMaNV}' đã có yêu cầu đang chờ Admin duyệt.");
            }

            const string insertSql = @"
INSERT INTO dbo.PasswordResetLogs (MaNV, ThongTinLienHe, LyDo, TrangThai)
VALUES (@MaNV, @LienHe, @LyDo, N'ChoDuyet');";
            using var cmd = new SqlCommand(insertSql, conn);
            cmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
            cmd.Parameters.AddWithValue("@LienHe", string.IsNullOrWhiteSpace(thongTinLienHe) ? (object)DBNull.Value : thongTinLienHe.Trim());
            cmd.Parameters.AddWithValue("@LyDo", string.IsNullOrWhiteSpace(lyDo) ? (object)DBNull.Value : lyDo.Trim());
            cmd.ExecuteNonQuery();

            return (true, "NONE", "Đã gửi yêu cầu khôi phục mật khẩu tới Admin! Vui lòng chờ Admin duyệt và cấp mật khẩu tạm.");
        }

        public List<PasswordResetLogDto> LayDanhSachYeuCauQuenMatKhau(string? trangThai = null)
        {
            var list = new List<PasswordResetLogDto>();
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
SELECT l.ID, l.MaNV, nv.Ten AS TenNV, l.ThongTinLienHe, l.LyDo, l.TrangThai,
       l.MatKhauTam, l.NguoiDuyet, l.LyDoTuChoi, l.NgayTao, l.NgayDuyet
FROM dbo.PasswordResetLogs l
INNER JOIN dbo.NhanVien nv ON l.MaNV = nv.MaNV
WHERE (@TrangThai IS NULL OR l.TrangThai = @TrangThai)
ORDER BY CASE WHEN l.TrangThai = N'ChoDuyet' THEN 0 ELSE 1 END, l.NgayTao DESC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@TrangThai", string.IsNullOrWhiteSpace(trangThai) ? (object)DBNull.Value : trangThai.Trim());
            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new PasswordResetLogDto
                {
                    ID = Convert.ToInt32(r["ID"]),
                    MaNV = r["MaNV"].ToString() ?? string.Empty,
                    TenNV = r["TenNV"].ToString() ?? string.Empty,
                    ThongTinLienHe = r["ThongTinLienHe"] == DBNull.Value ? null : r["ThongTinLienHe"].ToString(),
                    LyDo = r["LyDo"] == DBNull.Value ? null : r["LyDo"].ToString(),
                    TrangThai = r["TrangThai"].ToString() ?? "ChoDuyet",
                    MatKhauTam = r["MatKhauTam"] == DBNull.Value ? null : r["MatKhauTam"].ToString(),
                    NguoiDuyet = r["NguoiDuyet"] == DBNull.Value ? null : r["NguoiDuyet"].ToString(),
                    LyDoTuChoi = r["LyDoTuChoi"] == DBNull.Value ? null : r["LyDoTuChoi"].ToString(),
                    NgayTao = Convert.ToDateTime(r["NgayTao"]).ToString("yyyy-MM-dd HH:mm:ss"),
                    NgayDuyet = r["NgayDuyet"] == DBNull.Value ? null : Convert.ToDateTime(r["NgayDuyet"]).ToString("yyyy-MM-dd HH:mm:ss")
                });
            }
            return list;
        }

        public (bool Success, string ErrorCode, string Message, string? MatKhauTam, string? TargetMaNV) DuyetYeuCauQuenMatKhau(
            int id,
            string adminMaNV,
            bool approve,
            string? matKhauTam,
            string? lyDoTuChoi)
        {
            if (!approve && string.IsNullOrWhiteSpace(lyDoTuChoi))
                return (false, "MISSING_REASON", "Vui lòng nhập lý do từ chối.", null, null);

            string? generatedTempPass = null;
            if (approve)
            {
                if (string.IsNullOrWhiteSpace(matKhauTam))
                {
                    int code = RandomNumberGenerator.GetInt32(100000, 999999);
                    generatedTempPass = $"Temp@{code}";
                }
                else
                {
                    if (matKhauTam.Trim().Length < 6)
                        return (false, "WEAK_PASSWORD", "Mật khẩu tạm phải có ít nhất 6 ký tự.", null, null);
                    generatedTempPass = matKhauTam.Trim();
                }
            }

            using SqlConnection conn = GetConnection();
            conn.Open();
            using SqlTransaction tx = conn.BeginTransaction();
            try
            {
                string targetMaNV;
                string status;
                const string selectSql = "SELECT MaNV, TrangThai FROM dbo.PasswordResetLogs WITH (UPDLOCK) WHERE ID = @ID;";
                using (var selCmd = new SqlCommand(selectSql, conn, tx))
                {
                    selCmd.Parameters.AddWithValue("@ID", id);
                    using SqlDataReader r = selCmd.ExecuteReader();
                    if (!r.Read())
                    {
                        tx.Rollback();
                        return (false, "NOT_FOUND", "Không tìm thấy yêu cầu quên mật khẩu.", null, null);
                    }
                    targetMaNV = r["MaNV"].ToString() ?? string.Empty;
                    status = r["TrangThai"].ToString() ?? string.Empty;
                }

                if (!string.Equals(status, "ChoDuyet", StringComparison.OrdinalIgnoreCase))
                {
                    tx.Rollback();
                    return (false, "ALREADY_REVIEWED", "Yêu cầu này đã được xử lý trước đó.", null, null);
                }

                if (approve)
                {
                    const string updEmpSql = "UPDATE dbo.NhanVien SET MatKhauHash = @Hash, MustChangePassword = 1 WHERE MaNV = @MaNV;";
                    using (var empCmd = new SqlCommand(updEmpSql, conn, tx))
                    {
                        empCmd.Parameters.AddWithValue("@Hash", PasswordHelper.BamMatKhau(generatedTempPass!));
                        empCmd.Parameters.AddWithValue("@MaNV", targetMaNV);
                        empCmd.ExecuteNonQuery();
                    }

                    const string updLogSql = @"
UPDATE dbo.PasswordResetLogs
SET TrangThai = N'DaDuyet', MatKhauTam = @MatKhauTam, NguoiDuyet = @Admin, NgayDuyet = SYSDATETIME()
WHERE ID = @ID;";
                    using var logCmd = new SqlCommand(updLogSql, conn, tx);
                    logCmd.Parameters.AddWithValue("@MatKhauTam", generatedTempPass!);
                    logCmd.Parameters.AddWithValue("@Admin", adminMaNV);
                    logCmd.Parameters.AddWithValue("@ID", id);
                    logCmd.ExecuteNonQuery();

                    tx.Commit();
                    return (true, "NONE", $"Đã duyệt & cấp mật khẩu tạm cho '{targetMaNV}': {generatedTempPass}", generatedTempPass, targetMaNV);
                }
                else
                {
                    const string rejectSql = @"
UPDATE dbo.PasswordResetLogs
SET TrangThai = N'TuChoi', LyDoTuChoi = @LyDo, NguoiDuyet = @Admin, NgayDuyet = SYSDATETIME()
WHERE ID = @ID;";
                    using var rejCmd = new SqlCommand(rejectSql, conn, tx);
                    rejCmd.Parameters.AddWithValue("@LyDo", lyDoTuChoi!.Trim());
                    rejCmd.Parameters.AddWithValue("@Admin", adminMaNV);
                    rejCmd.Parameters.AddWithValue("@ID", id);
                    rejCmd.ExecuteNonQuery();

                    tx.Commit();
                    return (true, "NONE", $"Đã từ chối yêu cầu của '{targetMaNV}'.", null, targetMaNV);
                }
            }
            catch (Exception ex)
            {
                try { tx.Rollback(); } catch { }
                return (false, "INTERNAL_ERROR", ex.Message, null, null);
            }
        }

        public bool DatLaiMatKhau(string maNV, string matKhauMoi, bool mustChangePassword = false)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
UPDATE dbo.NhanVien
SET MatKhauHash = @MatKhauHash, MustChangePassword = @MustChange
WHERE MaNV = @MaNV;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MatKhauHash", PasswordHelper.BamMatKhau(matKhauMoi));
            cmd.Parameters.AddWithValue("@MustChange", mustChangePassword);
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
            TimeSpan gioKetThuc = new TimeSpan(17, 0, 0);

            const string shiftSql = "SELECT TenCa, GioBatDau, GioKetThuc FROM dbo.CaLam WHERE MaCa = @MaCa;";
            using (var shiftCmd = new SqlCommand(shiftSql, conn))
            {
                shiftCmd.Parameters.AddWithValue("@MaCa", effectiveMaCa);
                using SqlDataReader r = shiftCmd.ExecuteReader();
                if (r.Read())
                {
                    tenCa = r["TenCa"].ToString() ?? tenCa;
                    gioBatDau = (TimeSpan)r["GioBatDau"];
                    gioKetThuc = (TimeSpan)r["GioKetThuc"];
                }
                else
                {
                    effectiveMaCa = "HC";
                }
            }

            LeaveCalcInput? todayLeave = LayDonNghiDaDuyetTheoNgay(conn, maNV.Trim(), DateTime.Today);
            DateTime gioVao = DateTime.Now;
            string trangThai = PayrollCalculator.DetermineAttendanceStatus(gioVao.TimeOfDay, null, gioBatDau, gioKetThuc, todayLeave);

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
SELECT cc.ID, cc.GioVao, cc.GioRa, cc.TrangThai,
       ISNULL(cl.GioBatDau, CAST('08:00:00' AS TIME)) AS GioBatDau,
       ISNULL(cl.GioKetThuc, CAST('17:00:00' AS TIME)) AS GioKetThuc
FROM dbo.ChamCong cc
LEFT JOIN dbo.CaLam cl ON cc.MaCa = cl.MaCa
WHERE cc.MaNV = @MaNV AND cc.NgayChamCong = @NgayChamCong;";

            int recordId;
            DateTime? gioVao;
            DateTime? gioRaHienTai;
            TimeSpan gioBatDauCa;
            TimeSpan gioKetThucCa;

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
                gioBatDauCa = (TimeSpan)r["GioBatDau"];
                gioKetThucCa = (TimeSpan)r["GioKetThuc"];
            }

            if (!gioVao.HasValue)
            {
                return (false, "NOT_CHECKED_IN", "Chưa có dữ liệu giờ vào hôm nay.", null);
            }

            if (gioRaHienTai.HasValue)
            {
                return (false, "ALREADY_CHECKED_OUT", "Bạn đã chấm công ra hôm nay rồi.", null);
            }

            LeaveCalcInput? todayLeave = LayDonNghiDaDuyetTheoNgay(conn, maNV.Trim(), DateTime.Today);
            DateTime gioRa = DateTime.Now;
            string trangThai = PayrollCalculator.DetermineAttendanceStatus(
                gioVao.Value.TimeOfDay,
                gioRa.TimeOfDay,
                gioBatDauCa,
                gioKetThucCa,
                todayLeave);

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

            bool deductLunch = todayLeave == null && (gioKetThucCa - gioBatDauCa).TotalHours >= 9.0;
            decimal soGioLam = PayrollCalculator.ComputeNetWorkedHours(gioVao.Value, gioRa, deductLunch);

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

            DateTime? tuNgay = null;
            DateTime? denNgay = null;
            if (thang >= 1 && thang <= 12 && nam >= 2000)
            {
                (DateTime s, DateTime e) = PayrollCalculator.GetPayrollCycleDates(thang, nam);
                tuNgay = s;
                denNgay = e;
            }

            const string sql = @"
SELECT
    cc.ID,
    cc.MaNV,
    nv.Ten AS TenNV,
    cc.NgayChamCong,
    cc.GioVao,
    cc.GioRa,
    cc.IP,
    cc.TrangThai,
    cc.MaCa,
    ISNULL(cl.TenCa, N'Ca hành chính') AS TenCa,
    cl.GioBatDau,
    cl.GioKetThuc,
    cc.AnhCheckIn
FROM dbo.ChamCong cc
INNER JOIN dbo.NhanVien nv ON cc.MaNV = nv.MaNV
LEFT JOIN dbo.CaLam cl ON cc.MaCa = cl.MaCa
WHERE (@MaNV IS NULL OR cc.MaNV = @MaNV)
  AND (@TuNgay IS NULL OR cc.NgayChamCong >= @TuNgay)
  AND (@DenNgay IS NULL OR cc.NgayChamCong <= @DenNgay)
ORDER BY cc.NgayChamCong DESC, cc.MaNV ASC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", string.IsNullOrWhiteSpace(maNV) ? (object)DBNull.Value : maNV.Trim());
            cmd.Parameters.AddWithValue("@TuNgay", tuNgay.HasValue ? (object)tuNgay.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@DenNgay", denNgay.HasValue ? (object)denNgay.Value : DBNull.Value);

            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                DateTime? gioVao = r["GioVao"] == DBNull.Value ? null : Convert.ToDateTime(r["GioVao"]);
                DateTime? gioRa = r["GioRa"] == DBNull.Value ? null : Convert.ToDateTime(r["GioRa"]);

                bool deductLunch = true;
                if (r["GioBatDau"] != DBNull.Value && r["GioKetThuc"] != DBNull.Value)
                    deductLunch = ((TimeSpan)r["GioKetThuc"] - (TimeSpan)r["GioBatDau"]).TotalHours >= 9.0;

                decimal soGio = (gioVao.HasValue && gioRa.HasValue && gioRa.Value >= gioVao.Value)
                    ? PayrollCalculator.ComputeNetWorkedHours(gioVao.Value, gioRa.Value, deductLunch)
                    : 0m;

                list.Add(new HistoryItemDto
                {
                    Id = Convert.ToInt32(r["ID"]),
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
SELECT MaNV, Ten, ChucVu,
       ISNULL(MucLuong, 8000000) AS MucLuong,
       ISNULL(SoNgayCongChuan, 26) AS SoNgayCongChuan,
       ISNULL(SoNgayPhepConLai, 1.00) AS SoNgayPhepConLai,
       ISNULL(MustChangePassword, 0) AS MustChangePassword
FROM dbo.NhanVien
ORDER BY CASE WHEN ChucVu = N'Admin' THEN 0 ELSE 1 END, MaNV;";

            using (var cmd = new SqlCommand(sql, conn))
            using (SqlDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new EmployeeDto
                    {
                        MaNV = r["MaNV"].ToString() ?? string.Empty,
                        Ten = r["Ten"].ToString() ?? string.Empty,
                        ChucVu = r["ChucVu"].ToString() ?? "NhanVien",
                        MucLuong = Convert.ToDecimal(r["MucLuong"]),
                        SoNgayCongChuan = Convert.ToInt32(r["SoNgayCongChuan"]),
                        SoNgayPhepConLai = Convert.ToDecimal(r["SoNgayPhepConLai"]),
                        MustChangePassword = Convert.ToBoolean(r["MustChangePassword"])
                    });
                }
            }

            foreach (EmployeeDto emp in list)
                emp.SoNgayPhepConLai = EnsureMonthlyLeaveAccrual(conn, emp.MaNV);

            return list;
        }

        public EmployeeDto? LayNhanVien(string maNV)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            decimal syncedLeave = EnsureMonthlyLeaveAccrual(conn, maNV);

            const string sql = @"
SELECT MaNV, Ten, ChucVu,
       ISNULL(MucLuong, 8000000) AS MucLuong,
       ISNULL(SoNgayCongChuan, 26) AS SoNgayCongChuan,
       ISNULL(SoNgayPhepConLai, 1.00) AS SoNgayPhepConLai,
       ISNULL(MustChangePassword, 0) AS MustChangePassword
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
                MucLuong = Convert.ToDecimal(r["MucLuong"]),
                SoNgayCongChuan = Convert.ToInt32(r["SoNgayCongChuan"]),
                SoNgayPhepConLai = syncedLeave,
                MustChangePassword = Convert.ToBoolean(r["MustChangePassword"])
            };
        }

        public (bool Success, string Message) CapNhatNhanVien(
            string maNV,
            string ten,
            string chucVu,
            decimal mucLuong,
            int soNgayCongChuan = 26,
            decimal? soNgayPhepConLai = null)
        {
            if (string.IsNullOrWhiteSpace(maNV) || string.IsNullOrWhiteSpace(ten))
                return (false, "Mã nhân viên và họ tên không được để trống.");

            if (mucLuong < 0)
                return (false, "Mức lương không được âm.");

            if (soNgayCongChuan < 1 || soNgayCongChuan > 31)
                return (false, "Số ngày công chuẩn phải từ 1 đến 31.");

            if (soNgayPhepConLai.HasValue && soNgayPhepConLai.Value < 0)
                return (false, "Số ngày phép còn lại không được âm.");

            string normalizedRole = string.Equals(chucVu, "Admin", StringComparison.OrdinalIgnoreCase)
                ? "Admin"
                : "NhanVien";

            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
UPDATE dbo.NhanVien
SET Ten = @Ten,
    ChucVu = @ChucVu,
    MucLuong = @MucLuong,
    SoNgayCongChuan = @SoNgayCongChuan,
    SoNgayPhepConLai = ISNULL(@SoNgayPhep, SoNgayPhepConLai)
WHERE MaNV = @MaNV;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
            cmd.Parameters.AddWithValue("@Ten", ten.Trim());
            cmd.Parameters.AddWithValue("@ChucVu", normalizedRole);
            cmd.Parameters.AddWithValue("@MucLuong", mucLuong);
            cmd.Parameters.AddWithValue("@SoNgayCongChuan", soNgayCongChuan);
            cmd.Parameters.AddWithValue("@SoNgayPhep", soNgayPhepConLai.HasValue ? (object)soNgayPhepConLai.Value : DBNull.Value);

            int rows = cmd.ExecuteNonQuery();
            return rows > 0
                ? (true, "Cập nhật thông tin nhân viên thành công.")
                : (false, "Không tìm thấy nhân viên cần cập nhật.");
        }

        public (bool Success, string ErrorCode, string Message) XoaNhanVien(string maNV, string adminMaNV)
        {
            if (string.IsNullOrWhiteSpace(maNV))
                return (false, "MISSING_FIELD", "Vui lòng chọn mã nhân viên cần xóa.");

            string cleanMaNV = maNV.Trim();
            string cleanAdmin = adminMaNV.Trim();

            if (string.Equals(cleanMaNV, cleanAdmin, StringComparison.OrdinalIgnoreCase))
                return (false, "CANNOT_DELETE_SELF", "Bạn không thể tự xóa tài khoản Admin đang đăng nhập.");

            if (string.Equals(cleanMaNV, "ADMIN", StringComparison.OrdinalIgnoreCase))
                return (false, "CANNOT_DELETE_ADMIN", "Không thể xóa tài khoản quản trị mặc định (ADMIN).");

            using SqlConnection conn = GetConnection();
            conn.Open();
            using SqlTransaction tx = conn.BeginTransaction();
            try
            {
                string? targetRole = null;
                const string selSql = "SELECT ChucVu FROM dbo.NhanVien WITH (UPDLOCK) WHERE MaNV = @MaNV;";
                using (var selCmd = new SqlCommand(selSql, conn, tx))
                {
                    selCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                    object? val = selCmd.ExecuteScalar();
                    if (val != null && val != DBNull.Value)
                        targetRole = val.ToString();
                }

                if (string.IsNullOrWhiteSpace(targetRole))
                {
                    tx.Rollback();
                    return (false, "NOT_FOUND", $"Không tìm thấy nhân viên '{cleanMaNV}'.");
                }

                if (string.Equals(targetRole, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    const string adminCountSql = "SELECT COUNT(1) FROM dbo.NhanVien WHERE ChucVu = N'Admin';";
                    using var cntCmd = new SqlCommand(adminCountSql, conn, tx);
                    int adminCount = Convert.ToInt32(cntCmd.ExecuteScalar());
                    if (adminCount <= 1)
                    {
                        tx.Rollback();
                        return (false, "CANNOT_DELETE_ADMIN", "Không thể xóa quản trị viên cuối cùng của hệ thống.");
                    }
                }

                const string cascadeSql = @"
DELETE FROM dbo.BangLuong WHERE MaNV = @MaNV;
DELETE FROM dbo.ChamCong WHERE MaNV = @MaNV;
DELETE FROM dbo.DonNghiPhep WHERE MaNV = @MaNV;
DELETE FROM dbo.LichSuCongPhep WHERE MaNV = @MaNV;
DELETE FROM dbo.TangCa WHERE MaNV = @MaNV;
DELETE FROM dbo.AttendanceEditLogs WHERE MaNV = @MaNV;
DELETE FROM dbo.PasswordResetLogs WHERE MaNV = @MaNV;
DELETE FROM dbo.NhanVien WHERE MaNV = @MaNV;";
                using (var delCmd = new SqlCommand(cascadeSql, conn, tx))
                {
                    delCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                    delCmd.ExecuteNonQuery();
                }

                tx.Commit();
                return (true, "NONE", $"Đã xóa vĩnh viễn tài khoản nhân viên '{cleanMaNV}' và toàn bộ dữ liệu liên quan.");
            }
            catch (Exception ex)
            {
                try { tx.Rollback(); } catch { }
                return (false, "INTERNAL_ERROR", ex.Message);
            }
        }

        // ==================== LEAVE MANAGEMENT ====================

        public MyLeaveDataResponseDto LayDuLieuNghiPhepCuaNhanVien(string maNV)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            string cleanMaNV = maNV.Trim();
            decimal balance = EnsureMonthlyLeaveAccrual(conn, cleanMaNV);

            string? lastMonth = null;
            using (var mCmd = new SqlCommand("SELECT ThangCongPhepGanNhat FROM dbo.NhanVien WHERE MaNV = @MaNV;", conn))
            {
                mCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                object? val = mCmd.ExecuteScalar();
                lastMonth = val == null || val == DBNull.Value ? null : val.ToString();
            }

            return new MyLeaveDataResponseDto
            {
                SoNgayPhepConLai = balance,
                ThangCongPhepGanNhat = lastMonth,
                DanhSachDon = QueryLeaveRequests(conn, cleanMaNV, null)
            };
        }

        public List<LeaveRequestDto> LayTatCaDonNghiPhep(string? trangThai = null)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();
            return QueryLeaveRequests(conn, null, trangThai);
        }

        private static List<LeaveRequestDto> QueryLeaveRequests(SqlConnection conn, string? maNV, string? trangThai)
        {
            var list = new List<LeaveRequestDto>();
            const string sql = @"
SELECT d.ID, d.MaNV, nv.Ten AS TenNV, ISNULL(nv.SoNgayPhepConLai, 0) AS SoNgayPhepConLai,
       d.NgayNghi, d.ThoiLuong, d.SoNgay, d.LoaiNghi, d.LyDo, d.TrangThai,
       d.NguoiDuyet, d.LyDoTuChoi, d.NgayTao, d.NgayDuyet
FROM dbo.DonNghiPhep d
INNER JOIN dbo.NhanVien nv ON d.MaNV = nv.MaNV
WHERE (@MaNV IS NULL OR d.MaNV = @MaNV)
  AND (@TrangThai IS NULL OR d.TrangThai = @TrangThai)
ORDER BY CASE WHEN d.TrangThai = N'ChoDuyet' THEN 0 ELSE 1 END, d.NgayNghi DESC, d.ID DESC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", string.IsNullOrWhiteSpace(maNV) ? (object)DBNull.Value : maNV.Trim());
            cmd.Parameters.AddWithValue("@TrangThai", string.IsNullOrWhiteSpace(trangThai) ? (object)DBNull.Value : trangThai.Trim());
            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new LeaveRequestDto
                {
                    ID = Convert.ToInt32(r["ID"]),
                    MaNV = r["MaNV"].ToString() ?? string.Empty,
                    TenNV = r["TenNV"].ToString() ?? string.Empty,
                    SoNgayPhepConLai = Convert.ToDecimal(r["SoNgayPhepConLai"]),
                    NgayNghi = Convert.ToDateTime(r["NgayNghi"]).ToString("yyyy-MM-dd"),
                    ThoiLuong = r["ThoiLuong"].ToString() ?? "CaNgay",
                    SoNgay = Convert.ToDecimal(r["SoNgay"]),
                    LoaiNghi = r["LoaiNghi"].ToString() ?? "CoLuong",
                    LyDo = r["LyDo"].ToString() ?? string.Empty,
                    TrangThai = r["TrangThai"].ToString() ?? "ChoDuyet",
                    NguoiDuyet = r["NguoiDuyet"] == DBNull.Value ? null : r["NguoiDuyet"].ToString(),
                    LyDoTuChoi = r["LyDoTuChoi"] == DBNull.Value ? null : r["LyDoTuChoi"].ToString(),
                    NgayTao = Convert.ToDateTime(r["NgayTao"]).ToString("yyyy-MM-dd HH:mm:ss"),
                    NgayDuyet = r["NgayDuyet"] == DBNull.Value ? null : Convert.ToDateTime(r["NgayDuyet"]).ToString("yyyy-MM-dd HH:mm:ss")
                });
            }
            return list;
        }

        public (bool Success, string ErrorCode, string Message, decimal NewLeaveBalance) TaoDonNghiPhep(
            string maNV,
            DateTime ngayNghi,
            string thoiLuong,
            string loaiNghi,
            string lyDo)
        {
            if (string.IsNullOrWhiteSpace(lyDo))
                return (false, "MISSING_REASON", "Vui lòng nhập lý do xin nghỉ.", 0m);

            string normThoiLuong = thoiLuong?.Trim() switch
            {
                "NuaNgaySang" => "NuaNgaySang",
                "NuaNgayChieu" => "NuaNgayChieu",
                _ => "CaNgay"
            };
            decimal soNgay = normThoiLuong == "CaNgay" ? 1.0m : 0.5m;
            string normLoaiNghi = string.Equals(loaiNghi?.Trim(), "KhongLuong", StringComparison.OrdinalIgnoreCase)
                ? "KhongLuong"
                : "CoLuong";

            string cleanMaNV = maNV.Trim();
            using SqlConnection conn = GetConnection();
            conn.Open();

            decimal balance = EnsureMonthlyLeaveAccrual(conn, cleanMaNV);

            if (normLoaiNghi == "CoLuong" && balance < soNgay)
            {
                return (
                    false,
                    "INSUFFICIENT_LEAVE",
                    $"Số ngày phép có lương còn lại ({balance:0.0}) không đủ cho đơn {soNgay:0.0} ngày. Bạn có thể chọn 'Nghỉ không lương'.",
                    balance);
            }

            const string dupSql = @"
SELECT COUNT(1)
FROM dbo.DonNghiPhep
WHERE MaNV = @MaNV AND NgayNghi = @NgayNghi AND TrangThai IN (N'ChoDuyet', N'DaDuyet')
  AND (ThoiLuong = N'CaNgay' OR @ThoiLuong = N'CaNgay' OR ThoiLuong = @ThoiLuong);";
            using (var dupCmd = new SqlCommand(dupSql, conn))
            {
                dupCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                dupCmd.Parameters.AddWithValue("@NgayNghi", ngayNghi.Date);
                dupCmd.Parameters.AddWithValue("@ThoiLuong", normThoiLuong);
                if (Convert.ToInt32(dupCmd.ExecuteScalar()) > 0)
                    return (false, "DUPLICATE_LEAVE", $"Đã có đơn nghỉ trùng thời gian vào ngày {ngayNghi:dd/MM/yyyy}.", balance);
            }

            const string insSql = @"
INSERT INTO dbo.DonNghiPhep (MaNV, NgayNghi, ThoiLuong, SoNgay, LoaiNghi, LyDo, TrangThai)
VALUES (@MaNV, @NgayNghi, @ThoiLuong, @SoNgay, @LoaiNghi, @LyDo, N'ChoDuyet');";
            using var cmd = new SqlCommand(insSql, conn);
            cmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
            cmd.Parameters.AddWithValue("@NgayNghi", ngayNghi.Date);
            cmd.Parameters.AddWithValue("@ThoiLuong", normThoiLuong);
            cmd.Parameters.AddWithValue("@SoNgay", soNgay);
            cmd.Parameters.AddWithValue("@LoaiNghi", normLoaiNghi);
            cmd.Parameters.AddWithValue("@LyDo", lyDo.Trim());
            cmd.ExecuteNonQuery();

            return (true, "NONE", "Đã gửi đơn xin nghỉ phép thành công! Đang chờ Admin duyệt.", balance);
        }

        public (bool Success, string ErrorCode, string Message) DuyetDonNghiPhep(
            int id,
            string adminMaNV,
            bool approve,
            string? lyDoTuChoi)
        {
            if (!approve && string.IsNullOrWhiteSpace(lyDoTuChoi))
                return (false, "MISSING_REASON", "Vui lòng nhập lý do từ chối đơn.");

            using SqlConnection conn = GetConnection();
            conn.Open();
            using SqlTransaction tx = conn.BeginTransaction();
            try
            {
                string maNV;
                string loaiNghi;
                decimal soNgay;
                string trangThai;

                const string selSql = @"
SELECT MaNV, LoaiNghi, SoNgay, TrangThai
FROM dbo.DonNghiPhep WITH (UPDLOCK)
WHERE ID = @ID;";
                using (var selCmd = new SqlCommand(selSql, conn, tx))
                {
                    selCmd.Parameters.AddWithValue("@ID", id);
                    using SqlDataReader r = selCmd.ExecuteReader();
                    if (!r.Read())
                    {
                        tx.Rollback();
                        return (false, "NOT_FOUND", "Không tìm thấy đơn xin nghỉ phép.");
                    }
                    maNV = r["MaNV"].ToString() ?? string.Empty;
                    loaiNghi = r["LoaiNghi"].ToString() ?? "KhongLuong";
                    soNgay = Convert.ToDecimal(r["SoNgay"]);
                    trangThai = r["TrangThai"].ToString() ?? string.Empty;
                }

                if (!string.Equals(trangThai, "ChoDuyet", StringComparison.OrdinalIgnoreCase))
                {
                    tx.Rollback();
                    return (false, "ALREADY_REVIEWED", "Đơn này đã được xử lý trước đó.");
                }

                if (approve)
                {
                    if (string.Equals(loaiNghi, "CoLuong", StringComparison.OrdinalIgnoreCase))
                    {
                        const string balSql = "SELECT ISNULL(SoNgayPhepConLai, 0) FROM dbo.NhanVien WITH (UPDLOCK) WHERE MaNV = @MaNV;";
                        using var balCmd = new SqlCommand(balSql, conn, tx);
                        balCmd.Parameters.AddWithValue("@MaNV", maNV);
                        decimal currentBal = Convert.ToDecimal(balCmd.ExecuteScalar());
                        if (currentBal < soNgay)
                        {
                            tx.Rollback();
                            return (false, "INSUFFICIENT_LEAVE", $"Nhân viên '{maNV}' chỉ còn {currentBal:0.0} ngày phép, không đủ trừ {soNgay:0.0} ngày.");
                        }

                        const string dedSql = "UPDATE dbo.NhanVien SET SoNgayPhepConLai = SoNgayPhepConLai - @SoNgay WHERE MaNV = @MaNV;";
                        using var dedCmd = new SqlCommand(dedSql, conn, tx);
                        dedCmd.Parameters.AddWithValue("@SoNgay", soNgay);
                        dedCmd.Parameters.AddWithValue("@MaNV", maNV);
                        dedCmd.ExecuteNonQuery();
                    }

                    const string appSql = @"
UPDATE dbo.DonNghiPhep
SET TrangThai = N'DaDuyet', NguoiDuyet = @Admin, NgayDuyet = SYSDATETIME()
WHERE ID = @ID;";
                    using var appCmd = new SqlCommand(appSql, conn, tx);
                    appCmd.Parameters.AddWithValue("@Admin", adminMaNV);
                    appCmd.Parameters.AddWithValue("@ID", id);
                    appCmd.ExecuteNonQuery();

                    tx.Commit();
                    return (true, "NONE", $"Đã duyệt đơn nghỉ {(loaiNghi == "CoLuong" ? "có lương" : "không lương")} ({soNgay:0.0} ngày) cho '{maNV}'.");
                }
                else
                {
                    const string rejSql = @"
UPDATE dbo.DonNghiPhep
SET TrangThai = N'TuChoi', LyDoTuChoi = @LyDo, NguoiDuyet = @Admin, NgayDuyet = SYSDATETIME()
WHERE ID = @ID;";
                    using var rejCmd = new SqlCommand(rejSql, conn, tx);
                    rejCmd.Parameters.AddWithValue("@LyDo", lyDoTuChoi!.Trim());
                    rejCmd.Parameters.AddWithValue("@Admin", adminMaNV);
                    rejCmd.Parameters.AddWithValue("@ID", id);
                    rejCmd.ExecuteNonQuery();

                    tx.Commit();
                    return (true, "NONE", $"Đã từ chối đơn xin nghỉ của '{maNV}'.");
                }
            }
            catch (Exception ex)
            {
                try { tx.Rollback(); } catch { }
                return (false, "INTERNAL_ERROR", ex.Message);
            }
        }

        private static LeaveCalcInput? LayDonNghiDaDuyetTheoNgay(SqlConnection conn, string maNV, DateTime ngay)
        {
            const string sql = @"
SELECT TOP 1 NgayNghi, ThoiLuong, SoNgay, LoaiNghi
FROM dbo.DonNghiPhep
WHERE MaNV = @MaNV AND NgayNghi = @Ngay AND TrangThai = N'DaDuyet';";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV);
            cmd.Parameters.AddWithValue("@Ngay", ngay.Date);
            using SqlDataReader r = cmd.ExecuteReader();
            if (!r.Read())
                return null;
            return new LeaveCalcInput
            {
                NgayNghi = Convert.ToDateTime(r["NgayNghi"]),
                ThoiLuong = r["ThoiLuong"].ToString() ?? "CaNgay",
                SoNgay = Convert.ToDecimal(r["SoNgay"]),
                LoaiNghi = r["LoaiNghi"].ToString() ?? "CoLuong"
            };
        }

        // ==================== OVERTIME (ADMIN CREATES, CLIENT VIEWS) ====================

        public (bool Success, string ErrorCode, string Message) TaoTangCa(
            string maNV,
            DateTime ngayTangCa,
            TimeSpan? tuGio,
            TimeSpan? denGio,
            decimal soGio,
            decimal heSoLuong,
            string? ghiChu,
            string adminMaNV)
        {
            if (string.IsNullOrWhiteSpace(maNV))
                return (false, "MISSING_FIELD", "Vui lòng chọn nhân viên.");
            if (soGio <= 0 || soGio > 24)
                return (false, "INVALID_DATA", "Số giờ tăng ca phải > 0 và <= 24.");
            if (heSoLuong < 1.0m || heSoLuong > 5.0m)
                return (false, "INVALID_DATA", "Hệ số lương tăng ca phải từ 1.0 đến 5.0.");

            string cleanMaNV = maNV.Trim();
            using SqlConnection conn = GetConnection();
            conn.Open();

            using (var checkEmp = new SqlCommand("SELECT COUNT(1) FROM dbo.NhanVien WHERE MaNV = @MaNV;", conn))
            {
                checkEmp.Parameters.AddWithValue("@MaNV", cleanMaNV);
                if (Convert.ToInt32(checkEmp.ExecuteScalar()) == 0)
                    return (false, "NOT_FOUND", $"Không tìm thấy nhân viên '{cleanMaNV}'.");
            }

            const string insSql = @"
INSERT INTO dbo.TangCa (MaNV, NgayTangCa, TuGio, DenGio, SoGio, HeSoLuong, GhiChu, NguoiTao)
VALUES (@MaNV, @Ngay, @TuGio, @DenGio, @SoGio, @HeSo, @GhiChu, @NguoiTao);";
            using var cmd = new SqlCommand(insSql, conn);
            cmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
            cmd.Parameters.AddWithValue("@Ngay", ngayTangCa.Date);
            cmd.Parameters.AddWithValue("@TuGio", tuGio.HasValue ? (object)tuGio.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@DenGio", denGio.HasValue ? (object)denGio.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@SoGio", Math.Round(soGio, 2, MidpointRounding.AwayFromZero));
            cmd.Parameters.AddWithValue("@HeSo", Math.Round(heSoLuong, 2, MidpointRounding.AwayFromZero));
            cmd.Parameters.AddWithValue("@GhiChu", string.IsNullOrWhiteSpace(ghiChu) ? (object)DBNull.Value : ghiChu.Trim());
            cmd.Parameters.AddWithValue("@NguoiTao", adminMaNV);
            cmd.ExecuteNonQuery();

            return (true, "NONE", $"Đã tạo ca tăng ca {soGio:0.##}h (x{heSoLuong:0.##}) cho '{cleanMaNV}' ngày {ngayTangCa:dd/MM/yyyy}.");
        }

        public List<OvertimeDto> LayDanhSachTangCa(string? maNV, int thang = 0, int nam = 0)
        {
            var list = new List<OvertimeDto>();
            using SqlConnection conn = GetConnection();
            conn.Open();

            DateTime? tuNgay = null;
            DateTime? denNgay = null;
            if (thang >= 1 && thang <= 12 && nam >= 2000)
            {
                (DateTime s, DateTime e) = PayrollCalculator.GetPayrollCycleDates(thang, nam);
                tuNgay = s;
                denNgay = e;
            }

            const string sql = @"
SELECT t.ID, t.MaNV, nv.Ten AS TenNV, t.NgayTangCa, t.TuGio, t.DenGio,
       t.SoGio, t.HeSoLuong, t.GhiChu, t.NguoiTao, t.NgayTao
FROM dbo.TangCa t
INNER JOIN dbo.NhanVien nv ON t.MaNV = nv.MaNV
WHERE (@MaNV IS NULL OR t.MaNV = @MaNV)
  AND (@TuNgay IS NULL OR t.NgayTangCa >= @TuNgay)
  AND (@DenNgay IS NULL OR t.NgayTangCa <= @DenNgay)
ORDER BY t.NgayTangCa DESC, t.ID DESC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", string.IsNullOrWhiteSpace(maNV) ? (object)DBNull.Value : maNV.Trim());
            cmd.Parameters.AddWithValue("@TuNgay", tuNgay.HasValue ? (object)tuNgay.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@DenNgay", denNgay.HasValue ? (object)denNgay.Value : DBNull.Value);

            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                TimeSpan? tu = r["TuGio"] == DBNull.Value ? null : (TimeSpan)r["TuGio"];
                TimeSpan? den = r["DenGio"] == DBNull.Value ? null : (TimeSpan)r["DenGio"];
                list.Add(new OvertimeDto
                {
                    ID = Convert.ToInt32(r["ID"]),
                    MaNV = r["MaNV"].ToString() ?? string.Empty,
                    TenNV = r["TenNV"].ToString() ?? string.Empty,
                    NgayTangCa = Convert.ToDateTime(r["NgayTangCa"]).ToString("yyyy-MM-dd"),
                    TuGio = tu?.ToString(@"hh\:mm"),
                    DenGio = den?.ToString(@"hh\:mm"),
                    SoGio = Convert.ToDecimal(r["SoGio"]),
                    HeSoLuong = Convert.ToDecimal(r["HeSoLuong"]),
                    GhiChu = r["GhiChu"] == DBNull.Value ? null : r["GhiChu"].ToString(),
                    NguoiTao = r["NguoiTao"].ToString() ?? "ADMIN",
                    NgayTao = Convert.ToDateTime(r["NgayTao"]).ToString("yyyy-MM-dd HH:mm:ss")
                });
            }
            return list;
        }

        public bool XoaTangCa(int id)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();
            using var cmd = new SqlCommand("DELETE FROM dbo.TangCa WHERE ID = @ID;", conn);
            cmd.Parameters.AddWithValue("@ID", id);
            return cmd.ExecuteNonQuery() > 0;
        }

        // ==================== ATTENDANCE CORRECTION + AUDIT LOG ====================

        public (bool Success, string ErrorCode, string Message) ChinhSuaCong(
            string maNV,
            DateTime ngayChamCong,
            DateTime? gioVaoMoi,
            DateTime? gioRaMoi,
            string maCa,
            string trangThaiMoi,
            string lyDo,
            string adminMaNV)
        {
            if (string.IsNullOrWhiteSpace(maNV))
                return (false, "MISSING_FIELD", "Vui lòng chọn nhân viên.");

            if (string.IsNullOrWhiteSpace(lyDo))
                return (false, "MISSING_REASON", "Bắt buộc phải nhập lý do chỉnh sửa công để lưu Audit Log.");

            if (gioVaoMoi.HasValue && gioRaMoi.HasValue && gioRaMoi.Value < gioVaoMoi.Value)
                return (false, "INVALID_DATA", "Giờ ra mới không được nhỏ hơn giờ vào mới.");

            string cleanMaNV = maNV.Trim();
            string cleanMaCa = string.IsNullOrWhiteSpace(maCa) ? "HC" : maCa.Trim();
            string cleanStatus = trangThaiMoi switch
            {
                "DiMuon" or "VeSom" or "DiMuonVeSom" or "ChuaCheckOut" => trangThaiMoi,
                _ => "DungGio"
            };

            using SqlConnection conn = GetConnection();
            conn.Open();
            using SqlTransaction tx = conn.BeginTransaction();
            try
            {
                int? existingId = null;
                DateTime? gioVaoCu = null;
                DateTime? gioRaCu = null;
                string? trangThaiCu = null;

                const string selSql = @"
SELECT ID, GioVao, GioRa, TrangThai
FROM dbo.ChamCong WITH (UPDLOCK)
WHERE MaNV = @MaNV AND NgayChamCong = @Ngay;";
                using (var selCmd = new SqlCommand(selSql, conn, tx))
                {
                    selCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                    selCmd.Parameters.AddWithValue("@Ngay", ngayChamCong.Date);
                    using SqlDataReader r = selCmd.ExecuteReader();
                    if (r.Read())
                    {
                        existingId = Convert.ToInt32(r["ID"]);
                        gioVaoCu = r["GioVao"] == DBNull.Value ? null : Convert.ToDateTime(r["GioVao"]);
                        gioRaCu = r["GioRa"] == DBNull.Value ? null : Convert.ToDateTime(r["GioRa"]);
                        trangThaiCu = r["TrangThai"]?.ToString();
                    }
                }

                if (existingId.HasValue)
                {
                    const string updSql = @"
UPDATE dbo.ChamCong
SET GioVao = @GioVao, GioRa = @GioRa, MaCa = @MaCa, TrangThai = @TrangThai
WHERE ID = @ID;";
                    using var updCmd = new SqlCommand(updSql, conn, tx);
                    updCmd.Parameters.AddWithValue("@GioVao", gioVaoMoi.HasValue ? (object)gioVaoMoi.Value : DBNull.Value);
                    updCmd.Parameters.AddWithValue("@GioRa", gioRaMoi.HasValue ? (object)gioRaMoi.Value : DBNull.Value);
                    updCmd.Parameters.AddWithValue("@MaCa", cleanMaCa);
                    updCmd.Parameters.AddWithValue("@TrangThai", cleanStatus);
                    updCmd.Parameters.AddWithValue("@ID", existingId.Value);
                    updCmd.ExecuteNonQuery();
                }
                else
                {
                    const string insSql = @"
INSERT INTO dbo.ChamCong (MaNV, NgayChamCong, GioVao, GioRa, IP, TrangThai, MaCa)
VALUES (@MaNV, @Ngay, @GioVao, @GioRa, 'ADMIN-EDIT', @TrangThai, @MaCa);";
                    using var insCmd = new SqlCommand(insSql, conn, tx);
                    insCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                    insCmd.Parameters.AddWithValue("@Ngay", ngayChamCong.Date);
                    insCmd.Parameters.AddWithValue("@GioVao", gioVaoMoi.HasValue ? (object)gioVaoMoi.Value : DBNull.Value);
                    insCmd.Parameters.AddWithValue("@GioRa", gioRaMoi.HasValue ? (object)gioRaMoi.Value : DBNull.Value);
                    insCmd.Parameters.AddWithValue("@TrangThai", cleanStatus);
                    insCmd.Parameters.AddWithValue("@MaCa", cleanMaCa);
                    insCmd.ExecuteNonQuery();
                }

                const string logSql = @"
INSERT INTO dbo.AttendanceEditLogs
    (MaNV, NgayChamCong, GioVaoCu, GioRaCu, TrangThaiCu, GioVaoMoi, GioRaMoi, TrangThaiMoi, NguoiSua, LyDo)
VALUES
    (@MaNV, @Ngay, @VaoCu, @RaCu, @StatusCu, @VaoMoi, @RaMoi, @StatusMoi, @NguoiSua, @LyDo);";
                using (var logCmd = new SqlCommand(logSql, conn, tx))
                {
                    logCmd.Parameters.AddWithValue("@MaNV", cleanMaNV);
                    logCmd.Parameters.AddWithValue("@Ngay", ngayChamCong.Date);
                    logCmd.Parameters.AddWithValue("@VaoCu", gioVaoCu.HasValue ? (object)gioVaoCu.Value : DBNull.Value);
                    logCmd.Parameters.AddWithValue("@RaCu", gioRaCu.HasValue ? (object)gioRaCu.Value : DBNull.Value);
                    logCmd.Parameters.AddWithValue("@StatusCu", string.IsNullOrWhiteSpace(trangThaiCu) ? (object)DBNull.Value : trangThaiCu);
                    logCmd.Parameters.AddWithValue("@VaoMoi", gioVaoMoi.HasValue ? (object)gioVaoMoi.Value : DBNull.Value);
                    logCmd.Parameters.AddWithValue("@RaMoi", gioRaMoi.HasValue ? (object)gioRaMoi.Value : DBNull.Value);
                    logCmd.Parameters.AddWithValue("@StatusMoi", cleanStatus);
                    logCmd.Parameters.AddWithValue("@NguoiSua", adminMaNV);
                    logCmd.Parameters.AddWithValue("@LyDo", lyDo.Trim());
                    logCmd.ExecuteNonQuery();
                }

                tx.Commit();
                return (true, "NONE", $"Đã chỉnh sửa công ngày {ngayChamCong:dd/MM/yyyy} cho '{cleanMaNV}' và lưu Audit Log.");
            }
            catch (Exception ex)
            {
                try { tx.Rollback(); } catch { }
                return (false, "INTERNAL_ERROR", ex.Message);
            }
        }

        public List<AttendanceEditLogDto> LayNhatKySuaCong(string? maNV, int thang = 0, int nam = 0)
        {
            var list = new List<AttendanceEditLogDto>();
            using SqlConnection conn = GetConnection();
            conn.Open();

            DateTime? tuNgay = null;
            DateTime? denNgay = null;
            if (thang >= 1 && thang <= 12 && nam >= 2000)
            {
                (DateTime s, DateTime e) = PayrollCalculator.GetPayrollCycleDates(thang, nam);
                tuNgay = s;
                denNgay = e;
            }

            const string sql = @"
SELECT l.ID, l.MaNV, nv.Ten AS TenNV, l.NgayChamCong,
       l.GioVaoCu, l.GioRaCu, l.TrangThaiCu,
       l.GioVaoMoi, l.GioRaMoi, l.TrangThaiMoi,
       l.NguoiSua, l.ThoiGianSua, l.LyDo
FROM dbo.AttendanceEditLogs l
INNER JOIN dbo.NhanVien nv ON l.MaNV = nv.MaNV
WHERE (@MaNV IS NULL OR l.MaNV = @MaNV)
  AND (@TuNgay IS NULL OR l.NgayChamCong >= @TuNgay)
  AND (@DenNgay IS NULL OR l.NgayChamCong <= @DenNgay)
ORDER BY l.ThoiGianSua DESC, l.ID DESC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", string.IsNullOrWhiteSpace(maNV) ? (object)DBNull.Value : maNV.Trim());
            cmd.Parameters.AddWithValue("@TuNgay", tuNgay.HasValue ? (object)tuNgay.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@DenNgay", denNgay.HasValue ? (object)denNgay.Value : DBNull.Value);

            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                DateTime? vCu = r["GioVaoCu"] == DBNull.Value ? null : Convert.ToDateTime(r["GioVaoCu"]);
                DateTime? rCu = r["GioRaCu"] == DBNull.Value ? null : Convert.ToDateTime(r["GioRaCu"]);
                DateTime? vMoi = r["GioVaoMoi"] == DBNull.Value ? null : Convert.ToDateTime(r["GioVaoMoi"]);
                DateTime? rMoi = r["GioRaMoi"] == DBNull.Value ? null : Convert.ToDateTime(r["GioRaMoi"]);

                list.Add(new AttendanceEditLogDto
                {
                    ID = Convert.ToInt32(r["ID"]),
                    MaNV = r["MaNV"].ToString() ?? string.Empty,
                    TenNV = r["TenNV"].ToString() ?? string.Empty,
                    NgayChamCong = Convert.ToDateTime(r["NgayChamCong"]).ToString("yyyy-MM-dd"),
                    GioVaoCu = vCu?.ToString("HH:mm:ss") ?? "-",
                    GioRaCu = rCu?.ToString("HH:mm:ss") ?? "-",
                    TrangThaiCu = r["TrangThaiCu"] == DBNull.Value ? "Chưa có" : r["TrangThaiCu"].ToString() ?? "",
                    GioVaoMoi = vMoi?.ToString("HH:mm:ss") ?? "-",
                    GioRaMoi = rMoi?.ToString("HH:mm:ss") ?? "-",
                    TrangThaiMoi = r["TrangThaiMoi"].ToString() ?? "",
                    NguoiSua = r["NguoiSua"].ToString() ?? "",
                    ThoiGianSua = Convert.ToDateTime(r["ThoiGianSua"]).ToString("yyyy-MM-dd HH:mm:ss"),
                    LyDo = r["LyDo"].ToString() ?? ""
                });
            }
            return list;
        }

        // ==================== CYCLE-25 PAYROLL & DAILY EARNINGS ====================

        public PayrollSummaryDto? TinhLuongThang(string maNV, int thang, int nam, bool forceRecalculate = false, DateTime? asOfDate = null)
        {
            EmployeeDto? emp = LayNhanVien(maNV);
            if (emp == null)
                return null;

            DateTime refDate = (asOfDate ?? DateTime.Today).Date;
            (DateTime startDate, DateTime endDate) = PayrollCalculator.GetPayrollCycleDates(thang, nam);
            DateTime queryEnd = refDate > endDate ? refDate : endDate;

            using SqlConnection conn = GetConnection();
            conn.Open();

            PayrollSummaryDto? frozen = LayPhieuLuongDaChot(conn, emp, thang, nam);
            List<AttendanceCalcInput> inputs = LayAttendanceInputs(conn, emp.MaNV, startDate, queryEnd);
            List<LeaveCalcInput> leaves = LayApprovedLeavesForEmployee(conn, emp.MaNV, startDate, queryEnd);
            List<OvertimeCalcInput> ots = LayOvertimesForEmployee(conn, emp.MaNV, startDate, queryEnd);

            if (frozen != null && !forceRecalculate)
            {
                // Luôn gắn thêm thu nhập hôm nay (HomNay) để hiển thị chính xác trên UI mà không thay đổi số liệu kỳ cũ đã chốt
                PayrollSummaryDto liveToday = PayrollCalculator.CalculateMonthlyPayroll(emp, thang, nam, inputs, leaves, ots, refDate);
                frozen.HomNay = liveToday.HomNay;
                return frozen;
            }

            PayrollSummaryDto calc = PayrollCalculator.CalculateMonthlyPayroll(emp, thang, nam, inputs, leaves, ots, refDate);

            // Vào ngày 25 (hoặc sau khi kỳ kết thúc), tự động chốt bản ghi bảng lương nếu chưa chốt
            if (frozen == null && PayrollCalculator.ShouldAutoClosePeriod(thang, nam, refDate))
            {
                calc = LuuBangLuong(calc, isAutoClosed: true);
            }
            else if (frozen != null)
            {
                calc.DaChotLuong = frozen.DaChotLuong;
                calc.IsAutoClosed = frozen.IsAutoClosed;
                calc.NgayTinhLuong = frozen.NgayTinhLuong;
            }

            return calc;
        }

        public List<PayrollSummaryDto> TinhLuongTatCa(int thang, int nam, bool forceRecalculate = false)
        {
            List<EmployeeDto> employees = LayDanhSachNhanVien();
            var result = new List<PayrollSummaryDto>(employees.Count);

            foreach (EmployeeDto emp in employees)
            {
                PayrollSummaryDto? summary = TinhLuongThang(emp.MaNV, thang, nam, forceRecalculate);
                if (summary != null)
                    result.Add(summary);
            }

            return result;
        }

        public List<PayrollSummaryDto> LayLichSuPhieuLuongDaChot(string maNV)
        {
            var list = new List<PayrollSummaryDto>();
            using SqlConnection conn = GetConnection();
            conn.Open();

            const string sql = @"
SELECT b.MaNV, nv.Ten AS TenNV, nv.ChucVu, b.Thang, b.Nam, b.TuNgay, b.DenNgay,
       b.MucLuongCoBan, b.SoNgayCongChuan, b.SoNgayCong,
       ISNULL(b.SoNgayNghiCoLuong, 0) AS SoNgayNghiCoLuong,
       ISNULL(b.SoNgayNghiKhongLuong, 0) AS SoNgayNghiKhongLuong,
       b.TongGioLam, b.SoLanDiMuon,
       ISNULL(b.TongPhutDiMuonVeSom, 0) AS TongPhutDiMuonVeSom,
       b.GioTangCa, b.LuongNgayCong, b.TienTangCa, b.TienPhatDiMuon, b.ThucLinh,
       ISNULL(b.IsAutoClosed, 0) AS IsAutoClosed, b.NgayTinhLuong
FROM dbo.BangLuong b
INNER JOIN dbo.NhanVien nv ON b.MaNV = nv.MaNV
WHERE b.MaNV = @MaNV
ORDER BY b.Nam DESC, b.Thang DESC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV.Trim());
            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(MapBangLuongRow(r));
            }
            return list;
        }

        public PayrollSummaryDto LuuBangLuong(PayrollSummaryDto p, bool isAutoClosed = false)
        {
            using SqlConnection conn = GetConnection();
            conn.Open();

            (DateTime s, DateTime e) = PayrollCalculator.GetPayrollCycleDates(p.Thang, p.Nam);
            DateTime now = DateTime.Now;
            const string sql = @"
MERGE dbo.BangLuong AS target
USING (SELECT @MaNV AS MaNV, @Thang AS Thang, @Nam AS Nam) AS src
ON target.MaNV = src.MaNV AND target.Thang = src.Thang AND target.Nam = src.Nam
WHEN MATCHED THEN
    UPDATE SET
        TuNgay               = @TuNgay,
        DenNgay              = @DenNgay,
        MucLuongCoBan        = @MucLuongCoBan,
        SoNgayCongChuan      = @SoNgayCongChuan,
        SoNgayCong           = @SoNgayCong,
        SoNgayNghiCoLuong    = @SoNgayNghiCoLuong,
        SoNgayNghiKhongLuong = @SoNgayNghiKhongLuong,
        TongGioLam           = @TongGioLam,
        SoLanDiMuon          = @SoLanDiMuon,
        TongPhutDiMuonVeSom  = @TongPhutDiMuonVeSom,
        GioTangCa            = @GioTangCa,
        LuongNgayCong        = @LuongNgayCong,
        TienTangCa           = @TienTangCa,
        TienPhatDiMuon       = @TienPhatDiMuon,
        ThucLinh             = @ThucLinh,
        IsAutoClosed         = @IsAutoClosed,
        NgayTinhLuong        = @NgayTinhLuong
WHEN NOT MATCHED THEN
    INSERT (MaNV, Thang, Nam, TuNgay, DenNgay, MucLuongCoBan, SoNgayCongChuan, SoNgayCong,
            SoNgayNghiCoLuong, SoNgayNghiKhongLuong, TongGioLam, SoLanDiMuon, TongPhutDiMuonVeSom,
            GioTangCa, LuongNgayCong, TienTangCa, TienPhatDiMuon, ThucLinh, IsAutoClosed, NgayTinhLuong)
    VALUES (@MaNV, @Thang, @Nam, @TuNgay, @DenNgay, @MucLuongCoBan, @SoNgayCongChuan, @SoNgayCong,
            @SoNgayNghiCoLuong, @SoNgayNghiKhongLuong, @TongGioLam, @SoLanDiMuon, @TongPhutDiMuonVeSom,
            @GioTangCa, @LuongNgayCong, @TienTangCa, @TienPhatDiMuon, @ThucLinh, @IsAutoClosed, @NgayTinhLuong);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", p.MaNV);
            cmd.Parameters.AddWithValue("@Thang", p.Thang);
            cmd.Parameters.AddWithValue("@Nam", p.Nam);
            cmd.Parameters.AddWithValue("@TuNgay", s);
            cmd.Parameters.AddWithValue("@DenNgay", e);
            cmd.Parameters.AddWithValue("@MucLuongCoBan", p.MucLuongCoBan);
            cmd.Parameters.AddWithValue("@SoNgayCongChuan", p.SoNgayCongChuan);
            cmd.Parameters.AddWithValue("@SoNgayCong", p.SoNgayCong);
            cmd.Parameters.AddWithValue("@SoNgayNghiCoLuong", p.SoNgayNghiCoLuong);
            cmd.Parameters.AddWithValue("@SoNgayNghiKhongLuong", p.SoNgayNghiKhongLuong);
            cmd.Parameters.AddWithValue("@TongGioLam", p.TongGioLam);
            cmd.Parameters.AddWithValue("@SoLanDiMuon", p.SoLanDiMuon);
            cmd.Parameters.AddWithValue("@TongPhutDiMuonVeSom", p.TongPhutDiMuonVeSom);
            cmd.Parameters.AddWithValue("@GioTangCa", p.GioTangCa);
            cmd.Parameters.AddWithValue("@LuongNgayCong", p.LuongNgayCong);
            cmd.Parameters.AddWithValue("@TienTangCa", p.TienTangCa);
            cmd.Parameters.AddWithValue("@TienPhatDiMuon", p.TienPhatDiMuon);
            cmd.Parameters.AddWithValue("@ThucLinh", p.ThucLinh);
            cmd.Parameters.AddWithValue("@IsAutoClosed", isAutoClosed);
            cmd.Parameters.AddWithValue("@NgayTinhLuong", now);
            cmd.ExecuteNonQuery();

            p.DaChotLuong = true;
            p.IsAutoClosed = isAutoClosed;
            p.NgayTinhLuong = now.ToString("yyyy-MM-dd HH:mm:ss");
            return p;
        }

        private static PayrollSummaryDto? LayPhieuLuongDaChot(SqlConnection conn, EmployeeDto emp, int thang, int nam)
        {
            const string sql = @"
SELECT b.MaNV, @TenNV AS TenNV, @ChucVu AS ChucVu, b.Thang, b.Nam, b.TuNgay, b.DenNgay,
       b.MucLuongCoBan, b.SoNgayCongChuan, b.SoNgayCong,
       ISNULL(b.SoNgayNghiCoLuong, 0) AS SoNgayNghiCoLuong,
       ISNULL(b.SoNgayNghiKhongLuong, 0) AS SoNgayNghiKhongLuong,
       b.TongGioLam, b.SoLanDiMuon,
       ISNULL(b.TongPhutDiMuonVeSom, 0) AS TongPhutDiMuonVeSom,
       b.GioTangCa, b.LuongNgayCong, b.TienTangCa, b.TienPhatDiMuon, b.ThucLinh,
       ISNULL(b.IsAutoClosed, 0) AS IsAutoClosed, b.NgayTinhLuong
FROM dbo.BangLuong b
WHERE b.MaNV = @MaNV AND b.Thang = @Thang AND b.Nam = @Nam;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", emp.MaNV);
            cmd.Parameters.AddWithValue("@TenNV", emp.Ten);
            cmd.Parameters.AddWithValue("@ChucVu", emp.ChucVu);
            cmd.Parameters.AddWithValue("@Thang", thang);
            cmd.Parameters.AddWithValue("@Nam", nam);

            using SqlDataReader r = cmd.ExecuteReader();
            return r.Read() ? MapBangLuongRow(r) : null;
        }

        private static PayrollSummaryDto MapBangLuongRow(SqlDataReader r)
        {
            int thang = Convert.ToInt32(r["Thang"]);
            int nam = Convert.ToInt32(r["Nam"]);
            (DateTime defS, DateTime defE) = PayrollCalculator.GetPayrollCycleDates(thang, nam);
            DateTime tu = r["TuNgay"] == DBNull.Value ? defS : Convert.ToDateTime(r["TuNgay"]);
            DateTime den = r["DenNgay"] == DBNull.Value ? defE : Convert.ToDateTime(r["DenNgay"]);

            decimal mucLuong = Convert.ToDecimal(r["MucLuongCoBan"]);
            int stdDays = Convert.ToInt32(r["SoNgayCongChuan"]);
            decimal exactDaily = stdDays > 0 ? mucLuong / stdDays : 0m;
            decimal soNgayCong = Convert.ToDecimal(r["SoNgayCong"]);
            decimal nghiCoLuong = Convert.ToDecimal(r["SoNgayNghiCoLuong"]);

            return new PayrollSummaryDto
            {
                MaNV = r["MaNV"].ToString() ?? string.Empty,
                TenNV = r["TenNV"].ToString() ?? string.Empty,
                ChucVu = r["ChucVu"].ToString() ?? "NhanVien",
                Thang = thang,
                Nam = nam,
                TuNgay = tu.ToString("yyyy-MM-dd"),
                DenNgay = den.ToString("yyyy-MM-dd"),
                KyLuongLabel = PayrollCalculator.FormatCycleLabel(thang, nam),
                MucLuongCoBan = mucLuong,
                SoNgayCongChuan = stdDays > 0 ? stdDays : PayrollCalculator.StandardWorkDaysPerMonth,
                SoNgayCongLamViec = Math.Max(0m, soNgayCong - nghiCoLuong),
                SoNgayNghiCoLuong = nghiCoLuong,
                SoNgayNghiKhongLuong = Convert.ToDecimal(r["SoNgayNghiKhongLuong"]),
                SoNgayCong = soNgayCong,
                TongGioLam = Convert.ToDecimal(r["TongGioLam"]),
                SoLanDiMuon = Convert.ToInt32(r["SoLanDiMuon"]),
                TongPhutDiMuonVeSom = Convert.ToInt32(r["TongPhutDiMuonVeSom"]),
                GioTangCa = Convert.ToDecimal(r["GioTangCa"]),
                DonGiaNgay = Math.Round(exactDaily, 0, MidpointRounding.AwayFromZero),
                DonGiaGio = Math.Round(exactDaily / PayrollCalculator.DefaultShiftHours, 0, MidpointRounding.AwayFromZero),
                LuongNgayCong = Convert.ToDecimal(r["LuongNgayCong"]),
                TienTangCa = Convert.ToDecimal(r["TienTangCa"]),
                TienPhatDiMuon = Convert.ToDecimal(r["TienPhatDiMuon"]),
                ThucLinh = Convert.ToDecimal(r["ThucLinh"]),
                DaChotLuong = true,
                IsAutoClosed = Convert.ToBoolean(r["IsAutoClosed"]),
                NgayTinhLuong = Convert.ToDateTime(r["NgayTinhLuong"]).ToString("yyyy-MM-dd HH:mm:ss")
            };
        }

        private static List<AttendanceCalcInput> LayAttendanceInputs(
            SqlConnection conn,
            string maNV,
            DateTime startDate,
            DateTime endDate)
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
  AND cc.NgayChamCong >= @StartDate
  AND cc.NgayChamCong <= @EndDate;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV);
            cmd.Parameters.AddWithValue("@StartDate", startDate.Date);
            cmd.Parameters.AddWithValue("@EndDate", endDate.Date);

            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                TimeSpan shiftStart = r["GioBatDau"] == DBNull.Value ? new TimeSpan(8, 0, 0) : (TimeSpan)r["GioBatDau"];
                TimeSpan shiftEnd = r["GioKetThuc"] == DBNull.Value ? new TimeSpan(17, 0, 0) : (TimeSpan)r["GioKetThuc"];
                decimal stdHours = PayrollCalculator.ComputeShiftStandardHours(shiftStart, shiftEnd);

                list.Add(new AttendanceCalcInput
                {
                    NgayChamCong = Convert.ToDateTime(r["NgayChamCong"]),
                    GioVao = r["GioVao"] == DBNull.Value ? null : Convert.ToDateTime(r["GioVao"]),
                    GioRa = r["GioRa"] == DBNull.Value ? null : Convert.ToDateTime(r["GioRa"]),
                    TrangThai = r["TrangThai"].ToString() ?? string.Empty,
                    ShiftStart = shiftStart,
                    ShiftEnd = shiftEnd,
                    ShiftStandardHours = stdHours
                });
            }

            return list;
        }

        private static List<LeaveCalcInput> LayApprovedLeavesForEmployee(
            SqlConnection conn,
            string maNV,
            DateTime startDate,
            DateTime endDate)
        {
            var list = new List<LeaveCalcInput>();
            const string sql = @"
SELECT NgayNghi, ThoiLuong, SoNgay, LoaiNghi
FROM dbo.DonNghiPhep
WHERE MaNV = @MaNV
  AND TrangThai = N'DaDuyet'
  AND NgayNghi >= @StartDate
  AND NgayNghi <= @EndDate;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV);
            cmd.Parameters.AddWithValue("@StartDate", startDate.Date);
            cmd.Parameters.AddWithValue("@EndDate", endDate.Date);
            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new LeaveCalcInput
                {
                    NgayNghi = Convert.ToDateTime(r["NgayNghi"]),
                    ThoiLuong = r["ThoiLuong"].ToString() ?? "CaNgay",
                    SoNgay = Convert.ToDecimal(r["SoNgay"]),
                    LoaiNghi = r["LoaiNghi"].ToString() ?? "CoLuong"
                });
            }
            return list;
        }

        private static List<OvertimeCalcInput> LayOvertimesForEmployee(
            SqlConnection conn,
            string maNV,
            DateTime startDate,
            DateTime endDate)
        {
            var list = new List<OvertimeCalcInput>();
            const string sql = @"
SELECT NgayTangCa, SoGio, HeSoLuong
FROM dbo.TangCa
WHERE MaNV = @MaNV
  AND NgayTangCa >= @StartDate
  AND NgayTangCa <= @EndDate;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaNV", maNV);
            cmd.Parameters.AddWithValue("@StartDate", startDate.Date);
            cmd.Parameters.AddWithValue("@EndDate", endDate.Date);
            using SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new OvertimeCalcInput
                {
                    NgayTangCa = Convert.ToDateTime(r["NgayTangCa"]),
                    SoGio = Convert.ToDecimal(r["SoGio"]),
                    HeSoLuong = Convert.ToDecimal(r["HeSoLuong"])
                });
            }
            return list;
        }
    }
}
