-- Speelschema per poule voor het teamrooster (#2045): het hoogste speelnummer uit /poule-indeling, alleen 12 of 14
-- (anders NULL = geen schema). Sleutel is de poulecode, dus een team in een nieuwe poule erft nooit een oude waarde.
-- Geen persoonsgegevens. Postgres: migratie 059.
CREATE TABLE [dbo].[PouleSpeelschema] (
    [ClubCode]    NVARCHAR(20) NOT NULL,      -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
    [PouleCode]   BIGINT       NOT NULL,
    [Speelschema] SMALLINT     NULL CONSTRAINT [CK_PouleSpeelschema_Speelschema] CHECK ([Speelschema] IS NULL OR [Speelschema] IN (12, 14)),
    [AantalTeams] SMALLINT     NOT NULL,
    [OpgehaaldOp] DATETIME2    NOT NULL CONSTRAINT [DF_PouleSpeelschema_OpgehaaldOp] DEFAULT GETUTCDATE(), -- UTC
    CONSTRAINT [PK_PouleSpeelschema] PRIMARY KEY CLUSTERED ([ClubCode] ASC, [PouleCode] ASC)
);
GO
