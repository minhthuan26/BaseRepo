/*
  V002: Seed đầy đủ quyền cho tài khoản chuẩn UserId 'admin' (idempotent).
  Nguồn: Base/Gateway/Gateway.Api/SQL/seed_admin_account.sql (bỏ USE BaseRepo).
*/

DECLARE @UserId    VARCHAR(20)   = 'admin';
DECLARE @RoleId    VARCHAR(20)   = 'ADMIN';
DECLARE @RoleName  NVARCHAR(255) = N'Admin';
DECLARE @CreatedBy NVARCHAR(20)  = 'seed_script';

DECLARE @DefaultSiteId   VARCHAR(20)   = 'MAIN';
DECLARE @DefaultSiteName NVARCHAR(255) = N'Trụ sở chính';

-- ============================================================================
-- 0) Xác định SiteId - ưu tiên dò theo tài khoản 'admin' đã có sẵn
-- ============================================================================
DECLARE @SiteId VARCHAR(20);
SELECT TOP 1 @SiteId = SiteId FROM tbl_Users WHERE UserId = @UserId AND Status = 1;

DECLARE @UserExists BIT = IIF(@SiteId IS NOT NULL, 1, 0);
IF @SiteId IS NULL
BEGIN
    SET @SiteId = @DefaultSiteId;
END

-- ============================================================================
-- 1) Site - tạo nếu chưa có (chỉ áp dụng khi DB chưa có user admin)
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM tbl_Site WHERE SiteId = @SiteId)
BEGIN
    INSERT INTO tbl_Site (SiteId, SiteName, Status, CreatedDate, CreatedBy)
    VALUES (@SiteId, @DefaultSiteName, 1, SYSUTCDATETIME(), @CreatedBy);
END

-- ============================================================================
-- 2) Role full quyền - tạo nếu chưa có hoặc kích hoạt lại nếu đã soft-delete
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM tbl_Roles WHERE RoleId = @RoleId AND SiteId = @SiteId)
BEGIN
    INSERT INTO tbl_Roles (RoleId, RoleName, SiteId, Status, CreatedDate, CreatedBy)
    VALUES (@RoleId, @RoleName, @SiteId, 1, SYSUTCDATETIME(), @CreatedBy);
END
ELSE IF EXISTS (SELECT 1 FROM tbl_Roles WHERE RoleId = @RoleId AND SiteId = @SiteId AND Status <> 1)
BEGIN
    UPDATE tbl_Roles SET Status = 1, UpdatedDate = SYSUTCDATETIME(), UpdatedBy = @CreatedBy
    WHERE RoleId = @RoleId AND SiteId = @SiteId;
END

-- ============================================================================
-- 3) Seed catalog Modules -> Site_Module -> Screens -> Functions (insert-only)
-- ============================================================================
DECLARE @SeedModules TABLE (
    ModuleId   VARCHAR(50)   PRIMARY KEY,
    ModuleName NVARCHAR(MAX) NOT NULL
);
INSERT INTO @SeedModules (ModuleId, ModuleName) VALUES
    ('GATEWAY',             N'Cổng dịch vụ (Gateway)'),
    ('SITE',                N'Quản trị hệ thống (Site)'),
    ('ADMINISTRATIVE_UNIT', N'Danh mục hành chính (AdministrativeUnit)');

INSERT INTO tbl_Modules (ModuleId, ModuleName, Status, CreatedDate, CreatedBy)
SELECT m.ModuleId, m.ModuleName, 1, SYSUTCDATETIME(), @CreatedBy
FROM @SeedModules m
WHERE NOT EXISTS (
    SELECT 1 FROM tbl_Modules existing WHERE existing.ModuleId = m.ModuleId
);

INSERT INTO tbl_Site_Module (SiteId, ModuleId, Status, CreatedDate, CreatedBy)
SELECT @SiteId, m.ModuleId, 1, SYSUTCDATETIME(), @CreatedBy
FROM @SeedModules m
WHERE NOT EXISTS (
    SELECT 1 FROM tbl_Site_Module existing WHERE existing.SiteId = @SiteId AND existing.ModuleId = m.ModuleId
);

DECLARE @SeedScreens TABLE (
    ScreenId   VARCHAR(20)   PRIMARY KEY,
    ScreenName NVARCHAR(255) NOT NULL,
    ModuleId   VARCHAR(50)   NOT NULL
);
INSERT INTO @SeedScreens (ScreenId, ScreenName, ModuleId) VALUES
    ('USER',          N'Quản lý người dùng',              'GATEWAY'),
    ('SITE',          N'Quản lý Site',                    'SITE'),
    ('SITE_MODULE',   N'Quản lý Module theo Site',        'SITE'),
    ('MODULE',        N'Quản lý Module',                  'SITE'),
    ('SCREEN',        N'Quản lý Màn hình',                'SITE'),
    ('FUNCTION',      N'Quản lý Chức năng',               'SITE'),
    ('ROLE',          N'Quản lý Vai trò',                 'SITE'),
    ('ROLE_FUNCTION', N'Phân quyền Vai trò - Chức năng',  'SITE'),
    ('USER_ROLE',     N'Phân quyền Người dùng - Vai trò', 'SITE'),
    ('PROVINCE',      N'Quản lý Tỉnh/Thành phố',          'ADMINISTRATIVE_UNIT'),
    ('WARD',          N'Quản lý Phường/Xã',               'ADMINISTRATIVE_UNIT');

INSERT INTO tbl_Screens (ScreenId, ScreenName, ModuleId, Status, CreatedDate, CreatedBy)
SELECT s.ScreenId, s.ScreenName, s.ModuleId, 1, SYSUTCDATETIME(), @CreatedBy
FROM @SeedScreens s
WHERE NOT EXISTS (
    SELECT 1 FROM tbl_Screens existing WHERE existing.ScreenId = s.ScreenId
);

-- Lưu ý: AssignRolePermissions dài 21 ký tự, vượt FunctionId VARCHAR(20) của schema gốc nên tạm không seed; cần migration riêng mở rộng cột rồi seed sau.
DECLARE @SeedFunctions TABLE (
    FunctionId   VARCHAR(20)   PRIMARY KEY,
    FunctionName NVARCHAR(255) NOT NULL,
    ScreenId     VARCHAR(50)   NOT NULL
);
INSERT INTO @SeedFunctions (FunctionId, FunctionName, ScreenId) VALUES
    ('CreateUser',            N'Tạo người dùng',                 'USER'),
    ('UpdateUser',            N'Cập nhật người dùng',            'USER'),
    ('DeleteUser',            N'Xóa người dùng',                 'USER'),
    ('ImportUsers',           N'Nhập danh sách người dùng',      'USER'),
    ('CreateUserRole',        N'Gán vai trò cho người dùng',     'USER_ROLE'),
    ('DeleteUserRole',        N'Gỡ vai trò khỏi người dùng',     'USER_ROLE'),
    ('ImportUserRoles',       N'Nhập phân quyền người dùng',     'USER_ROLE'),
    ('ProvisionSiteModule',   N'Cấp phát Module cho Site',       'SITE_MODULE'),
    ('ToggleSiteModule',      N'Bật/tắt Module của Site',        'SITE_MODULE'),
    ('CreateSite',            N'Tạo Site',                       'SITE'),
    ('ImportSites',           N'Nhập danh sách Site',            'SITE'),
    ('CreateScreen',          N'Tạo Màn hình',                   'SCREEN'),
    ('UpdateScreen',          N'Cập nhật Màn hình',              'SCREEN'),
    ('DeleteScreen',          N'Xóa Màn hình',                   'SCREEN'),
    ('ImportScreens',         N'Nhập danh sách Màn hình',        'SCREEN'),
    ('CreateRoleFunction',    N'Gán chức năng cho vai trò',      'ROLE_FUNCTION'),
    ('DeleteRoleFunction',    N'Gỡ chức năng khỏi vai trò',      'ROLE_FUNCTION'),
    ('ImportRoleFunctions',   N'Nhập phân quyền vai trò',        'ROLE_FUNCTION'),
    ('CreateRole',            N'Tạo Vai trò',                    'ROLE'),
    ('UpdateRole',            N'Cập nhật Vai trò',               'ROLE'),
    ('DeleteRole',            N'Xóa Vai trò',                    'ROLE'),
    ('ImportRoles',           N'Nhập danh sách Vai trò',         'ROLE'),
    ('CreateModule',          N'Tạo Module',                     'MODULE'),
    ('UpdateModule',          N'Cập nhật Module',                'MODULE'),
    ('DeleteModule',          N'Xóa Module',                     'MODULE'),
    ('ImportModules',         N'Nhập danh sách Module',          'MODULE'),
    ('CreateFunction',        N'Tạo Chức năng',                  'FUNCTION'),
    ('UpdateFunction',        N'Cập nhật Chức năng',             'FUNCTION'),
    ('DeleteFunction',        N'Xóa Chức năng',                  'FUNCTION'),
    ('ImportFunctions',       N'Nhập danh sách Chức năng',       'FUNCTION'),
    ('CreateWard',            N'Tạo Phường/Xã',                  'WARD'),
    ('UpdateWard',            N'Cập nhật Phường/Xã',             'WARD'),
    ('DeleteWard',            N'Xóa Phường/Xã',                  'WARD'),
    ('ImportWards',           N'Nhập danh sách Phường/Xã',       'WARD'),
    ('CreateProvince',        N'Tạo Tỉnh/Thành phố',             'PROVINCE'),
    ('UpdateProvince',        N'Cập nhật Tỉnh/Thành phố',        'PROVINCE'),
    ('DeleteProvince',        N'Xóa Tỉnh/Thành phố',             'PROVINCE'),
    ('ImportProvinces',       N'Nhập danh sách Tỉnh/Thành phố',  'PROVINCE');

INSERT INTO tbl_Functions (FunctionId, FunctionName, ScreenId, Status, CreatedDate, CreatedBy)
SELECT f.FunctionId, f.FunctionName, f.ScreenId, 1, SYSUTCDATETIME(), @CreatedBy
FROM @SeedFunctions f
WHERE NOT EXISTS (
    SELECT 1 FROM tbl_Functions existing WHERE existing.FunctionId = f.FunctionId
);

-- ============================================================================
-- 4) Toàn bộ FunctionId đang được [RequireFunction(...)] enforce trong code hiện tại
-- ============================================================================
DECLARE @Functions TABLE (FunctionId VARCHAR(20) PRIMARY KEY);
INSERT INTO @Functions (FunctionId) VALUES
    ('CreateUser'), ('UpdateUser'), ('DeleteUser'), ('ImportUsers'),
    ('CreateUserRole'), ('DeleteUserRole'), ('ImportUserRoles'),
    ('ProvisionSiteModule'), ('ToggleSiteModule'),
    ('CreateSite'), ('ImportSites'),
    ('CreateScreen'), ('UpdateScreen'), ('DeleteScreen'), ('ImportScreens'),
    ('CreateRoleFunction'), ('DeleteRoleFunction'), ('ImportRoleFunctions'),
    ('CreateRole'), ('UpdateRole'), ('DeleteRole'), ('ImportRoles'),
    ('CreateModule'), ('UpdateModule'), ('DeleteModule'), ('ImportModules'),
    ('CreateFunction'), ('UpdateFunction'), ('DeleteFunction'), ('ImportFunctions'),
    ('CreateWard'), ('UpdateWard'), ('DeleteWard'), ('ImportWards'),
    ('CreateProvince'), ('UpdateProvince'), ('DeleteProvince'), ('ImportProvinces');

UPDATE rf
SET Status = 1, UpdatedDate = SYSUTCDATETIME(), UpdatedBy = @CreatedBy
FROM tbl_Role_Function rf
INNER JOIN @Functions f ON f.FunctionId = rf.FunctionId
WHERE rf.RoleId = @RoleId AND rf.Status <> 1;

INSERT INTO tbl_Role_Function (RoleId, FunctionId, SiteId, Status, CreatedDate, CreatedBy)
SELECT @RoleId, f.FunctionId, @SiteId, 1, SYSUTCDATETIME(), @CreatedBy
FROM @Functions f
WHERE NOT EXISTS (
    SELECT 1 FROM tbl_Role_Function rf WHERE rf.RoleId = @RoleId AND rf.FunctionId = f.FunctionId
);

-- ============================================================================
-- 5) Gán Role cho User 'admin' (chỉ khi User đã tồn tại)
-- ============================================================================
IF @UserExists = 1
BEGIN
    IF NOT EXISTS (SELECT 1 FROM tbl_User_Role WHERE UserId = @UserId AND RoleId = @RoleId AND SiteId = @SiteId)
    BEGIN
        INSERT INTO tbl_User_Role (UserId, RoleId, SiteId, Status, CreatedDate, CreatedBy)
        VALUES (@UserId, @RoleId, @SiteId, 1, SYSUTCDATETIME(), @CreatedBy);
    END
    ELSE IF EXISTS (SELECT 1 FROM tbl_User_Role WHERE UserId = @UserId AND RoleId = @RoleId AND SiteId = @SiteId AND Status <> 1)
    BEGIN
        UPDATE tbl_User_Role SET Status = 1, UpdatedDate = SYSUTCDATETIME(), UpdatedBy = @CreatedBy
        WHERE UserId = @UserId AND RoleId = @RoleId AND SiteId = @SiteId;
    END
END
GO
