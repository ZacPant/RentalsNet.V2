-- SQL Server. Run once in the application database before deploying V2.
-- All houses and languages. Never updates or deletes existing text rows.
-- Re-running does not re-import values or overwrite Admin edits.
SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.RentalSectionEyebrows',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RentalSectionEyebrows (
        HouseId int NOT NULL,
        SectionId int NOT NULL REFERENCES dbo.RentalPresentationSections(Id),
        LanguageId int NOT NULL,
        Eyebrow nvarchar(max) NOT NULL,
        Active bit NOT NULL,
        CONSTRAINT PK_RentalSectionEyebrows PRIMARY KEY (HouseId,SectionId,LanguageId)
    );

    -- Only section-level Eyebrows. Later groups remain visible in Admin history.
    -- Do not pick a winner when the old values or activation flags disagree.
    ;WITH candidates AS (
        SELECT t.HouseId,t.LayoutId,t.LanguageId,CONVERT(int,t.Active) AS Enabled,
               LTRIM(RTRIM(CONVERT(nvarchar(max),t.[Value]))) COLLATE Latin1_General_100_BIN2 AS Label
        FROM dbo.RentalPresentationTexts t
        JOIN dbo.RentalPresentationSections s ON s.Id=t.LayoutId AND s.HouseId=t.HouseId
        WHERE t.TextKind=N'Section' AND t.FieldType=N'Eyebrow'
          AND t.[Usage] IN (N'Main',N'Detail') AND t.DisplayOrder IN (0,1)
    )
    INSERT dbo.RentalSectionEyebrows (HouseId,SectionId,LanguageId,Eyebrow,Active)
    SELECT HouseId,LayoutId,LanguageId,MIN(Label),MIN(Enabled)
    FROM candidates
    WHERE NULLIF(Label,N'') IS NOT NULL
    GROUP BY HouseId,LayoutId,LanguageId
    HAVING MIN(Label)=MAX(Label) AND MIN(Enabled)=MAX(Enabled);
END;

-- Read-only inspection with explicit column names. Retain every duplicate for diagnosis.
IF OBJECT_ID(N'dbo.RentalSectionCopy',N'V') IS NULL
EXEC(N'CREATE VIEW dbo.RentalSectionCopy AS
WITH copy AS (
    SELECT HouseId,LayoutId,LanguageId,[Usage],DisplayOrder,FieldType,[Value],Active,
           ROW_NUMBER() OVER (PARTITION BY HouseId,LayoutId,LanguageId,[Usage],DisplayOrder,FieldType ORDER BY Id) AS seq
    FROM dbo.RentalPresentationTexts
    WHERE TextKind=N''Section'' AND FieldType IN (N''Title'',N''Text'')
), blocks AS (
    SELECT HouseId,LayoutId,LanguageId,[Usage],DisplayOrder,seq,
           MAX(CASE WHEN FieldType=N''Title'' THEN CONVERT(nvarchar(max),[Value]) END) AS Title,
           MAX(CASE WHEN FieldType=N''Text'' THEN CONVERT(nvarchar(max),[Value]) END) AS [Text],
           MAX(CASE WHEN FieldType=N''Title'' THEN CONVERT(int,Active) END) AS TitleActive,
           MAX(CASE WHEN FieldType=N''Text'' THEN CONVERT(int,Active) END) AS TextActive
    FROM copy GROUP BY HouseId,LayoutId,LanguageId,[Usage],DisplayOrder,seq
)
SELECT s.HouseId,s.Id AS SectionId,s.Name,COALESCE(b.LanguageId,e.LanguageId) AS LanguageId,
       e.Eyebrow,e.Active AS EyebrowActive,b.[Usage],b.DisplayOrder,b.Title,b.TitleActive,b.[Text],b.TextActive
FROM blocks b FULL JOIN dbo.RentalSectionEyebrows e
 ON e.HouseId=b.HouseId AND e.SectionId=b.LayoutId AND e.LanguageId=b.LanguageId
JOIN dbo.RentalPresentationSections s
 ON s.Id=COALESCE(b.LayoutId,e.SectionId) AND s.HouseId=COALESCE(b.HouseId,e.HouseId)');
COMMIT;

-- Old values without a shared record. Review these in Admin > Presentation.
SELECT t.HouseId,t.LayoutId AS SectionId,s.Name,t.LanguageId,t.[Usage],t.DisplayOrder,t.Active,t.[Value] AS PreviousEyebrow
FROM dbo.RentalPresentationTexts t
JOIN dbo.RentalPresentationSections s ON s.Id=t.LayoutId AND s.HouseId=t.HouseId
LEFT JOIN dbo.RentalSectionEyebrows e
 ON e.HouseId=t.HouseId AND e.SectionId=t.LayoutId AND e.LanguageId=t.LanguageId
WHERE t.TextKind=N'Section' AND t.FieldType=N'Eyebrow' AND e.SectionId IS NULL
ORDER BY t.HouseId,t.LayoutId,t.LanguageId,t.DisplayOrder;
