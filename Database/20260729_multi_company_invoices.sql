SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID('dbo.Company', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Company (Id INT IDENTITY PRIMARY KEY, Name NVARCHAR(200) NOT NULL, Address NVARCHAR(500) NULL);
END;

IF OBJECT_ID('dbo.AppUser', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppUser
    (
        Id INT IDENTITY PRIMARY KEY, CompanyId INT NOT NULL, Email NVARCHAR(256) NOT NULL,
        PasswordHash NVARCHAR(500) NOT NULL, IsActive BIT NOT NULL CONSTRAINT DF_AppUser_IsActive DEFAULT 1,
        CONSTRAINT FK_AppUser_Company FOREIGN KEY (CompanyId) REFERENCES dbo.Company(Id),
        CONSTRAINT UQ_AppUser_Email UNIQUE (Email)
    );
END;

IF OBJECT_ID('dbo.InvoiceFieldDefinition', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.InvoiceFieldDefinition
    (
        Id INT IDENTITY PRIMARY KEY, CompanyId INT NOT NULL, Label NVARCHAR(150) NOT NULL,
        DataType VARCHAR(20) NOT NULL, IsRequired BIT NOT NULL, SortOrder INT NOT NULL, IsActive BIT NOT NULL DEFAULT 1,
        CONSTRAINT FK_InvoiceField_Company FOREIGN KEY (CompanyId) REFERENCES dbo.Company(Id),
        CONSTRAINT UQ_InvoiceField_CompanyLabel UNIQUE (CompanyId, Label),
        CONSTRAINT CK_InvoiceField_DataType CHECK (DataType IN ('text','number','date','email','tel','textarea'))
    );
END;

IF OBJECT_ID('dbo.Invoice', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Invoice
    (
        Id INT IDENTITY PRIMARY KEY, CompanyId INT NOT NULL, InvoiceNumber NVARCHAR(30) NOT NULL,
        Name NVARCHAR(200) NOT NULL, Address NVARCHAR(500) NOT NULL, CreatedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_Invoice_Company FOREIGN KEY (CompanyId) REFERENCES dbo.Company(Id),
        CONSTRAINT UQ_Invoice_CompanyNumber UNIQUE (CompanyId, InvoiceNumber)
    );
END;

IF OBJECT_ID('dbo.InvoiceFieldValue', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.InvoiceFieldValue
    (
        InvoiceId INT NOT NULL, FieldId INT NOT NULL, FieldValue NVARCHAR(2000) NULL,
        CONSTRAINT PK_InvoiceFieldValue PRIMARY KEY (InvoiceId, FieldId),
        CONSTRAINT FK_InvoiceValue_Invoice FOREIGN KEY (InvoiceId) REFERENCES dbo.Invoice(Id) ON DELETE CASCADE,
        CONSTRAINT FK_InvoiceValue_Field FOREIGN KEY (FieldId) REFERENCES dbo.InvoiceFieldDefinition(Id)
    );
END;

DECLARE @Seeds TABLE (Name NVARCHAR(200), Address NVARCHAR(500), Email NVARCHAR(256), PasswordHash NVARCHAR(500));
INSERT @Seeds VALUES
(N'Alpha Trading', N'Dhaka, Bangladesh', N'alpha@demo.com', N'pbkdf2.NY9l2c5H0DK6xH5fveE6Wg==.QpaFyyc+j6uMuffyfatOJCGbbKxMwXz8n2eTLr3Dlvw='),
(N'Beta Solutions', N'Chattogram, Bangladesh', N'beta@demo.com', N'pbkdf2.P5HTZ1Qgw42CxbCzLDKYUQ==.BwsUADibPGIhXA/nlAm3+0LNwT/tjlClvh3lXNXSgbc='),
(N'Gamma Enterprise', N'Sylhet, Bangladesh', N'gamma@demo.com', N'pbkdf2.iRrJmhaNrnoyEFvxvttzFA==.EWKcwjgMULW/RwqgU97K1YdnwIDNx28Jt1FE7H4W9/0=');
MERGE dbo.Company AS T USING @Seeds AS S ON T.Name=S.Name WHEN NOT MATCHED THEN INSERT(Name,Address) VALUES(S.Name,S.Address);
INSERT dbo.AppUser(CompanyId,Email,PasswordHash)
SELECT C.Id,S.Email,S.PasswordHash FROM @Seeds S JOIN dbo.Company C ON C.Name=S.Name
WHERE NOT EXISTS (SELECT 1 FROM dbo.AppUser U WHERE U.Email=S.Email);
COMMIT;
GO

CREATE OR ALTER PROCEDURE dbo.usp_AppUser_LoginByEmail
    @Email NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        U.Id,
        U.CompanyId,
        U.Email,
        U.PasswordHash,
        C.Name AS CompanyName
    FROM dbo.AppUser AS U
    INNER JOIN dbo.Company AS C
        ON C.Id = U.CompanyId
    WHERE U.Email = LOWER(LTRIM(RTRIM(@Email)))
      AND U.IsActive = 1;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_InvoiceFields_GetByCompany
    @CompanyId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        F.Id,
        F.Label,
        F.DataType,
        F.IsRequired,
        F.SortOrder
    FROM dbo.InvoiceFieldDefinition AS F
    WHERE F.CompanyId = @CompanyId
      AND F.IsActive = 1
    ORDER BY F.SortOrder, F.Id;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_InvoiceFields_Save @CompanyId INT, @FieldsJson NVARCHAR(MAX) AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON; BEGIN TRANSACTION;
 DECLARE @F TABLE(Id INT, Label NVARCHAR(150), DataType VARCHAR(20), IsRequired BIT, SortOrder INT);
 INSERT @F SELECT Id,Label,DataType,IsRequired,SortOrder FROM OPENJSON(@FieldsJson)
 WITH(Id INT '$.Id',Label NVARCHAR(150) '$.Label',DataType VARCHAR(20) '$.DataType',IsRequired BIT '$.IsRequired',SortOrder INT '$.SortOrder');
 IF EXISTS(SELECT 1 FROM @F F JOIN dbo.InvoiceFieldDefinition D ON D.Id=F.Id WHERE D.CompanyId<>@CompanyId)
  THROW 50001, 'A field does not belong to this company.', 1;
 UPDATE D SET Label=F.Label,DataType=F.DataType,IsRequired=F.IsRequired,SortOrder=F.SortOrder,IsActive=1
 FROM dbo.InvoiceFieldDefinition D JOIN @F F ON F.Id=D.Id OR (ISNULL(F.Id,0)=0 AND D.Label=F.Label)
 WHERE D.CompanyId=@CompanyId;
 UPDATE F SET Id=D.Id
 FROM @F F JOIN dbo.InvoiceFieldDefinition D ON D.CompanyId=@CompanyId AND D.Label=F.Label
 WHERE ISNULL(F.Id,0)=0;
 UPDATE D SET IsActive=0 FROM dbo.InvoiceFieldDefinition D WHERE D.CompanyId=@CompanyId AND NOT EXISTS(SELECT 1 FROM @F F WHERE F.Id=D.Id);
 INSERT dbo.InvoiceFieldDefinition(CompanyId,Label,DataType,IsRequired,SortOrder)
 SELECT @CompanyId,Label,DataType,IsRequired,SortOrder FROM @F WHERE ISNULL(Id,0)=0;
 COMMIT;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Invoice_GetAll @CompanyId INT AS
BEGIN
 SET NOCOUNT ON;
 SELECT Id,InvoiceNumber,Name,Address,CreatedAtUtc FROM dbo.Invoice WHERE CompanyId=@CompanyId ORDER BY Id DESC;
 SELECT V.InvoiceId,V.FieldId,F.Label,F.DataType,V.FieldValue AS Value FROM dbo.InvoiceFieldValue V
 JOIN dbo.Invoice I ON I.Id=V.InvoiceId JOIN dbo.InvoiceFieldDefinition F ON F.Id=V.FieldId
 WHERE I.CompanyId=@CompanyId AND F.CompanyId=@CompanyId ORDER BY F.SortOrder;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Invoice_Create @CompanyId INT,@Name NVARCHAR(200),@Address NVARCHAR(500),@ValuesJson NVARCHAR(MAX) AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 DECLARE @V TABLE(FieldId INT PRIMARY KEY, FieldValue NVARCHAR(2000));
 INSERT @V SELECT FieldId,Value FROM OPENJSON(@ValuesJson) WITH(FieldId INT '$.FieldId',Value NVARCHAR(2000) '$.Value');
 IF EXISTS(SELECT 1 FROM @V V LEFT JOIN dbo.InvoiceFieldDefinition F ON F.Id=V.FieldId AND F.CompanyId=@CompanyId AND F.IsActive=1 WHERE F.Id IS NULL)
  THROW 50001, 'An invoice field is invalid for this company.', 1;
 IF EXISTS(SELECT 1 FROM dbo.InvoiceFieldDefinition F LEFT JOIN @V V ON V.FieldId=F.Id WHERE F.CompanyId=@CompanyId AND F.IsActive=1 AND F.IsRequired=1 AND NULLIF(LTRIM(RTRIM(V.FieldValue)),N'') IS NULL)
  THROW 50001, 'Please complete all required fields.', 1;
 BEGIN TRANSACTION;
 DECLARE @Id INT,@Number NVARCHAR(30),@Next INT=(SELECT ISNULL(MAX(Id),0)+1 FROM dbo.Invoice WITH(UPDLOCK,HOLDLOCK));
 SET @Number=CONCAT('INV-',FORMAT(SYSUTCDATETIME(),'yyyyMMdd'),'-',RIGHT(CONCAT('00000',@Next),5));
 INSERT dbo.Invoice(CompanyId,InvoiceNumber,Name,Address) VALUES(@CompanyId,@Number,LTRIM(RTRIM(@Name)),LTRIM(RTRIM(@Address)));
 SET @Id=SCOPE_IDENTITY();
 INSERT dbo.InvoiceFieldValue(InvoiceId,FieldId,FieldValue) SELECT @Id,F.Id,V.FieldValue FROM dbo.InvoiceFieldDefinition F LEFT JOIN @V V ON V.FieldId=F.Id WHERE F.CompanyId=@CompanyId AND F.IsActive=1;
 COMMIT; SELECT @Id;
END;
GO
