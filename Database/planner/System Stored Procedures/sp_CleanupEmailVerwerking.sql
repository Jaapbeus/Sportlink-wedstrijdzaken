CREATE PROCEDURE [planner].[sp_CleanupEmailVerwerking]
AS
BEGIN
    SET NOCOUNT ON;

    -- #2107 (besluit eigenaar): na 30 dagen wordt alles verwijderd — verwerkingsrij en beslissingstrace.
    -- Er is geen anonimiseringsfase meer. Het getal is gelijk aan EmailBewaartermijn.Dagen; een test
    -- bewaakt dat. Elke grens wordt eenmalig uit GETUTCDATE() berekend, zodat een rij niet tussen twee
    -- statements door van venster wisselt.
    DECLARE @VerwijderVoor DATETIME = DATEADD(DAY, -30, GETUTCDATE());
    -- De wachtrij met onbekende teamteksten bevat geen bericht en houdt haar eigen termijn.
    DECLARE @WachtrijVoor  DATETIME = DATEADD(DAY, -90, GETUTCDATE());

    -- Stap 1: correctierijen die verwijzen naar een rij die hieronder verdwijnt.
    --
    -- planner.ClassificatieCorrectie heeft twee foreign keys naar deze tabel
    -- (FK_..._Origineel en FK_..._Correctie) zonder ON DELETE CASCADE. Cascade is hier ook geen
    -- optie: twee cascadepaden vanuit dezelfde tabel naar dezelfde ouder weigert SQL Server met
    -- Msg 1785 ("may cause cycles or multiple cascade paths").
    --
    -- Een correctierij kan JONGER zijn dan de rij waarnaar hij verwijst. Zonder deze DELETE faalt
    -- stap 3 op een FK-schending en wordt er vanaf dat moment nooit meer iets verwijderd (#424).
    DELETE cc
    FROM [planner].[ClassificatieCorrectie] cc
    WHERE cc.[Herkomst] = N'Reply'   -- #1568 deel C: een admin-leermoment heeft geen FK en is permanent
      AND EXISTS (
        SELECT 1
        FROM [planner].[EmailVerwerking] ev
        WHERE ev.[Id] IN (cc.[OrigineleVerwerkingId], cc.[CorrectionVerwerkingId])
          AND ev.[mta_inserted] < @VerwijderVoor
    );

    -- Stap 2: traces. Vóór stap 3, zodat ook een recent bijgewerkte trace van een verlopen rij meegaat.
    IF OBJECT_ID(N'[planner].[EmailTrace]', N'U') IS NOT NULL
        DELETE FROM [planner].[EmailTrace]
        WHERE [Aangemaakt] < @VerwijderVoor
           OR [VerwerkingId] IN (SELECT [Id] FROM [planner].[EmailVerwerking] WHERE [mta_inserted] < @VerwijderVoor);

    -- Stap 3: de verwerkingsrijen zelf.
    DELETE FROM [planner].[EmailVerwerking]
    WHERE [mta_inserted] < @VerwijderVoor;

    -- #1568 deel C: een wachtrijregel die 90 dagen niet meer is gezien is verlopen, ook als hij nog
    -- 'open' staat.
    IF OBJECT_ID(N'[planner].[OnbekendeTeamTekst]', N'U') IS NOT NULL
        DELETE FROM [planner].[OnbekendeTeamTekst]
        WHERE [LaatstGezien] < @WachtrijVoor;
END;
