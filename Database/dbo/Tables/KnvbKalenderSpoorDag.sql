-- KNVB speeldagenkalender per spoor (#2032): één kolom van de PDF per seizoen en regio.
-- Landelijke gegevens, geen ClubCode (zelfde uitzondering als dbo.KnvbKalenderDag). Postgres: migratie 057.
-- Vulling en correcties: Database/Script.PostDeployment1.sql, gestuurd door dbo.KnvbKalenderVersie.
CREATE TABLE [dbo].[KnvbKalenderSpoorDag] (
    [Seizoen] VARCHAR(9)  NOT NULL,           -- '2026/2027'
    [Regio]   VARCHAR(20) NOT NULL,           -- 'West'
    [Spoor]   VARCHAR(30) NOT NULL,           -- bijv. 'senioren-a-schema14', 'junioren-b', 'pupillen'
    [Datum]   DATE        NOT NULL,
    [DagType] VARCHAR(20) NOT NULL,           -- 'Competitie','Beker','Inhaal','InhaalOfBeker','Vrij','NC'
    [Fase]    SMALLINT    NULL,               -- alleen bij fasevoetbal (junioren, meiden, pupillen)
    CONSTRAINT [PK_KnvbKalenderSpoorDag] PRIMARY KEY CLUSTERED ([Seizoen] ASC, [Regio] ASC, [Spoor] ASC, [Datum] ASC),
    CONSTRAINT [CK_KnvbKalenderSpoorDag_DagType] CHECK ([DagType] IN ('Competitie','Beker','Inhaal','InhaalOfBeker','Vrij','NC')),
    CONSTRAINT [CK_KnvbKalenderSpoorDag_Fase] CHECK ([Fase] IS NULL OR [Fase] BETWEEN 1 AND 4)
);
GO
