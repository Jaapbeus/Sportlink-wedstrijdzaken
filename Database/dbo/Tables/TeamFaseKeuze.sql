CREATE TABLE [dbo].[TeamFaseKeuze] (
    [ClubCode] NVARCHAR(20) NOT NULL,
    [TeamId] INT NOT NULL,
    [Seizoen] VARCHAR(9) NOT NULL,
    [CategorieKeuze] VARCHAR(16) NULL,
    [RegioKeuze] VARCHAR(16) NULL,
    [HandmatigeCategorie] VARCHAR(1) NULL,
    CONSTRAINT [PK_TeamFaseKeuze] PRIMARY KEY ([ClubCode], [TeamId], [Seizoen]),
    CONSTRAINT [FK_TeamFaseKeuze_Teams] FOREIGN KEY ([TeamId]) REFERENCES [dbo].[Teams]([TeamId]) ON DELETE CASCADE,
    CONSTRAINT [CK_TeamFaseKeuze_CategorieKeuze] CHECK ([CategorieKeuze] IN ('sportlink','handmatig')),
    CONSTRAINT [CK_TeamFaseKeuze_RegioKeuze] CHECK ([RegioKeuze] IN ('sportlink','handmatig','clubstandaard')),
    CONSTRAINT [CK_TeamFaseKeuze_HandmatigeCategorie] CHECK ([HandmatigeCategorie] IN ('A','B'))
);
GO
