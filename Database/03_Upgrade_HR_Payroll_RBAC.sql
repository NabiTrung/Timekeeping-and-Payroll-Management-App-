-- ============================================================================
-- Script Migration nâng cấp CSDL QuanLyChamCong (SQL Server)
-- Bổ sung: RBAC, Quên mật khẩu duyệt qua Admin (PasswordResetLogs),
-- Quản lý nghỉ phép & Quỹ phép năm (DonNghiPhep, LichSuCongPhep),
-- Tăng ca (TangCa), Nhật ký chỉnh sửa công (AttendanceEditLogs),
-- và Chu kỳ chốt lương ngày 25 (BangLuong mở rộng).
-- Script hoàn toàn idempotent (chạy nhiều lần vẫn an toàn trên DB hiện tại).
-- ============================================================================

USE QuanLyChamCong;
GO

-- 1. Mở rộng bảng dbo.NhanVien
IF COL_LENGTH(N'dbo.NhanVien', N'SoNgayCongChuan') IS NULL
BEGIN
    ALTER TABLE dbo.NhanVien
    ADD SoNgayCongChuan INT NOT NULL CONSTRAINT DF_NhanVien_CongChuan DEFAULT 26;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_NhanVien_CongChuan' AND parent_object_id = OBJECT_ID(N'dbo.NhanVien')
)
BEGIN
    ALTER TABLE dbo.NhanVien
    ADD CONSTRAINT CK_NhanVien_CongChuan CHECK (SoNgayCongChuan BETWEEN 1 AND 31);
END
GO

IF COL_LENGTH(N'dbo.NhanVien', N'MustChangePassword') IS NULL
BEGIN
    ALTER TABLE dbo.NhanVien
    ADD MustChangePassword BIT NOT NULL CONSTRAINT DF_NhanVien_MustChangePass DEFAULT 0;
END
GO

IF COL_LENGTH(N'dbo.NhanVien', N'SoNgayPhepConLai') IS NULL
BEGIN
    ALTER TABLE dbo.NhanVien
    ADD SoNgayPhepConLai DECIMAL(5, 2) NOT NULL CONSTRAINT DF_NhanVien_PhepConLai DEFAULT 1.00;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_NhanVien_PhepConLai' AND parent_object_id = OBJECT_ID(N'dbo.NhanVien')
)
BEGIN
    ALTER TABLE dbo.NhanVien
    ADD CONSTRAINT CK_NhanVien_PhepConLai CHECK (SoNgayPhepConLai >= 0);
END
GO

IF COL_LENGTH(N'dbo.NhanVien', N'ThangCongPhepGanNhat') IS NULL
BEGIN
    ALTER TABLE dbo.NhanVien
    ADD ThangCongPhepGanNhat VARCHAR(7) NULL;
END
GO

-- 2. Cập nhật CHECK trạng thái trên dbo.ChamCong (bổ sung VeSom, DiMuonVeSom)
IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_ChamCong_TrangThai' AND parent_object_id = OBJECT_ID(N'dbo.ChamCong')
)
BEGIN
    ALTER TABLE dbo.ChamCong DROP CONSTRAINT CK_ChamCong_TrangThai;
END
GO

ALTER TABLE dbo.ChamCong
ADD CONSTRAINT CK_ChamCong_TrangThai
CHECK (TrangThai IN (N'DungGio', N'DiMuon', N'VeSom', N'DiMuonVeSom', N'ChuaCheckOut'));
GO

-- 3. Mở rộng bảng dbo.BangLuong hỗ trợ công lẻ 0.5 & chu kỳ 26 -> 25
IF EXISTS (
    SELECT 1
    FROM sys.columns c
    INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
    WHERE c.object_id = OBJECT_ID(N'dbo.BangLuong')
      AND c.name = N'SoNgayCong'
      AND t.name = N'int'
)
BEGIN
    DECLARE @dfName NVARCHAR(128);
    SELECT @dfName = dc.name
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.BangLuong')
      AND c.name = N'SoNgayCong';

    IF @dfName IS NOT NULL
        EXEC(N'ALTER TABLE dbo.BangLuong DROP CONSTRAINT [' + @dfName + N']');

    ALTER TABLE dbo.BangLuong ALTER COLUMN SoNgayCong DECIMAL(6, 2) NOT NULL;
    ALTER TABLE dbo.BangLuong ADD CONSTRAINT DF_BangLuong_NgayCong DEFAULT 0 FOR SoNgayCong;
END
GO

IF COL_LENGTH(N'dbo.BangLuong', N'TuNgay') IS NULL
    ALTER TABLE dbo.BangLuong ADD TuNgay DATE NULL;
GO

IF COL_LENGTH(N'dbo.BangLuong', N'DenNgay') IS NULL
    ALTER TABLE dbo.BangLuong ADD DenNgay DATE NULL;
GO

IF COL_LENGTH(N'dbo.BangLuong', N'SoNgayNghiCoLuong') IS NULL
    ALTER TABLE dbo.BangLuong ADD SoNgayNghiCoLuong DECIMAL(5, 2) NOT NULL CONSTRAINT DF_BangLuong_NghiCoLuong DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.BangLuong', N'SoNgayNghiKhongLuong') IS NULL
    ALTER TABLE dbo.BangLuong ADD SoNgayNghiKhongLuong DECIMAL(5, 2) NOT NULL CONSTRAINT DF_BangLuong_NghiKhongLuong DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.BangLuong', N'TongPhutDiMuonVeSom') IS NULL
    ALTER TABLE dbo.BangLuong ADD TongPhutDiMuonVeSom INT NOT NULL CONSTRAINT DF_BangLuong_PhutMuonSom DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.BangLuong', N'IsAutoClosed') IS NULL
    ALTER TABLE dbo.BangLuong ADD IsAutoClosed BIT NOT NULL CONSTRAINT DF_BangLuong_AutoClosed DEFAULT 0;
GO

-- 4. Bảng dbo.PasswordResetLogs (Luồng Quên mật khẩu duyệt qua Admin)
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
END
GO

-- 5. Bảng dbo.DonNghiPhep (Quản lý đơn nghỉ phép)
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
END
GO

-- 6. Bảng dbo.LichSuCongPhep (Chống cộng trùng +1 ngày phép/tháng)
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
END
GO

-- 7. Bảng dbo.TangCa (Admin tạo tăng ca cho nhân viên)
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
END
GO

-- 8. Bảng dbo.AttendanceEditLogs (Audit Log chỉnh sửa công bởi Admin)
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
END
GO
