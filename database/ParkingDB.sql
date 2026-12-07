/* =====================================================================
   نظام موقف السيارات - سكربت إنشاء الجداول
   ---------------------------------------------------------------------
   ملاحظة: البرنامج ينشئ قاعدة البيانات وينفذ هذا السكربت تلقائيًا
   عند أول تشغيل، فلا تحتاج تشغيله يدويًا.

   إذا أردت تشغيله يدويًا من SQL Server Management Studio:
     1) أنشئ قاعدة البيانات:   CREATE DATABASE ParkingDB;
     2) اخترها:                USE ParkingDB;
     3) نفّذ هذا السكربت كاملًا.

   السكربت آمن للتنفيذ أكثر من مرة (لا يعيد إنشاء جدول موجود).
   ===================================================================== */

/* ---------- 1) الإعدادات: كل إعداد في صف (مفتاح + قيمة) ---------- */
IF OBJECT_ID(N'dbo.Settings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Settings
    (
        SettingKey   NVARCHAR(50)  NOT NULL PRIMARY KEY,
        SettingValue NVARCHAR(MAX) NULL
    );
END
GO

/* ---------- 2) المستخدمون ---------- */
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users
    (
        Id                 INT IDENTITY(1,1) PRIMARY KEY,
        Username           NVARCHAR(50)  NOT NULL,
        FullName           NVARCHAR(100) NOT NULL,
        PasswordHash       NVARCHAR(200) NOT NULL,
        Role               NVARCHAR(20)  NOT NULL,          -- Admin أو Cashier
        IsActive           BIT           NOT NULL DEFAULT 1,
        MustChangePassword BIT           NOT NULL DEFAULT 0,
        CreatedAt          DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
        CONSTRAINT UQ_Users_Username UNIQUE (Username),
        CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'Cashier'))
    );
END
GO

/* ---------- 3) الورديات ---------- */
IF OBJECT_ID(N'dbo.Shifts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Shifts
    (
        Id           INT IDENTITY(1,1) PRIMARY KEY,
        UserId       INT            NOT NULL REFERENCES dbo.Users(Id),
        StartTime    DATETIME2      NOT NULL DEFAULT SYSDATETIME(),
        EndTime      DATETIME2      NULL,                    -- NULL = الوردية مفتوحة
        ExpectedCash DECIMAL(12,2)  NULL,                    -- المفروض في الدرج حسب النظام
        CountedCash  DECIMAL(12,2)  NULL,                    -- المبلغ الفعلي بعد العد
        Difference   DECIMAL(12,2)  NULL,                    -- الفعلي - المفروض (سالب = عجز)
        Notes        NVARCHAR(500)  NULL
    );
END
GO

/* ---------- 4) التذاكر: كل دخول مركبة = تذكرة ---------- */
IF OBJECT_ID(N'dbo.Tickets', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Tickets
    (
        Id            INT IDENTITY(1,1) PRIMARY KEY,         -- رقم التذكرة
        PlateNumber   NVARCHAR(20)   NOT NULL,
        VehicleType   NVARCHAR(30)   NOT NULL,
        EntryTime     DATETIME2      NOT NULL,
        ExitTime      DATETIME2      NULL,                   -- NULL = المركبة داخل الموقف
        Subtotal      DECIMAL(12,2)  NULL,                   -- المبلغ قبل الضريبة
        VatAmount     DECIMAL(12,2)  NULL,                   -- مبلغ الضريبة
        Amount        DECIMAL(12,2)  NULL,                   -- الإجمالي المدفوع
        PaymentMethod NVARCHAR(20)   NULL,                   -- Cash / Card / Subscription / Free / Cancelled
        IsLostTicket  BIT            NOT NULL DEFAULT 0,
        EntryUserId   INT            NOT NULL REFERENCES dbo.Users(Id),
        ExitUserId    INT            NULL REFERENCES dbo.Users(Id),
        EntryShiftId  INT            NULL REFERENCES dbo.Shifts(Id),
        ExitShiftId   INT            NULL REFERENCES dbo.Shifts(Id)
    );

    -- لا يمكن أن يكون لنفس اللوحة تذكرتان مفتوحتان في نفس الوقت
    CREATE UNIQUE INDEX UX_Tickets_OpenPlate ON dbo.Tickets(PlateNumber) WHERE ExitTime IS NULL;
    CREATE INDEX IX_Tickets_ExitTime ON dbo.Tickets(ExitTime);
END
GO

/* ---------- 5) المصروفات ---------- */
IF OBJECT_ID(N'dbo.Expenses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Expenses
    (
        Id          INT IDENTITY(1,1) PRIMARY KEY,
        Description NVARCHAR(200)  NOT NULL,
        Amount      DECIMAL(12,2)  NOT NULL CHECK (Amount > 0),
        ExpenseDate DATETIME2      NOT NULL DEFAULT SYSDATETIME(),
        UserId      INT            NOT NULL REFERENCES dbo.Users(Id),
        ShiftId     INT            NULL REFERENCES dbo.Shifts(Id)
    );
END
GO

/* ---------- 6) الاشتراكات الشهرية ---------- */
IF OBJECT_ID(N'dbo.Subscriptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Subscriptions
    (
        Id            INT IDENTITY(1,1) PRIMARY KEY,
        PlateNumber   NVARCHAR(20)   NOT NULL,
        CustomerName  NVARCHAR(100)  NOT NULL,
        Phone         NVARCHAR(20)   NULL,
        StartDate     DATE           NOT NULL,
        EndDate       DATE           NOT NULL,
        Subtotal      DECIMAL(12,2)  NOT NULL,
        VatAmount     DECIMAL(12,2)  NOT NULL,
        Amount        DECIMAL(12,2)  NOT NULL,
        PaymentMethod NVARCHAR(20)   NOT NULL,               -- Cash / Card
        CreatedAt     DATETIME2      NOT NULL DEFAULT SYSDATETIME(),
        UserId        INT            NOT NULL REFERENCES dbo.Users(Id),
        ShiftId       INT            NULL REFERENCES dbo.Shifts(Id),
        CONSTRAINT CK_Subscriptions_Dates CHECK (EndDate >= StartDate)
    );

    CREATE INDEX IX_Subscriptions_Plate ON dbo.Subscriptions(PlateNumber, EndDate);
END
GO

/* ---------- 7) تحديث: أنواع الاشتراكات (اشتراك / إيجار موقف / تصريح) ---------- */
IF COL_LENGTH(N'dbo.Subscriptions', N'SubscriptionType') IS NULL
BEGIN
    ALTER TABLE dbo.Subscriptions ADD
        SubscriptionType NVARCHAR(20)  NOT NULL CONSTRAINT DF_Subscriptions_Type DEFAULT N'Monthly', -- Monthly / Rental / Permit
        SpotNumber       NVARCHAR(20)  NULL,                                                         -- رقم الموقف المؤجَّر
        Notes            NVARCHAR(200) NULL;
END
GO

/* ---------- 8) تحديث: بلد اللوحة (YE يمنية / SA سعودية / OM عمانية / XX أخرى) ---------- */
IF COL_LENGTH(N'dbo.Tickets', N'PlateCountry') IS NULL
BEGIN
    ALTER TABLE dbo.Tickets ADD
        PlateCountry NVARCHAR(5) NOT NULL CONSTRAINT DF_Tickets_PlateCountry DEFAULT N'YE';
END
GO

/* نفس الرقم من بلدين مختلفين = مركبتان مختلفتان، فالفهرس الفريد على (اللوحة + البلد) */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Tickets_OpenPlateCountry' AND object_id = OBJECT_ID(N'dbo.Tickets'))
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Tickets_OpenPlate' AND object_id = OBJECT_ID(N'dbo.Tickets'))
        DROP INDEX UX_Tickets_OpenPlate ON dbo.Tickets;

    CREATE UNIQUE INDEX UX_Tickets_OpenPlateCountry ON dbo.Tickets(PlateNumber, PlateCountry) WHERE ExitTime IS NULL;
END
GO

/* ---------- 9) تحديث: اسم البلد عند اختيار "أخرى" (يكتبه الموظف) ---------- */
IF COL_LENGTH(N'dbo.Tickets', N'PlateCountryName') IS NULL
BEGIN
    ALTER TABLE dbo.Tickets ADD PlateCountryName NVARCHAR(30) NULL;
END
GO
