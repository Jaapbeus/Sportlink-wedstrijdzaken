-- Versie en betrouwbaarheid van één kalender per seizoen + regio + spoor (#2032). Geen rij = kalender ontbreekt.
-- Postgres: migratie 057.
CREATE TABLE [dbo].[KnvbKalenderVersie] (
    [Seizoen]         VARCHAR(9)   NOT NULL,
    [Regio]           VARCHAR(20)  NOT NULL,
    [Spoor]           VARCHAR(30)  NOT NULL,
    [Status]          VARCHAR(20)  NOT NULL,  -- 'gecontroleerd', 'concept' (overgenomen, nog niet gecontroleerd), 'alleen-startdatum'
    [Startdatum]      DATE         NULL,
    [Bronversie]      VARCHAR(200) NULL,      -- document en datum van overname
    [GecontroleerdOp] DATE         NULL,
    CONSTRAINT [PK_KnvbKalenderVersie] PRIMARY KEY CLUSTERED ([Seizoen] ASC, [Regio] ASC, [Spoor] ASC),
    CONSTRAINT [CK_KnvbKalenderVersie_Status] CHECK ([Status] IN ('gecontroleerd','concept','alleen-startdatum'))
);
GO
