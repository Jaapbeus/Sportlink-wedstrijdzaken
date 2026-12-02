CREATE TABLE [dbo].[TeamFaseDistrictCache] (
    [ClubCode] NVARCHAR(20) NOT NULL,
    [Seizoen] VARCHAR(9) NOT NULL,
    [PouleCode] BIGINT NOT NULL,
    [BronSleutel] VARCHAR(64) NOT NULL,
    [District] NVARCHAR(100) NULL,
    [Status] VARCHAR(32) NOT NULL,
    [GecontroleerdOpUtc] DATETIME2 NOT NULL,
    [OpnieuwVanafUtc] DATETIME2 NULL,
    [BewijsWedstrijdcode] BIGINT NULL,
    [BewijsWedstrijdnummer] BIGINT NULL,
    [BewijsDatum] DATE NULL,
    CONSTRAINT [PK_TeamFaseDistrictCache] PRIMARY KEY ([ClubCode], [Seizoen], [PouleCode], [BronSleutel])
);
GO
