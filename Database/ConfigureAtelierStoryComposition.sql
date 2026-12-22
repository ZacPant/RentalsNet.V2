USE [PLweb2];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

-- Only the existing Atelier homepage is updated. No legacy or Detail rows change.
BEGIN TRY
    BEGIN TRAN;

    DECLARE @HouseId int = 1;
    DECLARE @HomeId int, @SpacesId int;

    SELECT @HomeId = Id
    FROM dbo.RentalPresentationSections
    WHERE HouseId = @HouseId AND ParentId IS NULL
      AND Name = N'home' AND HtmlStyle = N'Atelier' AND Active = 1;

    SELECT @SpacesId = Id
    FROM dbo.RentalPresentationSections
    WHERE HouseId = @HouseId AND ParentId = @HomeId
      AND Name = N'spaces' AND Active = 1;

    IF @SpacesId IS NULL
        THROW 51020, 'The Atelier spaces section was not found.', 1;

    UPDATE dbo.RentalPresentationSections
    SET HtmlStyle = N'StoryComposition'
    WHERE HouseId = @HouseId AND Id = @SpacesId;

    -- Initial choice for slot 2: copy the first distinct active Detail photo
    -- as a separate Main assignment. Keep the existing cover in slot 1.
    -- Do not overwrite any previously customized two-photo composition.
    DECLARE @Seed TABLE (
        LayoutId int PRIMARY KEY,
        DetailRecordId int NOT NULL,
        ExistingMainId int NULL
    );

    INSERT @Seed (LayoutId, DetailRecordId, ExistingMainId)
    SELECT S.Id, D.Id, E.Id
    FROM dbo.RentalPresentationSections S
    CROSS APPLY (
        SELECT TOP (1) P.Id, P.PhotoId, P.PhotoPath
        FROM dbo.RentalPresentationPhotos P
        WHERE P.HouseId = @HouseId AND P.LayoutId = S.Id
          AND P.Usage = N'Main' AND P.Active = 1 AND P.DisplayOrder = 1
        ORDER BY P.Id
    ) M
    CROSS APPLY (
        SELECT TOP (1) P.Id, P.PhotoId, P.PhotoPath
        FROM dbo.RentalPresentationPhotos P
        WHERE P.HouseId = @HouseId AND P.LayoutId = S.Id
          AND P.Usage = N'Detail' AND P.Active = 1
          AND (P.PhotoId IS NULL OR M.PhotoId IS NULL OR P.PhotoId <> M.PhotoId)
          AND P.PhotoPath <> M.PhotoPath
          AND NULLIF(P.PhotoPath, N'') IS NOT NULL
        ORDER BY P.DisplayOrder, P.Id
    ) D
    OUTER APPLY (
        SELECT TOP (1) P.Id
        FROM dbo.RentalPresentationPhotos P
        WHERE P.HouseId = @HouseId AND P.LayoutId = S.Id
          AND P.Usage = N'Main' AND P.Active = 0
          AND (P.PhotoId = D.PhotoId OR P.PhotoPath = D.PhotoPath)
        ORDER BY P.Id
    ) E
    WHERE S.HouseId = @HouseId AND S.ParentId = @SpacesId
      AND S.Active = 1 AND S.PageTemplate = N'StoryPage'
      AND (SELECT COUNT(*) FROM dbo.RentalPresentationPhotos P
           WHERE P.HouseId = @HouseId AND P.LayoutId = S.Id
             AND P.Usage = N'Main' AND P.Active = 1) = 1;

    UPDATE P SET P.Active = 1, P.DisplayOrder = 2
    FROM dbo.RentalPresentationPhotos P
    JOIN @Seed S ON S.ExistingMainId = P.Id
    WHERE P.HouseId = @HouseId AND P.Usage = N'Main';

    INSERT dbo.RentalPresentationPhotos
        (PhotoId, HouseId, LayoutId, Usage, Name, PhotoPath, Portrait, DisplayOrder, Active)
    SELECT P.PhotoId, @HouseId, S.LayoutId, N'Main', P.Name, P.PhotoPath, P.Portrait, 2, 1
    FROM @Seed S
    JOIN dbo.RentalPresentationPhotos P ON P.Id = S.DetailRecordId
    WHERE S.ExistingMainId IS NULL;

    -- Preserve the localized captions of the chosen image for the new assignment.
    -- Existing captions, if any, are not overwritten.
    INSERT dbo.RentalPresentationTexts
        (TextId, HouseId, LayoutId, Usage, TextKind, LanguageId, FieldType,
         Value, DisplayOrder, Active, PhotoRecordId, SourceFileId, SourceEntityId, SourceFileName)
    SELECT T.TextId, @HouseId, S.LayoutId, N'Main', N'Photo', T.LanguageId, T.FieldType,
           T.Value, T.DisplayOrder, 1, P.Id, T.SourceFileId, T.SourceEntityId, T.SourceFileName
    FROM @Seed S
    JOIN dbo.RentalPresentationPhotos P
      ON P.HouseId = @HouseId AND P.LayoutId = S.LayoutId
     AND P.Usage = N'Main' AND P.Active = 1 AND P.DisplayOrder = 2
    JOIN dbo.RentalPresentationTexts T
      ON T.HouseId = @HouseId AND T.PhotoRecordId = S.DetailRecordId
     AND T.TextKind = N'Photo' AND T.Active = 1
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.RentalPresentationTexts X
        WHERE X.HouseId = @HouseId AND X.PhotoRecordId = P.Id
          AND X.TextKind = N'Photo' AND X.FieldType = T.FieldType
          AND X.LanguageId = T.LanguageId AND X.DisplayOrder = T.DisplayOrder
    );

    SELECT S.Name, S.HtmlStyle, S.DisplayOrder
    FROM dbo.RentalPresentationSections S
    WHERE S.HouseId = @HouseId AND S.ParentId = @HomeId
      AND S.Name IN (N'introduction', N'spaces');

    SELECT S.Name AS Section, P.Usage, P.DisplayOrder, P.Name, P.PhotoPath
    FROM dbo.RentalPresentationSections S
    JOIN dbo.RentalPresentationPhotos P ON P.LayoutId = S.Id AND P.HouseId = S.HouseId
    WHERE S.HouseId = @HouseId AND P.Usage = N'Main' AND P.Active = 1
      AND (S.ParentId = @SpacesId OR (S.ParentId = @HomeId AND S.Name = N'introduction'))
    ORDER BY S.ParentId, S.DisplayOrder, P.DisplayOrder;

    COMMIT;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
END CATCH;
