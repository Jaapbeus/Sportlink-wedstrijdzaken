CREATE PROCEDURE [planner].[sp_CleanupClassificatieCorrectie]
AS
BEGIN
    SET NOCOUNT ON;

    -- AANROEPVOLGORDE: deze procedure loopt vóór sp_CleanupEmailVerwerking, maar de correctheid
    -- hangt daar niet van af. Deze procedure verwijdert correctierijen alleen op hun EIGEN leeftijd,
    -- en een correctierij kan jonger zijn dan de rij waarnaar hij verwijst. Het opruimen van die
    -- verwijzingen gebeurt daarom in sp_CleanupEmailVerwerking zelf, met exact dezelfde grens die
    -- bepaalt welke ouderrijen verdwijnen (#424).

    DECLARE @VerwijderVoor DATETIME = DATEADD(DAY, -30, GETUTCDATE());

    -- #1568 deel C: uitsluitend herkomst 'Reply'. Een admin-leermoment is permanent (besluit eigenaar
    -- 2026-10-06): de samenvatting is door de beheerder geredigeerd en door de PII-arme sanering gehaald.
    -- #2107: een reply-leermoment wordt na 30 dagen verwijderd, niet meer eerst geanonimiseerd.
    DELETE FROM [planner].[ClassificatieCorrectie]
    WHERE [Herkomst] = N'Reply'
      AND [mta_inserted] < @VerwijderVoor;
END;
