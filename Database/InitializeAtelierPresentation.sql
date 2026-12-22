USE [PLweb2];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

-- First run with @Apply = 0 to inspect the proposed sections, photos and text.
-- Set @Apply = 1 to commit. This script never edits the legacy tables or HouseId 2.
DECLARE @Apply bit = 0;
DECLARE @HouseId int = 1, @Version smallint = 2;

BEGIN TRY
    BEGIN TRAN;

    IF NOT EXISTS (SELECT 1 FROM dbo.RentalSiteProfiles
        WHERE SiteId = 11 AND HouseId = @HouseId AND LayoutVersion = @Version AND Active = 1)
        THROW 51000, 'Site 11 must be the active V2 profile for house 1.', 1;

    IF EXISTS (SELECT 1 FROM dbo.RentalPresentationSections WITH (UPDLOCK,HOLDLOCK) WHERE HouseId = @HouseId)
       OR EXISTS (SELECT 1 FROM dbo.RentalPresentationPhotos WHERE HouseId = @HouseId)
       OR EXISTS (SELECT 1 FROM dbo.RentalPresentationTexts WHERE HouseId = @HouseId)
        THROW 51001, 'House 1 already has ordered presentation data. Review it before any migration.', 1;

    DECLARE @Legacy TABLE (
        OldId int PRIMARY KEY, DivisionId int NOT NULL, ParentOldId int NULL,
        Name nvarchar(100) NOT NULL, HtmlStyle nvarchar(100) NULL, PageTemplate nvarchar(100) NULL,
        DisplayOrder smallint NOT NULL, Active bit NOT NULL, ShowOnIndex bit NOT NULL,
        MainMenu bit NOT NULL, FooterMenu bit NOT NULL, FileTypeId int NOT NULL
    );

    INSERT @Legacy
    SELECT L.Id,L.DivisionId,L.ParentLayoutId,L.Name,
        CASE
            WHEN L.ParentLayoutId IS NULL THEN N'Atelier'
            WHEN L.Name = N'introduction' THEN N'EditorialIntro'
            WHEN L.Name = N'spaces' THEN N'StoryOverview'
            WHEN L.Name IN (N'booking',N'island') THEN N'ImageTextLink'
            ELSE L.HtmlStyle
        END,
        CASE
            WHEN L.ParentLayoutId IS NULL THEN N'Index'
            WHEN L.Name IN (N'courtyard',N'living-area',N'kitchen',N'island') THEN N'StoryPage'
            WHEN L.Name = N'booking' THEN N'BookingPage'
            WHEN L.Name = N'guest-guide' THEN N'GuestGuide'
            WHEN L.Name IN (N'terms',N'privacy',N'covid') THEN N'LegalText'
            ELSE L.PageTemplate
        END,
        L.DisplayOrder,L.Active,L.ShowOnIndex,L.MainMenu,L.FooterMenu,D.FileTypeId
    FROM dbo.RentalDivisionLayouts L
    JOIN dbo.RentalDivisions D ON D.Id = L.DivisionId AND D.HouseId = @HouseId
    WHERE L.Version = @Version;

    IF (SELECT COUNT(*) FROM @Legacy WHERE ParentOldId IS NULL AND Active = 1) <> 1
        OR EXISTS (SELECT 1 FROM @Legacy L WHERE L.ParentOldId IS NOT NULL
            AND NOT EXISTS (SELECT 1 FROM @Legacy P WHERE P.OldId = L.ParentOldId))
        THROW 51002, 'The legacy house 1 hierarchy is incomplete.', 1;

    IF (SELECT COUNT(*) FROM @Legacy WHERE Name IN
        (N'home',N'introduction',N'spaces',N'courtyard',N'living-area',N'kitchen',
         N'island',N'booking',N'reviews',N'guest-guide') AND Active = 1) <> 10
        THROW 51003, 'Expected legacy sections are missing or inactive.', 1;

    -- Assign fresh identities. No IDs are assumed or reused from RHV.
    DECLARE @Map TABLE (OldId int PRIMARY KEY, NewId int UNIQUE NOT NULL);
    WHILE (SELECT COUNT(*) FROM @Map) < (SELECT COUNT(*) FROM @Legacy)
    BEGIN
        INSERT dbo.RentalPresentationSections
            (HouseId,ParentId,Name,HtmlStyle,PageTemplate,DisplayOrder,
             HasCategories,Active,ShowOnIndex,MainMenu,FooterMenu,SourceDivisionId)
        SELECT @HouseId,M.NewId,L.Name,L.HtmlStyle,L.PageTemplate,L.DisplayOrder,
            CASE WHEN EXISTS (SELECT 1 FROM @Legacy C WHERE C.ParentOldId=L.OldId AND C.Active=1)
                 THEN 1 ELSE 0 END,
            L.Active,L.ShowOnIndex,L.MainMenu,L.FooterMenu,L.DivisionId
        FROM @Legacy L
        LEFT JOIN @Map M ON M.OldId = L.ParentOldId
        WHERE NOT EXISTS (SELECT 1 FROM @Map X WHERE X.OldId=L.OldId)
          AND (L.ParentOldId IS NULL OR M.NewId IS NOT NULL);

        IF @@ROWCOUNT = 0 THROW 51004, 'Cannot resolve the section hierarchy.', 1;

        INSERT @Map
        SELECT L.OldId,S.Id
        FROM @Legacy L
        JOIN dbo.RentalPresentationSections S
            ON S.HouseId=@HouseId AND S.SourceDivisionId=L.DivisionId
        WHERE NOT EXISTS (SELECT 1 FROM @Map M WHERE M.OldId=L.OldId);
    END;

    DECLARE @PhotoSource TABLE (
        PhotoId int PRIMARY KEY, DivId int, Name nvarchar(100), PhotoPath nvarchar(300),
        Portrait bit, Active bit, IsMain bit, SortOrder int, FileTypeId int
    );

    INSERT @PhotoSource
    SELECT P.Id,P.DivId,P.Name,
        COALESCE(NULLIF(P.PhotoPathV2,N''),
            CASE WHEN P.PhotoPath LIKE N'/img/12/%'
                 THEN N'/img/11/' + SUBSTRING(P.PhotoPath,9,300)
                 ELSE P.PhotoPath END),
        P.Orient,P.Active,P.Main,COALESCE(P.DisplayOrder,32767),P.FileTypeId
    FROM dbo.RentalPhotos P WHERE P.HouseId=@HouseId;

    DECLARE @HeroSelection TABLE (Name nvarchar(100) PRIMARY KEY, Position int);
    INSERT @HeroSelection VALUES (N'yard16.jpg',1),(N'house2.jpg',2),(N'yard21.jpg',3);

    IF EXISTS (SELECT 1 FROM @HeroSelection H
        WHERE (SELECT COUNT(*) FROM @PhotoSource P
            WHERE LOWER(P.Name)=H.Name AND P.Active=1 AND NULLIF(P.PhotoPath,N'') IS NOT NULL) <> 1)
        THROW 51005, 'The three selected introduction photos must each have exactly one active entry with a valid path in the old photo library.', 1;

    DECLARE @Candidates TABLE (
        LayoutId int NOT NULL, Usage nvarchar(10) NOT NULL,
        PhotoId int NOT NULL, Priority int NOT NULL, SortOrder int NOT NULL, Enabled bit NOT NULL
    );

    -- Keep all explicit legacy photo assignments. Cover is for the main card,
    -- Hero/Story/Gallery for the page. A cover also serves as a page fallback.
    INSERT @Candidates
    SELECT M.NewId,
        CASE WHEN L.Name=N'introduction' OR A.PhotoRole=N'Cover' THEN N'Main' ELSE N'Detail' END,
        P.PhotoId,
        CASE A.PhotoRole WHEN N'Hero' THEN 10 WHEN N'Cover' THEN 20
            WHEN N'Story' THEN 30 ELSE 40 END,
        A.DisplayOrder,A.Active
    FROM dbo.RentalLayoutPhotos A
    JOIN @Legacy L ON L.OldId=A.LayoutId
    JOIN @Map M ON M.OldId=L.OldId
    JOIN @PhotoSource P ON P.PhotoId=A.PhotoId
    WHERE NULLIF(P.PhotoPath,N'') IS NOT NULL;

    INSERT @Candidates
    SELECT M.NewId,N'Detail',P.PhotoId,20,A.DisplayOrder,A.Active
    FROM dbo.RentalLayoutPhotos A
    JOIN @Legacy L ON L.OldId=A.LayoutId
    JOIN @Map M ON M.OldId=L.OldId
    JOIN @PhotoSource P ON P.PhotoId=A.PhotoId
    WHERE A.PhotoRole=N'Cover'
      AND L.Name IN (N'booking',N'island',N'courtyard',N'living-area',N'kitchen')
      AND NULLIF(P.PhotoPath,N'') IS NOT NULL;

    -- Use existing source photos only as a fallback for sections without active
    -- explicit Detail assignments; otherwise retain them as inactive choices.
    INSERT @Candidates
    SELECT M.NewId,N'Detail',P.PhotoId,100,
        P.SortOrder,
        CASE WHEN P.Active=1 AND NOT EXISTS (SELECT 1 FROM @Candidates C
            WHERE C.LayoutId=M.NewId AND C.Usage=N'Detail' AND C.Enabled=1)
            THEN 1 ELSE 0 END
    FROM @PhotoSource P
    JOIN @Legacy L ON L.DivisionId=P.DivId
    JOIN @Map M ON M.OldId=L.OldId
    WHERE NULLIF(P.PhotoPath,N'') IS NOT NULL;

    -- One backup cover for cards with no explicit Main photo.
    ;WITH Fallback AS (
        SELECT M.NewId,P.PhotoId,P.Active,
            ROW_NUMBER() OVER (PARTITION BY M.NewId ORDER BY P.IsMain DESC,P.Portrait,P.SortOrder,P.PhotoId) AS N
        FROM @PhotoSource P
        JOIN @Legacy L ON L.DivisionId=P.DivId
        JOIN @Map M ON M.OldId=L.OldId
        WHERE P.Active=1 AND NULLIF(P.PhotoPath,N'') IS NOT NULL
          AND L.Name IN (N'booking',N'island',N'courtyard',N'living-area',N'kitchen')
          AND NOT EXISTS (SELECT 1 FROM @Candidates C WHERE C.LayoutId=M.NewId
                AND C.Usage=N'Main' AND C.Enabled=1)
    )
    INSERT @Candidates
    SELECT NewId,N'Main',PhotoId,100,1,1 FROM Fallback WHERE N=1;

    -- The approved editorial composition. Earlier Main choices remain available
    -- but inactive; there is no duplicate assignment for the same photo and usage.
    DECLARE @Intro int = (SELECT M.NewId FROM @Map M JOIN @Legacy L ON L.OldId=M.OldId
        WHERE L.Name=N'introduction');
    UPDATE @Candidates SET Enabled=0 WHERE LayoutId=@Intro AND Usage=N'Main';
    INSERT @Candidates
    SELECT @Intro,N'Main',P.PhotoId,0,H.Position,1
    FROM @HeroSelection H JOIN @PhotoSource P ON LOWER(P.Name)=H.Name
        AND P.Active=1 AND NULLIF(P.PhotoPath,N'') IS NOT NULL;

    ;WITH UniquePhoto AS (
        SELECT C.*,ROW_NUMBER() OVER(PARTITION BY C.LayoutId,C.Usage,C.PhotoId
            ORDER BY C.Enabled DESC,C.Priority,C.SortOrder) AS DuplicateRank
        FROM @Candidates C
    ), OrderedPhoto AS (
        SELECT C.*,ROW_NUMBER() OVER(PARTITION BY C.LayoutId,C.Usage
            ORDER BY C.Enabled DESC,C.Priority,C.SortOrder,C.PhotoId) AS Position
        FROM UniquePhoto C WHERE DuplicateRank=1
    )
    INSERT dbo.RentalPresentationPhotos
        (PhotoId,HouseId,LayoutId,Usage,Name,PhotoPath,Portrait,DisplayOrder,Active)
    SELECT P.PhotoId,@HouseId,C.LayoutId,C.Usage,P.Name,P.PhotoPath,P.Portrait,C.Position,
        CASE WHEN C.Enabled=0 THEN 0
            WHEN S.Name=N'introduction' AND C.Usage=N'Main' AND C.Position>3 THEN 0
            WHEN C.Usage=N'Main' AND S.Name<>N'introduction' AND C.Position>1 THEN 0
            WHEN C.Usage=N'Detail' AND S.Name IN (N'courtyard',N'living-area',N'kitchen') AND C.Position>3 THEN 0
            WHEN C.Usage=N'Detail' AND S.Name=N'booking' AND C.Position>1 THEN 0
            ELSE 1 END
    FROM OrderedPhoto C
    JOIN @PhotoSource P ON P.PhotoId=C.PhotoId
    JOIN dbo.RentalPresentationSections S ON S.Id=C.LayoutId AND S.HouseId=@HouseId;

    INSERT dbo.RentalPresentationPhotos
        (PhotoId,HouseId,LayoutId,Usage,Name,PhotoPath,Portrait,DisplayOrder,Active)
    SELECT P.PhotoId,@HouseId,NULL,N'Detail',P.Name,P.PhotoPath,P.Portrait,
        ROW_NUMBER() OVER(ORDER BY P.PhotoId),0
    FROM @PhotoSource P
    WHERE NOT EXISTS (SELECT 1 FROM dbo.RentalPresentationPhotos N
        WHERE N.HouseId=@HouseId AND N.PhotoId=P.PhotoId);

    -- Localized text: use layout-specific text before original division text,
    -- with one active row per field, language, section and usage.
    DECLARE @Usage TABLE (LayoutId int, OldId int, Usage nvarchar(10), PRIMARY KEY(LayoutId,Usage));
    INSERT @Usage SELECT NewId,OldId,N'Detail' FROM @Map;
    INSERT @Usage
    SELECT M.NewId,M.OldId,N'Main' FROM @Map M JOIN @Legacy L ON L.OldId=M.OldId
    WHERE L.ParentOldId IS NULL OR L.ShowOnIndex=1
       OR L.Name IN (N'courtyard',N'living-area',N'kitchen',N'amenities');

    ;WITH Fields AS (
        SELECT U.LayoutId,U.Usage,G.Id,G.LanguageId,G.FieldType,G.Value,
            G.FileId,G.EntityId,G.FileName,
            ROW_NUMBER() OVER(PARTITION BY U.LayoutId,U.Usage,G.LanguageId,G.FieldType
                ORDER BY CASE WHEN NULLIF(LTRIM(RTRIM(G.Value)),N'') IS NULL THEN 1 ELSE 0 END,
                    CASE WHEN G.FileId=9 THEN 0 ELSE 1 END,G.Id) AS N
        FROM @Usage U JOIN @Legacy L ON L.OldId=U.OldId
        JOIN dbo.RentalGlobalization G ON G.HouseId=@HouseId AND
            ((G.FileId=9 AND G.EntityId=L.OldId) OR
             (G.FileId<>9 AND G.FileId=L.FileTypeId AND G.EntityId=L.DivisionId))
        WHERE NULLIF(G.FieldType,N'') IS NOT NULL
    )
    INSERT dbo.RentalPresentationTexts
        (TextId,HouseId,LayoutId,Usage,TextKind,LanguageId,FieldType,Value,DisplayOrder,Active,
         SourceFileId,SourceEntityId,SourceFileName)
    SELECT Id,@HouseId,LayoutId,Usage,N'Section',LanguageId,FieldType,
        COALESCE(Value,N''),1,
        CASE WHEN N=1 AND NULLIF(LTRIM(RTRIM(Value)),N'') IS NOT NULL THEN 1 ELSE 0 END,
        FileId,EntityId,FileName
    FROM Fields;

    -- Retain all item translations, but preserve the old public-content filter.
    ;WITH Items AS (
        SELECT M.NewId,K.Id AS ItemId,K.Name,K.uClass,K.Icon,K.Active AS ItemActive,
            ROW_NUMBER() OVER(PARTITION BY M.NewId,K.Id,G.LanguageId,G.FieldType
                ORDER BY CASE WHEN NULLIF(LTRIM(RTRIM(G.Value)),N'') IS NULL THEN 1 ELSE 0 END,G.Id) AS N,
            DENSE_RANK() OVER(PARTITION BY M.NewId ORDER BY COALESCE(K.DisplayOrder,32767),K.Id) AS Position,
            G.Id AS TextId,G.LanguageId,G.FieldType,G.Value,G.FileId,G.EntityId,G.FileName
        FROM dbo.RentalKeimena K
        JOIN @Legacy L ON L.DivisionId=K.DivId
        JOIN @Map M ON M.OldId=L.OldId
        JOIN dbo.RentalGlobalization G ON G.HouseId=@HouseId AND G.FileId=K.FileTypeId AND G.EntityId=K.Id
        WHERE K.HouseId=@HouseId AND NULLIF(G.FieldType,N'') IS NOT NULL
    )
    INSERT dbo.RentalPresentationTexts
        (TextId,HouseId,LayoutId,Usage,TextKind,LanguageId,FieldType,Value,DisplayOrder,Active,
         ItemId,ItemName,ItemClass,IconPath,SourceFileId,SourceEntityId,SourceFileName)
    SELECT TextId,@HouseId,NewId,N'Detail',N'Item',LanguageId,FieldType,COALESCE(Value,N''),Position,
        CASE WHEN N=1 AND ItemActive=1 AND uClass=N'3' AND NULLIF(LTRIM(RTRIM(Value)),N'') IS NOT NULL
            THEN 1 ELSE 0 END,
        ItemId,Name,uClass,Icon,FileId,EntityId,FileName
    FROM Items;

    -- Photo captions are linked to each individual assignment, never just PhotoId.
    ;WITH Captions AS (
        SELECT P.Id AS PhotoRecordId,P.LayoutId,P.Usage,P.Active AS PhotoActive,
            G.Id AS TextId,G.LanguageId,G.FieldType,G.Value,G.FileId,G.EntityId,G.FileName,
            ROW_NUMBER() OVER(PARTITION BY P.Id,G.LanguageId,G.FieldType
                ORDER BY CASE WHEN NULLIF(LTRIM(RTRIM(G.Value)),N'') IS NULL THEN 1 ELSE 0 END,G.Id) AS N
        FROM dbo.RentalPresentationPhotos P
        JOIN @PhotoSource S ON S.PhotoId=P.PhotoId
        JOIN dbo.RentalGlobalization G ON G.HouseId=@HouseId AND G.FileId=S.FileTypeId AND G.EntityId=S.PhotoId
        WHERE P.HouseId=@HouseId AND NULLIF(G.FieldType,N'') IS NOT NULL
    )
    INSERT dbo.RentalPresentationTexts
        (TextId,HouseId,LayoutId,Usage,TextKind,LanguageId,FieldType,Value,DisplayOrder,Active,
         PhotoRecordId,SourceFileId,SourceEntityId,SourceFileName)
    SELECT TextId,@HouseId,LayoutId,Usage,N'Photo',LanguageId,FieldType,COALESCE(Value,N''),1,
        CASE WHEN N=1 AND PhotoActive=1 AND LayoutId IS NOT NULL
            AND NULLIF(LTRIM(RTRIM(Value)),N'') IS NOT NULL THEN 1 ELSE 0 END,
        PhotoRecordId,FileId,EntityId,FileName
    FROM Captions;

    INSERT dbo.RentalPresentationTexts
        (TextId,HouseId,LayoutId,Usage,TextKind,LanguageId,FieldType,Value,DisplayOrder,Active,
         SourceFileId,SourceEntityId,SourceFileName)
    SELECT G.Id,@HouseId,NULL,N'Detail',N'Unassigned',G.LanguageId,
        COALESCE(NULLIF(G.FieldType,N''),N'Text'),COALESCE(G.Value,N''),1,0,
        G.FileId,G.EntityId,G.FileName
    FROM dbo.RentalGlobalization G WHERE G.HouseId=@HouseId
      AND NOT EXISTS (SELECT 1 FROM dbo.RentalPresentationTexts T
            WHERE T.HouseId=@HouseId AND T.TextId=G.Id);

    -- Initial editorial headings (English and Greek). The original text remains
    -- in the new table as inactive records, and in the unmodified legacy table.
    DECLARE @Titles TABLE (Name nvarchar(100),LanguageId int,Title nvarchar(300),PRIMARY KEY(Name,LanguageId));
    INSERT @Titles VALUES
        (N'spaces',1,N'Experience the house'),(N'spaces',2,N'Ζήστε το σπίτι'),
        (N'courtyard',1,N'Days in the courtyard'),(N'courtyard',2,N'Μέρες στην αυλή'),
        (N'living-area',1,N'Wake up without hurry'),(N'living-area',2,N'Ξυπνήστε χωρίς βιασύνη'),
        (N'kitchen',1,N'The little pleasures of each day'),(N'kitchen',2,N'Μικρές καθημερινές απολαύσεις');

    UPDATE T SET Active=0
    FROM dbo.RentalPresentationTexts T JOIN dbo.RentalPresentationSections S
        ON S.Id=T.LayoutId AND S.HouseId=T.HouseId
    JOIN @Titles A ON A.Name=S.Name AND A.LanguageId=T.LanguageId
    WHERE T.HouseId=@HouseId AND T.TextKind=N'Section' AND T.DisplayOrder=1
      AND (T.FieldType=N'Title' OR (S.Name=N'spaces' AND T.FieldType=N'Headline'));

    INSERT dbo.RentalPresentationTexts
        (HouseId,LayoutId,Usage,TextKind,LanguageId,FieldType,Value,DisplayOrder,Active)
    SELECT @HouseId,S.Id,U.Usage,N'Section',A.LanguageId,N'Title',A.Title,1,1
    FROM @Titles A
    JOIN dbo.RentalPresentationSections S ON S.HouseId=@HouseId AND S.Name=A.Name
    JOIN @Usage U ON U.LayoutId=S.Id;

    DECLARE @IntroCopy TABLE(LanguageId int,FieldType nvarchar(100),Value nvarchar(300));
    INSERT @IntroCopy VALUES
        (1,N'Tagline',N'A little retreat in Symi'),
        (2,N'Tagline',N'Ένα μικρό καταφύγιο στη Σύμη');

    INSERT dbo.RentalPresentationTexts
        (HouseId,LayoutId,Usage,TextKind,LanguageId,FieldType,Value,DisplayOrder,Active)
    SELECT @HouseId,@Intro,N'Main',N'Section',A.LanguageId,A.FieldType,A.Value,1,1
    FROM @IntroCopy A
    WHERE NOT EXISTS (SELECT 1 FROM dbo.RentalPresentationTexts T
        WHERE T.HouseId=@HouseId AND T.LayoutId=@Intro AND T.Usage=N'Main'
          AND T.TextKind=N'Section' AND T.LanguageId=A.LanguageId AND T.FieldType=A.FieldType
          AND T.DisplayOrder=1 AND T.Active=1);

    -- Verify what will be visible without touching the old application.
    SELECT S.Id,S.ParentId,S.Name,S.HtmlStyle,S.PageTemplate,S.DisplayOrder,
        S.HasCategories,S.ShowOnIndex,S.MainMenu,S.FooterMenu
    FROM dbo.RentalPresentationSections S
    WHERE S.HouseId=@HouseId ORDER BY S.ParentId,S.DisplayOrder,S.Id;

    SELECT S.Name AS Section,P.Usage,P.DisplayOrder,P.Name,P.PhotoPath
    FROM dbo.RentalPresentationPhotos P
    JOIN dbo.RentalPresentationSections S ON S.Id=P.LayoutId AND S.HouseId=P.HouseId
    WHERE P.HouseId=@HouseId AND P.Active=1
      AND S.Name IN (N'introduction',N'spaces',N'courtyard',N'living-area',N'kitchen',N'booking',N'island')
    ORDER BY S.Name,P.Usage,P.DisplayOrder;

    SELECT S.Name,T.Usage,T.DisplayOrder,T.FieldType,LEFT(T.Value,300) AS Preview
    FROM dbo.RentalPresentationTexts T JOIN dbo.RentalPresentationSections S
        ON S.Id=T.LayoutId AND S.HouseId=T.HouseId
    WHERE T.HouseId=@HouseId AND T.Active=1 AND T.TextKind=N'Section'
      AND T.LanguageId=2 AND S.Name IN (N'introduction',N'spaces',N'courtyard',N'living-area',N'kitchen')
    ORDER BY S.DisplayOrder,S.Name,T.Usage,T.DisplayOrder,T.FieldType;

    IF @Apply=1
    BEGIN
        COMMIT;
        PRINT 'House 1 presentation initialized.';
    END
    ELSE
    BEGIN
        ROLLBACK;
        PRINT 'Preview only. No presentation data was saved. Set @Apply = 1 to commit.';
    END;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT>0 ROLLBACK;
    THROW;
END CATCH;
