CREATE OR ALTER PROCEDURE dbo.usp_Company_GetAll
AS
BEGIN
    SET NOCOUNT ON;

    SELECT C.Id, C.Name, C.Address
    FROM dbo.Company AS C
    ORDER BY C.Id DESC;

    SELECT V.CompanyId, V.FieldId, F.DisplayName, F.DataType,
           V.FieldValue AS [Value]
    FROM dbo.CompanyDynamicFieldValue AS V
    INNER JOIN dbo.DynamicFieldDefinition AS F ON F.Id = V.FieldId
    INNER JOIN dbo.Company AS C ON C.Id = V.CompanyId
    ORDER BY V.CompanyId, F.Id;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Company_GetById
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT C.Id, C.Name, C.Address
    FROM dbo.Company AS C
    WHERE C.Id = @Id;

    SELECT V.CompanyId, V.FieldId, F.DisplayName, F.DataType,
           V.FieldValue AS [Value]
    FROM dbo.CompanyDynamicFieldValue AS V
    INNER JOIN dbo.DynamicFieldDefinition AS F ON F.Id = V.FieldId
    WHERE V.CompanyId = @Id
    ORDER BY F.Id;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Company_CreateOrUpdate
    @Id INT = 0,
    @Name NVARCHAR(200),
    @Address NVARCHAR(500) = NULL,
    @DynamicFieldsJson NVARCHAR(MAX) = N'[]'
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Id < 0 THROW 50001, 'Company ID cannot be negative.', 1;
    IF NULLIF(LTRIM(RTRIM(@Name)), N'') IS NULL
        THROW 50001, 'Company name is required.', 1;

    SET @DynamicFieldsJson = COALESCE(@DynamicFieldsJson, N'[]');
    IF ISJSON(@DynamicFieldsJson) <> 1
        THROW 50001, 'Dynamic fields JSON is invalid.', 1;

    DECLARE @DynamicFields TABLE
    (
        RowId INT IDENTITY(1,1) PRIMARY KEY,
        FieldId INT NOT NULL,
        Label NVARCHAR(150) NOT NULL,
        FieldValue NVARCHAR(2000) NULL
    );

    INSERT INTO @DynamicFields (FieldId, Label, FieldValue)
    SELECT COALESCE(J.FieldId, 0), LTRIM(RTRIM(J.Label)),
           NULLIF(LTRIM(RTRIM(J.FieldValue)), N'')
    FROM OPENJSON(@DynamicFieldsJson)
    WITH
    (
        FieldId INT '$.FieldId',
        Label NVARCHAR(150) '$.Label',
        FieldValue NVARCHAR(2000) '$.Value'
    ) AS J;

    IF EXISTS (SELECT 1 FROM @DynamicFields WHERE FieldId < 0 OR Label = N'')
        THROW 50001, 'Every dynamic field must have a valid label.', 1;
    IF EXISTS (SELECT Label FROM @DynamicFields GROUP BY Label HAVING COUNT(*) > 1)
        THROW 50001, 'Duplicate dynamic field labels are not allowed.', 1;
    IF EXISTS
    (
        SELECT 1 FROM @DynamicFields AS DF
        LEFT JOIN dbo.DynamicFieldDefinition AS FD ON FD.Id = DF.FieldId
        WHERE DF.FieldId > 0 AND FD.Id IS NULL
    )
        THROW 50001, 'One or more dynamic fields are invalid.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @RowId INT, @Label NVARCHAR(150), @NewFieldId INT;
        WHILE EXISTS (SELECT 1 FROM @DynamicFields WHERE FieldId = 0)
        BEGIN
            SELECT TOP (1) @RowId = RowId, @Label = Label
            FROM @DynamicFields WHERE FieldId = 0 ORDER BY RowId;

            INSERT INTO dbo.DynamicFieldDefinition (DisplayName, DataType)
            VALUES (@Label, 'text');
            SET @NewFieldId = CONVERT(INT, SCOPE_IDENTITY());
            UPDATE @DynamicFields SET FieldId = @NewFieldId WHERE RowId = @RowId;
        END;

        IF @Id = 0
        BEGIN
            INSERT INTO dbo.Company (Name, Address)
            VALUES (LTRIM(RTRIM(@Name)), NULLIF(LTRIM(RTRIM(@Address)), N''));
            SET @Id = CONVERT(INT, SCOPE_IDENTITY());
        END
        ELSE
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM dbo.Company WHERE Id = @Id)
                THROW 50002, 'Company was not found.', 1;
            UPDATE dbo.Company
            SET Name = LTRIM(RTRIM(@Name)),
                Address = NULLIF(LTRIM(RTRIM(@Address)), N'')
            WHERE Id = @Id;
        END;

        UPDATE FD SET FD.DisplayName = DF.Label
        FROM dbo.DynamicFieldDefinition AS FD
        INNER JOIN @DynamicFields AS DF ON DF.FieldId = FD.Id;

        DELETE V FROM dbo.CompanyDynamicFieldValue AS V
        WHERE V.CompanyId = @Id
          AND NOT EXISTS (SELECT 1 FROM @DynamicFields AS DF WHERE DF.FieldId = V.FieldId);

        UPDATE V SET V.FieldValue = DF.FieldValue
        FROM dbo.CompanyDynamicFieldValue AS V
        INNER JOIN @DynamicFields AS DF ON DF.FieldId = V.FieldId
        WHERE V.CompanyId = @Id;

        INSERT INTO dbo.CompanyDynamicFieldValue (CompanyId, FieldId, FieldValue)
        SELECT @Id, DF.FieldId, DF.FieldValue FROM @DynamicFields AS DF
        WHERE NOT EXISTS
        (
            SELECT 1 FROM dbo.CompanyDynamicFieldValue AS V
            WHERE V.CompanyId = @Id AND V.FieldId = DF.FieldId
        );

        COMMIT TRANSACTION;
        SELECT @Id AS CompanyId;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

IF EXISTS
(
    SELECT 1 FROM sys.key_constraints
    WHERE parent_object_id = OBJECT_ID('dbo.DynamicFieldDefinition')
      AND name = 'UQ_DynamicFieldDefinition_FieldName'
)
    ALTER TABLE dbo.DynamicFieldDefinition
    DROP CONSTRAINT UQ_DynamicFieldDefinition_FieldName;
GO

DECLARE @Sql NVARCHAR(MAX) = N'';
SELECT @Sql += N'ALTER TABLE dbo.DynamicFieldDefinition DROP CONSTRAINT '
             + QUOTENAME(dc.name) + N';'
FROM sys.default_constraints AS dc
INNER JOIN sys.columns AS c
    ON c.object_id = dc.parent_object_id
   AND c.column_id = dc.parent_column_id
WHERE dc.parent_object_id = OBJECT_ID('dbo.DynamicFieldDefinition')
  AND c.name IN ('IsRequired', 'IsActive', 'SortOrder');
EXEC sys.sp_executesql @Sql;
GO

ALTER TABLE dbo.DynamicFieldDefinition DROP COLUMN
    FieldName,
    IsRequired,
    MaxLength,
    DefaultValue,
    ValidationRegex,
    IsActive,
    SortOrder;
GO
