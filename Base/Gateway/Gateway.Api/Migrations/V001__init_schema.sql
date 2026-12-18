-- =======================================================================
-- V001: Khởi tạo schema Gateway & BaseRepo (idempotent)
-- Nguồn: Base/Gateway/Gateway.Api/SQL/BaseSQL.sql (bỏ USE, bọc IF OBJECT_ID / sys.indexes)
-- =======================================================================

-- =======================================================================
-- 1. SITE
-- =======================================================================
IF OBJECT_ID(N'dbo.tbl_Site', N'U') IS NULL
CREATE TABLE [dbo].[tbl_Site] (
    [AutoId] BIGINT IDENTITY(1,1) NOT NULL,
    [SiteId] VARCHAR(20) NOT NULL,
    [SiteName] NVARCHAR(255) NOT NULL,
    [SiteLogo] VARBINARY(MAX) NULL,
    [Address] NVARCHAR(MAX) NULL,
    [Email] VARCHAR(255) NULL,
    [Hotline] VARCHAR(20) NULL,
    [TaxCode] VARCHAR(50) NULL,
    [Representative] NVARCHAR(MAX) NULL,
    [RepresentativeIdNumber] VARCHAR(12) NULL,

    [CreatedDate] DATETIME2 NULL,
    [UpdatedDate] DATETIME2 NULL,
    [CreatedBy] NVARCHAR(20) NULL,
    [UpdatedBy] NVARCHAR(20) NULL,
    [Status] INT NOT NULL CONSTRAINT [DF_tbl_Site_Status] DEFAULT 1,
    [DeviceName] NVARCHAR(255) NULL,
    [DeviceId] NVARCHAR(255) NULL,

    CONSTRAINT [PK_tbl_Site] PRIMARY KEY CLUSTERED ([AutoId] ASC),
    CONSTRAINT [UQ_tbl_Site_SiteId] UNIQUE ([SiteId])
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Site_Status_CreatedDate_UpdatedDate' AND object_id = OBJECT_ID(N'dbo.tbl_Site'))
CREATE INDEX [IX_tbl_Site_Status_CreatedDate_UpdatedDate]
ON [dbo].[tbl_Site]([Status], [CreatedDate] DESC, [UpdatedDate] DESC);
GO

-- =======================================================================
-- 2. USERS
-- =======================================================================
IF OBJECT_ID(N'dbo.tbl_Users', N'U') IS NULL
CREATE TABLE [dbo].[tbl_Users] (
    [AutoId] BIGINT IDENTITY(1,1) NOT NULL,
    [UserId] VARCHAR(20) NOT NULL,
    [SiteId] VARCHAR(20) NOT NULL,
    [Password] VARCHAR(255) NOT NULL,
    [UserName] NVARCHAR(255) NOT NULL,
    [Priority] INT NOT NULL CONSTRAINT [DF_tbl_Users_Priority] DEFAULT 1,
    [RefreshToken] VARCHAR(MAX) NULL,
    [Signature] VARBINARY(MAX) NULL,
    [Email] VARCHAR(255) NULL,
    [QuickCode] VARCHAR(20) NULL,

    [CreatedDate] DATETIME2 NULL,
    [UpdatedDate] DATETIME2 NULL,
    [CreatedBy] NVARCHAR(20) NULL,
    [UpdatedBy] NVARCHAR(20) NULL,
    [Status] INT NOT NULL CONSTRAINT [DF_tbl_Users_Status] DEFAULT 1,
    [DeviceName] NVARCHAR(255) NULL,
    [DeviceId] NVARCHAR(255) NULL,

    CONSTRAINT [PK_tbl_Users] PRIMARY KEY CLUSTERED ([AutoId] ASC),
    CONSTRAINT [UQ_tbl_Users_SiteId_UserId] UNIQUE ([SiteId], [UserId]),
    CONSTRAINT [FK_tbl_Users_Site] FOREIGN KEY ([SiteId]) REFERENCES [dbo].[tbl_Site]([SiteId])
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Users_SiteId' AND object_id = OBJECT_ID(N'dbo.tbl_Users'))
CREATE INDEX [IX_tbl_Users_SiteId] ON [dbo].[tbl_Users]([SiteId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Users_Email' AND object_id = OBJECT_ID(N'dbo.tbl_Users'))
CREATE INDEX [IX_tbl_Users_Email] ON [dbo].[tbl_Users]([Email]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Users_QuickCode' AND object_id = OBJECT_ID(N'dbo.tbl_Users'))
CREATE INDEX [IX_tbl_Users_QuickCode] ON [dbo].[tbl_Users]([QuickCode]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Users_Status_CreatedDate_UpdatedDate' AND object_id = OBJECT_ID(N'dbo.tbl_Users'))
CREATE INDEX [IX_tbl_Users_Status_CreatedDate_UpdatedDate]
ON [dbo].[tbl_Users]([Status], [CreatedDate] DESC, [UpdatedDate] DESC);
GO

-- =======================================================================
-- 3. MODULES
-- =======================================================================
IF OBJECT_ID(N'dbo.tbl_Modules', N'U') IS NULL
CREATE TABLE [dbo].[tbl_Modules] (
    [AutoId] BIGINT IDENTITY(1,1) NOT NULL,
    [ModuleId] VARCHAR(50) NOT NULL,
    [ModuleName] NVARCHAR(MAX) NOT NULL,

    [CreatedDate] DATETIME2 NULL,
    [UpdatedDate] DATETIME2 NULL,
    [CreatedBy] NVARCHAR(20) NULL,
    [UpdatedBy] NVARCHAR(20) NULL,
    [Status] INT NOT NULL CONSTRAINT [DF_tbl_Modules_Status] DEFAULT 1,
    [DeviceName] NVARCHAR(255) NULL,
    [DeviceId] NVARCHAR(255) NULL,

    CONSTRAINT [PK_tbl_Modules] PRIMARY KEY CLUSTERED ([AutoId] ASC),
    CONSTRAINT [UQ_tbl_Modules_ModuleId] UNIQUE ([ModuleId])
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Modules_Status_CreatedDate_UpdatedDate' AND object_id = OBJECT_ID(N'dbo.tbl_Modules'))
CREATE INDEX [IX_tbl_Modules_Status_CreatedDate_UpdatedDate]
ON [dbo].[tbl_Modules]([Status], [CreatedDate] DESC, [UpdatedDate] DESC);
GO

-- =======================================================================
-- 4. SITE_MODULE — module nào được bật cho site nào
-- =======================================================================
IF OBJECT_ID(N'dbo.tbl_Site_Module', N'U') IS NULL
CREATE TABLE [dbo].[tbl_Site_Module] (
    [AutoId] BIGINT IDENTITY(1,1) NOT NULL,
    [SiteId] VARCHAR(20) NOT NULL,
    [ModuleId] VARCHAR(50) NOT NULL,

    [CreatedDate] DATETIME2 NULL,
    [UpdatedDate] DATETIME2 NULL,
    [CreatedBy] NVARCHAR(20) NULL,
    [UpdatedBy] NVARCHAR(20) NULL,
    [Status] INT NOT NULL CONSTRAINT [DF_tbl_Site_Module_Status] DEFAULT 1,
    [DeviceName] NVARCHAR(255) NULL,
    [DeviceId] NVARCHAR(255) NULL,

    CONSTRAINT [PK_tbl_Site_Module] PRIMARY KEY CLUSTERED ([AutoId] ASC),
    CONSTRAINT [UQ_tbl_Site_Module_SiteId_ModuleId] UNIQUE ([SiteId], [ModuleId]),
    CONSTRAINT [FK_tbl_Site_Module_Site] FOREIGN KEY ([SiteId]) REFERENCES [dbo].[tbl_Site]([SiteId]),
    CONSTRAINT [FK_tbl_Site_Module_Module] FOREIGN KEY ([ModuleId]) REFERENCES [dbo].[tbl_Modules]([ModuleId])
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Site_Module_SiteId' AND object_id = OBJECT_ID(N'dbo.tbl_Site_Module'))
CREATE INDEX [IX_tbl_Site_Module_SiteId] ON [dbo].[tbl_Site_Module]([SiteId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Site_Module_ModuleId' AND object_id = OBJECT_ID(N'dbo.tbl_Site_Module'))
CREATE INDEX [IX_tbl_Site_Module_ModuleId] ON [dbo].[tbl_Site_Module]([ModuleId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Site_Module_Status_CreatedDate_UpdatedDate' AND object_id = OBJECT_ID(N'dbo.tbl_Site_Module'))
CREATE INDEX [IX_tbl_Site_Module_Status_CreatedDate_UpdatedDate]
ON [dbo].[tbl_Site_Module]([Status], [CreatedDate] DESC, [UpdatedDate] DESC);
GO

-- =======================================================================
-- 5. SCREENS — thuộc 1 Module
-- =======================================================================
IF OBJECT_ID(N'dbo.tbl_Screens', N'U') IS NULL
CREATE TABLE [dbo].[tbl_Screens] (
    [AutoId] BIGINT IDENTITY(1,1) NOT NULL,
    [ScreenId] VARCHAR(20) NOT NULL,
    [ScreenName] NVARCHAR(255) NOT NULL,
    [ModuleId] VARCHAR(50) NOT NULL,

    [CreatedDate] DATETIME2 NULL,
    [UpdatedDate] DATETIME2 NULL,
    [CreatedBy] NVARCHAR(20) NULL,
    [UpdatedBy] NVARCHAR(20) NULL,
    [Status] INT NOT NULL CONSTRAINT [DF_tbl_Screens_Status] DEFAULT 1,
    [DeviceName] NVARCHAR(255) NULL,
    [DeviceId] NVARCHAR(255) NULL,

    CONSTRAINT [PK_tbl_Screens] PRIMARY KEY CLUSTERED ([AutoId] ASC),
    CONSTRAINT [UQ_tbl_Screens_ScreenId] UNIQUE ([ScreenId]),
    CONSTRAINT [FK_tbl_Screens_Module] FOREIGN KEY ([ModuleId]) REFERENCES [dbo].[tbl_Modules]([ModuleId])
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Screens_ModuleId' AND object_id = OBJECT_ID(N'dbo.tbl_Screens'))
CREATE INDEX [IX_tbl_Screens_ModuleId] ON [dbo].[tbl_Screens]([ModuleId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Screens_Status_CreatedDate_UpdatedDate' AND object_id = OBJECT_ID(N'dbo.tbl_Screens'))
CREATE INDEX [IX_tbl_Screens_Status_CreatedDate_UpdatedDate]
ON [dbo].[tbl_Screens]([Status], [CreatedDate] DESC, [UpdatedDate] DESC);
GO

-- =======================================================================
-- 6. FUNCTIONS — thuộc 1 Screen
-- =======================================================================
IF OBJECT_ID(N'dbo.tbl_Functions', N'U') IS NULL
CREATE TABLE [dbo].[tbl_Functions] (
    [AutoId] BIGINT IDENTITY(1,1) NOT NULL,
    [FunctionId] VARCHAR(20) NOT NULL,
    [FunctionName] NVARCHAR(255) NOT NULL,
    [ScreenId] VARCHAR(50) NOT NULL,

    [CreatedDate] DATETIME2 NULL,
    [UpdatedDate] DATETIME2 NULL,
    [CreatedBy] NVARCHAR(20) NULL,
    [UpdatedBy] NVARCHAR(20) NULL,
    [Status] INT NOT NULL CONSTRAINT [DF_tbl_Functions_Status] DEFAULT 1,
    [DeviceName] NVARCHAR(255) NULL,
    [DeviceId] NVARCHAR(255) NULL,

    CONSTRAINT [PK_tbl_Functions] PRIMARY KEY CLUSTERED ([AutoId] ASC),
    CONSTRAINT [UQ_tbl_Functions_FunctionId] UNIQUE ([FunctionId]),
    CONSTRAINT [FK_tbl_Functions_Screen] FOREIGN KEY ([ScreenId]) REFERENCES [dbo].[tbl_Screens]([ScreenId])
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Functions_ScreenId' AND object_id = OBJECT_ID(N'dbo.tbl_Functions'))
CREATE INDEX [IX_tbl_Functions_ScreenId] ON [dbo].[tbl_Functions]([ScreenId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Functions_Status_CreatedDate_UpdatedDate' AND object_id = OBJECT_ID(N'dbo.tbl_Functions'))
CREATE INDEX [IX_tbl_Functions_Status_CreatedDate_UpdatedDate]
ON [dbo].[tbl_Functions]([Status], [CreatedDate] DESC, [UpdatedDate] DESC);
GO

-- =======================================================================
-- 7. ROLES — thuộc 1 Site
-- =======================================================================
IF OBJECT_ID(N'dbo.tbl_Roles', N'U') IS NULL
CREATE TABLE [dbo].[tbl_Roles] (
    [AutoId] BIGINT IDENTITY(1,1) NOT NULL,
    [RoleId] VARCHAR(20) NOT NULL,
    [RoleName] NVARCHAR(255) NOT NULL,
    [SiteId] VARCHAR(50) NOT NULL,

    [CreatedDate] DATETIME2 NULL,
    [UpdatedDate] DATETIME2 NULL,
    [CreatedBy] NVARCHAR(20) NULL,
    [UpdatedBy] NVARCHAR(20) NULL,
    [Status] INT NOT NULL CONSTRAINT [DF_tbl_Roles_Status] DEFAULT 1,
    [DeviceName] NVARCHAR(255) NULL,
    [DeviceId] NVARCHAR(255) NULL,

    CONSTRAINT [PK_tbl_Roles] PRIMARY KEY CLUSTERED ([AutoId] ASC),
    CONSTRAINT [UQ_tbl_Roles_SiteId_RoleId] UNIQUE ([SiteId], [RoleId]),
    CONSTRAINT [FK_tbl_Roles_Site] FOREIGN KEY ([SiteId]) REFERENCES [dbo].[tbl_Site]([SiteId])
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Roles_SiteId' AND object_id = OBJECT_ID(N'dbo.tbl_Roles'))
CREATE INDEX [IX_tbl_Roles_SiteId] ON [dbo].[tbl_Roles]([SiteId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Roles_Status_CreatedDate_UpdatedDate' AND object_id = OBJECT_ID(N'dbo.tbl_Roles'))
CREATE INDEX [IX_tbl_Roles_Status_CreatedDate_UpdatedDate]
ON [dbo].[tbl_Roles]([Status], [CreatedDate] DESC, [UpdatedDate] DESC);
GO

-- =======================================================================
-- 8. USER_ROLE — user nào có role nào (N-N, có SiteId sẵn trong bảng để FK composite)
-- =======================================================================
IF OBJECT_ID(N'dbo.tbl_User_Role', N'U') IS NULL
CREATE TABLE [dbo].[tbl_User_Role] (
    [AutoId] BIGINT IDENTITY(1,1) NOT NULL,
    [RoleId] VARCHAR(50) NOT NULL,
    [UserId] VARCHAR(20) NOT NULL,
    [SiteId] VARCHAR(50) NOT NULL,

    [CreatedDate] DATETIME2 NULL,
    [UpdatedDate] DATETIME2 NULL,
    [CreatedBy] NVARCHAR(20) NULL,
    [UpdatedBy] NVARCHAR(20) NULL,
    [Status] INT NOT NULL CONSTRAINT [DF_tbl_User_Role_Status] DEFAULT 1,
    [DeviceName] NVARCHAR(255) NULL,
    [DeviceId] NVARCHAR(255) NULL,

    CONSTRAINT [PK_tbl_User_Role] PRIMARY KEY CLUSTERED ([AutoId] ASC),
    CONSTRAINT [UQ_tbl_User_Role_UserId_RoleId] UNIQUE ([UserId], [RoleId]),
    CONSTRAINT [FK_tbl_User_Role_User] FOREIGN KEY ([SiteId], [UserId]) REFERENCES [dbo].[tbl_Users]([SiteId], [UserId]),
    CONSTRAINT [FK_tbl_User_Role_Role] FOREIGN KEY ([SiteId], [RoleId]) REFERENCES [dbo].[tbl_Roles]([SiteId], [RoleId])
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_User_Role_RoleId' AND object_id = OBJECT_ID(N'dbo.tbl_User_Role'))
CREATE INDEX [IX_tbl_User_Role_RoleId] ON [dbo].[tbl_User_Role]([RoleId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_User_Role_UserId' AND object_id = OBJECT_ID(N'dbo.tbl_User_Role'))
CREATE INDEX [IX_tbl_User_Role_UserId] ON [dbo].[tbl_User_Role]([UserId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_User_Role_SiteId' AND object_id = OBJECT_ID(N'dbo.tbl_User_Role'))
CREATE INDEX [IX_tbl_User_Role_SiteId] ON [dbo].[tbl_User_Role]([SiteId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_User_Role_Status_CreatedDate_UpdatedDate' AND object_id = OBJECT_ID(N'dbo.tbl_User_Role'))
CREATE INDEX [IX_tbl_User_Role_Status_CreatedDate_UpdatedDate]
ON [dbo].[tbl_User_Role]([Status], [CreatedDate] DESC, [UpdatedDate] DESC);
GO

-- =======================================================================
-- 9. ROLE_FUNCTION — role nào được gán function nào (N-N, có SiteId sẵn để FK composite tới Roles)
-- =======================================================================
IF OBJECT_ID(N'dbo.tbl_Role_Function', N'U') IS NULL
CREATE TABLE [dbo].[tbl_Role_Function] (
    [AutoId] BIGINT IDENTITY(1,1) NOT NULL,
    [RoleId] VARCHAR(50) NOT NULL,
    [FunctionId] VARCHAR(20) NOT NULL,
    [SiteId] VARCHAR(50) NOT NULL,

    [CreatedDate] DATETIME2 NULL,
    [UpdatedDate] DATETIME2 NULL,
    [CreatedBy] NVARCHAR(20) NULL,
    [UpdatedBy] NVARCHAR(20) NULL,
    [Status] INT NOT NULL CONSTRAINT [DF_tbl_Role_Function_Status] DEFAULT 1,
    [DeviceName] NVARCHAR(255) NULL,
    [DeviceId] NVARCHAR(255) NULL,

    CONSTRAINT [PK_tbl_Role_Function] PRIMARY KEY CLUSTERED ([AutoId] ASC),
    CONSTRAINT [UQ_tbl_Role_Function_FunctionId_RoleId] UNIQUE ([FunctionId], [RoleId]),
    CONSTRAINT [FK_tbl_Role_Function_Role] FOREIGN KEY ([SiteId], [RoleId]) REFERENCES [dbo].[tbl_Roles]([SiteId], [RoleId]),
    CONSTRAINT [FK_tbl_Role_Function_Function] FOREIGN KEY ([FunctionId]) REFERENCES [dbo].[tbl_Functions]([FunctionId])
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Role_Function_RoleId' AND object_id = OBJECT_ID(N'dbo.tbl_Role_Function'))
CREATE INDEX [IX_tbl_Role_Function_RoleId] ON [dbo].[tbl_Role_Function]([RoleId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Role_Function_FunctionId' AND object_id = OBJECT_ID(N'dbo.tbl_Role_Function'))
CREATE INDEX [IX_tbl_Role_Function_FunctionId] ON [dbo].[tbl_Role_Function]([FunctionId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Role_Function_SiteId' AND object_id = OBJECT_ID(N'dbo.tbl_Role_Function'))
CREATE INDEX [IX_tbl_Role_Function_SiteId] ON [dbo].[tbl_Role_Function]([SiteId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_Role_Function_Status_CreatedDate_UpdatedDate' AND object_id = OBJECT_ID(N'dbo.tbl_Role_Function'))
CREATE INDEX [IX_tbl_Role_Function_Status_CreatedDate_UpdatedDate]
ON [dbo].[tbl_Role_Function]([Status], [CreatedDate] DESC, [UpdatedDate] DESC);
GO
