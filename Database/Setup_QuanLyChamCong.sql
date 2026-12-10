-- ============================================================================
-- Script khởi tạo & nâng cấp đồng bộ CSDL QuanLyChamCong (SQL Server)
-- Tổng hợp SQLQuery1.sql + 02_MoRongDatabase.sql + Update_ChamCong_Camera.sql
-- Bổ sung bảng BangLuong phục vụ tính lương tự động từ NhanVien.MucLuong
-- ============================================================================

IF DB_ID(N'QuanLyChamCong') IS NULL
BEGIN
    CREATE DATABASE QuanLyChamCong;
END
GO

USE QuanLyChamCong;
GO

-- 1. Bảng CaLam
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
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.CaLam WHERE MaCa = 'HC')
    INSERT INTO dbo.CaLam (MaCa, TenCa, GioBatDau, GioKetThuc)
    VALUES ('HC', N'Ca hành chính', '08:00', '17:00');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.CaLam WHERE MaCa = 'CS')
    INSERT INTO dbo.CaLam (MaCa, TenCa, GioBatDau, GioKetThuc)
    VALUES ('CS', N'Ca sáng', '07:30', '11:30');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.CaLam WHERE MaCa = 'CC')
    INSERT INTO dbo.CaLam (MaCa, TenCa, GioBatDau, GioKetThuc)
    VALUES ('CC', N'Ca chiều', '13:00', '17:30');
GO

-- 2. Bảng NhanVien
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
    BEGIN
        ALTER TABLE dbo.NhanVien ADD MucLuong DECIMAL(18, 2) NOT NULL CONSTRAINT DF_NhanVien_MucLuong DEFAULT 8000000;
    END
    ELSE
    BEGIN
        UPDATE dbo.NhanVien SET MucLuong = 8000000 WHERE MucLuong IS NULL;
        IF EXISTS (
            SELECT 1 FROM sys.columns
            WHERE object_id = OBJECT_ID(N'dbo.NhanVien')
              AND name = 'MucLuong'
              AND is_nullable = 1
        )
        BEGIN
            ALTER TABLE dbo.NhanVien ALTER COLUMN MucLuong DECIMAL(18, 2) NOT NULL;
        END
    END

    IF NOT EXISTS (
        SELECT 1 FROM sys.check_constraints
        WHERE name = N'CK_NhanVien_MucLuong'
          AND parent_object_id = OBJECT_ID(N'dbo.NhanVien')
    )
    BEGIN
        ALTER TABLE dbo.NhanVien ADD CONSTRAINT CK_NhanVien_MucLuong CHECK (MucLuong >= 0);
    END
END
GO

-- 3. Bảng ChamCong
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
    BEGIN
        ALTER TABLE dbo.ChamCong ADD MaCa VARCHAR(20) NULL;
    END

    UPDATE dbo.ChamCong SET MaCa = 'HC' WHERE MaCa IS NULL;

    IF EXISTS (
        SELECT 1 FROM sys.columns
        WHERE object_id = OBJECT_ID(N'dbo.ChamCong')
          AND name = 'MaCa'
          AND is_nullable = 1
    )
    BEGIN
        ALTER TABLE dbo.ChamCong ALTER COLUMN MaCa VARCHAR(20) NOT NULL;
    END

    IF NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_ChamCong_CaLam'
          AND parent_object_id = OBJECT_ID(N'dbo.ChamCong')
    )
    BEGIN
        ALTER TABLE dbo.ChamCong
        ADD CONSTRAINT FK_ChamCong_CaLam FOREIGN KEY (MaCa) REFERENCES dbo.CaLam(MaCa);
    END

    IF COL_LENGTH(N'dbo.ChamCong', N'AnhCheckIn') IS NULL
    BEGIN
        ALTER TABLE dbo.ChamCong ADD AnhCheckIn NVARCHAR(255) NULL;
    END
END
GO

-- 4. Bảng BangLuong (Lưu bảng lương tự động theo tháng)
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
END
GO
