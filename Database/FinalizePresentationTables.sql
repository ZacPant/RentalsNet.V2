USE [PLweb2];
GO
SET XACT_ABORT ON;

-- Run while the updated V2 application is stopped.
-- Legacy RentalDivisions, RentalPhotos, RentalKeimena and RentalGlobalization
-- are not renamed or edited. sp_rename preserves data, IDs and FK links.
DECLARE @Names TABLE (OldName sysname NOT NULL, NewName sysname NOT NULL);
INSERT INTO @Names VALUES
    (N'RentalDivisionLayouts_New', N'RentalPresentationSections'),
    (N'RentalPhotosV2', N'RentalPresentationPhotos'),
    (N'RentalTextsV2', N'RentalPresentationTexts');

BEGIN TRY
    BEGIN TRAN;

    IF EXISTS (
        SELECT 1 FROM @Names
        WHERE (OBJECT_ID(N'dbo.' + OldName, N'U') IS NULL
               AND OBJECT_ID(N'dbo.' + NewName, N'U') IS NULL)
           OR (OBJECT_ID(N'dbo.' + OldName) IS NOT NULL
               AND OBJECT_ID(N'dbo.' + NewName) IS NOT NULL)
           OR (OBJECT_ID(N'dbo.' + NewName) IS NOT NULL
               AND OBJECT_ID(N'dbo.' + NewName, N'U') IS NULL)
    )
        THROW 50001, 'Missing or conflicting presentation table names. No renames performed.', 1;

    -- SQL modules do not automatically rewrite their source on sp_rename.
    -- Report them rather than guessing how to change a production object.
    IF EXISTS (
        SELECT 1 FROM sys.sql_modules M CROSS JOIN @Names N
        WHERE OBJECT_ID(N'dbo.' + N.OldName, N'U') IS NOT NULL
          AND CHARINDEX(N.OldName, M.definition) > 0
    )
    BEGIN
        SELECT DISTINCT OBJECT_SCHEMA_NAME(M.object_id) AS SchemaName,
            OBJECT_NAME(M.object_id) AS ObjectName
        FROM sys.sql_modules M CROSS JOIN @Names N
        WHERE OBJECT_ID(N'dbo.' + N.OldName, N'U') IS NOT NULL
          AND CHARINDEX(N.OldName, M.definition) > 0;
        THROW 50002, 'SQL modules reference old names. Review the listed objects before migration.', 1;
    END;

    IF OBJECT_ID(N'dbo.RentalDivisionLayouts_New', N'U') IS NOT NULL
        EXEC sys.sp_rename N'dbo.RentalDivisionLayouts_New', N'RentalPresentationSections', N'OBJECT';
    IF OBJECT_ID(N'dbo.RentalPhotosV2', N'U') IS NOT NULL
        EXEC sys.sp_rename N'dbo.RentalPhotosV2', N'RentalPresentationPhotos', N'OBJECT';
    IF OBJECT_ID(N'dbo.RentalTextsV2', N'U') IS NOT NULL
        EXEC sys.sp_rename N'dbo.RentalTextsV2', N'RentalPresentationTexts', N'OBJECT';

    COMMIT;

    EXEC sys.sp_executesql N'SELECT HouseId, COUNT(*) AS Sections
    FROM dbo.RentalPresentationSections GROUP BY HouseId;
    SELECT HouseId, COUNT(*) AS Photos
    FROM dbo.RentalPresentationPhotos GROUP BY HouseId;
    SELECT HouseId, COUNT(*) AS Texts
    FROM dbo.RentalPresentationTexts GROUP BY HouseId;';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
END CATCH;
