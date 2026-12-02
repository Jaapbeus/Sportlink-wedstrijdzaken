/*
Post-Deployment Script Template							
--------------------------------------------------------------------------------------
 This file contains SQL statements that will be appended to the build script.		
 Use SQLCMD syntax to include a file in the post-deployment script.			
 Example:      :r .\myfile.sql								
 Use SQLCMD syntax to reference a variable in the post-deployment script.		
 Example:      :setvar TableName MyTable							
               SELECT * FROM [$(TableName)]					
--------------------------------------------------------------------------------------
*/
-- ============================================================
-- #734/#595: TABELFUNDAMENT — de tabellen die het DB-project definieert maar die nergens in dit
-- script werden aangemaakt.
--
-- De deploy publiceert geen dacpac; alleen dit script draait tegen de database. Van deze zeven
-- tabellen stond hieronder wél een ALTER of een seed, maar nooit een CREATE. Op de bestaande
-- productiedatabase valt dat niet op — die tabellen zijn er historisch — maar een club die de repo
-- forkt en voor het eerst deployt, krijgt een database zonder AppSettings, Velden, Speeltijden,
-- TeamRegels, VeldBeschikbaarheid, EmailVerwerking en GeplandeWedstrijden. Dat is dezelfde klasse
-- als #738 (dbo.KnvbKalenderDag) en precies het gat dat #595 heette te dichten.
--
-- Staat bovenaan omdat de eerste seed hieronder al uit dbo.AppSettings leest. Volgorde binnen dit
-- blok is niet vrij: dbo.Velden moet vóór VeldBeschikbaarheid en GeplandeWedstrijden, want die
-- verwijzen ernaar met een foreign key.
--
-- Definities zijn één-op-één overgenomen uit Database/**/Tables/*.sql. De CI-check
-- "Schema-drift check" in build.yml faalt zodra ze uit elkaar lopen — inclusief op kolomniveau.
-- ============================================================
-- Schema's eerst: op een verse database bestaan alleen dbo en sys. Zonder deze guards faalt
-- bijvoorbeeld `CREATE VIEW [pub].[DateTable]` met "The specified schema name pub either does not
-- exist or you do not have permission to use it".
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'stg')     EXEC('CREATE SCHEMA [stg]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'his')     EXEC('CREATE SCHEMA [his]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'mta')     EXEC('CREATE SCHEMA [mta]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'pub')     EXEC('CREATE SCHEMA [pub]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'avg')     EXEC('CREATE SCHEMA [avg]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'planner') EXEC('CREATE SCHEMA [planner]');
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.AppSettings'))
BEGIN
    CREATE TABLE [dbo].[AppSettings] (
        [ClubName]                   NVARCHAR(100)  NOT NULL,
        [ClubCode]                   NVARCHAR(20)   NOT NULL CONSTRAINT [CK_AppSettings_ClubCode] CHECK (LEN(LTRIM(RTRIM([ClubCode]))) > 0),
        [SportlinkApiUrl]            NVARCHAR(100)  NOT NULL,
        [SportlinkClientId]          NVARCHAR(50)   NOT NULL,
        [SeasonStartMonth]           INT            NOT NULL,
        [Accommodatie]               NVARCHAR(200)  NULL,
        [LastSyncTimestamp]          DATETIME2      NULL,
        [FetchSchedule]              NVARCHAR(50)   NOT NULL DEFAULT '0 0 4 * * *',
        [PlannerAfzenderNaam]        NVARCHAR(100)  NULL,
        [CoordinatorNaam]            NVARCHAR(100)  NULL,
        [CoordinatorFunctie]         NVARCHAR(100)  NULL,
        [PlannerEmailAdres]          NVARCHAR(200)  NULL,
        [HerplanDeadlineDagen]       INT            NULL,
        [BufferMinuten]              INT            NULL,
        [EmailVoetnoot]              NVARCHAR(MAX)  NULL,
        [AccommodatiePlaats]         NVARCHAR(100)  NULL,
        [AccommodatieLatitude]       FLOAT          NULL,
        [AccommodatieLongitude]      FLOAT          NULL,
        [UseRealtimeApi]             BIT            NOT NULL DEFAULT 1,
        [ThemeColorPrimary]          NVARCHAR(7)    NULL,
        [ThemeColorSecondary]        NVARCHAR(7)    NULL,
        [ThemeColorAccent]           NVARCHAR(7)    NULL,
        [ThemeColorTextOnPrimary]    NVARCHAR(7)    NULL,
        [ThemeClubWebsiteUrl]        NVARCHAR(300)  NULL,
        [SyncEnabled]                BIT            NOT NULL DEFAULT 1,
        [KnvbPdfBijlageIngeschakeld] BIT            NOT NULL DEFAULT 1,
        [KnvbStandaardRegio]         NVARCHAR(20)   NULL,
        [SportlinkExtensionEnabled]  BIT            NOT NULL DEFAULT 0
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.Velden'))
BEGIN
    CREATE TABLE [dbo].[Velden] (
        [VeldNummer]      INT           NOT NULL,
        [VeldNaam]        NVARCHAR(50)  NOT NULL,
        [VeldType]        NVARCHAR(20)  NOT NULL CONSTRAINT [DF_Velden_Type] DEFAULT 'kunstgras',
        [HeeftKunstlicht] BIT           NOT NULL,
        [Actief]          BIT           NOT NULL CONSTRAINT [DF_Velden_Actief] DEFAULT 1,
        [ClubCode]        NVARCHAR(20)  NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        CONSTRAINT [PK_Velden] PRIMARY KEY CLUSTERED ([VeldNummer] ASC)
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.Speeltijden'))
BEGIN
    CREATE TABLE [dbo].[Speeltijden] (
        [Leeftijd]              NVARCHAR(10)  NOT NULL,
        [Veldafmeting]          DECIMAL(4,2)  NOT NULL,
        [WedstrijdTotaal]       INT           NOT NULL,
        [WedstrijdHelft]        INT           NOT NULL,
        [WedstrijdRust]         INT           NOT NULL,
        [WedstrijdHelften]      INT           NOT NULL CONSTRAINT [DF_Speeltijden_WedstrijdHelften] DEFAULT 2,
        [StandaardVoorkeurTijd] TIME          NULL,
        [ClubCode]              NVARCHAR(20)  NOT NULL,
        CONSTRAINT [PK_Speeltijden] PRIMARY KEY CLUSTERED ([Leeftijd] ASC, [ClubCode] ASC),
        CONSTRAINT [CK_Speeltijden_WedstrijdHelften] CHECK ([WedstrijdHelften] IN (1, 2))
    );
END
GO
-- #1962: kolom vóór de seeds en de democlub-kopie, zodat die hem op een bestaande database al kunnen gebruiken.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Speeltijden') AND name = 'WedstrijdHelften')
    ALTER TABLE [dbo].[Speeltijden]
        ADD [WedstrijdHelften] INT NOT NULL CONSTRAINT [DF_Speeltijden_WedstrijdHelften] DEFAULT 2;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Speeltijden_WedstrijdHelften')
    ALTER TABLE [dbo].[Speeltijden]
        ADD CONSTRAINT [CK_Speeltijden_WedstrijdHelften] CHECK ([WedstrijdHelften] IN (1, 2));
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.TeamRegels'))
BEGIN
    CREATE TABLE [dbo].[TeamRegels] (
        [Id]               INT            IDENTITY(1,1) NOT NULL,
        [TeamNaam]         NVARCHAR(100)  NOT NULL,
        [RegelType]        NVARCHAR(50)   NOT NULL,
        [WaardeMinuten]    INT            NULL,
        [WaardeVeldNummer] INT            NULL,
        [WaardeTijd]       TIME           NULL,
        [Prioriteit]       INT            NOT NULL CONSTRAINT [DF_TeamRegels_Prioriteit] DEFAULT 0,
        [Actief]           BIT            NOT NULL CONSTRAINT [DF_TeamRegels_Actief] DEFAULT 1,
        [Opmerking]        NVARCHAR(500)  NULL,
        [ClubCode]         NVARCHAR(20)   NOT NULL,
        CONSTRAINT [PK_TeamRegels] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.VeldBeschikbaarheid'))
BEGIN
    CREATE TABLE [dbo].[VeldBeschikbaarheid] (
        [Id]                   INT           IDENTITY(1,1) NOT NULL,
        [VeldNummer]           INT           NOT NULL,
        [DagVanWeek]           INT           NOT NULL,
        [BeschikbaarVanaf]     TIME          NOT NULL,
        [BeschikbaarTot]       TIME          NOT NULL,
        [GebruikZonsondergang] BIT           NOT NULL CONSTRAINT [DF_VeldBeschikbaarheid_Zon] DEFAULT 0,
        [ClubCode]             NVARCHAR(20)  NOT NULL,
        CONSTRAINT [PK_VeldBeschikbaarheid] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_VeldBeschikbaarheid_Velden] FOREIGN KEY ([VeldNummer]) REFERENCES [dbo].[Velden]([VeldNummer])
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('planner.GeplandeWedstrijden'))
BEGIN
    CREATE TABLE [planner].[GeplandeWedstrijden] (
        [Id]                     INT            IDENTITY(1,1) NOT NULL,
        [Datum]                  DATE           NOT NULL,
        [AanvangsTijd]           TIME           NOT NULL,
        [EindTijd]               TIME           NOT NULL,
        [VeldNummer]             INT            NOT NULL,
        [VeldDeelGebruik]        DECIMAL(4,2)   NOT NULL CONSTRAINT [DF_GeplandeWedstrijden_Deel] DEFAULT 1.00,
        [LeeftijdsCategorie]     NVARCHAR(10)   NULL,
        [TeamNaam]               NVARCHAR(100)  NULL,
        [Tegenstander]           NVARCHAR(100)  NULL,
        [WedstrijdDuurMinuten]   INT            NOT NULL,
        [Status]                 NVARCHAR(20)   NOT NULL CONSTRAINT [DF_GeplandeWedstrijden_Status] DEFAULT 'Te bevestigen',
        [AangevraagdDoor]        NVARCHAR(200)  NULL,
        [Opmerking]              NVARCHAR(500)  NULL,
        [IsVervallen]            BIT            NOT NULL CONSTRAINT [DF_GeplandeWedstrijden_IsVervallen] DEFAULT 0,
        [SportlinkWedstrijdCode] BIGINT         NULL,
        [ClubCode]               NVARCHAR(20)   NOT NULL,
        [mta_inserted]           DATETIME       NOT NULL CONSTRAINT [DF_GeplandeWedstrijden_Ins] DEFAULT GETUTCDATE(),
        [mta_modified]           DATETIME       NOT NULL CONSTRAINT [DF_GeplandeWedstrijden_Mod] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_GeplandeWedstrijden] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_GeplandeWedstrijden_Velden] FOREIGN KEY ([VeldNummer]) REFERENCES [dbo].[Velden]([VeldNummer]),
        CONSTRAINT [UQ_GeplandeWedstrijden_Slot] UNIQUE ([ClubCode], [Datum], [AanvangsTijd], [VeldNummer], [VeldDeelGebruik])
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('planner.EmailVerwerking'))
BEGIN
    CREATE TABLE [planner].[EmailVerwerking] (
        [Id]                   INT             IDENTITY(1,1) NOT NULL,
        [MessageId]            NVARCHAR(500)   NOT NULL,
        [ConversationId]       NVARCHAR(500)   NULL,
        [Afzender]             NVARCHAR(200)   NOT NULL,
        [Onderwerp]            NVARCHAR(500)   NOT NULL,
        [OntvangstDatum]       DATETIME2       NOT NULL,
        [EmailBody]            NVARCHAR(MAX)   NULL,
        [VerzoekType]          NVARCHAR(50)    NOT NULL,
        [GeextraheerdeData]    NVARCHAR(MAX)   NULL,
        [PlannerResponse]      NVARCHAR(MAX)   NULL,
        [AntwoordEmail]        NVARCHAR(MAX)   NULL,
        [VerstuurdNaar]        NVARCHAR(1000)  NULL,
        [IsBeantwoord]         BIT             NOT NULL CONSTRAINT [DF_EmailVerwerking_IsBeantwoord] DEFAULT 0,
        [VerzendPogingOpUtc]   DATETIME2       NULL,
        [Status]               NVARCHAR(30)    NOT NULL CONSTRAINT [DF_EmailVerwerking_Status] DEFAULT 'Ontvangen',
        [FoutMelding]          NVARCHAR(1000)  NULL,
        [IsReplyOpOnsAntwoord] BIT             NULL,
        [ReplyOpVerwerkingId]  INT             NULL,
        [Pogingen]             INT             NOT NULL CONSTRAINT [DF_EmailVerwerking_Pogingen] DEFAULT 0,
        [ClubCode]             NVARCHAR(20)    NOT NULL CONSTRAINT [CK_EmailVerwerking_ClubCode] CHECK (LEN([ClubCode]) > 0),
        [mta_inserted]         DATETIME        NOT NULL CONSTRAINT [DF_EmailVerwerking_Ins] DEFAULT GETUTCDATE(),
        [mta_modified]         DATETIME        NOT NULL CONSTRAINT [DF_EmailVerwerking_Mod] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_EmailVerwerking] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [UQ_EmailVerwerking_MessageId] UNIQUE ([MessageId])
    );
END
GO

-- New setup needed for the first time (#435: gebruik IF NOT EXISTS i.p.v. scalar subquery die faalt bij >1 rij)
--
-- #598: ClubCode wordt expliciet meegegeven met de neutrale placeholder 'CLUB'. Voorheen leunde deze
-- INSERT op een DEFAULT-constraint met een clubnaam erin; op een verse dacpac-deploy (waar
-- dbo.AppSettings.ClubCode NOT NULL is zonder default) faalde de INSERT juist daardoor.
-- De beheerder stelt de echte ClubCode in via Beheer → Instellingen.
--
-- Dynamische SQL omdat [ClubCode] op een pre-multi-club database nog niet bestaat: SQL Server bindt
-- kolomnamen bij batch-compilatie, dus een statische verwijzing zou de hele batch laten falen
-- (zelfde valkuil als #564).
IF NOT EXISTS (SELECT 1 FROM [dbo].[AppSettings])
BEGIN
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ClubCode')
        EXEC('
            INSERT INTO [dbo].[AppSettings]
                ([ClubName], [ClubCode], [SportlinkApiUrl], [SportlinkClientId], [SeasonStartMonth], [FetchSchedule])
            VALUES
                (''Uw clubnaam'', ''CLUB'', ''https://data.sportlink.com'', ''APIKEY'', 7, ''0 0 4 * * *'');
        ');
    ELSE
        INSERT INTO [dbo].[AppSettings]
            ([ClubName], [SportlinkApiUrl], [SportlinkClientId], [SeasonStartMonth], [FetchSchedule])
        VALUES
            ('Uw clubnaam', 'https://data.sportlink.com', 'APIKEY', 7, '0 0 4 * * *');
END
GO

-- ============================================================
-- Initiële referentie-/voorbeelddata voor de primaire club.
--
-- #598: alle onderstaande seeds geven [ClubCode] expliciet mee, gelezen uit dbo.AppSettings.
-- Voorheen leunden ze op een DEFAULT-constraint met een clubnaam erin — dat brak de multi-club
-- invariant én faalde op een verse dacpac-deploy waar die default niet bestaat.
--
-- Alles staat in dynamische SQL: op een pre-multi-club database bestaat de kolom [ClubCode] nog
-- niet en zou een statische verwijzing de hele batch laten falen op naam-binding (vgl. #564).
-- Op zulke databases zijn de tabellen al gevuld, dus de seeds worden overgeslagen.
-- ============================================================
-- Speeltijden: statische referentiedata per club, één keer per club.
--
-- #740: dit blok koos eerder de alfabetisch eerste club (`TOP 1 ORDER BY [ClubCode]`) en stond
-- achter een guard op tabelniveau (`IF NOT EXISTS (SELECT 1 FROM Speeltijden)`). Twee gevolgen:
--   1. Bestaat de democlub 'ALLSTARS' al vóór de eerste seed, dan sorteert die vóór vrijwel elke
--      echte clubcode en kregen de speeltijden de verkeerde clubcode. Het blok verderop dat de
--      speeltijden naar de democlub kopieert, sloeg zichzelf daarna over — de echte club bleef
--      dus zonder speeltijden achter, en her-runs herstelden dat niet.
--   2. Zodra één club rijen had, werd er nooit meer geseed, ook niet voor een club zonder rijen.
--
-- Nu: de democlub wordt uitgesloten (die krijgt verderop een kopie van de primaire club, inclusief
-- eventuele aangepaste voorkeurstijden) en de guard staat per club, zodat een club zonder rijen
-- alsnog gevuld wordt. dbo.AppSettings is op dit punt gegarandeerd niet leeg: het blok hierboven
-- zet desnoods een placeholder-club neer.
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Speeltijden') AND name = 'ClubCode')
    EXEC('
    INSERT INTO [dbo].[Speeltijden] ([Leeftijd], [Veldafmeting], [WedstrijdTotaal], [WedstrijdHelft], [WedstrijdRust], [ClubCode])
    SELECT v.[Leeftijd], v.[Veldafmeting], v.[WedstrijdTotaal], v.[WedstrijdHelft], v.[WedstrijdRust], a.[ClubCode]
    FROM (VALUES
        (''JO7'',  0.25, 50,  20, 10),
        (''JO8'',  0.25, 50,  20, 10),
        (''JO9'',  0.25, 50,  20, 10),
        (''JO10'', 0.25, 65,  25, 15),
        (''JO11'', 0.50, 75,  30, 15),
        (''JO12'', 0.50, 75,  30, 15),
        (''JO13'', 1.00, 75,  30, 15),
        (''JO14'', 1.00, 85,  35, 15),
        (''JO15'', 1.00, 85,  35, 15),
        (''JO16'', 1.00, 95,  40, 15),
        (''JO17'', 1.00, 95,  40, 15),
        (''JO18'', 1.00, 105, 45, 15),
        (''JO19'', 1.00, 105, 45, 15),
        (''JO23'', 1.00, 105, 45, 15),
        (''MO13'', 1.00, 75,  30, 15),
        (''MO15'', 1.00, 85,  35, 15),
        (''MO17'', 1.00, 95,  40, 15),
        (''MO19'', 1.00, 105, 45, 15),
        (''MO20'', 1.00, 105, 45, 15),
        (''VR'',   1.00, 105, 45, 15),
        (''G'',    0.50, 75,  30, 15),
        (''1-99'', 1.00, 105, 45, 15)
    ) AS v([Leeftijd], [Veldafmeting], [WedstrijdTotaal], [WedstrijdHelft], [WedstrijdRust])
    CROSS JOIN (
        SELECT s.[ClubCode]
        FROM [dbo].[AppSettings] s
        WHERE s.[ClubCode] <> ''ALLSTARS''
          AND NOT EXISTS (SELECT 1 FROM [dbo].[Speeltijden] t WHERE t.[ClubCode] = s.[ClubCode])
    ) a;
    ');
GO

-- #740: loopt de seed hierboven op nul clubs uit én zijn er helemaal geen speeltijden, dan is er
-- iets mis met dbo.AppSettings — bijvoorbeeld uitsluitend een democlub-rij. Dat is geen reden om de
-- deploy af te breken (de rest van dit script vult AppSettings verderop alsnog aan), maar het mag
-- niet stil blijven: zonder speeltijden vindt de planner geen wedstrijdduur.
IF NOT EXISTS (SELECT 1 FROM [dbo].[Speeltijden])
    PRINT 'WAARSCHUWING: dbo.Speeltijden is leeg na de seed. Controleer of dbo.AppSettings een club bevat die niet de democlub ALLSTARS is.';
GO

-- Velden: voorbeeld-velddefinities voor de primaire club (bij multi-club handmatig per club inserten)
IF NOT EXISTS (SELECT 1 FROM [dbo].[Velden])
   AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Velden') AND name = 'ClubCode')
    EXEC('
    INSERT INTO [dbo].[Velden] ([VeldNummer], [VeldNaam], [VeldType], [HeeftKunstlicht], [Actief], [ClubCode])
    SELECT v.[VeldNummer], v.[VeldNaam], v.[VeldType], v.[HeeftKunstlicht], v.[Actief], a.[ClubCode]
    FROM (VALUES
        (1, ''veld 1'', ''kunstgras'',  1, 1),
        (2, ''veld 2'', ''kunstgras'',  1, 1),
        (3, ''veld 3'', ''kunstgras'',  1, 1),
        (4, ''veld 4'', ''kunstgras'',  1, 1),
        (5, ''veld 5'', ''natuurgras'', 0, 1),
        (6, ''veld 6'', ''natuurgras'', 0, 0)   -- niet functioneel
    ) AS v([VeldNummer], [VeldNaam], [VeldType], [HeeftKunstlicht], [Actief])
    CROSS APPLY (SELECT TOP 1 [ClubCode] FROM [dbo].[AppSettings] ORDER BY [ClubCode]) a;
    ');
GO

-- VeldBeschikbaarheid: voorbeeld-beschikbaarheid per dag van de week
-- DagVanWeek: 1=Monday, 2=Tuesday, ..., 6=Saturday, 7=Sunday
-- Vrijdag (5) en zondag (7): geen rijen = geen wedstrijden
IF NOT EXISTS (SELECT 1 FROM [dbo].[VeldBeschikbaarheid])
   AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.VeldBeschikbaarheid') AND name = 'ClubCode')
    EXEC('
    INSERT INTO [dbo].[VeldBeschikbaarheid] ([VeldNummer], [DagVanWeek], [BeschikbaarVanaf], [BeschikbaarTot], [GebruikZonsondergang], [ClubCode])
    SELECT v.[VeldNummer], v.[DagVanWeek], v.[BeschikbaarVanaf], v.[BeschikbaarTot], v.[GebruikZonsondergang], a.[ClubCode]
    FROM (VALUES
        -- maandag t/m donderdag: alleen veld 5, tot zonsondergang
        (5, 1, ''18:00'', ''22:00'', 1),
        (5, 2, ''18:00'', ''22:00'', 1),
        (5, 3, ''18:00'', ''22:00'', 1),
        (5, 4, ''18:00'', ''22:00'', 1),
        -- zaterdag: alle velden
        (1, 6, ''08:30'', ''22:00'', 0),
        (2, 6, ''08:30'', ''22:00'', 0),
        (3, 6, ''08:30'', ''22:00'', 0),
        (4, 6, ''08:30'', ''22:00'', 0),
        (5, 6, ''08:30'', ''17:00'', 0)
    ) AS v([VeldNummer], [DagVanWeek], [BeschikbaarVanaf], [BeschikbaarTot], [GebruikZonsondergang])
    CROSS APPLY (SELECT TOP 1 [ClubCode] FROM [dbo].[AppSettings] ORDER BY [ClubCode]) a;
    ');
GO

-- TeamRegels: voorbeeld-uitzonderingen voor het standaardteam van de primaire club.
-- #598: de teamnaam wordt club-neutraal opgebouwd als "<ClubCode> 1" — nooit een hardcoded clubnaam.
IF NOT EXISTS (SELECT 1 FROM [dbo].[TeamRegels])
   AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.TeamRegels') AND name = 'ClubCode')
    EXEC('
    INSERT INTO [dbo].[TeamRegels] ([TeamNaam], [RegelType], [WaardeMinuten], [Prioriteit], [Actief], [Opmerking], [ClubCode])
    SELECT a.[ClubCode] + '' 1'', v.[RegelType], v.[WaardeMinuten], v.[Prioriteit], v.[Actief], v.[Opmerking], a.[ClubCode]
    FROM (VALUES
        (''BufferVoor'', 60, 10, 1, ''1 uur voor de wedstrijd geen andere wedstrijden op hetzelfde veld''),
        (''BufferNa'',   30, 10, 1, ''30 min na de wedstrijd geen andere wedstrijden op hetzelfde veld'')
    ) AS v([RegelType], [WaardeMinuten], [Prioriteit], [Actief], [Opmerking])
    CROSS APPLY (SELECT TOP 1 [ClubCode] FROM [dbo].[AppSettings] ORDER BY [ClubCode]) a;
    ');
GO

-- AppSettings: UseRealtimeApi kolom toevoegen (idempotent)
IF NOT EXISTS (
    SELECT 1 FROM [sys].[columns]
    WHERE [object_id] = OBJECT_ID('[dbo].[AppSettings]') AND [name] = 'UseRealtimeApi'
)
BEGIN
    ALTER TABLE [dbo].[AppSettings] ADD [UseRealtimeApi] BIT NOT NULL DEFAULT 1
END
GO

-- AppSettings: clubbrede starttijd voor veldoptimalisatie (#1979, nullable voor legacygedrag).
IF NOT EXISTS (
    SELECT 1 FROM [sys].[columns]
    WHERE [object_id] = OBJECT_ID('[dbo].[AppSettings]') AND [name] = 'OptimalisatieAanvang'
)
BEGIN
    ALTER TABLE [dbo].[AppSettings] ADD [OptimalisatieAanvang] TIME NULL
END
GO

-- AppSettings: FaviconUrl en LogoUrl toevoegen voor club-thema (#339, idempotent)
IF NOT EXISTS (
    SELECT 1 FROM [sys].[columns]
    WHERE [object_id] = OBJECT_ID('[dbo].[AppSettings]') AND [name] = 'FaviconUrl'
)
BEGIN
    ALTER TABLE [dbo].[AppSettings] ADD [FaviconUrl] NVARCHAR(2048) NULL
END
GO

IF NOT EXISTS (
    SELECT 1 FROM [sys].[columns]
    WHERE [object_id] = OBJECT_ID('[dbo].[AppSettings]') AND [name] = 'LogoUrl'
)
BEGIN
    ALTER TABLE [dbo].[AppSettings] ADD [LogoUrl] NVARCHAR(2048) NULL
END
GO

-- AppSettings: AppSettingsAuditBewaarDagen kolom toevoegen (idempotent) — #781 (AVG art. 5 lid 1
-- sub e). Configureerbare bewaartermijn (dagen) voor dbo.AppSettingsAudit, gelezen door
-- dbo.sp_CleanupAppSettingsAudit verderop in dit script. Default 730 dagen (24 maanden) is een
-- gedocumenteerd uitgangspunt — zie Database/dbo/System Stored Procedures/sp_CleanupAppSettingsAudit.sql
-- voor de volledige toelichting en de reden dat dit geen "club-specifieke string" is.
IF NOT EXISTS (
    SELECT 1 FROM [sys].[columns]
    WHERE [object_id] = OBJECT_ID('[dbo].[AppSettings]') AND [name] = 'AppSettingsAuditBewaarDagen'
)
BEGIN
    ALTER TABLE [dbo].[AppSettings] ADD [AppSettingsAuditBewaarDagen] INT NOT NULL DEFAULT 730
END
GO

-- AppSettings: email-integratie velden vullen
IF EXISTS (SELECT 1 FROM [dbo].[AppSettings] WHERE [PlannerAfzenderNaam] IS NULL)
BEGIN
    UPDATE [dbo].[AppSettings]
    SET [PlannerAfzenderNaam] = 'Veldplanner',
        [CoordinatorFunctie] = N'Coördinator thuiswedstrijden'
    WHERE [PlannerAfzenderNaam] IS NULL
END
GO

-- #738: dbo.KnvbKalenderDag AANMAKEN vóór de seeds.
-- De tabel stond alleen in het DB-project, en de deploy publiceert geen dacpac — alleen dit
-- script draait tegen de productiedatabase. Alle acht seed-blokken hieronder faalden daardoor
-- met "Invalid object name 'dbo.KnvbKalenderDag'", bij twee opeenvolgende releases, zonder dat
-- de deploy rood werd (zie #739 voor die maskering). De schema-drift check uit #595 zag het niet:
-- die accepteert elke vermelding van de tabelnaam als dekking, ook een INSERT (zie #734).
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.KnvbKalenderDag'))
BEGIN
    CREATE TABLE [dbo].[KnvbKalenderDag] (
        [Seizoen]          VARCHAR(9)    NOT NULL,
        [Regio]            VARCHAR(20)   NOT NULL,
        [Datum]            DATE          NOT NULL,
        [DagType]          VARCHAR(20)   NOT NULL,
        [HeeftSenioren]    BIT           NOT NULL,
        [HeeftJeugd]       BIT           NOT NULL,
        [HeeftMeiden]      BIT           NOT NULL,
        [PupillenToernooi] BIT           NOT NULL CONSTRAINT [DF_KnvbKalenderDag_Pup] DEFAULT 0,
        [Schoolvakantie]   VARCHAR(10)   NULL,
        [Feestdag]         NVARCHAR(50)  NULL,
        [Opmerking]        NVARCHAR(200) NULL,
        [Bron]             NVARCHAR(200) NULL,
        CONSTRAINT [PK_KnvbKalenderDag] PRIMARY KEY CLUSTERED ([Seizoen] ASC, [Regio] ASC, [Datum] ASC),
        CONSTRAINT [CK_KnvbKalenderDag_DagType] CHECK ([DagType] IN ('Competitie','Beker','Inhaal','Vrij','NC','Toernooi','Feestdag'))
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.KnvbKalenderDag') AND name = 'IX_KnvbKalenderDag_Datum')
    CREATE NONCLUSTERED INDEX [IX_KnvbKalenderDag_Datum]
        ON [dbo].[KnvbKalenderDag] ([Datum] ASC)
        INCLUDE ([Regio], [DagType]);
GO

-- KnvbKalenderDag: KNVB speeldagenkalender seizoen 2025/2026 (West + Landelijk)
-- Bron: https://www.knvb.nl/assist-wedstrijdsecretarissen/veldvoetbal/seizoensplanning/speeldagenkalenders
-- Geseed per regio+seizoen; her-runs zijn idempotent dankzij IF NOT EXISTS.
IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderDag] WHERE [Seizoen] = '2025/2026' AND [Regio] = 'West')
BEGIN
    INSERT INTO [dbo].[KnvbKalenderDag]
        ([Seizoen],[Regio],[Datum],[DagType],[HeeftSenioren],[HeeftJeugd],[HeeftMeiden],[PupillenToernooi],[Schoolvakantie],[Feestdag],[Opmerking],[Bron])
    VALUES
        -- Augustus / september 2025
        ('2025/2026','West','2025-08-16','Vrij',       0,0,0,0,'Z',  NULL,                  N'Volledig vrij',                                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-08-23','Beker',      0,1,0,0,'N',  NULL,                  N'Beker O23 categorie A',                                  'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-08-30','Beker',      1,1,1,0,'M',  NULL,                  N'Bekerpoule senioren+jeugd; start fase 1 meiden MO17/MO20', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-09-06','Beker',      1,1,1,0,NULL, NULL,                  N'Bekerpoule senioren+jeugd; meiden week 2 / start fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-09-13','Beker',      1,1,1,0,NULL, NULL,                  N'Bekerpoule senioren+jeugd',                              'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-09-19','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-09-20','Competitie', 1,1,1,0,NULL, NULL,                  N'R1 senioren; WD1 NJ jeugd',                              'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-09-27','Competitie', 1,1,1,0,NULL, NULL,                  N'R2 / WD2 NJ',                                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        -- Oktober 2025
        ('2025/2026','West','2025-10-03','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-10-04','Competitie', 1,1,1,0,NULL, NULL,                  N'R3 / WD3 NJ',                                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-10-11','Competitie', 1,1,1,0,'Z',  NULL,                  N'R4 / WD4 NJ; herfstvak Zuid 11-19 okt',                  'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-10-18','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek alle categorieen; herfstvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-10-25','Competitie', 1,1,1,0,'MN', NULL,                  N'R5 / WD5 NJ; herfstvak Midden+Noord',                    'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-10-31','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        -- November 2025
        ('2025/2026','West','2025-11-01','Competitie', 1,1,1,0,NULL, NULL,                  N'R6 / WD6 NJ; start fase 2 meiden+jeugd',                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-11-08','Competitie', 1,1,1,0,NULL, NULL,                  N'R7 / WD7 NJ',                                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-11-14','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-11-15','Competitie', 1,1,1,0,NULL, NULL,                  N'R8/Inh./Bek; WD8 NJ',                                    'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-11-22','Competitie', 1,1,1,0,NULL, NULL,                  N'R9/R8; WD9 NJ',                                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-11-28','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-11-29','Competitie', 1,1,1,0,NULL, NULL,                  N'R10/R9; WD10 NJ',                                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        -- December 2025
        ('2025/2026','West','2025-12-06','Competitie', 1,1,1,0,NULL, NULL,                  N'R11/R10; WD11 NJ',                                       'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-12-13','Inhaal',     1,1,1,0,NULL, NULL,                  N'Inh./Bek alle senioren+jeugd',                           'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2025-12-20','Vrij',       0,0,1,0,'MNZ',NULL,                  N'Kerstvakantie 20 dec - 4 jan; alleen meiden inhaal mogelijk', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        -- Januari 2026
        ('2025/2026','West','2026-01-10','Inhaal',     1,0,0,0,NULL, NULL,                  N'Inh./Bek senioren cat A; rest vrij',                     'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-01-17','Competitie', 1,1,1,0,NULL, NULL,                  N'R12 schema 14; rest Inh./Bek',                           'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-01-24','Competitie', 1,1,1,0,NULL, NULL,                  N'R13/R11; WD1 VJ start; beker O13-O19; start fase 3',     'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-01-31','Competitie', 1,1,1,0,NULL, NULL,                  N'R14/R12; WD1-2 VJ; fase 3',                              'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        -- Februari 2026
        ('2025/2026','West','2026-02-07','Competitie', 1,1,1,0,NULL, NULL,                  N'R15/R13; WD2-3 VJ; fase 3',                              'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-02-14','Competitie', 1,1,1,0,'MZ', NULL,                  N'Schema 12B R14 (Vak.regio N) of Inh./Bek; voorjaarsvak M+Z 14-22 feb (Carnaval)', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-02-21','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek alle; voorjaarsvakantie alle regio''s',         'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-02-28','Competitie', 1,1,1,0,'N',  NULL,                  N'R16/R14; WD3 VJ; voorjaarsvak Noord 21 feb-1 mrt',       'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        -- Maart 2026
        ('2025/2026','West','2026-03-06','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-03-07','Competitie', 1,1,1,0,NULL, NULL,                  N'R17/R15; WD4 VJ; fase 3',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-03-14','Competitie', 1,1,1,0,NULL, NULL,                  N'R18/R16; WD5 VJ; fase 3',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-03-21','Competitie', 1,1,1,0,NULL, NULL,                  N'R19/R17; WD6 VJ; fase 3',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-03-27','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-03-28','Competitie', 1,1,1,0,NULL, NULL,                  N'R20/R18; WD7 VJ; fase 3',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        -- April 2026
        ('2025/2026','West','2026-04-04','Inhaal',     1,1,1,0,NULL, N'Paaszaterdag',       N'Inh./Bek senioren+jeugd; Vrij/Bek meiden+JunB',          'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-04-06','Feestdag',   1,0,0,0,NULL, N'2e Paasdag',         N'Inh./Bek schema 14/12; rest geen wedstrijden',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-04-11','Competitie', 1,1,1,0,NULL, NULL,                  N'R21/R19; WD8 VJ; start fase 4 pupillen',                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-04-17','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-04-18','Competitie', 1,1,1,0,NULL, NULL,                  N'R22/R20; WD9 VJ; fase 3',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-04-25','Competitie', 1,1,1,0,'M',  NULL,                  N'R23 schema 14; rest Inh./Bek; meivak 25 apr-3 mei',      'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        -- Mei 2026
        ('2025/2026','West','2026-05-02','Inhaal',     1,1,1,0,'M',  NULL,                  N'Inh./Bek alle; meivak einde',                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-05-08','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-05-09','Competitie', 1,1,1,0,NULL, NULL,                  N'R24/R21; WD10 VJ; fase 3',                               'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-05-13','Inhaal',     1,0,0,0,NULL, N'Bekerfinale 1e elftallen mannen', N'Inhaal schema 12B (woensdag)',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-05-14','Inhaal',     1,1,0,0,NULL, N'Hemelvaartsdag',     N'Inhaal schema 14/12 + O23 cat A (donderdag)',            'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-05-16','Competitie', 1,1,1,0,NULL, NULL,                  N'R25/R22; WD11 VJ; fase 3',                               'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-05-23','Competitie', 1,1,1,0,NULL, N'Pinksterzaterdag',   N'Zat: R26 schema 14; NC schema 12; WD14 VJ',              'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-05-25','Feestdag',   1,0,0,0,NULL, N'2e Pinksterdag',     N'Zon: R26 schema 14; NC schema 12',                       'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-05-29','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-05-30','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren; jeugd inhaal; finales districtsbeker; fase 4 pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        -- Juni 2026
        ('2025/2026','West','2026-06-06','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren; final league meiden+O23',                   'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026'),
        ('2025/2026','West','2026-06-13','NC',         1,0,0,0,NULL, NULL,                  N'NC alleen senioren',                                     'https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026');
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderDag] WHERE [Seizoen] = '2025/2026' AND [Regio] = 'Landelijk')
BEGIN
    INSERT INTO [dbo].[KnvbKalenderDag]
        ([Seizoen],[Regio],[Datum],[DagType],[HeeftSenioren],[HeeftJeugd],[HeeftMeiden],[PupillenToernooi],[Schoolvakantie],[Feestdag],[Opmerking],[Bron])
    VALUES
        -- Augustus / september 2025
        ('2025/2026','Landelijk','2025-08-16','Competitie', 1,0,0,0,'Z',  NULL,                 N'2e/3e divisie ronde 1',                                  'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-08-23','Competitie', 1,1,0,0,'N',  NULL,                 N'2e/3e + 4e divisie; jeugd: Beker Jeugdcup',              'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-08-30','Competitie', 1,1,1,0,'M',  NULL,                 N'Divisies + Bekerpoule sen mannen; Q1 Beker BV vrouwen; landelijke jeugd start', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-09-06','Competitie', 1,1,1,0,NULL, NULL,                 N'Divisies + bekerpoule + Q2 Beker BV vrouwen',            'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-09-13','Competitie', 1,1,0,0,NULL, NULL,                 N'Divisies + bekerpoule sen mannen',                       'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-09-20','Competitie', 1,1,1,0,NULL, NULL,                 N'Divisies + sen mannen/vrouwen ronde 1',                  'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-09-27','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 7/6/2',                                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        -- Oktober 2025
        ('2025/2026','Landelijk','2025-10-04','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 8/7/3',                                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-10-11','Competitie', 1,1,1,0,'Z',  NULL,                 N'Ronde 9/8/4; herfstvak Zuid',                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-10-18','Inhaal',     1,1,1,0,'MNZ',NULL,                 N'Inh./Bek alle; herfstvak alle regio''s',                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-10-25','Competitie', 1,1,1,0,'MN', NULL,                 N'Ronde 11/9/5; herfstvak Midden+Noord',                   'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        -- November 2025
        ('2025/2026','Landelijk','2025-11-01','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 10/6; 2e/3e div inhaal',                           'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-11-08','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 12/11/7',                                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-11-15','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 13/12/8',                                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-11-22','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 14/9; 4e div inhaal',                              'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-11-29','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 15/13/10; jeugd inhaal',                           'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        -- December 2025
        ('2025/2026','Landelijk','2025-12-06','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 16/14/11',                                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-12-13','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 17/15; senioren Inh./Bek; jeugd 14',               'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-12-20','Inhaal',     1,1,0,0,'MNZ',NULL,                 N'2e/3e div inhaal + 4e div Inh./Bek; senioren vrij; kerstvak start', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2025-12-27','Vrij',       0,0,0,0,'MNZ',NULL,                 N'Kerstvakantie',                                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        -- Januari 2026
        ('2025/2026','Landelijk','2026-01-03','Vrij',       0,0,0,0,'MNZ',NULL,                 N'Kerstvakantie',                                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-01-10','Competitie', 1,0,1,0,NULL, NULL,                 N'2e/3e div ronde 18; sen mannen/vrouwen Inh./Bek; rest vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-01-17','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 19/16; jeugd ronde 1; senioren Inh./Bek',          'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-01-24','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 20/17; jeugd ronde 2; senioren Inh./Bek',          'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-01-31','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 21/18/12; jeugd Beker 1/8 finale',                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        -- Februari 2026
        ('2025/2026','Landelijk','2026-02-07','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 22/19/13',                                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-02-14','Competitie', 1,1,1,0,'MZ', NULL,                 N'Senioren ronde 14 of Inh./Bek; voorjaarsvak M+Z (Carnaval)', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-02-21','Competitie', 1,1,1,0,'MNZ',NULL,                 N'2e/3e div ronde 23; jeugd Beker 1/4 finale; voorjaarsvak alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-02-28','Competitie', 1,1,1,0,'N',  NULL,                 N'Ronde 24/20; senioren ronde 14 of Inh.; voorjaarsvak Noord', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        -- Maart 2026
        ('2025/2026','Landelijk','2026-03-07','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 25/21/15',                                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-03-14','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 26/22/16',                                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-03-21','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 27/23/17',                                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-03-28','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 28/24/18',                                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        -- April 2026
        ('2025/2026','Landelijk','2026-04-04','Inhaal',     1,1,1,0,NULL, N'Paaszaterdag',      N'Inh./Bek alle; jeugd Beker 1/2 finale',                  'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-04-06','Feestdag',   1,0,1,0,NULL, N'2e Paasdag',        N'Inh./Bek senioren mannen+vrouwen',                       'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-04-11','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 29/25/19; jeugd ronde 9',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-04-18','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 30/26/20; jeugd ronde 10',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-04-25','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 31/27; senioren Inh./Bek; jeugd Bekerfinale',      'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        -- Mei 2026
        ('2025/2026','Landelijk','2026-05-02','Competitie', 1,1,1,0,NULL, NULL,                 N'Jeugd ronde 11; rest Inh./Bek',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-05-09','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 32/28/21; jeugd ronde 12',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-05-13','Feestdag',   1,0,0,0,NULL, N'Bekerfinale 1e elftallen', N'Bekerfinale 4e divisie (woe/do 13-14 mei)',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-05-14','Inhaal',     1,1,0,0,NULL, N'Hemelvaartsdag',    N'Inhaal 2e/3e div + jeugd; bekerfinale 4e div',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-05-16','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 33/29/22; jeugd ronde 13',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-05-23','Competitie', 1,1,1,0,NULL, N'Pinksterzaterdag',  N'Ronde 34/30 divisies; NC senioren; jeugd inhaal',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-05-25','NC',         1,0,1,0,NULL, N'2e Pinksterdag',    N'NC senioren mannen+vrouwen',                             'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-05-30','NC',         1,1,1,0,NULL, NULL,                 N'NC alle senioren+divisies; jeugd ronde 14',              'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        -- Juni 2026
        ('2025/2026','Landelijk','2026-06-06','NC',         1,1,1,0,NULL, NULL,                 N'NC alle senioren; finale divisie 1 jeugd',               'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026'),
        ('2025/2026','Landelijk','2026-06-13','NC',         1,0,0,0,NULL, NULL,                 N'NC alleen senioren',                                     'https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026');
END
GO

-- ============================================================
-- #521: KnvbKalenderDag seizoen 2026/2027 (West + Landelijk)
-- Bron: https://www.knvb.nl/assist-wedstrijdsecretarissen/veldvoetbal/seizoensplanning/speeldagenkalenders
-- Weekendrijen gebruiken de zaterdagdatum; vrijdagrijen zijn pupillen 7x7-toernooien.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderDag] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West')
BEGIN
    INSERT INTO [dbo].[KnvbKalenderDag]
        ([Seizoen],[Regio],[Datum],[DagType],[HeeftSenioren],[HeeftJeugd],[HeeftMeiden],[PupillenToernooi],[Schoolvakantie],[Feestdag],[Opmerking],[Bron])
    VALUES
        -- Augustus / september 2026
        ('2026/2027','West','2026-08-15','Vrij',       0,0,0,0,'N',  NULL,                  N'Volledig vrij; schoolvak. Noord t/m 16 aug',              'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-08-22','Vrij',       0,0,0,0,'Z',  NULL,                  N'Volledig vrij; schoolvak. Zuid t/m 23 aug',               'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-08-29','Beker',      1,1,1,0,'M',  NULL,                  N'Bekerpoule senioren+junioren; Beker KO O23 cat A; start fase 1 meiden div+hoofdkl', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-09-05','Beker',      1,1,1,0,NULL, NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23 cat A; Beker KO O23 cat B; start fase 1 junioren+pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-09-12','Beker',      1,1,1,0,NULL, NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23; meiden week 3 / fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-09-18','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-09-19','Competitie', 1,1,1,0,NULL, NULL,                  N'Start competitie: WD senioren; WD NJ O23+junioren; meiden week 4 / fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-09-26','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden week 5 / fase 1',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        -- Oktober 2026
        ('2026/2027','West','2026-10-02','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag, week 1)',                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-10-03','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden week 6 / fase 1',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-10-09','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag, week 2)',                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-10-10','Competitie', 1,1,1,0,'N',  NULL,                  N'WD senioren; junioren inhaal; meiden week 7 / inhaal; herfstvak. Noord 10-18 okt', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-10-17','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. senioren+O23+junioren cat A; meiden inhaal; herfstvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-10-24','Competitie', 1,1,0,0,'MZ', NULL,                  N'WD senioren; WD NJ O23; start fase 2 junioren cat A+pupillen; meiden vrij; herfstvak. M+Z 17-25 okt', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-10-30','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-10-31','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden div fase 2 / hoofdkl fase 2', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        -- November 2026
        ('2026/2027','West','2026-11-07','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-11-13','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-11-14','Competitie', 1,1,1,0,NULL, NULL,                  N'WD schema 14; Inh./Bek. schema 12; WD NJ O23+junioren; meiden fase 2', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-11-21','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-11-27','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-11-28','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        -- December 2026
        ('2026/2027','West','2026-12-05','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-12-12','Competitie', 1,1,1,0,NULL, NULL,                  N'Laatste speelronde najaar: WD schema 14 cat A; rest Inh./Bek.; pupillen uitwijk', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2026-12-19','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. schema 14 cat A + O23 cat A + junioren cat B; meiden hoofdkl inhaal; kerstvakantie 19 dec-3 jan', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        -- Januari 2027
        ('2026/2027','West','2027-01-09','Vrij',       0,0,0,0,NULL, NULL,                  N'Volledig vrij',                                           'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-01-16','Competitie', 1,1,0,0,NULL, NULL,                  N'Start voorjaar cat B: WD schema 14 cat B; Inh./Bek. schema 12 cat B; Beker O23 cat A; junioren cat B inhaal', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-01-23','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren (Inh./Bek. schema 12 cat A); WD VJ O23 cat A; beker junioren; start fase 3 meiden+pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-01-30','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23; beker junioren; meiden+pupillen fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        -- Februari 2027
        ('2026/2027','West','2027-02-06','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; start fase 3 junioren districtscomp.; carnavalsweekend', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-02-13','Competitie', 1,1,1,0,'Z',  NULL,                  N'WD cat B senioren; Inh./Bek. cat A; WD VJ O23 cat B+junioren; voorjaarsvak. Zuid 13-21 feb', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-02-20','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. alle categorieen; meiden inhaal; voorjaarsvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-02-27','Competitie', 1,1,1,0,'MN', NULL,                  N'WD cat A senioren; Inh./Bek. cat B+junioren; WD VJ O23 cat A; voorjaarsvak. Noord+Midden 20-28 feb', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        -- Maart 2027
        ('2026/2027','West','2027-03-06','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-03-13','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-03-19','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-03-20','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-03-27','Inhaal',     1,1,1,0,NULL, N'Paaszaterdag',       N'Inh./Bek. cat A senioren+O23; Vrij/Bek. cat B; meiden inhaal; junioren Inh./Bek.', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-03-29','Feestdag',   1,0,0,0,NULL, N'2e Paasdag',         N'Inh./Bek. cat A senioren; Vrij/Bek. cat B senioren; rest geen wedstrijden', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        -- April 2027
        ('2026/2027','West','2027-04-02','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-04-03','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; start fase 4 pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-04-10','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-04-16','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-04-17','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-04-24','Competitie', 1,1,1,0,'MNZ',NULL,                  N'WD schema 14; Inh./Bek. schema 12+junioren; WD VJ O23 cat A; meivakantie 24 apr-2 mei', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        -- Mei 2027
        ('2026/2027','West','2027-05-01','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. alle categorieen; evt. finale bekerkampioenschap standaardteams; meivakantie', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-05-06','Feestdag',   1,0,0,0,NULL, N'Hemelvaartsdag',     N'Evt. bekerfinale standaardteams; rest geen wedstrijden',   'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-05-07','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-05-08','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-05-15','Competitie', 1,1,1,0,NULL, N'Pinksterzaterdag',   N'WD cat A senioren + WD (zat) schema 14 cat B; Inh./Bek. O23+junioren; meiden inhaal', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-05-17','Feestdag',   1,1,0,0,NULL, N'2e Pinksterdag',     N'WD cat A senioren + WD (zon) schema 14 cat B; Inh./Bek. schema 12 cat B + junioren cat A', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-05-21','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-05-22','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-05-29','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren cat A; inhaal cat B; WD VJ O23 cat A+junioren; meiden hoofdkl fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        -- Juni 2027
        ('2026/2027','West','2027-06-05','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren cat A; Inh./Bek. cat B; beker O23+junioren; final league meiden; finales districtsbeker', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-06-12','NC',         1,0,0,0,NULL, NULL,                  N'NC alleen senioren cat A',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027'),
        ('2026/2027','West','2027-06-19','NC',         1,0,0,0,NULL, NULL,                  N'NC alleen senioren cat A',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027');
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderDag] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'Landelijk')
BEGIN
    INSERT INTO [dbo].[KnvbKalenderDag]
        ([Seizoen],[Regio],[Datum],[DagType],[HeeftSenioren],[HeeftJeugd],[HeeftMeiden],[PupillenToernooi],[Schoolvakantie],[Feestdag],[Opmerking],[Bron])
    VALUES
        -- Augustus / september 2026
        ('2026/2027','Landelijk','2026-08-08','Vrij',       0,0,0,0,NULL, NULL,                 N'Geen competitie',                                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-08-15','Competitie', 1,0,0,0,'N',  NULL,                 N'2e/3e divisie ronde 1; schoolvak. Noord t/m 16 aug',      'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-08-22','Competitie', 1,1,0,0,'Z',  NULL,                 N'2e/3e div ronde 2; O23 inhaal; jeugd inhaal/Jeugdcup; schoolvak. Zuid t/m 23 aug', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-08-29','Competitie', 1,1,1,0,'M',  NULL,                 N'2e/3e div ronde 3; 4e div ronde 1; bekerpoule vrouwen 1e klassen; O23+jeugd ronde 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-09-05','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 4/2; Beker Q1 vrouwen top+hoofdklasse; bekerpoule vrouwen 1e klassen; O23+jeugd ronde 2', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-09-12','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 5/3; Beker Q2 vrouwen top+hoofdklasse; bekerpoule vrouwen 1e klassen; O23+jeugd ronde 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-09-19','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 6/4; vrouwen ronde 1; O23+jeugd ronde 4',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-09-26','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 7/5; vrouwen ronde 2; O23+jeugd ronde 5',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        -- Oktober 2026
        ('2026/2027','Landelijk','2026-10-03','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 8/6; vrouwen ronde 3; O23+jeugd ronde 6',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-10-10','Competitie', 1,1,1,0,'N',  NULL,                 N'Ronde 9/7; vrouwen ronde 4; O23+jeugd ronde 7; herfstvak. Noord', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-10-17','Competitie', 1,1,1,0,'MNZ',NULL,                 N'2e/3e div ronde 10; rest Inh./Bek.; jeugd inhaal/Jeugdcup; herfstvak. alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-10-24','Competitie', 1,1,1,0,'MZ', NULL,                 N'Ronde 11/8; vrouwen Inh./Bek.; O23+jeugd ronde 8; herfstvak. Midden en Zuid', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-10-31','Competitie', 1,1,1,0,NULL, NULL,                 N'2e/3e div inhaal; 4e div ronde 9; vrouwen ronde 5; O23+jeugd ronde 9', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        -- November 2026
        ('2026/2027','Landelijk','2026-11-07','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 12/10; vrouwen ronde 6; O23+jeugd ronde 10',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-11-14','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 13/11; vrouwen ronde 7; O23+jeugd ronde 11',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-11-21','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 14/12; vrouwen ronde 8; O23+jeugd ronde 12',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-11-28','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 15/13; vrouwen ronde 9; O23 inhaal; jeugd inhaal/Jeugdcup', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        -- December 2026
        ('2026/2027','Landelijk','2026-12-05','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 16/14; vrouwen ronde 10; O23+jeugd ronde 13',       'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-12-12','Competitie', 1,1,1,0,NULL, NULL,                 N'Laatste speelronde najaar (verplaatsingsdeadline 13 dec 2026): ronde 17/15; vrouwen Inh./Bek.; O23+jeugd ronde 14', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-12-19','Inhaal',     1,1,0,0,'MNZ',NULL,                 N'Inhaalmoment uitsluitend voor calamiteiten of gelijktijdige laatste speelronde; vrouwen vrij; kerstvakantie', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2026-12-26','Vrij',       0,0,0,0,'MNZ',NULL,                 N'Kerstvakantie',                                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        -- Januari 2027
        ('2026/2027','Landelijk','2027-01-02','Vrij',       0,0,0,0,'MNZ',NULL,                 N'Kerstvakantie',                                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-01-09','Competitie', 1,0,0,0,NULL, NULL,                 N'2e/3e divisie ronde 18; rest vrij',                      'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-01-16','Competitie', 1,1,1,0,NULL, NULL,                 N'2e/3e div ronde 19; vrouwen Inh./Bek.; O23+jeugd voorjaar ronde 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-01-23','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 20/16; vrouwen ronde 11; O23+jeugd ronde 2',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-01-30','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 21/17; vrouwen ronde 12; O23+jeugd ronde 3',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        -- Februari 2027
        ('2026/2027','Landelijk','2027-02-06','Inhaal',     1,1,1,0,NULL, NULL,                 N'Inhaal alle divisies; vrouwen Inh./Bek.; jeugd inhaal/Jeugdcup; carnavalsweekend', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-02-13','Competitie', 1,1,1,0,'Z',  NULL,                 N'Ronde 22/18; vrouwen ronde 13; O23+jeugd inhaal; voorjaarsvak. Zuid', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-02-20','Competitie', 1,1,1,0,'MNZ',NULL,                 N'Ronde 23/19; vrouwen ronde 14; O23 inhaal; Jeugdcup kwartfinale; voorjaarsvak. alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-02-27','Competitie', 1,1,1,0,'M',  NULL,                 N'Ronde 24/20; vrouwen Inh./Bek.; O23+jeugd ronde 4; voorjaarsvak. Midden/West', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        -- Maart 2027
        ('2026/2027','Landelijk','2027-03-06','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 25/21; vrouwen ronde 15; O23+jeugd ronde 5',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-03-13','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 26/22; vrouwen ronde 16; O23+jeugd ronde 6',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-03-20','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 27/23; vrouwen ronde 17; O23+jeugd ronde 7',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-03-27','Inhaal',     1,1,1,0,NULL, N'Paaszaterdag',      N'Inhaal alle divisies; vrouwen Inh./Bek.; jeugd inhaal/Jeugdcup; paasweekend', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        -- April 2027
        ('2026/2027','Landelijk','2027-04-03','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 28/24; vrouwen ronde 18; O23+jeugd ronde 8',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-04-10','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 29/25; vrouwen ronde 19; O23+jeugd ronde 9',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-04-17','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 30/26; vrouwen ronde 20; O23+jeugd ronde 10',       'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-04-24','Competitie', 1,1,1,0,'MNZ',NULL,                 N'Ronde 31/27; vrouwen Inh./Bek.; O23+jeugd ronde 11; meivakantie', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        -- Mei 2027
        ('2026/2027','Landelijk','2027-05-01','Inhaal',     1,1,1,0,'MNZ',NULL,                 N'Inhaal alle divisies; vrouwen Inh./Bek.; Jeugdcup finale; meivakantie', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-05-06','Inhaal',     1,1,1,0,NULL, N'Hemelvaartsdag',    N'Midweeks inhaalmoment 5-6 mei; vrouwen Inh./Bek.',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-05-08','Competitie', 1,1,1,0,NULL, NULL,                 N'Ronde 32/28; vrouwen ronde 21; O23+jeugd ronde 12',       'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-05-15','Competitie', 1,1,1,0,NULL, N'Pinksterzaterdag',  N'Speelweekend 15-17 mei: ronde 33/29; vrouwen ronde 22; O23+jeugd ronde 13', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-05-22','Competitie', 1,1,1,0,NULL, NULL,                 N'Laatste inhaalmoment voorjaar 23 mei 2027: ronde 34/30; vrouwen NC; O23+jeugd inhaal', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-05-26','NC',         1,0,1,0,NULL, NULL,                 N'NC divisies mannen + vrouwen (woensdag)',                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-05-29','NC',         1,1,1,0,NULL, NULL,                 N'NC divisies + vrouwen; O23+jeugd ronde 14',               'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        -- Juni 2027
        ('2026/2027','Landelijk','2027-06-03','NC',         1,0,1,0,NULL, NULL,                 N'NC divisies mannen + vrouwen (donderdag)',                'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-06-05','NC',         1,1,1,0,NULL, NULL,                 N'NC divisies + vrouwen; finale divisie 1 O23+jeugd',       'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-06-09','NC',         1,0,1,0,NULL, NULL,                 N'NC divisies mannen + vrouwen (woensdag)',                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027'),
        ('2026/2027','Landelijk','2027-06-12','NC',         1,0,1,0,NULL, NULL,                 N'NC divisies mannen + vrouwen',                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027');
END
GO

-- ============================================================
-- #71: KnvbKalenderDag seizoen 2026/2027 — resterende regio's
-- Noord, Oost, Zuid en LandelijkJeugd. Samen met West + Landelijk (#521)
-- dekt dit alle zes KNVB-kalenders voor 2026/2027.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderDag] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'Noord')
BEGIN
    INSERT INTO [dbo].[KnvbKalenderDag]
        ([Seizoen],[Regio],[Datum],[DagType],[HeeftSenioren],[HeeftJeugd],[HeeftMeiden],[PupillenToernooi],[Schoolvakantie],[Feestdag],[Opmerking],[Bron])
    VALUES
        -- Augustus / september 2026
        ('2026/2027','Noord','2026-08-15','Vrij',       0,0,0,0,'N',  NULL,                  N'Volledig vrij; schoolvak. Noord t/m 16 aug',               'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-08-22','Beker',      0,1,0,0,'Z',  NULL,                  N'Alleen Beker KO O23 cat A; rest vrij; schoolvak. Zuid t/m 23 aug', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-08-29','Beker',      1,1,1,0,'M',  NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23 cat A; meiden vrij/inhaal', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-09-05','Beker',      1,1,1,0,NULL, NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23 cat A; start fase 1 meiden+junioren+pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-09-12','Competitie', 1,1,1,0,NULL, NULL,                  N'WD schema 14+12 cat A; bekerpoule cat B+junioren; meiden fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-09-18','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-09-19','Competitie', 1,1,1,0,NULL, NULL,                  N'Start competitie alle categorieen: WD senioren; WD NJ O23+junioren; meiden fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-09-26','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 1',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        -- Oktober 2026
        ('2026/2027','Noord','2026-10-02','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-10-03','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 1',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-10-10','Competitie', 1,1,1,0,'N',  NULL,                  N'WD senioren; WD NJ O23; meiden+junioren inhaal; pupillen vrij; herfstvak. Noord 10-18 okt', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-10-17','Inhaal',     1,1,0,0,'MNZ',NULL,                  N'Inh./Bek. senioren+O23+junioren cat A; meiden vrij; herfstvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-10-24','Competitie', 1,1,1,0,'MZ', NULL,                  N'WD senioren; WD NJ O23+junioren; start fase 2 meiden+junioren+pupillen; herfstvak. M+Z 17-25 okt', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-10-30','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-10-31','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden div fase 2 / hoofdkl fase 2', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        -- November 2026
        ('2026/2027','Noord','2026-11-07','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-11-13','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-11-14','Competitie', 1,1,1,0,NULL, NULL,                  N'WD cat A; Inh./Bek. schema 12 cat B; WD NJ O23+junioren; meiden fase 2', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-11-21','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-11-27','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-11-28','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        -- December 2026
        ('2026/2027','Noord','2026-12-05','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-12-12','Inhaal',     1,1,1,0,NULL, NULL,                  N'Inh./Bek. alle senioren+O23+junioren; meiden inhaal; pupillen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2026-12-19','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. schema 14 cat A + cat B + O23 + junioren; meiden div inhaal; kerstvakantie 19 dec-3 jan', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        -- Januari 2027
        ('2026/2027','Noord','2027-01-09','Vrij',       0,0,0,0,NULL, NULL,                  N'Volledig vrij',                                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-01-16','Inhaal',     1,1,0,0,NULL, NULL,                  N'Inh./Bek. senioren; Beker O23 cat A + junioren cat A; meiden vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-01-23','Competitie', 1,1,1,0,NULL, NULL,                  N'Start voorjaar: WD schema 14 cat A; Inh./Bek. schema 12; WD VJ O23; start fase 3 meiden+pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-01-30','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        -- Februari 2027
        ('2026/2027','Noord','2027-02-06','Competitie', 1,1,1,0,NULL, NULL,                  N'WD schema 14 cat A + schema 12 cat B; Inh./Bek. schema 12 cat A; meiden inhaal; carnavalsweekend', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-02-13','Competitie', 1,1,1,0,'Z',  NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; voorjaarsvak. Zuid 13-21 feb', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-02-20','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. alle categorieen; meiden inhaal; voorjaarsvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-02-27','Inhaal',     1,1,1,0,'MN', NULL,                  N'Inh./Bek. alle categorieen; meiden div inhaal / hoofdkl fase 3; voorjaarsvak. N+M 20-28 feb', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        -- Maart 2027
        ('2026/2027','Noord','2027-03-06','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-03-13','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-03-19','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-03-20','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-03-27','Inhaal',     1,1,1,0,NULL, N'Paaszaterdag',       N'Inh./Bek. senioren+O23+junioren; meiden inhaal; pupillen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-03-29','Feestdag',   1,1,0,0,NULL, N'2e Paasdag',         N'Inh./Bek. senioren+O23+junioren cat A; meiden vrij; pupillen geen wedstrijden', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        -- April 2027
        ('2026/2027','Noord','2027-04-02','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-04-03','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; start fase 4 pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-04-10','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-04-16','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-04-17','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-04-24','Competitie', 1,1,1,0,'MNZ',NULL,                  N'WD schema 14 + schema 12 cat B; Inh./Bek. schema 12 cat A + junioren; meivakantie 24 apr-2 mei', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        -- Mei 2027
        ('2026/2027','Noord','2027-05-01','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inhaal senioren cat A; Inh./Bek. cat B+O23+junioren; bekerfinale standaardteams volgens PDF-notitie; meivakantie', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-05-07','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-05-08','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-05-15','Competitie', 1,1,1,0,NULL, N'Pinksterzaterdag',   N'WD schema 14+12 cat A; Inh./Bek. cat B+O23+junioren; meiden div inhaal / hoofdkl fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-05-17','Feestdag',   1,1,0,0,NULL, N'2e Pinksterdag',     N'WD schema 14+12 cat A; Inh./Bek. schema 12 cat B + O23 + junioren; meiden vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-05-21','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-05-22','Competitie', 1,1,1,0,NULL, NULL,                  N'WD schema 14 + cat B; NC schema 12 cat A; WD VJ O23+junioren; meiden fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-05-29','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren cat A; Inh./Bek. cat B; WD VJ O23 cat A+junioren; meiden div inhaal / hoofdkl fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        -- Juni 2027
        ('2026/2027','Noord','2027-06-05','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren cat A; Inh./Bek. cat B; beker O23+junioren; final league meiden; finales districtsbeker', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-06-12','NC',         1,0,0,0,NULL, NULL,                  N'NC alleen senioren cat A',                                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027'),
        ('2026/2027','Noord','2027-06-19','NC',         1,0,0,0,NULL, NULL,                  N'NC alleen senioren cat A',                                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027');
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderDag] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'Oost')
BEGIN
    INSERT INTO [dbo].[KnvbKalenderDag]
        ([Seizoen],[Regio],[Datum],[DagType],[HeeftSenioren],[HeeftJeugd],[HeeftMeiden],[PupillenToernooi],[Schoolvakantie],[Feestdag],[Opmerking],[Bron])
    VALUES
        -- Augustus / september 2026
        ('2026/2027','Oost','2026-08-15','Vrij',       0,0,0,0,'N',  NULL,                  N'Volledig vrij; schoolvak. Noord t/m 16 aug',               'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-08-22','Beker',      0,1,0,0,'Z',  NULL,                  N'Alleen Beker KO O23 cat A; rest vrij; schoolvak. Zuid t/m 23 aug', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-08-29','Beker',      1,1,1,0,'M',  NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23 cat A; meiden vrij/inhaal', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-09-05','Beker',      1,1,1,0,NULL, NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23 cat A; start fase 1 meiden+junioren+pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-09-12','Beker',      1,1,1,0,NULL, NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23 cat A; meiden+pupillen fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-09-18','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-09-19','Competitie', 1,1,1,0,NULL, NULL,                  N'Start competitie: WD senioren; WD NJ O23+junioren; meiden fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-09-26','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 1',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        -- Oktober 2026
        ('2026/2027','Oost','2026-10-02','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-10-03','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 1',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-10-10','Competitie', 1,1,1,0,'N',  NULL,                  N'WD senioren; WD NJ O23; meiden+junioren inhaal; pupillen vrij; herfstvak. Noord 10-18 okt', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-10-17','Inhaal',     1,1,0,0,'MNZ',NULL,                  N'Inh./Bek. senioren+O23+junioren cat A; meiden vrij; herfstvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-10-24','Competitie', 1,1,1,0,'MZ', NULL,                  N'WD senioren; WD NJ O23+junioren; start fase 2 meiden+junioren+pupillen; herfstvak. M+Z 17-25 okt', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-10-30','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-10-31','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden div fase 2 / hoofdkl fase 2', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        -- November 2026
        ('2026/2027','Oost','2026-11-07','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-11-13','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-11-14','Competitie', 1,1,1,0,NULL, NULL,                  N'WD cat A; Inh./Bek. schema 12 cat B; WD NJ O23+junioren; meiden fase 2', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-11-21','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-11-27','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-11-28','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        -- December 2026
        ('2026/2027','Oost','2026-12-05','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-12-12','Competitie', 1,1,1,0,NULL, NULL,                  N'WD schema 14 cat A; Inh./Bek. schema 12+O23+junioren; meiden inhaal; pupillen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2026-12-19','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. alle senioren+O23+junioren; meiden div inhaal / hoofdkl vrij; kerstvakantie 19 dec-3 jan', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        -- Januari 2027
        ('2026/2027','Oost','2027-01-09','Vrij',       0,0,0,0,NULL, NULL,                  N'Volledig vrij',                                            'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-01-16','Inhaal',     1,1,0,0,NULL, NULL,                  N'Inh./Bek. senioren; Beker O23 cat A + junioren cat A; meiden vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-01-23','Competitie', 1,1,1,0,NULL, NULL,                  N'Start voorjaar: WD senioren; WD VJ O23 cat A; Inh./Bek. junioren; start fase 3 meiden+pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-01-30','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        -- Februari 2027
        ('2026/2027','Oost','2027-02-06','Inhaal',     1,1,1,0,NULL, NULL,                  N'Inh./Bek. alle categorieen; meiden inhaal; pupillen vrij; carnavalsweekend', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-02-13','Competitie', 1,1,1,0,'Z',  NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; voorjaarsvak. Zuid 13-21 feb', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-02-20','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. alle categorieen; meiden inhaal; voorjaarsvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-02-27','Competitie', 1,1,1,0,'MN', NULL,                  N'WD schema 14 cat A; Inh./Bek. rest; meiden div inhaal / hoofdkl fase 3; voorjaarsvak. N+M 20-28 feb', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        -- Maart 2027
        ('2026/2027','Oost','2027-03-06','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-03-13','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-03-19','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-03-20','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-03-27','Inhaal',     1,1,1,0,NULL, N'Paaszaterdag',       N'Inh./Bek. senioren+O23+junioren; meiden inhaal; pupillen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-03-29','Feestdag',   1,1,0,0,NULL, N'2e Paasdag',         N'Inh./Bek. senioren+O23+junioren cat A; meiden vrij; pupillen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        -- April 2027
        ('2026/2027','Oost','2027-04-02','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-04-03','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; start fase 4 pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-04-10','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-04-16','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-04-17','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-04-24','Competitie', 1,1,1,0,'MNZ',NULL,                  N'WD schema 14 + schema 12 cat B; Inh./Bek. schema 12 cat A + junioren; meivakantie 24 apr-2 mei', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        -- Mei 2027
        ('2026/2027','Oost','2027-05-01','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inhaal senioren cat A; Inh./Bek. cat B+O23+junioren; bekerfinale standaardteams volgens PDF-notitie; meivakantie', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-05-07','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-05-08','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-05-15','Competitie', 1,1,1,0,NULL, N'Pinksterzaterdag',   N'WD schema 14+12 cat A; Inh./Bek. cat B+junioren; WD VJ O23 cat A; meiden div inhaal / hoofdkl fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-05-17','Feestdag',   1,1,0,0,NULL, N'2e Pinksterdag',     N'WD schema 14+12 cat A; Inh./Bek. schema 12 cat B + O23; meiden vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-05-21','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-05-22','Competitie', 1,1,1,0,NULL, NULL,                  N'WD schema 14 + cat B; vrij/NC schema 12 cat A; WD VJ O23+junioren; meiden fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-05-29','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren cat A; Inh./Bek. cat B; WD VJ O23+junioren; meiden div inhaal / hoofdkl fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        -- Juni 2027
        ('2026/2027','Oost','2027-06-05','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren cat A; Inh./Bek. cat B; beker O23+junioren; final league meiden; finales districtsbeker', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-06-12','NC',         1,0,0,0,NULL, NULL,                  N'NC alleen senioren cat A',                                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027'),
        ('2026/2027','Oost','2027-06-19','NC',         1,0,0,0,NULL, NULL,                  N'NC alleen senioren cat A',                                 'https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027');
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderDag] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'Zuid')
BEGIN
    INSERT INTO [dbo].[KnvbKalenderDag]
        ([Seizoen],[Regio],[Datum],[DagType],[HeeftSenioren],[HeeftJeugd],[HeeftMeiden],[PupillenToernooi],[Schoolvakantie],[Feestdag],[Opmerking],[Bron])
    VALUES
        -- Augustus / september 2026
        ('2026/2027','Zuid','2026-08-15','Vrij',       0,0,0,0,'N',  NULL,                  N'Volledig vrij; schoolvak. Noord t/m 16 aug',               'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-08-22','Vrij',       0,0,0,0,'Z',  NULL,                  N'Volledig vrij; schoolvak. Zuid t/m 23 aug',                'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-08-29','Beker',      1,1,1,0,'M',  NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23 cat A; start fase 1 meiden+junioren+pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-09-05','Beker',      1,1,1,0,NULL, NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23; meiden+pupillen fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-09-12','Beker',      1,1,1,0,NULL, NULL,                  N'Bekerpoule senioren+junioren; WD NJ O23; meiden+pupillen fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-09-18','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-09-19','Competitie', 1,1,1,0,NULL, NULL,                  N'Start competitie: WD senioren; WD NJ O23+junioren; meiden fase 1', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-09-26','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 1',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        -- Oktober 2026
        ('2026/2027','Zuid','2026-10-02','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-10-03','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 1',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-10-10','Competitie', 1,1,1,0,'N',  NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 1; herfstvak. Noord 10-18 okt', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-10-17','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. senioren+O23+junioren; meiden inhaal; pupillen vrij; herfstvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-10-24','Competitie', 1,1,1,0,'MZ', NULL,                  N'WD senioren; WD NJ O23+junioren; meiden inhaal; start fase 2 hoofdkl junioren; herfstvak. M+Z 17-25 okt', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-10-30','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-10-31','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden div fase 2 / hoofdkl fase 2; start fase 2 pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        -- November 2026
        ('2026/2027','Zuid','2026-11-07','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-11-13','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-11-14','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-11-21','Competitie', 1,1,1,0,NULL, NULL,                  N'WD schema 14+12 cat A; Inh./Bek. schema 12 cat B; WD NJ O23+junioren; meiden fase 2', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-11-27','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-11-28','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        -- December 2026
        ('2026/2027','Zuid','2026-12-05','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD NJ O23+junioren; meiden fase 2',           'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-12-12','Inhaal',     1,1,1,0,NULL, NULL,                  N'Inh./Bek. senioren+junioren cat A; inhaal O23 cat A; WD NJ O23 cat B; meiden div fase 2 / hoofdkl fase 2', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2026-12-19','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. senioren+O23 cat B+junioren; inhaal O23 cat A; meiden inhaal; kerstvakantie 19 dec-3 jan', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        -- Januari 2027
        ('2026/2027','Zuid','2027-01-09','Inhaal',     1,0,0,0,NULL, NULL,                  N'Alleen schema 12 cat B Inh./Bek.; overige categorieen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-01-16','Competitie', 1,1,0,0,NULL, NULL,                  N'WD schema 14 cat A; Inh./Bek. schema 12; beker O23+junioren; meiden vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-01-23','Competitie', 1,1,1,0,NULL, NULL,                  N'Start voorjaar: WD schema 14 + schema 12 cat B; WD VJ O23+junioren; start fase 3 junioren+pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-01-30','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden div fase 2 / hoofdkl fase 3; pupillen fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        -- Februari 2027
        ('2026/2027','Zuid','2027-02-06','Vrij',       0,0,0,0,NULL, NULL,                  N'Volledig vrij — carnavalsweekend',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-02-13','Inhaal',     1,1,1,0,'Z',  NULL,                  N'Inh./Bek. alle categorieen; meiden inhaal; pupillen vrij; voorjaarsvak. Zuid 13-21 feb', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-02-20','Competitie', 1,1,1,0,'MNZ',NULL,                  N'WD senioren; WD VJ O23; Inh./Bek. junioren; meiden div inhaal / hoofdkl fase 3; voorjaarsvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-02-27','Competitie', 1,1,1,0,'MN', NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; voorjaarsvak. N+M 20-28 feb', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        -- Maart 2027
        ('2026/2027','Zuid','2027-03-06','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-03-12','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-03-13','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-03-20','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden+pupillen fase 3',  'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-03-27','Inhaal',     1,1,1,0,NULL, N'Paaszaterdag',       N'Inh./Bek. senioren+O23+junioren; meiden inhaal; pupillen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-03-29','Feestdag',   1,1,0,0,NULL, N'2e Paasdag',         N'Inh./Bek. senioren+O23+junioren cat A; meiden vrij; pupillen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        -- April 2027
        ('2026/2027','Zuid','2027-04-02','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-04-03','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; start fase 4 pupillen', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-04-10','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-04-17','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-04-23','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-04-24','Competitie', 1,1,1,0,'MNZ',NULL,                  N'WD schema 14 cat A; Inh./Bek. schema 12+O23+junioren; meiden inhaal; meivakantie 24 apr-2 mei', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        -- Mei 2027
        ('2026/2027','Zuid','2027-05-01','Inhaal',     1,1,1,0,'MNZ',NULL,                  N'Inh./Bek. alle categorieen; meiden inhaal; pupillen vrij; meivakantie', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-05-06','Feestdag',   1,0,0,0,NULL, N'Hemelvaartsdag',     N'Bekerfinale standaardteams; overige categorieen vrij',      'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-05-07','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-05-08','Competitie', 1,1,1,0,NULL, NULL,                  N'WD senioren; WD VJ O23+junioren; meiden div fase 2 / hoofdkl fase 3; pupillen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-05-15','Competitie', 1,1,1,0,NULL, N'Pinksterzaterdag',   N'WD schema 14+12 cat A; Inh./Bek. cat B+junioren; WD VJ O23; meiden div inhaal / hoofdkl fase 3', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-05-17','Feestdag',   1,0,0,0,NULL, N'2e Pinksterdag',     N'WD schema 14+12 cat A; Inh./Bek. schema 12 cat B; overige categorieen vrij', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-05-21','Toernooi',   0,0,0,1,NULL, NULL,                  N'Pupillen 7x7 toernooi (vrijdag)',                          'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-05-22','Competitie', 1,1,1,0,NULL, NULL,                  N'WD schema 14 + cat B; inhaal schema 12 cat A; WD VJ O23+junioren; meiden fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-05-29','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren cat A; Inh./Bek. cat B; WD VJ O23; meiden hoofdkl fase 3; pupillen fase 4', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        -- Juni 2027
        ('2026/2027','Zuid','2027-06-05','NC',         1,1,1,0,NULL, NULL,                  N'NC senioren cat A; inhaal cat B+O23+junioren; final league meiden; finales districtsbeker', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-06-12','NC',         1,0,0,0,NULL, NULL,                  N'NC senioren cat A; inhaal schema 12 cat B',                'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027'),
        ('2026/2027','Zuid','2027-06-19','NC',         1,0,0,0,NULL, NULL,                  N'NC senioren cat A; inhaal schema 12 cat B',                'https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027');
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderDag] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'LandelijkJeugd')
BEGIN
    INSERT INTO [dbo].[KnvbKalenderDag]
        ([Seizoen],[Regio],[Datum],[DagType],[HeeftSenioren],[HeeftJeugd],[HeeftMeiden],[PupillenToernooi],[Schoolvakantie],[Feestdag],[Opmerking],[Bron])
    VALUES
        -- Najaar 2026 — O21 t/m O13, divisies landelijk (alle leeftijden gelijk speelplan)
        ('2026/2027','LandelijkJeugd','2026-08-08','Vrij',       0,0,0,0,NULL, NULL,                 N'Geen competitie',                                    'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-08-15','Vrij',       0,0,0,0,'N',  NULL,                 N'Geen competitie; schoolvak. Noord t/m 16 aug',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-08-22','Inhaal',     1,1,0,0,'Z',  NULL,                 N'Inhaal / Jeugdcup alle leeftijden; schoolvak. Zuid t/m 23 aug', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-08-29','Competitie', 1,1,0,0,'M',  NULL,                 N'Start competitie: ronde 1 O21 t/m O13; schoolvak. Midden t/m 30 aug', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-09-05','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 2 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-09-12','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 3 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-09-19','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 4 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-09-26','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 5 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-10-03','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 6 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-10-10','Competitie', 1,1,0,0,'N',  NULL,                 N'Ronde 7 O21 t/m O13; herfstvak. Noord',              'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-10-17','Inhaal',     1,1,0,0,'MNZ',NULL,                 N'Inhaal / Jeugdcup; herfstvakantie alle regio''s',     'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-10-24','Competitie', 1,1,0,0,'MZ', NULL,                 N'Ronde 8 O21 t/m O13; herfstvak. Midden en Zuid',     'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-10-31','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 9 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-11-07','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 10 O21 t/m O13',                               'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-11-14','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 11 O21 t/m O13',                               'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-11-21','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 12 O21 t/m O13',                               'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-11-28','Inhaal',     1,1,0,0,NULL, NULL,                 N'Inhaal / Jeugdcup alle leeftijden',                  'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-12-05','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 13 O21 t/m O13',                               'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-12-12','Competitie', 1,1,0,0,NULL, NULL,                 N'Laatste speelronde najaar (verplaatsingsdeadline 13 dec 2026): ronde 14 O21 t/m O13', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-12-19','Inhaal',     1,1,0,0,'MNZ',NULL,                 N'Inhaalmoment uitsluitend voor calamiteiten of gelijktijdige laatste speelronde; kerstvakantie', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2026-12-26','Vrij',       0,0,0,0,'MNZ',NULL,                 N'Kerstvakantie',                                      'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        -- Voorjaar 2027
        ('2026/2027','LandelijkJeugd','2027-01-02','Vrij',       0,0,0,0,'MNZ',NULL,                 N'Kerstvakantie',                                      'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-01-09','Vrij',       0,0,0,0,NULL, NULL,                 N'Geen competitie',                                    'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-01-16','Competitie', 1,1,0,0,NULL, NULL,                 N'Start voorjaar: ronde 1 O21 t/m O13',                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-01-23','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 2 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-01-30','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 3 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-02-06','Inhaal',     1,1,0,0,NULL, NULL,                 N'Inhaal / Jeugdcup; carnavalsweekend',                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-02-13','Inhaal',     1,1,0,0,'Z',  NULL,                 N'Inhaal alle leeftijden; voorjaarsvak. Zuid',         'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-02-20','Beker',      1,1,0,0,'MNZ',NULL,                 N'Jeugdcup alle leeftijden; voorjaarsvakantie alle regio''s', 'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-02-27','Competitie', 1,1,0,0,'M',  NULL,                 N'Ronde 4 O21 t/m O13; voorjaarsvak. Midden/West',     'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-03-06','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 5 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-03-13','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 6 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-03-20','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 7 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-03-27','Inhaal',     1,1,0,0,NULL, N'Paaszaterdag',      N'Inhaal / Jeugdcup; paasweekend',                     'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-04-03','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 8 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-04-10','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 9 O21 t/m O13',                                'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-04-17','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 10 O21 t/m O13',                               'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-04-24','Competitie', 1,1,0,0,'MNZ',NULL,                 N'Ronde 11 O21 t/m O13; meivakantie',                  'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-05-01','Inhaal',     1,1,0,0,'MNZ',NULL,                 N'Inhaal / Jeugdcup finale; meivakantie',              'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-05-06','Inhaal',     1,1,0,0,NULL, N'Hemelvaartsdag',    N'Midweeks inhaalmoment 5-6 mei',                      'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-05-08','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 12 O21 t/m O13',                               'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-05-15','Competitie', 1,1,0,0,NULL, N'Pinksterzaterdag',  N'Speelweekend 15-17 mei: ronde 13 O21 t/m O13',        'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-05-22','Inhaal',     1,1,0,0,NULL, NULL,                 N'Laatste inhaalmoment voorjaar 23 mei 2027',          'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-05-26','Vrij',       0,0,0,0,NULL, NULL,                 N'Geen competitie (woensdag)',                         'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-05-29','Competitie', 1,1,0,0,NULL, NULL,                 N'Ronde 14 O21 t/m O13 — laatste speelronde',          'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        -- Juni 2027
        ('2026/2027','LandelijkJeugd','2027-06-03','Vrij',       0,0,0,0,NULL, NULL,                 N'Geen competitie (donderdag)',                        'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027'),
        ('2026/2027','LandelijkJeugd','2027-06-05','NC',         1,1,0,0,NULL, NULL,                 N'Finale divisie 1 O21 t/m O13',                       'https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027');
END
GO

-- De vier AVG-retentieprocedures (planner.sp_CleanupClassificatieCorrectie, avg.sp_CleanupImportLog,
-- planner.sp_CleanupEmailVerwerking, avg.sp_CleanupTeambegeleiding) stonden hier als
-- 'IF NOT EXISTS ... EXEC(N''CREATE PROCEDURE ...'')'. Daardoor kon hun definitie na de eerste
-- release nooit meer wijzigen (#707) en werden ze bovendien aangemaakt vóórdat de schema's
-- planner/avg bestaan. Ze staan nu als CREATE OR ALTER onderaan dit script — zie de sectie
-- "#707: AVG-retentieprocedures".

-- #1715/#1747: de seizoenen staan per club in dbo.ClubSeason en worden per club met de eigen startmaand
-- bijgehouden door dbo.sp_UpdateClubSeasonTable, aangeroepen direct na de definitie verderop. Het clubneutrale
-- dbo.Season (met de #631-opschoning) en dbo.sp_UpdateSeasonTable zijn in de contract-stap #1747 vervallen:
-- zie het blok "#1747: oude seizoensobjecten opruimen" hieronder.
GO
-- ============================================================
-- #30: Multi-club fundament — ClubCode + Accommodatie
-- De DEFAULT is uitsluitend migratie-backwards-compat (bestaande rijen krijgen hier een waarde) en
-- gebruikt de neutrale placeholder 'CLUB' — nooit een clubnaam (#598). Constraints worden hierna gedropt.
-- Alle nieuwe inserts geven ClubCode altijd expliciet mee vanuit AppSettings.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ClubCode')
    ALTER TABLE [dbo].[AppSettings] ADD [ClubCode] NVARCHAR(20) NOT NULL CONSTRAINT [DF_AppSettings_ClubCode] DEFAULT 'CLUB'; -- neutrale placeholder, constraint wordt direct hierna gedropt (#598/#610)
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'Accommodatie')
    ALTER TABLE [dbo].[AppSettings] ADD [Accommodatie] NVARCHAR(200) NULL; -- geen default — in te stellen via Beheer → Instellingen per club
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Velden') AND name = 'ClubCode')
    ALTER TABLE [dbo].[Velden] ADD [ClubCode] NVARCHAR(20) NOT NULL CONSTRAINT [DF_Velden_ClubCode] DEFAULT 'CLUB'; -- neutrale placeholder, constraint wordt direct hierna gedropt (#598/#610)
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Speeltijden') AND name = 'ClubCode')
    ALTER TABLE [dbo].[Speeltijden] ADD [ClubCode] NVARCHAR(20) NOT NULL CONSTRAINT [DF_Speeltijden_ClubCode] DEFAULT 'CLUB'; -- neutrale placeholder, constraint wordt direct hierna gedropt (#598/#610)
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.TeamRegels') AND name = 'ClubCode')
    ALTER TABLE [dbo].[TeamRegels] ADD [ClubCode] NVARCHAR(20) NOT NULL CONSTRAINT [DF_TeamRegels_ClubCode] DEFAULT 'CLUB'; -- neutrale placeholder, constraint wordt direct hierna gedropt (#598/#610)
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.VeldBeschikbaarheid') AND name = 'ClubCode')
    ALTER TABLE [dbo].[VeldBeschikbaarheid] ADD [ClubCode] NVARCHAR(20) NOT NULL CONSTRAINT [DF_VeldBeschikbaarheid_ClubCode] DEFAULT 'CLUB'; -- neutrale placeholder, constraint wordt direct hierna gedropt (#598/#610)
GO

-- #435: verwijder club-specifieke default-constraints — clubnaam heeft geen plek als DB-default
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_Speeltijden_ClubCode')
    ALTER TABLE [dbo].[Speeltijden] DROP CONSTRAINT [DF_Speeltijden_ClubCode];
GO

-- #738: PK_Speeltijden moet ([Leeftijd], [ClubCode]) zijn, niet ([Leeftijd]) alleen.
-- Het toevoegen van de ClubCode-kolom hierboven verandert een bestaande primaire sleutel niet, dus
-- op gemigreerde databases staat de PK nog op één kolom. Gevolg: twee clubs kunnen niet dezelfde
-- leeftijdscategorie hebben, en het kopiëren van de speeltijden naar de democlub botst op
-- "Violation of PRIMARY KEY ... duplicate key (1-99)". Dat is een schending van de
-- multi-club-invariant, geen cosmetisch verschil.
--
-- Idempotent: alleen herbouwen als de sleutel nu uit precies één kolom bestaat. Draait ná de
-- ClubCode-toevoeging, want anders bestaat de kolom nog niet om in de sleutel op te nemen.
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Speeltijden') AND name = 'ClubCode')
   AND EXISTS (
        SELECT 1
        FROM sys.key_constraints kc
        WHERE kc.parent_object_id = OBJECT_ID('dbo.Speeltijden')
          AND kc.type = 'PK'
          AND (SELECT COUNT(*) FROM sys.index_columns ic
               WHERE ic.object_id = kc.parent_object_id AND ic.index_id = kc.unique_index_id) = 1)
BEGIN
    DECLARE @pkNaam SYSNAME = (
        SELECT kc.name FROM sys.key_constraints kc
        WHERE kc.parent_object_id = OBJECT_ID('dbo.Speeltijden') AND kc.type = 'PK');

    -- Ontdubbelen kan hier niet nodig zijn: met een PK op alleen [Leeftijd] is elke leeftijd
    -- per definitie al uniek, dus de nieuwe sleutel kan niet botsen.
    EXEC('ALTER TABLE [dbo].[Speeltijden] DROP CONSTRAINT [' + @pkNaam + ']');
    ALTER TABLE [dbo].[Speeltijden]
        ADD CONSTRAINT [PK_Speeltijden] PRIMARY KEY CLUSTERED ([Leeftijd] ASC, [ClubCode] ASC);
END
GO
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_TeamRegels_ClubCode')
    ALTER TABLE [dbo].[TeamRegels] DROP CONSTRAINT [DF_TeamRegels_ClubCode];
GO
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_VeldBeschikbaarheid_ClubCode')
    ALTER TABLE [dbo].[VeldBeschikbaarheid] DROP CONSTRAINT [DF_VeldBeschikbaarheid_ClubCode];
GO
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_Velden_ClubCode')
    ALTER TABLE [dbo].[Velden] DROP CONSTRAINT [DF_Velden_ClubCode];
GO

-- ============================================================
-- #29: IsVervallen + SportlinkWedstrijdCode + status rename
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.GeplandeWedstrijden') AND name = 'IsVervallen')
    ALTER TABLE [planner].[GeplandeWedstrijden] ADD [IsVervallen] BIT NOT NULL CONSTRAINT [DF_GeplandeWedstrijden_IsVervallen] DEFAULT 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.GeplandeWedstrijden') AND name = 'SportlinkWedstrijdCode')
    ALTER TABLE [planner].[GeplandeWedstrijden] ADD [SportlinkWedstrijdCode] BIGINT NULL;
GO
-- Verander default constraint Status: 'Gepland' → 'Te bevestigen'
IF EXISTS (
    SELECT 1 FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('planner.GeplandeWedstrijden')
      AND c.name = 'Status'
      AND dc.definition = '(''Gepland'')'
)
BEGIN
    DECLARE @constraintName NVARCHAR(200);
    SELECT @constraintName = dc.name
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('planner.GeplandeWedstrijden') AND c.name = 'Status';
    EXEC('ALTER TABLE [planner].[GeplandeWedstrijden] DROP CONSTRAINT [' + @constraintName + ']');
    ALTER TABLE [planner].[GeplandeWedstrijden]
        ADD CONSTRAINT [DF_GeplandeWedstrijden_Status] DEFAULT 'Te bevestigen' FOR [Status];
END
GO
-- Bestaande 'Gepland' rijen bijwerken naar 'Te bevestigen'
UPDATE [planner].[GeplandeWedstrijden]
SET [Status] = 'Te bevestigen', [mta_modified] = GETUTCDATE()
WHERE [Status] = 'Gepland';
GO

-- ============================================================
-- v2 — #86: AppSettings schema uitbreiden
-- HerplanDeadlineDagen, BufferMinuten
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'HerplanDeadlineDagen')
    ALTER TABLE [dbo].[AppSettings] ADD [HerplanDeadlineDagen] INT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'BufferMinuten')
    ALTER TABLE [dbo].[AppSettings] ADD [BufferMinuten] INT NULL;
GO

-- v2 — #139: AccommodatiePlaats + GPS-coördinaten voor geocoding en zonsondergangsberekening
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'AccommodatiePlaats')
    ALTER TABLE [dbo].[AppSettings] ADD [AccommodatiePlaats] NVARCHAR(100) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'AccommodatieLatitude')
    ALTER TABLE [dbo].[AppSettings] ADD [AccommodatieLatitude] FLOAT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'AccommodatieLongitude')
    ALTER TABLE [dbo].[AppSettings] ADD [AccommodatieLongitude] FLOAT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'EmailVoetnoot')
    ALTER TABLE [dbo].[AppSettings] ADD [EmailVoetnoot] NVARCHAR(MAX) NULL;
GO

-- v2 — #88: AppSettingsAudit — append-only auditlog van AppSettings/template wijzigingen
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.AppSettingsAudit'))
BEGIN
    CREATE TABLE [dbo].[AppSettingsAudit] (
        [Id]            INT IDENTITY(1,1) NOT NULL,
        [Tijdstip]      DATETIME2 NOT NULL CONSTRAINT [DF_AppSettingsAudit_Tijdstip] DEFAULT GETUTCDATE(),
        [GewijzigdDoor] NVARCHAR(100) NOT NULL,
        [Veld]          NVARCHAR(100) NOT NULL,
        [OudeWaarde]    NVARCHAR(MAX) NULL,
        [NieuweWaarde]  NVARCHAR(MAX) NULL,
        [ClubCode]      NVARCHAR(20) NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        CONSTRAINT [PK_AppSettingsAudit] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END
GO
-- #501: Verwijder club-specifieke ClubCode-default uit AppSettingsAudit.ClubCode
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_AppSettingsAudit_ClubCode')
    ALTER TABLE [dbo].[AppSettingsAudit] DROP CONSTRAINT [DF_AppSettingsAudit_ClubCode];
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_AppSettingsAudit_ClubCode')
    ALTER TABLE [dbo].[AppSettingsAudit] ADD CONSTRAINT [CK_AppSettingsAudit_ClubCode] CHECK (LEN([ClubCode]) > 0);
GO

-- #988: SportlinkExtensieRollen — welke functionele rol (bv. 'Wedstrijdzaken') heeft een eigen,
-- smal-geschaald Sportlink-serviceaccount gekoppeld gekregen (Sportlink Web Extension, epic #986).
-- Geen live Sportlink-verificatie: SportlinkAccountNaam is handmatige invoer bij registratie.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.SportlinkExtensieRollen'))
BEGIN
    CREATE TABLE [dbo].[SportlinkExtensieRollen] (
        [RolNaam]              NVARCHAR(50)   NOT NULL,
        [LaatstGekoppeldDoor]  NVARCHAR(200)  NULL,
        [LaatstGekoppeldOp]    DATETIME2      NULL,
        [SportlinkAccountNaam] NVARCHAR(200)  NULL,
        [ClubCode]             NVARCHAR(20)   NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        -- Samengestelde sleutel: dit schema draait altijd met minstens twee clubs (echte club +
        -- AllStars FC-demo), en elke club registreert zijn eigen koppeling voor dezelfde rolnaam.
        CONSTRAINT [PK_SportlinkExtensieRollen] PRIMARY KEY CLUSTERED ([RolNaam] ASC, [ClubCode] ASC)
    );
END
GO

-- #990: encrypted authentication state for Sportlink automatic login. The deploy pipeline runs
-- this script rather than publishing the DACPAC, so keep the idempotent table definition here too.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.SportlinkAutoLogin'))
BEGIN
    CREATE TABLE [dbo].[SportlinkAutoLogin] (
        [ClubCode]             NVARCHAR(20)  NOT NULL,
        [RolNaam]              NVARCHAR(50)  NOT NULL,
        [CredentialsEncrypted] NVARCHAR(MAX) NULL,
        [RefreshEncrypted]     NVARCHAR(MAX) NULL,
        [LastLoginUtc]         DATETIME2(7)  NULL,
        [RetryAfterUtc]        DATETIME2(7)  NULL,
        [LastError]            NVARCHAR(64)  NULL,
        [FailureCount]         INT           NOT NULL CONSTRAINT [DF_SportlinkAutoLogin_FailureCount] DEFAULT (0),
        CONSTRAINT [PK_SportlinkAutoLogin] PRIMARY KEY CLUSTERED ([ClubCode] ASC, [RolNaam] ASC)
    );
END
GO

-- #1341: RolFeatureInstellingen — per-club, per-rol instelbare zichtbaarheid van Sportlink-acties
-- (kleedkamers/scheidsrechter/veld). Generiek opgezet, niet beperkt tot deze drie acties. Geen rij
-- voor een combinatie betekent UITGESCHAKELD (fail-closed); 'admin' komt hier nooit in voor.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.RolFeatureInstellingen'))
BEGIN
    CREATE TABLE [dbo].[RolFeatureInstellingen] (
        [ClubCode]   NVARCHAR(20)  NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        [RolNaam]    NVARCHAR(50)  NOT NULL,
        [FeatureKey] NVARCHAR(100) NOT NULL,
        [Enabled]    BIT           NOT NULL DEFAULT 0,
        CONSTRAINT [PK_RolFeatureInstellingen] PRIMARY KEY CLUSTERED ([ClubCode] ASC, [RolNaam] ASC, [FeatureKey] ASC)
    );
END
GO

-- #991/#998: SportlinkMutationAudit — eigen audit-trail voor Sportlink Web Extension-mutaties
-- (epic #986). Sportlink's eigen log groepeert alleen per gekoppeld serviceaccount, niet per
-- individuele webapp-gebruiker — deze tabel is de enige plek waar te herleiden is wélke ingelogde
-- webapp-gebruiker een specifieke Sportlink-mutatie heeft getriggerd. Nog niet aangesloten op een
-- schrijvend endpoint (dat volgt vanaf #992).
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.SportlinkMutationAudit'))
BEGIN
    CREATE TABLE [dbo].[SportlinkMutationAudit] (
        [Id]                      BIGINT IDENTITY(1,1) NOT NULL,
        [ClubCode]                NVARCHAR(20)  NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        [FunctioneleRol]          NVARCHAR(50)  NOT NULL,
        [TriggerdDoor]            NVARCHAR(200) NOT NULL,
        [PublicMatchId]           NVARCHAR(50)  NOT NULL,
        [Actie]                   NVARCHAR(100) NOT NULL,
        [WaardeVoor]              NVARCHAR(MAX) NULL,
        [WaardeNa]                NVARCHAR(MAX) NULL,
        [Resultaat]               NVARCHAR(20)  NOT NULL CONSTRAINT [DF_SportlinkMutationAudit_Resultaat] DEFAULT ('Pending'),
        [FoutmeldingSamenvatting] NVARCHAR(500) NULL,
        [CorrelationId]           NVARCHAR(50)  NULL,
        [Tijdstip]                DATETIME2     NOT NULL CONSTRAINT [DF_SportlinkMutationAudit_Tijdstip] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_SportlinkMutationAudit] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
    CREATE NONCLUSTERED INDEX [IX_SportlinkMutationAudit_ClubCode_Tijdstip] ON [dbo].[SportlinkMutationAudit] ([ClubCode], [Tijdstip] DESC);
    CREATE NONCLUSTERED INDEX [IX_SportlinkMutationAudit_PublicMatchId] ON [dbo].[SportlinkMutationAudit] ([PublicMatchId]);
END
GO

-- ============================================================================================
-- #1266: pariteit met de Postgres-tier herstellen.
--
-- Beide tiers zijn gelijkwaardig. Epic #986 is na de basisimplementatie alleen op de Postgres-tier
-- doorontwikkeld, omdat de premisse "de SQL Server-tier is rollback-only" (#1020) als norm werd
-- gebruikt zonder ooit als architectuurbesluit te zijn voorgelegd. Die premisse is ingetrokken.
--
-- De drie bestaande pariteitsguards keken maar één kant op — staat elk SQL Server-object ook in
-- Postgres — dus niets merkte op dat de omgekeerde richting achterliep.
-- ============================================================================================

-- #1266 (Postgres-migratie 016): AppSettings.SportlinkDryRun.
-- Standaard AAN: een club die de extensie nog niet bewust heeft ingericht mag nooit per ongeluk
-- echt naar Sportlink schrijven. Een club die de extensie al aan heeft staan, houdt zijn huidige
-- gedrag — zelfde afweging als in de Postgres-migratie.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'SportlinkDryRun')
BEGIN
    ALTER TABLE [dbo].[AppSettings] ADD [SportlinkDryRun] BIT NOT NULL CONSTRAINT [DF_AppSettings_SportlinkDryRun] DEFAULT (1);
    PRINT 'AppSettings.SportlinkDryRun toegevoegd (standaard 1 = dry-run aan).';
END
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'SportlinkDryRun')
   AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'SportlinkExtensionEnabled')
BEGIN
    -- Alleen bij de allereerste toevoeging zinvol; daarna is de kolom door de beheerder gezet.
    IF NOT EXISTS (SELECT 1 FROM [dbo].[AppSettings] WHERE [SportlinkDryRun] = 0)
        UPDATE [dbo].[AppSettings] SET [SportlinkDryRun] = 0 WHERE [SportlinkExtensionEnabled] = 1;
END
GO

-- #1266: GEEN primaire sleutel op dbo.AppSettings.ClubCode, en dat is bewust.
--
-- Postgres-migratie 025 (#1218) voegde daar een primaire sleutel toe omdat public.appsettings
-- helemaal geen constraint had: twee rijen met dezelfde clubcode waren mogelijk, en de applicatie
-- leest instellingen met LIMIT 1 — dus stilzwijgend de verkeerde configuratie.
--
-- Op deze tier bestaat dat gat niet. UQ_AppSettings_ClubCode dwingt dezelfde uniciteit al af sinds
-- #324 (zie verderop in dit bestand). Geverifieerd tegen een draaiende SQL Server-container bij
-- #1266: de constraint was aanwezig vóór enige wijziging uit dat issue. Een primaire sleutel
-- toevoegen zou alleen een tweede index op dezelfde kolom opleveren.

-- #1266 (Postgres-migraties 014 + 018): SportlinkPublicMatchIdCache.
-- Bewaart het resultaat van de reverse-lookup (#987/#1016). Sportlinks MatchProgramOverview matcht
-- op ExternalMatchId en is traag (12+ s) en niet club-gescoped; zonder cache zou elke wedstrijdactie
-- die lookup opnieuw doen.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.SportlinkPublicMatchIdCache'))
BEGIN
    CREATE TABLE [dbo].[SportlinkPublicMatchIdCache] (
        [Wedstrijdcode] BIGINT       NOT NULL,
        [ClubCode]      NVARCHAR(20) NOT NULL,
        [PublicMatchId] NVARCHAR(50) NOT NULL,
        [OpgehaaldOp]   DATETIME2    NOT NULL CONSTRAINT [DF_SportlinkPublicMatchIdCache_OpgehaaldOp] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_SportlinkPublicMatchIdCache] PRIMARY KEY CLUSTERED ([Wedstrijdcode] ASC, [ClubCode] ASC)
    );
    -- Twee query's filteren op ClubCode zonder Wedstrijdcode en kunnen de primaire sleutel dus niet
    -- gebruiken (bevinding A1 uit de review in #1122, Postgres-migratie 018).
    CREATE NONCLUSTERED INDEX [IX_SportlinkPublicMatchIdCache_ClubCode_OpgehaaldOp] ON [dbo].[SportlinkPublicMatchIdCache] ([ClubCode], [OpgehaaldOp] DESC);
    CREATE NONCLUSTERED INDEX [IX_SportlinkPublicMatchIdCache_ClubCode_PublicMatchId] ON [dbo].[SportlinkPublicMatchIdCache] ([ClubCode], [PublicMatchId]);
    PRINT 'dbo.SportlinkPublicMatchIdCache aangemaakt.';
END
GO

-- Only the new unique day+number lookup writes this witness. Existing and legacy-written mappings
-- remain NULL or become mismatched if a legacy writer changes PublicMatchId.
IF OBJECT_ID('dbo.SportlinkPublicMatchIdCache', 'U') IS NOT NULL
   AND COL_LENGTH('dbo.SportlinkPublicMatchIdCache', 'VerifiedPublicMatchId') IS NULL
BEGIN
    ALTER TABLE [dbo].[SportlinkPublicMatchIdCache] ADD [VerifiedPublicMatchId] NVARCHAR(50) NULL;
END
GO

-- #1266 (Postgres-migratie 016): SportlinkContractCheck.
-- Resultaat van de dagelijkse contract-check: een read-call die de vorm van de Sportlink
-- Match-respons controleert, zodat een stille Sportlink-release ons niet pas via een mislukte
-- mutatie bereikt. Bewust GEEN hergebruik van dbo.SportlinkMutationAudit — die tabel betekent
-- "een rij per mutatiepoging", en een contract-check is geen mutatie.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.SportlinkContractCheck'))
BEGIN
    CREATE TABLE [dbo].[SportlinkContractCheck] (
        [Id]                      BIGINT IDENTITY(1,1) NOT NULL,
        [ClubCode]                NVARCHAR(20)  NOT NULL,
        [RolNaam]                 NVARCHAR(50)  NOT NULL,
        [UitgevoerdOp]            DATETIME2     NOT NULL CONSTRAINT [DF_SportlinkContractCheck_UitgevoerdOp] DEFAULT (GETUTCDATE()),
        [IsOk]                    BIT           NOT NULL,
        [HttpStatus]              INT           NULL,
        [AfwijkendeVelden]        NVARCHAR(MAX) NULL,
        [FoutmeldingSamenvatting] NVARCHAR(500) NULL,
        CONSTRAINT [PK_SportlinkContractCheck] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
    CREATE NONCLUSTERED INDEX [IX_SportlinkContractCheck_ClubCode_UitgevoerdOp] ON [dbo].[SportlinkContractCheck] ([ClubCode], [UitgevoerdOp] DESC);
    PRINT 'dbo.SportlinkContractCheck aangemaakt.';
END
GO

-- v2 — #62: TeamVoorkeurTijden
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.TeamVoorkeurTijden'))
BEGIN
    CREATE TABLE [dbo].[TeamVoorkeurTijden] (
        [Id]            INT IDENTITY(1,1) NOT NULL,
        [TeamNaam]      NVARCHAR(100) NOT NULL,
        [DagVanWeek]    INT NOT NULL,           -- 6=zaterdag, 7=zondag, 1-5=doordeweeks
        [VoorkeurTijd]  TIME NOT NULL,
        [Prioriteit]    INT NOT NULL CONSTRAINT [DF_TeamVoorkeurTijden_Prioriteit] DEFAULT 5,
        [Actief]        BIT NOT NULL CONSTRAINT [DF_TeamVoorkeurTijden_Actief] DEFAULT 1,
        [ClubCode]      NVARCHAR(20) NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        [mta_inserted]  DATETIME2 NOT NULL CONSTRAINT [DF_TeamVoorkeurTijden_Inserted] DEFAULT GETUTCDATE(),
        [mta_modified]  DATETIME2 NOT NULL CONSTRAINT [DF_TeamVoorkeurTijden_Modified] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_TeamVoorkeurTijden] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END
GO
-- #501: Verwijder club-specifieke ClubCode-default uit TeamVoorkeurTijden.ClubCode
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_TeamVoorkeurTijden_ClubCode')
    ALTER TABLE [dbo].[TeamVoorkeurTijden] DROP CONSTRAINT [DF_TeamVoorkeurTijden_ClubCode];
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_TeamVoorkeurTijden_ClubCode')
    ALTER TABLE [dbo].[TeamVoorkeurTijden] ADD CONSTRAINT [CK_TeamVoorkeurTijden_ClubCode] CHECK (LEN([ClubCode]) > 0);
GO

-- #679: VeldTraining — terugkerende trainingsbezetting per veld per weekdag, vrij per club
-- instelbaar. Aparte tabel naast VeldBeschikbaarheid: beschikbaarheid is een venster, training
-- is een bezetter (zie #581 voor de onderbouwing).
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.VeldTraining'))
BEGIN
    CREATE TABLE [dbo].[VeldTraining] (
        [Id]           INT IDENTITY(1,1) NOT NULL,
        [VeldNummer]   INT NOT NULL,
        [DagVanWeek]   INT NOT NULL,
        [VanTijd]      TIME NOT NULL,
        [TotTijd]      TIME NOT NULL,
        [Omschrijving] NVARCHAR(100) NULL,
        [Actief]       BIT NOT NULL CONSTRAINT [DF_VeldTraining_Actief] DEFAULT 1,
        [ClubCode]     NVARCHAR(20) NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        CONSTRAINT [PK_VeldTraining] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_VeldTraining_Velden] FOREIGN KEY ([VeldNummer]) REFERENCES [dbo].[Velden]([VeldNummer])
    );
END
GO

-- v2 — UitgeslotenEmailAdressen: expliciete uitsluitingslijst voor email-verwerking
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.UitgeslotenEmailAdressen'))
BEGIN
    CREATE TABLE [dbo].[UitgeslotenEmailAdressen] (
        [Id]           INT IDENTITY(1,1) NOT NULL,
        [EmailAdres]   NVARCHAR(200) NOT NULL,
        [Omschrijving] NVARCHAR(500) NULL,
        [Actief]       BIT NOT NULL CONSTRAINT [DF_UitgeslotenEmailAdressen_Actief]    DEFAULT 1,
        [ClubCode]     NVARCHAR(20) NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        [mta_inserted] DATETIME2 NOT NULL CONSTRAINT [DF_UitgeslotenEmailAdressen_Inserted] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_UitgeslotenEmailAdressen] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [UQ_UitgeslotenEmailAdressen_Adres] UNIQUE ([EmailAdres], [ClubCode])
    );
END
GO
-- #501: Verwijder club-specifieke ClubCode-default uit UitgeslotenEmailAdressen.ClubCode
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_UitgeslotenEmailAdressen_ClubCode')
    ALTER TABLE [dbo].[UitgeslotenEmailAdressen] DROP CONSTRAINT [DF_UitgeslotenEmailAdressen_ClubCode];
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_UitgeslotenEmailAdressen_ClubCode')
    ALTER TABLE [dbo].[UitgeslotenEmailAdressen] ADD CONSTRAINT [CK_UitgeslotenEmailAdressen_ClubCode] CHECK (LEN([ClubCode]) > 0);
GO

-- v2 — #119: ClubCode toevoegen aan planner.EmailVerwerking (multi-club isolatie email-log)
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.EmailVerwerking') AND name = 'ClubCode')
    ALTER TABLE [planner].[EmailVerwerking] ADD [ClubCode] NVARCHAR(20) NOT NULL CONSTRAINT [DF_EmailVerwerking_ClubCode] DEFAULT 'CLUB'; -- neutrale placeholder, constraint wordt bij #242 gedropt
GO

-- #242: Verwijder de placeholder-DEFAULT uit EmailVerwerking.ClubCode
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_EmailVerwerking_ClubCode')
    ALTER TABLE [planner].[EmailVerwerking] DROP CONSTRAINT [DF_EmailVerwerking_ClubCode];
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_EmailVerwerking_ClubCode')
    ALTER TABLE [planner].[EmailVerwerking] ADD CONSTRAINT [CK_EmailVerwerking_ClubCode] CHECK (LEN([ClubCode]) > 0);
GO

-- #1674: index voor de opzoekingen per conversatie (antwoordlimiet en replydetectie filteren op
-- ClubCode + ConversationId). Additief en niet-uniek; staat ná het toevoegen van ClubCode zodat ook
-- een database van vóór #119 hem krijgt. Postgres-tegenhanger: migratie 041_emailverwerking_conversatie_index.sql.
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.EmailVerwerking') AND name = 'ClubCode')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = 'IX_EmailVerwerking_Club_Conversatie'
                     AND object_id = OBJECT_ID('planner.EmailVerwerking'))
    CREATE NONCLUSTERED INDEX [IX_EmailVerwerking_Club_Conversatie]
        ON [planner].[EmailVerwerking] ([ClubCode], [ConversationId]);
GO

-- avg schema + avg.Teambegeleiding (AVG/GDPR persoonsgegevens teambegeleiders)
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'avg')
    EXEC('CREATE SCHEMA [avg]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('avg.Teambegeleiding'))
BEGIN
    CREATE TABLE [avg].[Teambegeleiding] (
        [Id]                     INT            IDENTITY (1, 1) NOT NULL,
        [Team]                   NVARCHAR (100) NULL,
        [LeeftijdscategorieTeam] NVARCHAR (50)  NULL,
        [Teamrol]                NVARCHAR (100) NULL,
        [Naam]                   NVARCHAR (300) NULL,
        [Emailadres]             NVARCHAR (200) NULL,
        [Telefoonnummer]         NVARCHAR (50)  NULL,
        [mta_imported]           DATETIME       CONSTRAINT [DF_avg_Teambegeleiding_mta_imported] DEFAULT (GETUTCDATE()) NOT NULL,
        [ClubCode]               NVARCHAR (20)  NOT NULL CONSTRAINT [DF_avg_Teambegeleiding_ClubCode] DEFAULT '',
        CONSTRAINT [PK_avg_Teambegeleiding] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END
GO
-- ClubCode toevoegen aan bestaande avg.Teambegeleiding installaties (idempotent)
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('avg.Teambegeleiding') AND name = 'ClubCode')
    ALTER TABLE [avg].[Teambegeleiding] ADD [ClubCode] NVARCHAR(20) NOT NULL CONSTRAINT [DF_avg_Teambegeleiding_ClubCode] DEFAULT '';
GO

-- ============================================================
-- #291: ontbrekende categorieën (JO6 = 40 min; ontbrekende MO-categorieën = equivalent JO)
-- Idempotent: MERGE voor ontbrekende rijen.
-- De seniorencorrectie van #291 (105 → 115, inclusief 10 minuten buffer) is vervallen door #1962
-- (WZ-ADR-014): het totaal bevat geen buffer meer en wordt onderaan dit script herberekend.
-- ============================================================

-- Ontbrekende categorieën aanvullen.
--
-- #738: geeft nu [ClubCode] expliciet mee. De kolom is NOT NULL en de default-constraint wordt
-- eerder in dit script bewust gedropt (#435/#598), dus zonder ClubCode faalde deze MERGE in
-- productie met "Cannot insert the value NULL into column 'ClubCode'". Gevolg: JO6 en alle
-- MO-categorieën ontbraken daar, waardoor elke opzoeking van wedstrijdduur of standaard
-- voorkeurstijd voor die categorieën niets vond.
--
-- Gescoped op de clubs die al speeltijden hebben, niet op alle clubs in dbo.AppSettings: de
-- democlub krijgt zijn volledige set verderop in dit script als kopie van de primaire club, en
-- die kopie wordt overgeslagen zodra er al één rij voor die club bestaat. Zou deze MERGE de
-- democlub alvast een paar categorieën geven, dan bleef de rest van die set daar ontbreken.
MERGE [dbo].[Speeltijden] AS target
USING (
    SELECT v.[Leeftijd], v.[Veldafmeting], v.[WedstrijdTotaal], v.[WedstrijdHelft], v.[WedstrijdRust],
           c.[ClubCode]
    FROM (VALUES
        ('JO6',  0.25, 40,  15, 10),
        ('MO7',  0.25, 50,  20, 10),
        ('MO8',  0.25, 50,  20, 10),
        ('MO9',  0.25, 50,  20, 10),
        ('MO10', 0.25, 65,  25, 15),
        ('MO11', 0.50, 75,  30, 15),
        ('MO12', 0.50, 75,  30, 15),
        ('MO14', 1.00, 85,  35, 15),
        ('MO16', 1.00, 95,  40, 15),
        ('MO18', 1.00, 105, 45, 15),
        ('MO23', 1.00, 105, 45, 15)
    ) AS v([Leeftijd], [Veldafmeting], [WedstrijdTotaal], [WedstrijdHelft], [WedstrijdRust])
    CROSS JOIN (SELECT DISTINCT [ClubCode] FROM [dbo].[Speeltijden]) AS c
) AS src ([Leeftijd], [Veldafmeting], [WedstrijdTotaal], [WedstrijdHelft], [WedstrijdRust], [ClubCode])
ON  target.[Leeftijd] = src.[Leeftijd]
AND target.[ClubCode] = src.[ClubCode]
WHEN NOT MATCHED THEN
    INSERT ([Leeftijd], [Veldafmeting], [WedstrijdTotaal], [WedstrijdHelft], [WedstrijdRust], [ClubCode])
    VALUES (src.[Leeftijd], src.[Veldafmeting], src.[WedstrijdTotaal], src.[WedstrijdHelft], src.[WedstrijdRust], src.[ClubCode]);
GO

-- ============================================================
-- #323: Email feedback loop — IsReplyOpOnsAntwoord, ReplyOpVerwerkingId
--       en planner.ClassificatieCorrectie tabel
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.EmailVerwerking') AND name = 'IsReplyOpOnsAntwoord')
    ALTER TABLE [planner].[EmailVerwerking] ADD [IsReplyOpOnsAntwoord] BIT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.EmailVerwerking') AND name = 'ReplyOpVerwerkingId')
    ALTER TABLE [planner].[EmailVerwerking] ADD [ReplyOpVerwerkingId] INT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('planner.ClassificatieCorrectie'))
BEGIN
    CREATE TABLE [planner].[ClassificatieCorrectie] (
        [Id]                        INT             IDENTITY(1,1)   NOT NULL,
        [OrigineleVerwerkingId]     INT                             NOT NULL,
        [CorrectionVerwerkingId]    INT                             NOT NULL,
        [OrigineelVerzoekType]      NVARCHAR(50)                    NOT NULL,
        [AfgeleidJuistType]         NVARCHAR(50)                    NULL,
        [OrigineleSamenvatting]     NVARCHAR(500)                   NULL,
        [CorrectieSamenvatting]     NVARCHAR(500)                   NULL,
        [IsGevalideerd]             BIT             NOT NULL CONSTRAINT [DF_ClassificatieCorrectie_IsGevalideerd] DEFAULT 0,
        [IsAfgewezen]               BIT             NOT NULL CONSTRAINT [DF_ClassificatieCorrectie_IsAfgewezen] DEFAULT 0,
        [ClubCode]                  NVARCHAR(20)                    NOT NULL,
        [mta_inserted]              DATETIME        NOT NULL CONSTRAINT [DF_ClassificatieCorrectie_Ins] DEFAULT GETUTCDATE(),
        [mta_modified]              DATETIME        NOT NULL CONSTRAINT [DF_ClassificatieCorrectie_Mod] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_ClassificatieCorrectie] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_ClassificatieCorrectie_Origineel] FOREIGN KEY ([OrigineleVerwerkingId]) REFERENCES [planner].[EmailVerwerking]([Id]),
        CONSTRAINT [FK_ClassificatieCorrectie_Correctie] FOREIGN KEY ([CorrectionVerwerkingId]) REFERENCES [planner].[EmailVerwerking]([Id])
    );
END
GO

-- ============================================================
-- #1568 deel C: leren vanuit de trace — planner.ClassificatieCorrectie krijgt herkomst en audit, en de wachtrij
-- planner.OnbekendeTeamTekst ontstaat. Postgres-tegenhanger: Database.Postgres/migrations/039_leren_van_de_trace.sql;
-- bronbestanden: Database/planner/Tables/ClassificatieCorrectie.sql en OnbekendeTeamTekst.sql.
--
-- Dit blok staat BEWUST hier, direct na het aanmaken van de tabel en vóór de CREATE OR ALTER-procedures verderop:
-- sp_CleanupClassificatieCorrectie/sp_CleanupEmailVerwerking verwijzen naar [Herkomst], en een verwijzing naar een
-- kolom van een bestaande tabel (anders dan een ontbrekende tabel) valideert SQL Server wél bij het aanmaken.
--
-- Een admin-leermoment heeft geen reply-paar: beide verwerkings-id's worden nullable. De CHECK dwingt ze af voor
-- herkomst 'Reply'. UQ_ClassificatieCorrectie_Paar wordt een gefilterde unique index, want SQL Server telt NULL's
-- bij een UNIQUE-constraint als gelijk en twee admin-leermomenten zouden elkaar blokkeren.
-- ============================================================
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH('planner.ClassificatieCorrectie', 'Herkomst') IS NULL
    ALTER TABLE [planner].[ClassificatieCorrectie] ADD
        [Herkomst]             NVARCHAR(10)  NOT NULL CONSTRAINT [DF_ClassificatieCorrectie_Herkomst] DEFAULT N'Reply',
        [AangemaaktDoor]       NVARCHAR(64)  NULL,
        [AangemaaktDoorNaam]   NVARCHAR(100) NULL,
        [AangemaaktOp]         DATETIME2     NULL,
        [HerkomstVerwerkingId] INT           NULL;
GO
IF EXISTS (SELECT 1 FROM sys.key_constraints
           WHERE name = 'UQ_ClassificatieCorrectie_Paar' AND parent_object_id = OBJECT_ID('planner.ClassificatieCorrectie'))
    ALTER TABLE [planner].[ClassificatieCorrectie] DROP CONSTRAINT [UQ_ClassificatieCorrectie_Paar];
GO
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.ClassificatieCorrectie')
           AND name = 'OrigineleVerwerkingId' AND is_nullable = 0)
    ALTER TABLE [planner].[ClassificatieCorrectie] ALTER COLUMN [OrigineleVerwerkingId] INT NULL;
GO
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.ClassificatieCorrectie')
           AND name = 'CorrectionVerwerkingId' AND is_nullable = 0)
    ALTER TABLE [planner].[ClassificatieCorrectie] ALTER COLUMN [CorrectionVerwerkingId] INT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE name = 'CK_ClassificatieCorrectie_Herkomst' AND parent_object_id = OBJECT_ID('planner.ClassificatieCorrectie'))
    ALTER TABLE [planner].[ClassificatieCorrectie]
        ADD CONSTRAINT [CK_ClassificatieCorrectie_Herkomst] CHECK ([Herkomst] IN (N'Reply', N'Admin'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE name = 'CK_ClassificatieCorrectie_ReplyPaar' AND parent_object_id = OBJECT_ID('planner.ClassificatieCorrectie'))
    ALTER TABLE [planner].[ClassificatieCorrectie]
        ADD CONSTRAINT [CK_ClassificatieCorrectie_ReplyPaar]
        CHECK ([Herkomst] <> N'Reply' OR ([OrigineleVerwerkingId] IS NOT NULL AND [CorrectionVerwerkingId] IS NOT NULL));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = 'UX_ClassificatieCorrectie_Paar' AND object_id = OBJECT_ID('planner.ClassificatieCorrectie'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ClassificatieCorrectie_Paar]
        ON [planner].[ClassificatieCorrectie] ([OrigineleVerwerkingId], [CorrectionVerwerkingId])
        WHERE [OrigineleVerwerkingId] IS NOT NULL AND [CorrectionVerwerkingId] IS NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('planner.OnbekendeTeamTekst'))
BEGIN
    CREATE TABLE [planner].[OnbekendeTeamTekst] (
        [Id]                      INT            IDENTITY (1, 1) NOT NULL,
        [ClubCode]                NVARCHAR (20)  NOT NULL CONSTRAINT [CK_OnbekendeTeamTekst_ClubCode] CHECK (LEN([ClubCode]) > 0),
        [RuweTekstGenormaliseerd] NVARCHAR (200) NOT NULL,
        [VoorbeeldTekst]          NVARCHAR (80)  NOT NULL,
        [Aantal]                  INT            NOT NULL CONSTRAINT [DF_OnbekendeTeamTekst_Aantal] DEFAULT (1),
        [EerstGezien]             DATETIME2      NOT NULL CONSTRAINT [DF_OnbekendeTeamTekst_EerstGezien] DEFAULT (GETUTCDATE()),
        [LaatstGezien]            DATETIME2      NOT NULL CONSTRAINT [DF_OnbekendeTeamTekst_LaatstGezien] DEFAULT (GETUTCDATE()),
        [LaatsteVerwerkingId]     INT            NULL,
        [Status]                  NVARCHAR (12)  NOT NULL CONSTRAINT [DF_OnbekendeTeamTekst_Status] DEFAULT (N'open')
            CONSTRAINT [CK_OnbekendeTeamTekst_Status] CHECK ([Status] IN (N'open', N'afgehandeld', N'genegeerd')),
        CONSTRAINT [PK_OnbekendeTeamTekst] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [UQ_OnbekendeTeamTekst_Club_Sleutel] UNIQUE ([ClubCode], [RuweTekstGenormaliseerd])
    );
    CREATE NONCLUSTERED INDEX [IX_OnbekendeTeamTekst_Club_Status]
        ON [planner].[OnbekendeTeamTekst] ([ClubCode], [Status], [LaatstGezien] DESC);
END
GO

-- ============================================================
-- #324: AllStars FC — multi-club infrastructure
-- ============================================================
-- ClubCode kolom in his.* tabellen (idempotent).
--
-- #734: de his.*-tabellen worden niet door dit script aangemaakt maar dynamisch door de ETL
-- (sp_CreateTargetTableFromSource op basis van stg.*, die FunctionApp/CreateTable.cs vult bij de
-- eerste Sportlink-sync). Op een verse clubinstallatie bestaan ze dus nog niet, en dan sloeg de
-- `IF NOT EXISTS (sys.columns ...)`-guard juist aan — OBJECT_ID geeft NULL, dus de kolom "ontbreekt"
-- — waarna de ALTER faalde met "Cannot find the object his.teams". De tabelbestaanscheck moet er
-- dus vóór. Na de eerste sync voegt de volgende deploy de kolom alsnog toe.
IF OBJECT_ID('his.teams') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('his.teams') AND name = 'ClubCode')
    ALTER TABLE [his].[teams] ADD [ClubCode] NVARCHAR(20) NULL;
GO
IF OBJECT_ID('his.matches') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('his.matches') AND name = 'ClubCode')
    ALTER TABLE [his].[matches] ADD [ClubCode] NVARCHAR(20) NULL;
GO
IF OBJECT_ID('his.matchdetails') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('his.matchdetails') AND name = 'ClubCode')
    ALTER TABLE [his].[matchdetails] ADD [ClubCode] NVARCHAR(20) NULL;
GO

-- SyncEnabled kolom in dbo.AppSettings
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'SyncEnabled')
    ALTER TABLE [dbo].[AppSettings] ADD [SyncEnabled] BIT NOT NULL DEFAULT 1;
GO

-- #561: KnvbPdfBijlageIngeschakeld / KnvbStandaardRegio in dbo.AppSettings.
-- Deze twee kolommen stonden alleen in het DB-project. De deploy publiceert geen dacpac
-- (zie de schema-drift check in build.yml), dus zonder deze guard ontbreken ze in productie
-- en faalt GET /api/beheer/settings met "Invalid column name" — dat is de hele
-- Instellingen-pagina. De guard in build.yml controleert alleen tabellen, geen kolommen.
-- KnvbStandaardRegio blijft bewust NULL: zonder regio verandert het herplan-gedrag niet.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'KnvbPdfBijlageIngeschakeld')
    ALTER TABLE [dbo].[AppSettings] ADD [KnvbPdfBijlageIngeschakeld] BIT NOT NULL DEFAULT 1;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'KnvbStandaardRegio')
    ALTER TABLE [dbo].[AppSettings] ADD [KnvbStandaardRegio] NVARCHAR(20) NULL;
GO

-- #988: SportlinkExtensionEnabled kolom in dbo.AppSettings (Sportlink Web Extension, epic #986)
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'SportlinkExtensionEnabled')
    ALTER TABLE [dbo].[AppSettings] ADD [SportlinkExtensionEnabled] BIT NOT NULL DEFAULT 0;
GO

-- #1114: SportlinkMutationAuditBewaarDagen kolom in dbo.AppSettings (AVG art. 5 lid 1 sub e).
-- Bewaartermijn (dagen) voor dbo.SportlinkMutationAudit, gelezen door dbo.sp_CleanupSportlinkMutationAudit
-- verderop in dit script. Default 365 is een gedocumenteerd uitgangspunt — zie
-- Database/dbo/System Stored Procedures/sp_CleanupSportlinkMutationAudit.sql.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'SportlinkMutationAuditBewaarDagen')
    ALTER TABLE [dbo].[AppSettings] ADD [SportlinkMutationAuditBewaarDagen] INT NOT NULL DEFAULT 365;
GO

-- UNIQUE constraint op ClubCode in dbo.AppSettings (slechts één rij per club)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'UQ_AppSettings_ClubCode')
    ALTER TABLE [dbo].[AppSettings] ADD CONSTRAINT [UQ_AppSettings_ClubCode] UNIQUE ([ClubCode]);
GO

-- ClubCode kolom in dbo.AppSettings (indien ontbreekt — pre-multi-club installaties)
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ClubCode')
BEGIN
    ALTER TABLE [dbo].[AppSettings] ADD [ClubCode] NVARCHAR(20) NOT NULL DEFAULT 'CLUB';
END
GO

-- Bestaande his.* rijen koppelen aan de primaire club (eenmalig).
-- #734: dynamische SQL met een tabelbestaanscheck ervoor. Op een verse installatie bestaan de
-- his.*-tabellen nog niet (zie de toelichting bij de ClubCode-guards hierboven) en faalde deze
-- batch op naam-binding — dat is dezelfde valkuil als #564: SQL Server bindt tabelnamen bij
-- batch-compilatie, dus een `IF OBJECT_ID(...) IS NOT NULL` in dezelfde batch helpt niet.
IF OBJECT_ID('his.teams') IS NOT NULL
    EXEC('UPDATE [his].[teams] SET [ClubCode] = (SELECT TOP 1 [ClubCode] FROM [dbo].[AppSettings] WHERE [SyncEnabled] = 1) WHERE [ClubCode] IS NULL');
GO
IF OBJECT_ID('his.matches') IS NOT NULL
    EXEC('UPDATE [his].[matches] SET [ClubCode] = (SELECT TOP 1 [ClubCode] FROM [dbo].[AppSettings] WHERE [SyncEnabled] = 1) WHERE [ClubCode] IS NULL');
GO
IF OBJECT_ID('his.matchdetails') IS NOT NULL
    EXEC('UPDATE [his].[matchdetails] SET [ClubCode] = (SELECT TOP 1 [ClubCode] FROM [dbo].[AppSettings] WHERE [SyncEnabled] = 1) WHERE [ClubCode] IS NULL');
GO

-- AllStars FC demo-club seed (idempotent)
IF NOT EXISTS (SELECT 1 FROM [dbo].[AppSettings] WHERE [ClubCode] = 'ALLSTARS')
BEGIN
    INSERT INTO [dbo].[AppSettings]
        ([ClubName], [ClubCode], [SportlinkApiUrl], [SportlinkClientId], [SeasonStartMonth],
         [FetchSchedule], [SyncEnabled])
    VALUES
        ('AllStars FC', 'ALLSTARS', 'https://data.sportlink.com', 'ALLSTARS_NO_SYNC', 8,
         '0 0 4 * * *', 0);
END
GO

-- ============================================================
-- #325: Club-thema — ThemeColor* kolommen in dbo.AppSettings
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ThemeColorPrimary')
    ALTER TABLE [dbo].[AppSettings] ADD [ThemeColorPrimary] NVARCHAR(7) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ThemeColorSecondary')
    ALTER TABLE [dbo].[AppSettings] ADD [ThemeColorSecondary] NVARCHAR(7) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ThemeColorAccent')
    ALTER TABLE [dbo].[AppSettings] ADD [ThemeColorAccent] NVARCHAR(7) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ThemeColorTextOnPrimary')
    ALTER TABLE [dbo].[AppSettings] ADD [ThemeColorTextOnPrimary] NVARCHAR(7) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ThemeClubWebsiteUrl')
    ALTER TABLE [dbo].[AppSettings] ADD [ThemeClubWebsiteUrl] NVARCHAR(300) NULL;
GO

-- ============================================================
-- #1254 (epic #1249): volledig kleurenpalet per modus, als JSON
-- Bewust geen kolom per kleur — het aantal kleuren groeit nog. De vier platte ThemeColor*-kolommen
-- hierboven blijven de terugval voor clubs zonder licht/donker-set, dus dit is additief.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ThemeColorsLightJson')
    ALTER TABLE [dbo].[AppSettings] ADD [ThemeColorsLightJson] NVARCHAR(MAX) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ThemeColorsDarkJson')
    ALTER TABLE [dbo].[AppSettings] ADD [ThemeColorsDarkJson] NVARCHAR(MAX) NULL;
GO

-- v2 — #84: EmailTemplateInstellingen
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.EmailTemplateInstellingen'))
BEGIN
    CREATE TABLE [dbo].[EmailTemplateInstellingen] (
        [Id]            INT IDENTITY(1,1) NOT NULL,
        [TemplateKey]   NVARCHAR(100) NOT NULL,
        [Onderwerp]     NVARCHAR(500) NOT NULL,
        [BodyTemplate]  NVARCHAR(MAX) NOT NULL,
        [Actief]        BIT NOT NULL CONSTRAINT [DF_EmailTemplateInstellingen_Actief] DEFAULT 1,
        [ClubCode]      NVARCHAR(20) NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        [mta_inserted]  DATETIME2 NOT NULL CONSTRAINT [DF_EmailTemplateInstellingen_Inserted] DEFAULT GETUTCDATE(),
        [mta_modified]  DATETIME2 NOT NULL CONSTRAINT [DF_EmailTemplateInstellingen_Modified] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_EmailTemplateInstellingen] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [UQ_EmailTemplateInstellingen_Key] UNIQUE ([TemplateKey], [ClubCode])
    );
END
GO

-- #911: twee demo-sjablonen voor AllStars FC.
--
-- Zonder deze rijen geeft GET /api/beheer/templates op een verse database een lege lijst, op BEIDE
-- tiers: het endpoint leest uitsluitend de tabel en voegt geen standaardteksten uit code toe. De
-- zelftest kon daardoor twee heel verschillende situaties niet uit elkaar houden, want ze zien er
-- allebei uit als '[]': "de seed levert terecht niets" en "de sjabloonquery valt stil door een
-- kolom-/casingfout". Zie issue #911.
--
-- De teksten zijn letterlijk de hardcoded standaarden uit BlazorAdmin/Pages/EmailTemplates.razor
-- (OnTemplateKeyChange), zodat de demodata toont wat een beheerder bij 'Terugzetten naar standaard'
-- ook krijgt — niet een derde, afwijkende variant.
--
-- AVG: geen persoonsgegevens; uitsluitend sjabloontekst met {{placeholders}}, alleen voor ClubCode
-- 'ALLSTARS'. Idempotent per sleutel, zodat een club die er zelf een aanpast niet overschreven wordt.
IF EXISTS (SELECT 1 FROM [dbo].[AppSettings] WHERE [ClubCode] = 'ALLSTARS')
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [dbo].[EmailTemplateInstellingen] WHERE [ClubCode] = 'ALLSTARS' AND [TemplateKey] = 'bevestiging')
        INSERT INTO [dbo].[EmailTemplateInstellingen] ([TemplateKey], [Onderwerp], [BodyTemplate], [Actief], [ClubCode])
        VALUES ('bevestiging',
                'Bevestiging wedstrijd {{datum}} — {{team}} vs {{tegenstander}}',
                -- CHAR(10) zonder CHAR(13): de standaardteksten in BlazorAdmin gebruiken '\n', en
                -- de Postgres-tegenhanger (migratie 010) doet hetzelfde. CRLF hier zou de twee
                -- tiers ongelijke bodyteksten geven — precies de asymmetrie die #911 wegneemt.
                'Beste {{aanhef}},' + CHAR(10) + CHAR(10)
                + 'Hierbij bevestigen wij de wedstrijd op {{datum}} om {{aanvangstijd}}.' + CHAR(10) + CHAR(10)
                + 'Thuisteam: {{team}}' + CHAR(10) + 'Tegenstander: {{tegenstander}}' + CHAR(10) + CHAR(10)
                + 'Tot dan!',
                1, 'ALLSTARS');

    IF NOT EXISTS (SELECT 1 FROM [dbo].[EmailTemplateInstellingen] WHERE [ClubCode] = 'ALLSTARS' AND [TemplateKey] = 'buiten_scope')
        INSERT INTO [dbo].[EmailTemplateInstellingen] ([TemplateKey], [Onderwerp], [BodyTemplate], [Actief], [ClubCode])
        VALUES ('buiten_scope',
                'Uw bericht ontvangen',
                'Beste {{voornaam}},' + CHAR(10) + CHAR(10)
                + 'Bedankt voor uw bericht. Uw vraag valt buiten het bereik van de automatische verwerking. '
                + 'Neem contact op met de club voor verdere hulp.',
                1, 'ALLSTARS');
END
GO

-- ============================================================
-- #365: veld_subpositie — ALLSTARS testdata veldsplitsing
-- Slaat het velddeel op (A, B, A1, A2, B1, B2) zodat de planner
-- deelvelden correct visualiseert voor leeftijden met Veldafmeting < 1.00
-- ============================================================
-- #734: tabelbestaanscheck vóór de kolomcheck — his.matches bestaat pas na de eerste sync.
IF OBJECT_ID('his.matches') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('his.matches') AND name = 'veld_subpositie')
    ALTER TABLE [his].[matches] ADD [veld_subpositie] NVARCHAR(5) NULL;
GO

-- ============================================================
-- #428: ClubCode in planner.GeplandeWedstrijden + unique constraint
-- ============================================================
-- Deze migratie was permanent gebroken: SQL Server compileert een batch volledig vóór uitvoering,
-- dus de UPDATE en ALTER COLUMN die [ClubCode] noemen faalden op naam-binding (Msg 207/1911/1750)
-- terwijl de kolom in diezelfde batch nog moest worden toegevoegd. Omdat een batch die niet
-- compileert in zijn geheel niet draait, werd de kolom ook nooit aangemaakt — bij elke deploy
-- opnieuw. Opgelost door de DDL af te sluiten met GO en de DML in een aparte batch te zetten.
-- Ook verwijderd: ORDER BY [Id] — dbo.AppSettings heeft geen Id-kolom.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.GeplandeWedstrijden') AND name = 'ClubCode')
    ALTER TABLE [planner].[GeplandeWedstrijden] ADD [ClubCode] NVARCHAR(20) NULL;
GO

-- Backfill: koppel bestaande rijen aan de primaire club (de enige met SyncEnabled = 1).
-- SyncEnabled bestaat op dit punt zeker — het wordt hierboven toegevoegd.
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.GeplandeWedstrijden') AND name = 'ClubCode')
   AND EXISTS (SELECT 1 FROM [planner].[GeplandeWedstrijden] WHERE [ClubCode] IS NULL)
BEGIN
    UPDATE [planner].[GeplandeWedstrijden]
    SET [ClubCode] = (SELECT TOP 1 [ClubCode] FROM [dbo].[AppSettings] WHERE [SyncEnabled] = 1)
    WHERE [ClubCode] IS NULL;
END
GO

-- NOT NULL na backfill — alleen als er geen NULL's meer over zijn (anders faalt de ALTER)
IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID('planner.GeplandeWedstrijden')
             AND name = 'ClubCode' AND is_nullable = 1)
   AND NOT EXISTS (SELECT 1 FROM [planner].[GeplandeWedstrijden] WHERE [ClubCode] IS NULL)
    ALTER TABLE [planner].[GeplandeWedstrijden] ALTER COLUMN [ClubCode] NVARCHAR(20) NOT NULL;
GO

-- Update unique constraint om ClubCode op te nemen (drop + recreate, idempotent)
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('planner.GeplandeWedstrijden') AND name = 'UQ_GeplandeWedstrijden_Slot')
AND NOT EXISTS (
    SELECT 1 FROM sys.index_columns ic
    JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
    WHERE ic.object_id = OBJECT_ID('planner.GeplandeWedstrijden') AND ic.index_id =
        (SELECT index_id FROM sys.indexes WHERE object_id = OBJECT_ID('planner.GeplandeWedstrijden') AND name = 'UQ_GeplandeWedstrijden_Slot')
    AND c.name = 'ClubCode'
)
BEGIN
    ALTER TABLE [planner].[GeplandeWedstrijden] DROP CONSTRAINT [UQ_GeplandeWedstrijden_Slot];
    ALTER TABLE [planner].[GeplandeWedstrijden] ADD CONSTRAINT [UQ_GeplandeWedstrijden_Slot]
        UNIQUE ([ClubCode], [Datum], [AanvangsTijd], [VeldNummer], [VeldDeelGebruik]);
END
GO

-- ============================================================
-- #580 / #574: ClubCode en Wedstrijdcode in planner.AlleWedstrijdenOpVeld
--
-- De bezettingsquery filterde alleen op datum. In een database met productieclub +
-- ALLSTARS-demodata leverde dat clubvreemde bezetting op → onjuiste beschikbaarheid
-- en foutieve automatische "niet mogelijk"-antwoorden.
-- Herplan-exclusie gebruikte daarnaast een tekst-contains op de wedstrijdnaam; dat
-- matcht ook deelstrings (code 123 in 3123). Wedstrijdcode is nu een echte kolom.
--
-- his.matches.ClubCode is nullable (migratie 001): niet-gestempelde rijen horen bij de
-- primaire club — vandaar ISNULL(m.ClubCode, a.ClubCode). Zonder die tolerantie zouden
-- legacy-wedstrijden uit de bezetting vallen → onderschatte bezetting → dubbele boekingen.
--
-- CREATE OR ALTER is idempotent en houdt de definitie gelijk aan
-- Database/planner/Views/AlleWedstrijdenOpVeld.sql — houd beide synchroon.
--
-- ORDER BY [ClubCode] i.p.v. ORDER BY [Id]: dbo.AppSettings heeft geen Id-kolom, dus de
-- definitie in het DB-project compileerde niet (Msg 207) — zelfde valkuil als #564.
--
-- #719: veldkoppeling via OUTER APPLY i.p.v. RTRIM(LEFT(m.[veld], 6)). Die afkap registreerde een
-- wedstrijd op "veld 10" als bezetting op "veld 1" — veld 10 leek daardoor vrij, waarop er een tweede
-- wedstrijd op hetzelfde veld en tijdstip bij kon: een dubbele boeking. Een veldnaam langer dan zes
-- tekens ("hoofdveld") viel volledig uit de bezetting weg. De matching is nu gelijk aan
-- FunctionApp/Planner/VeldResolutie.cs en PlannerShared.ResolveVeld. VeldResolutieDriftTests bewaakt
-- dat deze kopie en die in het DB-project niet uit elkaar lopen — CI rolt alléén dit script uit.
-- ============================================================
-- #1814: ook matchdetails is nu een bron voor de duur; ontbreekt beide duurbronnen, dan is
-- EindTijd NULL en blokkeren de lezers planning expliciet.
-- #734: alleen aanmaken als de onderliggende tabellen bestaan. Op een verse clubinstallatie
-- bestaan de ETL-tabellen (his.*) nog niet — die worden pas bij de eerste Sportlink-sync
-- aangemaakt — en een CREATE VIEW faalt dan op naam-resolutie. Dynamische SQL stelt die
-- resolutie uit tot uitvoering, zodat de view eenvoudig wordt overgeslagen tot de sync is
-- gelopen. De volgende deploy maakt hem dan aan.
IF OBJECT_ID('his.matches') IS NOT NULL AND OBJECT_ID('his.matchdetails') IS NOT NULL
    EXEC(N'
CREATE OR ALTER VIEW [planner].[AlleWedstrijdenOpVeld]
AS
SELECT
    CAST(m.[kaledatum] AS DATE)                                                     AS Datum,
    CAST(m.[aanvangstijd] AS TIME)                                                  AS AanvangsTijd,
    CASE WHEN COALESCE(md.[Duration], 0) > 0 OR COALESCE(s.[WedstrijdTotaal], 0) > 0
        THEN DATEADD(MINUTE, CASE WHEN md.[Duration] > 0 THEN md.[Duration] + 15 ELSE s.[WedstrijdTotaal] END,
        CAST(CAST(m.[kaledatum] AS DATE) AS DATETIME) + CAST(m.[aanvangstijd] AS DATETIME))
        ELSE NULL END                        AS EindTijd,
    v.[VeldNummer],
    COALESCE(s.[Veldafmeting], 1.00)                                                AS VeldDeelGebruik,
    t.[leeftijdscategorie]                                                          AS LeeftijdsCategorie,
    m.[teamnaam]                                                                    AS TeamNaam,
    m.[wedstrijd]                                                                   AS Wedstrijd,
    v.[Subpositie]                                                                  AS VeldSubpositie,
    ''Competitie''                                                                    AS Bron,
    ISNULL(m.[ClubCode], a.[ClubCode])                                              AS ClubCode,
    CAST(m.[wedstrijdcode] AS BIGINT)                                               AS Wedstrijdcode
FROM [his].[matches] m
CROSS APPLY (SELECT TOP 1 [ClubCode], [Accommodatie] FROM [dbo].[AppSettings] WHERE [SyncEnabled] = 1 ORDER BY [ClubCode]) a
LEFT JOIN [his].[matchdetails] md
    ON md.[InternCode] = m.[wedstrijdcode] AND md.[mta_deleted] IS NULL
   AND ISNULL(md.[ClubCode], a.[ClubCode]) = ISNULL(m.[ClubCode], a.[ClubCode])
LEFT JOIN [his].[teams] t
    ON t.[teamnaam] = m.[teamnaam] AND t.[leeftijdscategorie] IS NOT NULL AND t.[leeftijdscategorie] <> ''''
   AND ISNULL(t.[ClubCode], a.[ClubCode]) = ISNULL(m.[ClubCode], a.[ClubCode])
   AND t.[mta_deleted] IS NULL
LEFT JOIN [dbo].[Speeltijden] s
    ON s.[Leeftijd] = CASE
        WHEN m.[teamnaam] LIKE a.[ClubCode] + '' G[0-9]%'' THEN ''G''
        WHEN ('' '' + UPPER(m.[teamnaam]) + '' '' LIKE ''%[^A-Z0-9]O23[^0-9]%'' OR '' '' + UPPER(m.[teamnaam]) + '' '' LIKE ''%[^A-Z0-9]JO23[^0-9]%'')
             AND EXISTS (SELECT 1 FROM [dbo].[Speeltijden] jo23 WHERE jo23.[Leeftijd] = ''JO23'' AND jo23.[WedstrijdTotaal] > 0 AND jo23.[ClubCode] = a.[ClubCode])
            THEN ''JO23'' -- #1863: O23-team = JO23-speeltijd, ook als Sportlink ''Senioren'' levert
        ELSE REPLACE(REPLACE(REPLACE(t.[leeftijdscategorie], ''Onder '', ''JO''), ''Meisjes '', ''MO''), ''Vrouwen'', ''VR'')
    END
   AND s.[ClubCode] = a.[ClubCode]
OUTER APPLY (
    SELECT TOP 1
        vv.[VeldNummer],
        NULLIF(LTRIM(SUBSTRING(LTRIM(RTRIM(REPLACE(ISNULL(m.[veld], ''''), ''  '', '' ''))), LEN(vn.[Naam]) + 1, 100)), '''') AS [Subpositie]
    FROM [dbo].[Velden] vv
    CROSS APPLY (SELECT LTRIM(RTRIM(REPLACE(ISNULL(vv.[VeldNaam], ''''), ''  '', '' ''))) AS [Naam]) vn
    WHERE vv.[ClubCode] = a.[ClubCode]
      AND LEN(vn.[Naam]) > 0
      AND (
            LTRIM(RTRIM(REPLACE(ISNULL(m.[veld], ''''), ''  '', '' ''))) = vn.[Naam]
            OR (
                 LEN(LTRIM(RTRIM(REPLACE(ISNULL(m.[veld], ''''), ''  '', '' '')))) > LEN(vn.[Naam])
                 AND LEFT(LTRIM(RTRIM(REPLACE(ISNULL(m.[veld], ''''), ''  '', '' ''))), LEN(vn.[Naam])) = vn.[Naam]
                 AND SUBSTRING(LTRIM(RTRIM(REPLACE(ISNULL(m.[veld], ''''), ''  '', '' ''))), LEN(vn.[Naam]) + 1, 1) = '' ''
               )
          )
    ORDER BY LEN(vn.[Naam]) DESC
) v
WHERE m.[accommodatie] LIKE ''%'' + a.[Accommodatie] + ''%''
  AND m.[status] <> ''Afgelast''
  AND m.[aanvangstijd] IS NOT NULL
  AND m.[mta_deleted] IS NULL
  AND v.[VeldNummer] IS NOT NULL

UNION ALL

SELECT
    [Datum],
    [AanvangsTijd],
    [EindTijd],
    [VeldNummer],
    [VeldDeelGebruik],
    [LeeftijdsCategorie],
    [TeamNaam],
    COALESCE([TeamNaam], '''') + '' - '' + COALESCE([Tegenstander], '''')                 AS Wedstrijd,
    ''''                                                                              AS VeldSubpositie,
    ''Planner''                                                                       AS Bron,
    [ClubCode],
    [SportlinkWedstrijdCode]                                                        AS Wedstrijdcode
FROM [planner].[GeplandeWedstrijden]
WHERE [Status] <> ''Geannuleerd''
  AND [IsVervallen] = 0;
');
GO

-- ============================================================
-- #598: verwijder de resterende club-specifieke DEFAULT-constraints op ClubCode.
--
-- Een clubnaam als DB-default breekt de multi-club architectuur voor elke fork. Deze vijf objecten
-- zijn bij eerdere opschoonrondes (#435 voor Speeltijden/TeamRegels/VeldBeschikbaarheid/Velden,
-- #242 voor EmailVerwerking) gemist. Patroon gelijk aan #242: DROP DEFAULT + CHECK (LEN > 0),
-- zodat de NOT NULL-garantie blijft maar er geen waarde meer stilzwijgend wordt ingevuld.
-- ============================================================
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_AppSettings_ClubCode')
    ALTER TABLE [dbo].[AppSettings] DROP CONSTRAINT [DF_AppSettings_ClubCode];
GO
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_AppSettingsAudit_ClubCode')
    ALTER TABLE [dbo].[AppSettingsAudit] DROP CONSTRAINT [DF_AppSettingsAudit_ClubCode];
GO
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_TeamVoorkeurTijden_ClubCode')
    ALTER TABLE [dbo].[TeamVoorkeurTijden] DROP CONSTRAINT [DF_TeamVoorkeurTijden_ClubCode];
GO
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_UitgeslotenEmailAdressen_ClubCode')
    ALTER TABLE [dbo].[UitgeslotenEmailAdressen] DROP CONSTRAINT [DF_UitgeslotenEmailAdressen_ClubCode];
GO
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_EmailTemplateInstellingen_ClubCode')
    ALTER TABLE [dbo].[EmailTemplateInstellingen] DROP CONSTRAINT [DF_EmailTemplateInstellingen_ClubCode];
GO

-- Onbedoeld naamloze DEFAULT op dbo.AppSettings.ClubCode (uit de oudere ADD COLUMN-migratie zonder
-- expliciete constraintnaam) — opzoeken via de kolom i.p.v. de naam.
DECLARE @dfNaam SYSNAME = (
    SELECT dc.name FROM sys.default_constraints dc
    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID('dbo.AppSettings') AND c.name = 'ClubCode');
IF @dfNaam IS NOT NULL
    EXEC('ALTER TABLE [dbo].[AppSettings] DROP CONSTRAINT [' + @dfNaam + ']');
GO

-- NOT NULL-garantie behouden zonder default: lege ClubCode expliciet verbieden.
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_AppSettings_ClubCode')
    ALTER TABLE [dbo].[AppSettings] ADD CONSTRAINT [CK_AppSettings_ClubCode] CHECK (LEN([ClubCode]) > 0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_AppSettingsAudit_ClubCode')
    ALTER TABLE [dbo].[AppSettingsAudit] ADD CONSTRAINT [CK_AppSettingsAudit_ClubCode] CHECK (LEN([ClubCode]) > 0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_TeamVoorkeurTijden_ClubCode')
    ALTER TABLE [dbo].[TeamVoorkeurTijden] ADD CONSTRAINT [CK_TeamVoorkeurTijden_ClubCode] CHECK (LEN([ClubCode]) > 0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_UitgeslotenEmailAdressen_ClubCode')
    ALTER TABLE [dbo].[UitgeslotenEmailAdressen] ADD CONSTRAINT [CK_UitgeslotenEmailAdressen_ClubCode] CHECK (LEN([ClubCode]) > 0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_EmailTemplateInstellingen_ClubCode')
    ALTER TABLE [dbo].[EmailTemplateInstellingen] ADD CONSTRAINT [CK_EmailTemplateInstellingen_ClubCode] CHECK (LEN([ClubCode]) > 0);
GO

-- ============================================================
-- #595: tabellen die alleen in het DB-project (.sqlproj) bestonden en daardoor ontbraken op een
-- verse deploy. De deploy-pipeline publiceerde nooit een dacpac, dus elk schema-object moet ook
-- hier idempotent staan. Zonder deze guards faalden productiefuncties met "Invalid object name":
--   - avg.ImportLog          — exports/import-teambegeleiding-to-sql.ps1, avg.sp_CleanupImportLog
--   - planner.HerplanVerzoeken — PlannerMatchRepository.cs (mist bovendien ClubCode)
--   - dbo.Zonsondergang      — AutoPlanService.cs e.a.
-- Definities gelijk houden aan Database/{avg,planner,dbo}/Tables/*.sql.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'avg')
    EXEC('CREATE SCHEMA [avg]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('avg.ImportLog'))
BEGIN
    CREATE TABLE [avg].[ImportLog] (
        [Id]               INT            IDENTITY (1, 1) NOT NULL,
        [ImportDatum]      DATETIME       CONSTRAINT [DF_avg_ImportLog_ImportDatum] DEFAULT (GETUTCDATE()) NOT NULL,
        [AantalRijen]      INT            NOT NULL,
        [CsvBestand]       NVARCHAR (500) NULL,
        [ImporterendeDoor] NVARCHAR (200) NULL,
        [Duur_ms]          INT            NULL,
        [ClubCode]         NVARCHAR (20)  NOT NULL CONSTRAINT [DF_avg_ImportLog_ClubCode] DEFAULT '',
        CONSTRAINT [PK_avg_ImportLog] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'planner')
    EXEC('CREATE SCHEMA [planner]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('planner.HerplanVerzoeken'))
BEGIN
    CREATE TABLE [planner].[HerplanVerzoeken] (
        [Id]                    INT            IDENTITY(1,1) NOT NULL,
        [Wedstrijdcode]         BIGINT         NOT NULL,
        [HuidigeWedstrijd]      NVARCHAR(200)  NOT NULL,
        [HuidigeDatum]          DATE           NOT NULL,
        [HuidigeAanvangsTijd]   TIME           NOT NULL,
        [HuidigeVeldNaam]       NVARCHAR(50)   NULL,
        [GewensteAanvangsTijd]  TIME           NOT NULL,
        [GewenstVeldNummer]     INT            NULL,
        [Status]                NVARCHAR(20)   NOT NULL CONSTRAINT [DF_HerplanVerzoeken_Status] DEFAULT 'Aangevraagd',
        [AangevraagdDoor]       NVARCHAR(200)  NULL,
        [Opmerking]             NVARCHAR(500)  NULL,
        [mta_inserted]          DATETIME       NOT NULL CONSTRAINT [DF_HerplanVerzoeken_Ins] DEFAULT GETUTCDATE(),
        [mta_modified]          DATETIME       NOT NULL CONSTRAINT [DF_HerplanVerzoeken_Mod] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_HerplanVerzoeken] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.Zonsondergang'))
BEGIN
    CREATE TABLE [dbo].[Zonsondergang] (
        [Datum]         DATE  NOT NULL,
        [Zonsondergang] TIME  NOT NULL,
        CONSTRAINT [PK_Zonsondergang] PRIMARY KEY CLUSTERED ([Datum] ASC)
    );
END
GO

-- #595: ClubCode-discriminator op planner.HerplanVerzoeken (multi-club invariant).
-- Zelfde nullable -> backfill -> NOT NULL patroon als planner.GeplandeWedstrijden (#428), en om
-- dezelfde reden in aparte batches: SQL Server bindt kolomnamen bij batch-compilatie, dus DML die
-- de nieuwe kolom noemt moet ná een GO staan (vgl. #564).
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.HerplanVerzoeken') AND name = 'ClubCode')
    ALTER TABLE [planner].[HerplanVerzoeken] ADD [ClubCode] NVARCHAR(20) NULL;
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.HerplanVerzoeken') AND name = 'ClubCode')
   AND EXISTS (SELECT 1 FROM [planner].[HerplanVerzoeken] WHERE [ClubCode] IS NULL)
    UPDATE [planner].[HerplanVerzoeken]
    SET [ClubCode] = (SELECT TOP 1 [ClubCode] FROM [dbo].[AppSettings] WHERE [SyncEnabled] = 1)
    WHERE [ClubCode] IS NULL;
GO

IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID('planner.HerplanVerzoeken')
             AND name = 'ClubCode' AND is_nullable = 1)
   AND NOT EXISTS (SELECT 1 FROM [planner].[HerplanVerzoeken] WHERE [ClubCode] IS NULL)
    ALTER TABLE [planner].[HerplanVerzoeken] ALTER COLUMN [ClubCode] NVARCHAR(20) NOT NULL;
GO

-- ============================================================
-- #606: indexen op de his.*-tabellen (business key + ClubCode).
--
-- De his-tabellen zijn heaps: elke join/filter op de business key of ClubCode doet een full scan.
-- Er is bovendien geen enkele schema-garantie tegen duplicaten als de MERGE ON-matching ooit
-- misaligneert (type-cast/whitespace) — een stil datakwaliteitsrisico.
--
-- De unieke index wordt alleen aangemaakt als de data dat toestaat. De Sportlink /teams-feed
-- levert aantoonbaar duplicaten (#569, nog open), en een mislukte CREATE UNIQUE INDEX zou de
-- volledige deploy laten falen. Blijven er duplicaten staan, dan komt er een niet-unieke index —
-- de performancewinst is er dan wel, en de uniciteit volgt zodra #569 is opgelost.
-- ============================================================
DECLARE @hisTabellen TABLE ([Tabel] SYSNAME, [Bk] SYSNAME);
INSERT INTO @hisTabellen ([Tabel], [Bk]) VALUES
    ('teams',        'bk_teams'),
    ('matches',      'bk_matches'),
    ('matchdetails', 'bk_InternCode');

DECLARE @tabel SYSNAME, @bk SYSNAME, @sql NVARCHAR(MAX), @objId INT, @duplicaten INT;
DECLARE hisCur CURSOR LOCAL FAST_FORWARD FOR SELECT [Tabel], [Bk] FROM @hisTabellen;
OPEN hisCur;
FETCH NEXT FROM hisCur INTO @tabel, @bk;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @objId = OBJECT_ID('his.' + @tabel);

    -- Alleen als de tabel én de business-key-kolom bestaan, en er nog geen bk-index is.
    IF @objId IS NOT NULL
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = @objId AND name = @bk)
       AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = @objId AND name = 'UQ_' + @tabel + '_bk')
       AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = @objId AND name = 'IX_' + @tabel + '_bk')
    BEGIN
        -- Duplicaten tellen; bepaalt of de index uniek kan zijn.
        SET @sql = N'SELECT @cnt = COUNT(*) FROM (SELECT ' + QUOTENAME(@bk) +
                   N' FROM [his].' + QUOTENAME(@tabel) +
                   N' GROUP BY ' + QUOTENAME(@bk) + N' HAVING COUNT(*) > 1) d;';
        EXEC sp_executesql @sql, N'@cnt INT OUTPUT', @cnt = @duplicaten OUTPUT;

        IF @duplicaten = 0
        BEGIN
            SET @sql = N'CREATE UNIQUE NONCLUSTERED INDEX ' + QUOTENAME('UQ_' + @tabel + '_bk') +
                       N' ON [his].' + QUOTENAME(@tabel) + N' (' + QUOTENAME(@bk) + N');';
            EXEC sp_executesql @sql;
            PRINT 'his.' + @tabel + ': unieke index op ' + @bk + ' aangemaakt.';
        END
        ELSE
        BEGIN
            SET @sql = N'CREATE NONCLUSTERED INDEX ' + QUOTENAME('IX_' + @tabel + '_bk') +
                       N' ON [his].' + QUOTENAME(@tabel) + N' (' + QUOTENAME(@bk) + N');';
            EXEC sp_executesql @sql;
            PRINT 'his.' + @tabel + ': ' + CAST(@duplicaten AS VARCHAR(10)) +
                  ' dubbele business keys gevonden (zie #569) — niet-unieke index aangemaakt.';
        END
    END

    -- Ondersteunende index op ClubCode.
    IF @objId IS NOT NULL
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = @objId AND name = 'ClubCode')
       AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = @objId AND name = 'IX_' + @tabel + '_ClubCode')
    BEGIN
        SET @sql = N'CREATE NONCLUSTERED INDEX ' + QUOTENAME('IX_' + @tabel + '_ClubCode') +
                   N' ON [his].' + QUOTENAME(@tabel) + N' ([ClubCode]);';
        EXEC sp_executesql @sql;
    END

    FETCH NEXT FROM hisCur INTO @tabel, @bk;
END

CLOSE hisCur;
DEALLOCATE hisCur;
GO

-- ============================================================
-- #595 (uitbreiding): mta.source_target_mapping ontbrak om dezelfde reden (en dbo.Season; #1747: die tabel is
-- opgeruimd, de seizoenen staan in dbo.ClubSeason).
--
-- Gevonden door de nieuwe schema-drift check in .github/workflows/build.yml. De tabel stond
-- alleen in het DB-project:
--   - mta.source_target_mapping — stuurt sp_CreateTargetTableFromSource + sp_MergeStgToHis; zonder
--                                 deze tabel (of zonder rijen) doet de volledige ETL stilzwijgend niets
--
-- De seed-rijen stonden in Database/mta/Tables/source_target_mapping.sql uitsluitend als SQL-comment,
-- dus zelfs een dacpac-publish liet de tabel leeg achter. De drie rijen hieronder zijn exact de
-- configuratie die in productie draait. Alle waarden zijn clubneutraal.
-- ============================================================
-- #1715: de seizoenen per club, elk uit de eigen SeasonStartMonth. Bron: Database/dbo/Tables/ClubSeason.sql.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.ClubSeason'))
BEGIN
    CREATE TABLE [dbo].[ClubSeason] (
        [ClubCode]  NVARCHAR(20) NOT NULL,
        [Name]      NCHAR(9)     NOT NULL,
        [DateFrom]  DATE         NOT NULL,
        [DateUntil] DATE         NOT NULL,
        CONSTRAINT [PK_ClubSeason] PRIMARY KEY ([ClubCode], [Name])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'mta')
    EXEC('CREATE SCHEMA [mta]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('mta.source_target_mapping'))
BEGIN
    CREATE TABLE [mta].[source_target_mapping] (
        [Id]            INT IDENTITY(1,1) NOT NULL,
        [source_type]   INT            NULL,
        [source_root]   NVARCHAR(250)  NULL,
        [source_schema] NVARCHAR(10)   NULL,
        [source_entity] NVARCHAR(250)  NULL,
        [source_pk]     NVARCHAR(250)  NULL,
        [target_type]   INT            NULL,
        [target_root]   NVARCHAR(250)  NULL,
        [target_schema] NVARCHAR(10)   NULL,
        [target_entity] NVARCHAR(250)  NULL,
        [target_pk]     NVARCHAR(250)  NULL
    );
END
GO

-- Seed per rij idempotent: bestaande installaties houden hun eigen aanpassingen.
INSERT INTO [mta].[source_target_mapping]
    ([source_type], [source_root], [source_schema], [source_entity], [source_pk],
     [target_type], [target_root], [target_schema], [target_entity], [target_pk])
SELECT v.* FROM (VALUES
    (0, 'SportlinkSqlDb', 'stg', 'teams',        '[teamcode],[lokaleteamcode],[poulecode]', 0, 'SportlinkSqlDb', 'his', 'teams',        'bk_teams NVARCHAR(100)'),
    (0, 'SportlinkSqlDb', 'stg', 'matches',      '[wedstrijdcode]',                         0, 'SportlinkSqlDb', 'his', 'matches',      'bk_matches NVARCHAR(100)'),
    (0, 'SportlinkSqlDb', 'stg', 'matchdetails', '[InternCode]',                            0, 'SportlinkSqlDb', 'his', 'matchdetails', 'bk_InternCode INT')
) AS v([source_type], [source_root], [source_schema], [source_entity], [source_pk],
       [target_type], [target_root], [target_schema], [target_entity], [target_pk])
WHERE NOT EXISTS (
    SELECT 1 FROM [mta].[source_target_mapping] m
    WHERE m.[source_schema] = v.[source_schema] AND m.[source_entity] = v.[source_entity]
      AND m.[target_schema] = v.[target_schema] AND m.[target_entity] = v.[target_entity]
);
GO

-- ============================================================
-- #595 (uitbreiding): stored procedures en views uit het DB-project.
--
-- Ook deze objecten stonden alleen in het DB-project en ontbraken dus volledig op een verse deploy.
-- Dat trof de kern van de ETL: Script.PostDeployment1.sql riep dbo.sp_UpdateSeasonTable al aan
-- zonder die procedure ooit aan te maken, en zonder sp_CreateTargetTableFromSource /
-- sp_MergeStgToHis draait de hele Sportlink-pipeline niet.
--
-- Gevonden door de uitgebreide schema-drift check in .github/workflows/build.yml.
--
-- CREATE OR ALTER is idempotent en houdt de definitie gelijk aan de bronbestanden onder
-- Database/. Wijzig een object dus altijd op BEIDE plekken, of genereer dit blok opnieuw.
-- ============================================================

-- Bron: Database/dbo/System Stored Procedures/sp_CreateDateTable.sql
CREATE OR ALTER PROCEDURE [dbo].[sp_CreateDateTable]
	@YearStart as int,
	@YearEnd   as int 
AS

IF  EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[DateTable]') AND type in (N'U'))
	DROP TABLE [dbo].[DateTable]

CREATE TABLE dbo.DateTable (
    Date DATE PRIMARY KEY,
    Day INT NOT NULL,
    Month INT NOT NULL,
    Year INT NOT NULL,
    Quarter INT NOT NULL,
    DayOfWeek INT NOT NULL, -- 1 = Monday, 7 = Sunday
    DayName VARCHAR(10) NOT NULL,
    MonthName VARCHAR(15) NOT NULL,
	IsWeekend BIT NOT NULL
);

-- Populate the table with dates
WITH RecursiveDates AS (
    SELECT DATEFROMPARTS(@YearStart,1,1) AS Date -- Starting date
    UNION ALL
    SELECT DATEADD(DAY, 1, Date) 
    FROM RecursiveDates
    WHERE Date < DATEFROMPARTS(@YearEnd,12,31) -- Ending date
)

INSERT INTO dbo.DateTable (Date, Day, Month, Year, Quarter, DayOfWeek, DayName, MonthName, IsWeekend)
SELECT
    d.Date,
    DAY(d.Date) AS Day,
    MONTH(d.Date) AS Month,
    YEAR(d.Date) AS Year,
    DATEPART(QUARTER, d.Date) AS Quarter,
    -- DATEPART(WEEKDAY) is afhankelijk van de sessie-instelling DATEFIRST (default 7 = zondag bij
    -- us_english). Daardoor gaf de oude berekening Monday = 2 in plaats van de gedocumenteerde 1,
    -- en markeerde IsWeekend vrijdag als weekend en zondag NIET als weekend.
    -- DATEDIFF vanaf 1900-01-01 (een maandag) is DATEFIRST-onafhankelijk en dus deterministisch.
    (DATEDIFF(DAY, '19000101', d.Date) % 7) + 1 AS DayOfWeek,
    DATENAME(WEEKDAY, d.Date) AS DayName,
    DATENAME(MONTH, d.Date) AS MonthName,
    CASE WHEN ((DATEDIFF(DAY, '19000101', d.Date) % 7) + 1) IN (6, 7) THEN 1 ELSE 0 END AS IsWeekend
FROM    RecursiveDates d
OPTION (MAXRECURSION 0); -- Allows for recursive CTE to handle larger datasets
GO

-- Bron: Database/dbo/System Stored Procedures/sp_UpdateClubSeasonTable.sql
CREATE OR ALTER PROCEDURE [dbo].[sp_UpdateClubSeasonTable]
    @ClubCode NVARCHAR(20),
    @Vandaag  DATE = NULL
AS
BEGIN
	-- #1715: de seizoenen per club (dbo.ClubSeason), elk uit de eigen SeasonStartMonth van die club. Opvolger
	-- van sp_UpdateSeasonTable (clubneutraal dbo.Season met MIN() over alle clubs), dat voor de overgang
	-- blijft bestaan maar niet meer wordt aangeroepen (expand/contract). Zelfde regel als
	-- Planner.Shared/Sync/SeizoenKalender.cs en Database.Postgres/PostgresSeasonProcedures.cs.
	--
	-- @Vandaag is er voor tests rond de jaarwisseling; zonder waarde geldt de huidige datum. De datumrekenkunde
	-- gebruikt DATEADD i.p.v. DATEFROMPARTS(.., @SeasonStartMonth-1/-2, ..): die vorm gaf bij januari/februari
	-- een ongeldige maand (0, -1).
	SET NOCOUNT ON;
	SET XACT_ABORT ON;
	IF @Vandaag IS NULL
		SET @Vandaag = CAST(GETDATE() AS DATE);

	DECLARE @SeasonStartMonth INT;
	DECLARE @Jaar      INT = YEAR(@Vandaag);
	DECLARE @Startjaar INT;
	DECLARE @YearStart INT;
	DECLARE @YearEnd   INT;

	BEGIN TRANSACTION;

	-- De startmaand van de club, onder lock (Codex-review #1743 ronde 1): een gelijktijdige wijziging in
	-- Beheer > Instellingen wacht tot de seizoenen van deze club klaar zijn, en omgekeerd.
	SELECT @SeasonStartMonth = [SeasonStartMonth]
	FROM [dbo].[AppSettings] WITH (UPDLOCK, HOLDLOCK)
	WHERE [ClubCode] = @ClubCode;

	IF @@ROWCOUNT = 0
	BEGIN
		COMMIT TRANSACTION;
		RETURN;
	END

	IF @SeasonStartMonth IS NULL OR @SeasonStartMonth NOT BETWEEN 1 AND 12
		SET @SeasonStartMonth = 7;

	-- No seasons found for this club! Add last two seasons
	IF NOT EXISTS (SELECT 1 FROM [dbo].[ClubSeason] WHERE [ClubCode] = @ClubCode)
	BEGIN
		INSERT INTO [dbo].[ClubSeason] ([ClubCode], [Name], [DateFrom], [DateUntil])
		VALUES
			(@ClubCode, CONCAT(@Jaar-2,'-',@Jaar-1),
			 DATEFROMPARTS(@Jaar-2,@SeasonStartMonth,1), DATEADD(DAY,-1,DATEFROMPARTS(@Jaar-1,@SeasonStartMonth,1))),
			(@ClubCode, CONCAT(@Jaar-1,'-',@Jaar),
			 DATEFROMPARTS(@Jaar-1,@SeasonStartMonth,1), DATEADD(DAY,-1,DATEFROMPARTS(@Jaar,@SeasonStartMonth,1)));
	END

	-- Doorrol: vanaf twee maanden vóór de start bestaat het seizoen. Zowel het seizoen dat dit kalenderjaar
	-- begint als dat van volgend jaar: bij een start in januari/februari ligt de drempel op 1 november resp.
	-- 1 december van dit jaar (SeizoenKalender.DoorTeRollenStartjaren).
	SET @Startjaar = @Jaar;
	WHILE @Startjaar <= @Jaar + 1
	BEGIN
		IF @Vandaag >= DATEADD(MONTH, @SeasonStartMonth - 3, DATEFROMPARTS(@Startjaar, 1, 1))
		   AND NOT EXISTS (SELECT 1 FROM [dbo].[ClubSeason]
		                   WHERE [ClubCode] = @ClubCode AND [Name] = CONCAT(@Startjaar,'-',@Startjaar+1))
			INSERT INTO [dbo].[ClubSeason] ([ClubCode], [Name], [DateFrom], [DateUntil])
			VALUES (@ClubCode, CONCAT(@Startjaar,'-',@Startjaar+1),
			        DATEFROMPARTS(@Startjaar,@SeasonStartMonth,1),
			        DATEADD(DAY,-1,DATEFROMPARTS(@Startjaar+1,@SeasonStartMonth,1)));
		SET @Startjaar = @Startjaar + 1;
	END

	COMMIT TRANSACTION;

	-- Create a new DateTable based on the seasons. De DateTable is een kalender zonder club en omvat daarom
	-- het bereik van de seizoenen van alle clubs (geen seizoensafleiding, alleen het datumbereik).
	SELECT @YearStart = YEAR(MIN([DateFrom])), @YearEnd = YEAR(MAX([DateUntil])) FROM [dbo].[ClubSeason];
	IF @YearStart IS NOT NULL
		EXEC [dbo].[sp_CreateDateTable] @YearStart, @YearEnd;
END;
GO

-- Seizoenen en DateTable bijwerken, per club met de eigen startmaand. Geen aggregaat over de rijen van
-- alle clubs: een scalar subquery zonder aggregatie faalde met Msg 512 (#435), MIN() gaf een gok (#1715).
-- Op een verse database bestaat de procedure pas vanaf dit punt, dus de aanroep staat hier (#734).
IF OBJECT_ID('dbo.sp_UpdateClubSeasonTable') IS NOT NULL
BEGIN
    DECLARE @SeasonClubCode NVARCHAR(20);
    DECLARE seizoen_clubs CURSOR LOCAL FAST_FORWARD FOR
        SELECT [ClubCode] FROM [dbo].[AppSettings] WHERE [ClubCode] IS NOT NULL ORDER BY [ClubCode];
    OPEN seizoen_clubs;
    FETCH NEXT FROM seizoen_clubs INTO @SeasonClubCode;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        EXEC [dbo].[sp_UpdateClubSeasonTable] @SeasonClubCode;
        FETCH NEXT FROM seizoen_clubs INTO @SeasonClubCode;
    END
    CLOSE seizoen_clubs;
    DEALLOCATE seizoen_clubs;
END
GO

-- ============================================================
-- #1747: oude seizoensobjecten opruimen (contract-stap van #1715, expand/contract).
--
-- Sinds #1715 lezen en schrijven alle consumenten (sync-venster, KNVB-seizoen, planner, bewaartermijn, pub.DateTable)
-- uitsluitend dbo.ClubSeason. dbo.Season (clubneutraal, met MIN() over clubs) en dbo.sp_UpdateSeasonTable
-- (de oude doorrol) werden alleen nog bewaard omdat deploy.yml het schema vóór de code toepast en de vorige
-- codeversie nog uit dbo.Season las; die versie is inmiddels vervangen. Zonder CASCADE: een object dat nog naar
-- deze twee verwijst laat de deploy hard falen in plaats van stil mee te verdwijnen. Idempotent.
-- ============================================================
IF OBJECT_ID('dbo.sp_UpdateSeasonTable', 'P') IS NOT NULL
    DROP PROCEDURE [dbo].[sp_UpdateSeasonTable];
GO
IF OBJECT_ID('dbo.Season', 'U') IS NOT NULL
    DROP TABLE [dbo].[Season];
GO

-- Bron: Database/dbo/System Stored Procedures/sp_CreateTargetTableFromSource.sql
CREATE OR ALTER PROCEDURE [dbo].[sp_CreateTargetTableFromSource]
	@SourceSchema NVARCHAR(128),
	@SourceName   NVARCHAR(128),
	@TargetSchema NVARCHAR(128),
	@TargetName   NVARCHAR(128)
AS
BEGIN
	/*
	version | date			| name					| description
	1.0		| 12-01-2025	| Jaap van Beusekom		| Initial setup
	1.1		| 2025			| Jaap van Beusekom		| Fixed target table name using @TargetName instead of @SourceName
	*/

	IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[' + @TargetSchema + '].[' + @TargetName +']') AND type in (N'U'))
	BEGIN
		SET NOCOUNT ON;
		DECLARE @SqlString NVARCHAR(MAX) = 'CREATE TABLE ' + QUOTENAME(@TargetSchema) + '.' + QUOTENAME(@TargetName) + ' (';

		-- Fetch the primary key field from the mapping table
		DECLARE @MtaTargetKey NVARCHAR(128);
    
		SELECT @MtaTargetKey = stm.target_pk
		  FROM mta.source_target_mapping stm
		 WHERE stm.source_entity = @SourceName 
		   AND stm.source_schema = @SourceSchema 
		   AND stm.target_entity = @TargetName
		   AND stm.target_schema = @TargetSchema;

		-- Add keyfield if exist at first
		IF @MtaTargetKey IS NOT NULL
			SET @SqlString += '' + @MtaTargetKey + ' NOT NULL,'		

		-- Fetch metadata sourcetable columns
		SELECT @SqlString += 
			QUOTENAME(c.name) + ' ' + 
			t.name + 
			CASE 
			WHEN t.name IN ('varchar', 'nvarchar', 'char', 'nchar') 
			THEN '(' + 
				CASE 
				WHEN c.max_length = -1 THEN 'MAX' 
				WHEN t.name IN ('nvarchar','nchar') THEN CAST(c.max_length / 2 AS VARCHAR) 
				ELSE CAST(c.max_length AS VARCHAR) 
				END + ')'
			ELSE '' 
			END + ' ' +
			CASE WHEN c.is_nullable = 1 THEN 'NULL' ELSE 'NOT NULL' END + ', '
		FROM sys.tables st
		INNER JOIN sys.schemas ss ON ss.schema_id = st.schema_id
		INNER JOIN sys.all_columns c ON c.object_id = st.object_id
		LEFT JOIN sys.types t ON c.user_type_id = t.user_type_id
		WHERE ss.name = @SourceSchema 
		  AND st.name = @SourceName;

		-- Add additional metadata columns
		SET @SqlString += '
			mta_inserted DATETIME NULL,
			mta_modified DATETIME NULL,
			mta_deleted  DATETIME NULL
		);';

		-- Execute this SQL command
		EXEC sp_executesql @SqlString;
		-- Output the generated SQL for verification
		-- PRINT @SqlString;

		/*
			#606: index op de business key en op ClubCode.

			Zonder index doet elke join/filter op de business key of ClubCode een full heap scan, en
			niets in het schema voorkomt duplicaten als de MERGE ON-matching ooit misaligneert.

			De business-key-index is UNIEK omdat de tabel hier net leeg is aangemaakt — dat kan dus
			niet falen. Voor bestaande tabellen gebeurt hetzelfde in Script.PostDeployment1.sql, daar
			wél voorwaardelijk: de Sportlink-feed levert aantoonbaar duplicaten (#569), en een
			mislukte CREATE UNIQUE INDEX zou de hele deploy laten falen.

			@MtaTargetKey heeft de vorm 'kolomnaam DATATYPE' — zelfde parsing als sp_MergeStgToHis.
		*/
		IF @MtaTargetKey IS NOT NULL
		BEGIN
			DECLARE @BkColumn NVARCHAR(128) =
				CASE WHEN CHARINDEX(' ', @MtaTargetKey) > 0
					 THEN LEFT(@MtaTargetKey, CHARINDEX(' ', @MtaTargetKey) - 1)
					 ELSE @MtaTargetKey END;

			DECLARE @IndexSql NVARCHAR(MAX) =
				'CREATE UNIQUE NONCLUSTERED INDEX ' + QUOTENAME('UQ_' + @TargetName + '_bk') +
				' ON ' + QUOTENAME(@TargetSchema) + '.' + QUOTENAME(@TargetName) +
				' (' + QUOTENAME(@BkColumn) + ');';
			EXEC sp_executesql @IndexSql;
		END

		-- Ondersteunende index op ClubCode voor his-tabellen die de discriminator hebben.
		IF EXISTS (SELECT 1 FROM sys.columns
				   WHERE object_id = OBJECT_ID(QUOTENAME(@TargetSchema) + '.' + QUOTENAME(@TargetName))
					 AND name = 'ClubCode')
		BEGIN
			DECLARE @ClubIndexSql NVARCHAR(MAX) =
				'CREATE NONCLUSTERED INDEX ' + QUOTENAME('IX_' + @TargetName + '_ClubCode') +
				' ON ' + QUOTENAME(@TargetSchema) + '.' + QUOTENAME(@TargetName) +
				' ([ClubCode]);';
			EXEC sp_executesql @ClubIndexSql;
		END
	END
	--ELSE
	--BEGIN
	--	PRINT '[' + @TargetSchema + '].[' + @TargetName +'] already exists'
	--END
END;
GO

-- Bron: Database/dbo/System Stored Procedures/sp_MergeStgToHis.sql
CREATE OR ALTER PROCEDURE [dbo].[sp_MergeStgToHis]
    @SourceSchema nvarchar(128),
    @SourceName   nvarchar(128),
    @TargetSchema nvarchar(128),
    @TargetName   nvarchar(128)
AS
BEGIN
    /*
    version | date       | name              | description
    1.0     | 12-01-2025 | Jaap van Beusekom | Initial setup
    1.1     | 25-01-2025 | Jaap van Beusekom | NULL handling for non-string columns using CAST AS NVARCHAR(MAX)
    1.2     | 2025       | Jaap van Beusekom | Multi-column business key support using CONCAT
    1.3     | 2026-10    | #1558             | Herstel mta_deleted bij terugkeer in stg (reconciliatie)
    */
    SET NOCOUNT ON;
    -- Create the target table from source structure if it does not yet exist
    EXECUTE [dbo].[sp_CreateTargetTableFromSource] @SourceSchema, @SourceName, @TargetSchema, @TargetName;

    DECLARE @ColName        NVARCHAR(MAX);
    DECLARE @Index          INT = 1;
    DECLARE @SqlString      NVARCHAR(MAX) = '';
    DECLARE @SqlStringTmp   NVARCHAR(MAX) = '';

    SET @SqlString +=
'DECLARE @Actions TABLE ([Action] nvarchar(10));
MERGE [' + @TargetSchema + '].[' + @TargetName + '] AS target
USING [' + @SourceSchema + '].[' + @SourceName + '] AS source
';
    -- Retrieve primary key columns and target key definition from metadata
    DECLARE @SourcePk       VARCHAR(255);
    DECLARE @SourcePkColumns VARCHAR(MAX);
    DECLARE @TargetPk       VARCHAR(255);
    DECLARE @TargetPkFull   VARCHAR(255);

    SELECT @SourcePk     = source_pk
         , @TargetPkFull = target_pk
      FROM mta.source_target_mapping
     WHERE source_entity = @SourceName
       AND source_schema = @SourceSchema
       AND target_schema = @TargetSchema
       AND target_entity = @TargetName;

    -- Extract just the column name from target_pk (format: 'columnname DATATYPE')
    IF @TargetPkFull IS NOT NULL
    BEGIN
        IF CHARINDEX(' ', @TargetPkFull) > 0
            SET @TargetPk = LTRIM(RTRIM(SUBSTRING(@TargetPkFull, 1, CHARINDEX(' ', @TargetPkFull) - 1)));
        ELSE
            SET @TargetPk = @TargetPkFull;
    END
    ELSE
        SET @TargetPk = 'bk_' + @TargetName;

    IF @SourcePk IS NULL
        RETURN;

    -- Build the ON clause using source PK columns, casting to NVARCHAR to support any data type
    DECLARE @ColNames TABLE (ColName NVARCHAR(MAX));
    INSERT INTO @ColNames (ColName)
        SELECT TRIM(value) FROM STRING_SPLIT(@SourcePk, ',');

    WHILE EXISTS (SELECT 1 FROM @ColNames WHERE ColName IS NOT NULL)
    BEGIN
        SELECT TOP 1 @ColName = ColName FROM @ColNames WHERE ColName IS NOT NULL;
        IF @Index = 1
        BEGIN
            SET @SqlString +=
'ON ISNULL(CAST(target.' + @ColName + ' AS NVARCHAR(MAX)), '''') = ISNULL(CAST(source.' + @ColName + ' AS NVARCHAR(MAX)), '''') ';
            SET @SourcePkColumns = 'source.' + @ColName + ' ';
        END
        ELSE
        BEGIN
            SET @SqlString +=
'AND ISNULL(CAST(target.' + @ColName + ' AS NVARCHAR(MAX)), '''') = ISNULL(CAST(source.' + @ColName + ' AS NVARCHAR(MAX)), '''') ';
            SET @SourcePkColumns += ', NCHAR(1), source.' + @ColName + ' ';
        END
        DELETE FROM @ColNames WHERE ColName = @ColName;
        SET @Index += 1;
    END

    SET @SqlString += '
WHEN MATCHED AND (';

    -- Build all source columns and non-PK source columns
    DECLARE @SourceTableColumns TABLE (TableColumn NVARCHAR(MAX));
    INSERT INTO @SourceTableColumns (TableColumn)
        SELECT '[' + c.name + ']'
        FROM sys.tables st
        INNER JOIN sys.schemas ss ON ss.schema_id = st.schema_id
        INNER JOIN sys.all_columns c ON c.object_id = st.object_id
        WHERE ss.name = @SourceSchema AND st.name = @SourceName;

    DECLARE @SourceTableColumnsNoPk TABLE (TableColumn NVARCHAR(MAX));
    INSERT INTO @SourceTableColumnsNoPk (TableColumn)
        SELECT '[' + c.name + ']'
        FROM sys.tables st
        INNER JOIN sys.schemas ss ON ss.schema_id = st.schema_id
        INNER JOIN sys.all_columns c ON c.object_id = st.object_id
        WHERE ss.name = @SourceSchema AND st.name = @SourceName
          AND '[' + c.name + ']' NOT IN (SELECT '[' + TRIM(value) + ']' FROM STRING_SPLIT(@SourcePk, ','));

    -- Build the WHEN MATCHED condition and UPDATE SET clause
    SET @Index = 1;
    WHILE EXISTS (SELECT 1 FROM @SourceTableColumnsNoPk WHERE TableColumn IS NOT NULL)
    BEGIN
        SELECT TOP 1 @ColName = TableColumn FROM @SourceTableColumnsNoPk WHERE TableColumn IS NOT NULL;
        IF @Index = 1
        BEGIN
            SET @SqlString  += '
    COALESCE(CAST(target.' + @ColName + ' AS NVARCHAR(MAX)), '''') <> COALESCE(CAST(source.' + @ColName + ' AS NVARCHAR(MAX)), '''') ';
            SET @SqlStringTmp += '
    target.' + @ColName + ' = source.' + @ColName + ',';
        END
        ELSE
        BEGIN
            SET @SqlString  += '
 OR COALESCE(CAST(target.' + @ColName + ' AS NVARCHAR(MAX)), '''') <> COALESCE(CAST(source.' + @ColName + ' AS NVARCHAR(MAX)), '''') ';
            SET @SqlStringTmp += '
    target.' + @ColName + ' = source.' + @ColName + ',';
        END
        DELETE FROM @SourceTableColumnsNoPk WHERE TableColumn = @ColName;
        SET @Index += 1;
    END

    -- Sportlink is leidend (#1558): een rij die opnieuw in stg verschijnt wordt hersteld
    -- (mta_deleted = NULL), ook zonder inhoudelijke wijziging. Spiegel van de Postgres-upsert (#1547).
    -- Alleen als de doeltabel de kolom heeft (oudere/dynamisch aangemaakte tabellen).
    DECLARE @RestoreCond NVARCHAR(MAX) = '';
    DECLARE @RestoreSet  NVARCHAR(MAX) = '';
    IF COL_LENGTH('[' + @TargetSchema + '].[' + @TargetName + ']', 'mta_deleted') IS NOT NULL
    BEGIN
        SET @RestoreCond = ' OR target.mta_deleted IS NOT NULL';
        SET @RestoreSet  = '
    target.mta_deleted = NULL,';
    END

    SET @SqlString += @RestoreCond + ')
THEN UPDATE SET '
        + @SqlStringTmp + @RestoreSet + '
    target.mta_modified = GETUTCDATE()';

    SET @SqlString += '
WHEN NOT MATCHED BY TARGET THEN ';

    -- Build the INSERT column list and VALUES for new records
    DECLARE @SqlStringTargets NVARCHAR(MAX) = '';
    DECLARE @SqlStringValues  NVARCHAR(MAX) = '';

    WHILE EXISTS (SELECT 1 FROM @SourceTableColumns WHERE TableColumn IS NOT NULL)
    BEGIN
        SELECT TOP 1 @ColName = TableColumn FROM @SourceTableColumns WHERE TableColumn IS NOT NULL;
        SET @SqlStringTargets += ', ' + @ColName;
        SET @SqlStringValues  += ', source.' + @ColName;
        DELETE FROM @SourceTableColumns WHERE TableColumn = @ColName;
    END

    -- Preserve single-column keys; separate composite components like the PostgreSQL tier.
    SET @SqlString += '
INSERT (' + @TargetPk + @SqlStringTargets + ', mta_inserted, mta_modified)
VALUES (CONCAT('''', ' + @SourcePkColumns + ')' + @SqlStringValues + ', GETUTCDATE(), GETUTCDATE())
OUTPUT $action INTO @Actions;
SELECT COUNT(CASE WHEN [Action] = ''INSERT'' THEN 1 END) AS Added,
       COUNT(CASE WHEN [Action] = ''UPDATE'' THEN 1 END) AS Updated
FROM @Actions;';

    EXEC sp_executesql @SqlString;

    PRINT 'Merged ' + @SourceName + ' into ' + @TargetName;
END;
GO


-- Bron: Database/pub/Views/DateTable.sql
-- #734: alleen aanmaken als de onderliggende tabellen bestaan. Op een verse clubinstallatie
-- bestaan de ETL-tabellen (his.*) nog niet — die worden pas bij de eerste Sportlink-sync
-- aangemaakt — en een CREATE VIEW faalt dan op naam-resolutie. Dynamische SQL stelt die
-- resolutie uit tot uitvoering, zodat de view eenvoudig wordt overgeslagen tot de sync is
-- gelopen. De volgende deploy maakt hem dan aan.
IF OBJECT_ID('dbo.DateTable') IS NOT NULL AND OBJECT_ID('dbo.ClubSeason') IS NOT NULL
    EXEC(N'
CREATE OR ALTER VIEW [pub].[DateTable]
	AS 
SELECT dt.[Date]
      ,dt.[Day]
      ,dt.[Month]
      ,dt.[Year]
      ,dt.[Quarter]
      ,dt.[DayOfWeek]
      ,dt.[DayName]
      ,dt.[MonthName]
      ,dt.[IsWeekend]
	  ,s.Name           As Season
	  ,s.ClubCode       As ClubCode
  FROM [dbo].[DateTable] dt
  INNER JOIN [dbo].[ClubSeason] s
	ON dt.Date BETWEEN s.DateFrom AND s.DateUntil;
');
GO

-- Bron: Database/pub/Views/Teams.sql
-- #734: alleen aanmaken als de onderliggende tabellen bestaan. Op een verse clubinstallatie
-- bestaan de ETL-tabellen (his.*) nog niet — die worden pas bij de eerste Sportlink-sync
-- aangemaakt — en een CREATE VIEW faalt dan op naam-resolutie. Dynamische SQL stelt die
-- resolutie uit tot uitvoering, zodat de view eenvoudig wordt overgeslagen tot de sync is
-- gelopen. De volgende deploy maakt hem dan aan.
IF OBJECT_ID('his.teams') IS NOT NULL
    EXEC(N'
CREATE OR ALTER VIEW [pub].[Teams]
	AS 
SELECT [bk_teams]			AS [TeamBk]
      ,[teamcode]			AS [TeamCode]
      ,[lokaleteamcode]		AS [TeamCodeLokaal]
      ,[teamnaam]			AS [TeamNaam]
      ,[teamsoort]			AS [TeamSoort]
      ,[geslacht]			AS [Geslacht]
      ,[leeftijdscategorie]	AS [LeeftijdsCategorie]
      ,[competitiesoort]	AS [CompetitieSoort]
      ,[competitienaam]		AS [CompetitieNaam]
      ,[klasse]				AS [CompetitieKlasse]
      ,[poule]				AS [Poule]
      ,[klassepoule]		AS [PouleKlasse]
      ,[poulecode]			AS [PouleCode]
      ,[spelsoort]			AS [SpelSoort]
      ,[speeldag]			AS [Speeldag]
      ,[ClubCode]			AS [ClubCode]
  FROM [his].[teams];
');
GO

-- Bron: Database/pub/Views/Matches.sql
-- #734: alleen aanmaken als de onderliggende tabellen bestaan. Op een verse clubinstallatie
-- bestaan de ETL-tabellen (his.*) nog niet — die worden pas bij de eerste Sportlink-sync
-- aangemaakt — en een CREATE VIEW faalt dan op naam-resolutie. Dynamische SQL stelt die
-- resolutie uit tot uitvoering, zodat de view eenvoudig wordt overgeslagen tot de sync is
-- gelopen. De volgende deploy maakt hem dan aan.
IF OBJECT_ID('his.matches') IS NOT NULL
    EXEC(N'
CREATE OR ALTER VIEW [pub].[Matches]
	AS 
SELECT m.[wedstrijdcode]					AS WedstrijdCode
	,tt.teamnaam							AS VerenigingsTeam
	,md.Categorie							AS CompetitieCategorie
	,m.[competitienaam]						AS CompetitieNaam
	,m.[competitiesoort]					AS CompetitieSoort
	,md.[PouleCode]							AS CompetitiePouleCode
	,m.[wedstrijdnummer]					AS WedstrijdNummer
	,m.[wedstrijd]							AS Wedstrijd
	,md.[WedstrijdType]						AS WestrijdType
	,CAST(m.[datum] AS date)				AS WedstrijdDatum
	,CAST(m.[aanvangstijd] AS time)			AS WedstrijdAanvangsTijd
	,md.[Duration]							AS WestrijdDuur
	,m.[status]								AS WedstrijdStatus
	,md.[VeldNaam]							AS VeldNaam
	,md.[VeldLocatie]						AS VeldLocatie
	,m.[thuisteam]							AS TeamThuis
	,m.[thuisteamid]						AS TeamThuisId
	,m.[uitteam]							AS TeamUit
	,m.[uitteamid]							AS TeamUitId
	,m.[uitslag]							AS Uitslag
	,m.[uitslag-regulier]					AS UitslagRegulier
	,m.[uitslag-nv]							AS UitslagNv
	,m.[uitslag-s]							AS UitslagS
	,md.[ThuisScore]						AS UitslagThuisScore
	,md.[ThuisScoreRegulier]				AS UitslagThuisScoreRegulier
	,md.[ThuisScoreNV]						AS UitslagThuisScoreNv
	,md.[ThuisScoreS]						AS UitslagThuisScoreS
	,md.[UitScore]							AS UitslagUitScore
	,md.[UitScoreRegulier]					AS UitslagUitScoreRegulier
	,md.[UitScoreNV]						AS UitslagUitScoreNv
	,md.[UitScoreS]							AS UitslagUitScoreS
	,m.[verenigingswedstrijd]				AS IsVerenigingsWedstrijd
	,''Thuis''								AS IsThuisUitWedstrijd
	,md.[Opmerkingen]						AS DivOpmerkingen
	,md.[VerenigingScheidsrechterCode]		AS DivOfficialScheidsrechterCode
	,md.[VerenigingScheidsrechter]			AS DivOfficialScheidsrechter
	,md.[OverigeOfficialCode]				AS DivOfficialOverigeCode
	,md.[OverigeOfficial]					AS DivOfficialOverige
	,m.[ClubCode]							AS ClubCode
FROM [his].[matches] m
LEFT JOIN [his].[matchdetails] md ON CAST(md.InternCode AS bigint)=CAST(m.wedstrijdcode AS bigint)
LEFT JOIN [his].[teams] tt ON tt.teamcode = m.thuisteamid AND (LEFT(tt.competitienaam,6) = LEFT(md.competitietype,6) OR md.PouleCode=tt.poulecode)
WHERE tt.teamnaam IS NOT NULL

UNION ALL

SELECT m.[wedstrijdcode]					AS WedstrijdCode
	,tu.teamnaam							AS VerenigingsTeam
	,md.Categorie							AS CompetitieCategorie
	,m.[competitienaam]						AS CompetitieNaam
	,m.[competitiesoort]					AS CompetitieSoort
	,md.[PouleCode]							AS CompetitiePouleCode
	,m.[wedstrijdnummer]					AS WedstrijdNummer
	,m.[wedstrijd]							AS Wedstrijd
	,md.[WedstrijdType]						AS WestrijdType
	,CAST(m.[datum] AS date)				AS WedstrijdDatum
	,CAST(m.[aanvangstijd] AS time)			AS WedstrijdAanvangsTijd
	,md.[Duration]							AS WestrijdDuur
	,m.[status]								AS WedstrijdStatus
	,md.[VeldNaam]							AS VeldNaam
	,md.[VeldLocatie]						AS VeldLocatie
	,m.[thuisteam]							AS TeamThuis
	,m.[thuisteamid]						AS TeamThuisId
	,m.[uitteam]							AS TeamUit
	,m.[uitteamid]							AS TeamUitId
	,m.[uitslag]							AS Uitslag
	,m.[uitslag-regulier]					AS UitslagRegulier
	,m.[uitslag-nv]							AS UitslagNv
	,m.[uitslag-s]							AS UitslagS
	,md.[ThuisScore]						AS UitslagThuisScore
	,md.[ThuisScoreRegulier]				AS UitslagThuisScoreRegulier
	,md.[ThuisScoreNV]						AS UitslagThuisScoreNv
	,md.[ThuisScoreS]						AS UitslagThuisScoreS
	,md.[UitScore]							AS UitslagUitScore
	,md.[UitScoreRegulier]					AS UitslagUitScoreRegulier
	,md.[UitScoreNV]						AS UitslagUitScoreNv
	,md.[UitScoreS]							AS UitslagUitScoreS
	,m.[verenigingswedstrijd]				AS IsVerenigingsWedstrijd
	,''Uit''								AS IsThuisUitWedstrijd
	,md.[Opmerkingen]						AS DivOpmerkingen
	,md.[VerenigingScheidsrechterCode]		AS DivOfficialScheidsrechterCode
	,md.[VerenigingScheidsrechter]			AS DivOfficialScheidsrechter
	,md.[OverigeOfficialCode]				AS DivOfficialOverigeCode
	,md.[OverigeOfficial]					AS DivOfficialOverige
	,m.[ClubCode]							AS ClubCode
  FROM [his].[matches] m
  LEFT JOIN [his].[matchdetails] md ON CAST(md.InternCode AS bigint)=CAST(m.wedstrijdcode AS bigint)
  LEFT JOIN [his].[teams] tu ON tu.teamcode = m.uitteamid   AND (LEFT(tu.competitienaam,6) = LEFT(md.competitietype,6) OR md.PouleCode=tu.poulecode)
  WHERE tu.teamnaam IS NOT NULL

  UNION ALL

  SELECT m.[wedstrijdcode]					AS WedstrijdCode
	,tu.teamnaam							AS VerenigingsTeam
	,md.Categorie							AS CompetitieCategorie
	,m.[competitienaam]						AS CompetitieNaam
	,m.[competitiesoort]					AS CompetitieSoort
	,md.[PouleCode]							AS CompetitiePouleCode
	,m.[wedstrijdnummer]					AS WedstrijdNummer
	,m.[wedstrijd]							AS Wedstrijd
	,md.[WedstrijdType]						AS WestrijdType
	,CAST(m.[datum] AS date)				AS WedstrijdDatum
	,CAST(m.[aanvangstijd] AS time)			AS WedstrijdAanvangsTijd
	,md.[Duration]							AS WestrijdDuur
	,m.[status]								AS WedstrijdStatus
	,md.[VeldNaam]							AS VeldNaam
	,md.[VeldLocatie]						AS VeldLocatie
	,m.[thuisteam]							AS TeamThuis
	,m.[thuisteamid]						AS TeamThuisId
	,m.[uitteam]							AS TeamUit
	,m.[uitteamid]							AS TeamUitId
	,m.[uitslag]							AS Uitslag
	,m.[uitslag-regulier]					AS UitslagRegulier
	,m.[uitslag-nv]							AS UitslagNv
	,m.[uitslag-s]							AS UitslagS
	,md.[ThuisScore]						AS UitslagThuisScore
	,md.[ThuisScoreRegulier]				AS UitslagThuisScoreRegulier
	,md.[ThuisScoreNV]						AS UitslagThuisScoreNv
	,md.[ThuisScoreS]						AS UitslagThuisScoreS
	,md.[UitScore]							AS UitslagUitScore
	,md.[UitScoreRegulier]					AS UitslagUitScoreRegulier
	,md.[UitScoreNV]						AS UitslagUitScoreNv
	,md.[UitScoreS]							AS UitslagUitScoreS
	,m.[verenigingswedstrijd]				AS IsVerenigingsWedstrijd
	,NULL								    AS IsThuisUitWedstrijd
	,md.[Opmerkingen]						AS DivOpmerkingen
	,md.[VerenigingScheidsrechterCode]		AS DivOfficialScheidsrechterCode
	,md.[VerenigingScheidsrechter]			AS DivOfficialScheidsrechter
	,md.[OverigeOfficialCode]				AS DivOfficialOverigeCode
	,md.[OverigeOfficial]					AS DivOfficialOverige
	,m.[ClubCode]							AS ClubCode
  FROM [his].[matches] m
  LEFT JOIN [his].[matchdetails] md ON CAST(md.InternCode AS bigint)=CAST(m.wedstrijdcode AS bigint)
  LEFT JOIN [his].[teams] tt ON tt.teamcode = m.thuisteamid AND (LEFT(tt.competitienaam,6) = LEFT(md.competitietype,6) OR md.PouleCode=tt.poulecode)
  LEFT JOIN [his].[teams] tu ON tu.teamcode = m.uitteamid   AND (LEFT(tu.competitienaam,6) = LEFT(md.competitietype,6) OR md.PouleCode=tu.poulecode)
  WHERE tt.teamnaam IS NULL
	AND tu.teamnaam IS NULL
');
GO

-- ============================================================
-- #707: AVG-retentieprocedures — CREATE OR ALTER, niet IF NOT EXISTS
--
-- Deze procedures stonden eerder verderop in dit script als
-- 'IF NOT EXISTS (... type = ''P'') BEGIN EXEC(N''CREATE PROCEDURE ...'') END'. De deploy-pipeline
-- publiceert geen dacpac — db-migrate runt uitsluitend dit script — en de procedures bestaan al
-- sinds een eerdere release. De guard was dus permanent onwaar en ELKE wijziging aan een van deze
-- procedures verdween geruisloos bij de deploy.
--
-- Dat was al ingetreden: de anonimisering van planner.EmailVerwerking.FoutMelding (#420) stond wel
-- in Database/planner/System Stored Procedures/sp_CleanupEmailVerwerking.sql en in de CHANGELOG,
-- maar niet in de gedeployde procedure. Een foutmelding kan een e-mailadres of berichtfragment
-- bevatten, dus productie anonimiseerde een persoonsgegeven niet.
--
-- CREATE OR ALTER mag niet binnen IF/BEGIN staan (moet het eerste statement van de batch zijn),
-- vandaar één eigen batch per procedure — hetzelfde patroon als de #595-sectie hierboven.
--
-- Deze sectie staat bewust NA het aanmaken van de schema's avg en planner: CREATE OR ALTER draait
-- onvoorwaardelijk en faalt op een verse database als het schema nog niet bestaat. De tabellen
-- hoeven nog niet te bestaan (deferred name resolution), maar het schema wel.
--
-- Definities één-op-één gelijk aan de bronbestanden onder
-- Database/{planner,avg,dbo}/System Stored Procedures/ — wijzig een procedure dus altijd op BEIDE
-- plekken. #781 voegde sp_CleanupAppSettingsAudit toe (dbo-schema, bestaat al bij CREATE TABLE
-- hierboven, dus geen schema-afhankelijkheid zoals bij de andere vier).
-- ============================================================

-- QUOTED_IDENTIFIER ON expliciet vóór deze procedure (#1568): de procedure wijzigt tabellen met een gefilterde index/
-- computed column, en de instelling wordt bij CREATE vastgelegd. sqlcmd zet hem standaard OFF.
SET QUOTED_IDENTIFIER ON;
GO

-- Bron: Database/planner/System Stored Procedures/sp_CleanupClassificatieCorrectie.sql  (#424)
CREATE OR ALTER PROCEDURE [planner].[sp_CleanupClassificatieCorrectie]
AS
BEGIN
    SET NOCOUNT ON;

    -- AANROEPVOLGORDE: deze procedure loopt vóór sp_CleanupEmailVerwerking, maar de correctheid
    -- hangt daar niet van af. Eerder stond hier dat de volgorde de FK-afhankelijkheid met
    -- planner.EmailVerwerking afdekte — dat was onjuist en misleidend. Deze procedure verwijdert
    -- correctierijen alleen op hun EIGEN leeftijd, en een correctierij kan jonger zijn dan de rij
    -- waarnaar hij verwijst. Een 91 dagen oude e-mailrij met een 51 dagen oude correctie bleef zo
    -- achter en liet de DELETE in sp_CleanupEmailVerwerking structureel op een FK-schending
    -- vastlopen. Het opruimen van die verwijzingen gebeurt daarom in sp_CleanupEmailVerwerking
    -- zelf, met exact dezelfde grens die bepaalt welke ouderrijen verdwijnen.

    -- Beide grenzen eenmalig uit GETUTCDATE(): anders kan een rij tussen de UPDATE en de DELETE
    -- door van venster wisselen.
    DECLARE @AnonimiseerVanaf DATETIME = DATEADD(DAY, -30, GETUTCDATE());
    DECLARE @VerwijderVoor    DATETIME = DATEADD(DAY, -90, GETUTCDATE());

    -- #1568 deel C: uitsluitend herkomst 'Reply'. Een admin-leermoment is permanent (besluit eigenaar
    -- 2026-10-06): de samenvatting is door de beheerder geredigeerd en door de PII-arme sanering gehaald,
    -- en het leermoment verliest zijn waarde als het na 30 dagen leeg wordt of na 90 dagen verdwijnt.

    -- Fase 1: anonimiseer samenvattingen in records 30-90 dagen oud
    UPDATE [planner].[ClassificatieCorrectie]
    SET [OrigineleSamenvatting] = NULL,
        [CorrectieSamenvatting] = NULL,
        [mta_modified]          = GETUTCDATE()
    WHERE [Herkomst] = N'Reply'
      AND [mta_inserted] < @AnonimiseerVanaf
      AND [mta_inserted] >= @VerwijderVoor
      AND ([OrigineleSamenvatting] IS NOT NULL
           OR [CorrectieSamenvatting] IS NOT NULL);

    -- Fase 2: verwijder records ouder dan 90 dagen — de eigen bewaartermijn van deze tabel.
    -- Correctierijen die jonger zijn maar naar een te verwijderen e-mailrij verwijzen, worden
    -- opgeruimd door sp_CleanupEmailVerwerking (fase 2a).
    DELETE FROM [planner].[ClassificatieCorrectie]
    WHERE [Herkomst] = N'Reply'
      AND [mta_inserted] < @VerwijderVoor;
END;
GO

-- QUOTED_IDENTIFIER ON expliciet vóór deze procedure (#1568): de procedure wijzigt tabellen met een gefilterde index/
-- computed column, en de instelling wordt bij CREATE vastgelegd. sqlcmd zet hem standaard OFF.
SET QUOTED_IDENTIFIER ON;
GO

-- Bron: Database/planner/System Stored Procedures/sp_CleanupEmailVerwerking.sql  (#208 / #420)
CREATE OR ALTER PROCEDURE [planner].[sp_CleanupEmailVerwerking]
AS
BEGIN
    SET NOCOUNT ON;

    -- De bewaartermijn van planner.EmailVerwerking staat hier op ÉÉN plek. Beide grenzen worden
    -- eenmalig uit GETUTCDATE() berekend: anders kan een rij tussen twee statements door van
    -- venster wisselen (geanonimiseerd maar niet verwijderd, of omgekeerd).
    DECLARE @AnonimiseerVanaf DATETIME = DATEADD(DAY, -30, GETUTCDATE());
    DECLARE @VerwijderVoor    DATETIME = DATEADD(DAY, -90, GETUTCDATE());

    -- Fase 1: anonimiseer PII in rijen van 30-90 dagen oud
    -- Afzender en Onderwerp zijn NOT NULL → vervangen door placeholder.
    -- Nullbare velden worden op NULL gezet, inclusief FoutMelding (#420): een foutmelding bevat
    -- vaak het e-mailadres of een fragment van het bericht en is dus zelf een persoonsgegeven.
    --
    -- NIET aanraken: [IsBeantwoord] en [VerzendPogingOpUtc] (#718, #716). Dat zijn geen
    -- persoonsgegevens — een boolean en een tijdstip zeggen niets over een persoon — en ze dragen
    -- twee harde grenzen: "wij hebben hierop geantwoord" (replydetectie én duplicaatbescherming) en
    -- "er is een verzendpoging met onbekende uitkomst". Werden die mee geanonimiseerd, dan zou een
    -- reply na 31 dagen niet meer als reply worden herkend en zou een oud bericht een tweede
    -- antwoord kunnen krijgen. Voeg ze dus nooit toe aan de SET-lijst hieronder.
    UPDATE [planner].[EmailVerwerking]
    SET [Afzender]          = '[geanonimiseerd]',
        [Onderwerp]         = '[geanonimiseerd]',
        [VerstuurdNaar]     = NULL,
        [EmailBody]         = NULL,
        [AntwoordEmail]     = NULL,
        [PlannerResponse]   = NULL,
        [GeextraheerdeData] = NULL,
        [FoutMelding]       = NULL,
        [mta_modified]      = GETUTCDATE()
    WHERE [mta_inserted] < @AnonimiseerVanaf
      AND [mta_inserted] >= @VerwijderVoor
      AND ([Afzender] <> '[geanonimiseerd]'
           OR [EmailBody] IS NOT NULL
           OR [AntwoordEmail] IS NOT NULL
           OR [PlannerResponse] IS NOT NULL
           OR [GeextraheerdeData] IS NOT NULL
           OR [FoutMelding] IS NOT NULL);

    -- Fase 2a: verwijder correctierijen die verwijzen naar een rij die hieronder verdwijnt.
    --
    -- planner.ClassificatieCorrectie heeft twee foreign keys naar deze tabel
    -- (FK_..._Origineel en FK_..._Correctie) zonder ON DELETE CASCADE. Cascade is hier ook geen
    -- optie: twee cascadepaden vanuit dezelfde tabel naar dezelfde ouder weigert SQL Server met
    -- Msg 1785 ("may cause cycles or multiple cascade paths").
    --
    -- Een correctierij kan JONGER zijn dan de rij waarnaar hij verwijst — replydetectie kent geen
    -- tijdgrens, dus een reply op dag 40 hoort bij een bericht van dag 0. De eigen 90-dagenregel in
    -- sp_CleanupClassificatieCorrectie ruimt die correctierij dan niet op. Zonder deze DELETE
    -- faalt fase 2b op een FK-schending, gooit de aanroepende Function de fout door en wordt er
    -- vanaf dat moment nooit meer iets verwijderd: elke wekelijkse run klapt op dezelfde rij en de
    -- bewaartermijn van 90 dagen wordt structureel niet gehaald.
    --
    -- Deze opruiming staat bewust in DEZE procedure: dezelfde @VerwijderVoor bepaalt welke
    -- ouderrijen verdwijnen en welke verwijzingen dus mee moeten. De twee kunnen daardoor niet uit
    -- elkaar lopen, en de aanroepvolgorde van de twee cleanup-procedures is niet langer bepalend
    -- voor de correctheid.
    DELETE cc
    FROM [planner].[ClassificatieCorrectie] cc
    WHERE cc.[Herkomst] = N'Reply'   -- #1568 deel C: een admin-leermoment heeft geen FK en is permanent
      AND EXISTS (
        SELECT 1
        FROM [planner].[EmailVerwerking] ev
        WHERE ev.[Id] IN (cc.[OrigineleVerwerkingId], cc.[CorrectionVerwerkingId])
          AND ev.[mta_inserted] < @VerwijderVoor
    );

    -- Fase 2b: verwijder rijen ouder dan 90 dagen
    DELETE FROM [planner].[EmailVerwerking]
    WHERE [mta_inserted] < @VerwijderVoor;

    -- #1568 deel C: de wachtrij met onbekende teamteksten bewaart een gesaneerde teamschrijfwijze plus een
    -- verwerking-id als aanwijzing. Een regel die 90 dagen niet meer is gezien is verlopen, ook als hij nog
    -- 'open' staat — de aanwijzing verwijst dan toch naar een verwijderde verwerking.
    IF OBJECT_ID(N'[planner].[OnbekendeTeamTekst]', N'U') IS NOT NULL
        DELETE FROM [planner].[OnbekendeTeamTekst]
        WHERE [LaatstGezien] < @VerwijderVoor;
END;
GO

-- Bron: Database/avg/System Stored Procedures/sp_CleanupImportLog.sql  (#426)
CREATE OR ALTER PROCEDURE [avg].[sp_CleanupImportLog]
AS
BEGIN
    SET NOCOUNT ON;

    -- Fase 1: anonimiseer PII in records ouder dan 90 dagen
    -- ImporterendeDoor is een persoonsgegeven (Entra display name).
    -- CsvBestand kan herleidbare info bevatten.
    UPDATE [avg].[ImportLog]
    SET [ImporterendeDoor] = NULL,
        [CsvBestand]       = NULL
    WHERE [ImportDatum] < DATEADD(DAY, -90, GETUTCDATE())
      AND ([ImporterendeDoor] IS NOT NULL
           OR [CsvBestand] IS NOT NULL);

    -- Fase 2: verwijder records ouder dan 1 jaar (gelijk aan avg.Teambegeleiding-retentie)
    DELETE FROM [avg].[ImportLog]
    WHERE [ImportDatum] < DATEADD(YEAR, -1, GETUTCDATE());
END;
GO

-- Bron: Database/avg/System Stored Procedures/sp_CleanupTeambegeleiding.sql  (#238)
CREATE OR ALTER PROCEDURE [avg].[sp_CleanupTeambegeleiding]
AS
BEGIN
    SET NOCOUNT ON;

    -- Verwijder rijen ouder dan 1 jaar.
    -- Vangnet voor het geval het importscript (TRUNCATE + herinsert) langere tijd
    -- niet gedraaid heeft. Actieve begeleiders worden bij elke import ververst
    -- en hebben altijd een recente mta_imported.
    DELETE FROM [avg].[Teambegeleiding]
    WHERE [mta_imported] < DATEADD(YEAR, -1, GETUTCDATE());
END;
GO

-- Bron: Database/dbo/System Stored Procedures/sp_CleanupAppSettingsAudit.sql  (#781)
--
-- AVG art. 5 lid 1 sub e: dbo.AppSettingsAudit had geen bewaartermijn. [GewijzigdDoor] is een
-- Entra-gebruikersnaam en [OudeWaarde]/[NieuweWaarde] kunnen e-mailadressen bevatten — beide
-- persoonsgegevens. Bewaartermijn is UITGANGSPUNT (730 dagen), geen definitief beleid — zie de
-- volledige toelichting in het bronbestand. Configureerbaar via
-- dbo.AppSettings.AppSettingsAuditBewaarDagen. Bewust géén anonimiseer-fase zoals bij de vier
-- procedures hierboven: het doel van dit log IS "wie heeft wat gewijzigd", dus een tussentijdse
-- anonimisering zou de traceerbaarheid ondermijnen zonder het risico wezenlijk te verkleinen.
CREATE OR ALTER PROCEDURE [dbo].[sp_CleanupAppSettingsAudit]
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @BewaarDagen INT;

    -- Primaire club (niet de ALLSTARS-democlub) is leidend voor deployment-brede instellingen,
    -- zelfde patroon als elders in dit script (#598/#740).
    SELECT TOP 1 @BewaarDagen = [AppSettingsAuditBewaarDagen]
    FROM [dbo].[AppSettings]
    WHERE [ClubCode] <> 'ALLSTARS'
    ORDER BY [ClubCode];

    -- Vangnet: alleen de democlub aanwezig, of de kolom bevat NULL door een pre-migratie rij.
    IF @BewaarDagen IS NULL
        SELECT TOP 1 @BewaarDagen = [AppSettingsAuditBewaarDagen]
        FROM [dbo].[AppSettings]
        ORDER BY [ClubCode];

    -- Kolom ontbreekt (nog niet gemigreerd) of bevat een onzinnige waarde: val terug op de
    -- gedocumenteerde default in plaats van nooit op te ruimen.
    IF @BewaarDagen IS NULL OR @BewaarDagen <= 0
        SET @BewaarDagen = 730;

    DELETE FROM [dbo].[AppSettingsAudit]
    WHERE [Tijdstip] < DATEADD(DAY, -@BewaarDagen, GETUTCDATE());
END;
GO

-- Bron: Database/dbo/System Stored Procedures/sp_CleanupSportlinkMutationAudit.sql  (#1114)
--
-- AVG art. 5 lid 1 sub e: dbo.SportlinkMutationAudit had geen bewaartermijn. [TriggerdDoor] is een
-- Entra-gebruikersnaam/UPN — een persoonsgegeven. Bewaartermijn is UITGANGSPUNT (365 dagen), geen
-- definitief beleid — zie het bronbestand. Configureerbaar via
-- dbo.AppSettings.SportlinkMutationAuditBewaarDagen. Enkele fase, zelfde redenering als
-- sp_CleanupAppSettingsAudit hierboven.
CREATE OR ALTER PROCEDURE [dbo].[sp_CleanupSportlinkMutationAudit]
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @BewaarDagen INT;

    -- Primaire club (niet de ALLSTARS-democlub) is leidend voor deployment-brede instellingen,
    -- zelfde patroon als sp_CleanupAppSettingsAudit (#598/#740).
    SELECT TOP 1 @BewaarDagen = [SportlinkMutationAuditBewaarDagen]
    FROM [dbo].[AppSettings]
    WHERE [ClubCode] <> 'ALLSTARS'
    ORDER BY [ClubCode];

    -- Vangnet: alleen de democlub aanwezig, of de kolom bevat NULL door een pre-migratie rij.
    IF @BewaarDagen IS NULL
        SELECT TOP 1 @BewaarDagen = [SportlinkMutationAuditBewaarDagen]
        FROM [dbo].[AppSettings]
        ORDER BY [ClubCode];

    -- Ontbrekende of onzinnige waarde: val terug op de gedocumenteerde default in plaats van nooit
    -- op te ruimen — een configuratiefout mag niet stilzwijgend in een AVG-overtreding ontaarden.
    IF @BewaarDagen IS NULL OR @BewaarDagen <= 0
        SET @BewaarDagen = 365;

    DELETE FROM [dbo].[SportlinkMutationAudit]
    WHERE [Tijdstip] < DATEADD(DAY, -@BewaarDagen, GETUTCDATE());
END;
GO

-- ============================================================
-- #635: AllStars FC demodata (idempotent)
--
-- De AppSettings-rij voor ALLSTARS werd hierboven al aangemaakt, maar de bijbehorende demodata
-- stond uitsluitend in scripts/migrations/002-seed-allstars-fc.sql. Die map wordt handmatig
-- uitgevoerd en is nooit tegen productie gelopen: de democlub bestond wel, maar had geen velden,
-- geen speeltijden en geen teams. De testmodus in de Admin GUI was daardoor een leeg scherm, en
-- clubs die de repo forken kregen geen werkende demo-omgeving.
--
-- Staat bewust aan het EINDE van dit script: alle betrokken tabellen en kolommen zijn dan
-- gegarandeerd aangemaakt door de blokken hierboven.
--
-- AVG: uitsluitend fictieve gegevens conform de vastgelegde uitzondering in CLAUDE.md --
-- voornamen zonder achternaam en het gereserveerde .test-TLD (RFC 2606), dat publiek niet bestaat.
-- Alleen rijen met ClubCode = 'ALLSTARS'; nooit gebruikt voor een echte club.
--
-- Speeldata worden relatief aan de deploydatum berekend. De oorspronkelijke seed had juni/juli 2026
-- hardcoded, waardoor de demo na die periode alleen verleden wedstrijden toonde.
-- ============================================================
DECLARE @DemoClub NVARCHAR(20) = 'ALLSTARS';

-- Alleen seeden als de democlub bestaat -- een fork die hem weghaalt houdt een schone database.
IF EXISTS (SELECT 1 FROM [dbo].[AppSettings] WHERE [ClubCode] = @DemoClub)
BEGIN
    -- Velden: nummers 101-103 vermijden een PK-conflict met de primaire club
    -- (PK_Velden staat op VeldNummer alleen).
    IF NOT EXISTS (SELECT 1 FROM [dbo].[Velden] WHERE [ClubCode] = @DemoClub)
        INSERT INTO [dbo].[Velden] ([VeldNummer], [VeldNaam], [VeldType], [HeeftKunstlicht], [Actief], [ClubCode])
        VALUES (101, 'Kunstgras 1', 'kunstgras',  1, 1, @DemoClub),
               (102, 'Kunstgras 2', 'kunstgras',  1, 1, @DemoClub),
               (103, 'Gras',        'natuurgras', 0, 1, @DemoClub);

    -- VeldBeschikbaarheid: DagVanWeek volgt dezelfde conventie als de rest van de applicatie —
    -- 1=maandag ... 7=zondag (zie PlannerAvailabilityRepository, dat .NET DayOfWeek.Sunday (0)
    -- expliciet omzet naar 7) — niet de .NET-native DayOfWeek-waarden. Een eerdere versie van deze
    -- seed gebruikte per abuis .NET DayOfWeek en zaaide daardoor maar 2 van de 7 dagen, met de
    -- "zondag"-rij als DagVanWeek=0 (geen match in DagNaam() en onvindbaar voor de planner, die
    -- altijd op 7 zoekt) — zie #812.
    -- 08:30-22:00 sluit aan op wat een club in de praktijk aanhoudt en is ruim genoeg voor de
    -- 14 thuiswedstrijden per speeldag; met een krapper venster loopt de planner over zijn
    -- beschikbaarheid heen en eindigt de demo met een onrealistisch schema.
    --
    -- Idempotente correctie (i.p.v. IF NOT EXISTS ... INSERT): een omgeving die al met de foutieve
    -- #812-seed is gevuld, herstelt zichzelf zo alsnog bij de volgende deploy, in plaats van dat de
    -- oude IF NOT EXISTS-guard verdere seeding blokkeert omdat er al (foutieve) rijen bestaan.
    UPDATE [dbo].[VeldBeschikbaarheid]
    SET [DagVanWeek] = 7
    WHERE [ClubCode] = @DemoClub AND [DagVanWeek] = 0;

    INSERT INTO [dbo].[VeldBeschikbaarheid]
        ([VeldNummer], [DagVanWeek], [BeschikbaarVanaf], [BeschikbaarTot], [GebruikZonsondergang], [ClubCode])
    SELECT v.[VeldNummer], d.[Dag], '08:30', '22:00', 0, @DemoClub
    FROM (VALUES (101), (102), (103)) AS v([VeldNummer])
    CROSS JOIN (VALUES (1), (2), (3), (4), (5), (6), (7)) AS d([Dag])
    WHERE NOT EXISTS (
        SELECT 1 FROM [dbo].[VeldBeschikbaarheid] vb
        WHERE vb.[ClubCode] = @DemoClub AND vb.[VeldNummer] = v.[VeldNummer] AND vb.[DagVanWeek] = d.[Dag]
    );

    -- Speeltijden: overgenomen van de primaire club in plaats van hardcoded. Dit zijn
    -- KNVB-standaarden, dus zo blijft de demo consistent met wat de club zelf heeft ingesteld
    -- (inclusief de correcties uit #291).
    IF NOT EXISTS (SELECT 1 FROM [dbo].[Speeltijden] WHERE [ClubCode] = @DemoClub)
        INSERT INTO [dbo].[Speeltijden]
            ([Leeftijd], [Veldafmeting], [WedstrijdTotaal], [WedstrijdHelft], [WedstrijdRust], [WedstrijdHelften], [ClubCode])
        SELECT [Leeftijd], [Veldafmeting], [WedstrijdTotaal], [WedstrijdHelft], [WedstrijdRust], [WedstrijdHelften], @DemoClub
        FROM [dbo].[Speeltijden]
        WHERE [ClubCode] = (SELECT MIN([ClubCode]) FROM [dbo].[AppSettings] WHERE [ClubCode] <> @DemoClub);

    -- TeamRegels (#862): één voorbeeldrij voor de democlub, zelfde vorm als de primaire-club-rij
    -- hierboven maar dan voor "AllStars Heren 1" — de teamnaam die de his.teams-seed
    -- (scripts/migrations/003-seed-allstars-demo-matches.sql) voor categorie "Heren" nummer 1
    -- aanmaakt. Geen FK op TeamNaam, dus deze rij kan onafhankelijk van die (mogelijk nog niet
    -- gelopen) seed bestaan.
    IF NOT EXISTS (SELECT 1 FROM [dbo].[TeamRegels] WHERE [ClubCode] = @DemoClub)
        INSERT INTO [dbo].[TeamRegels] ([TeamNaam], [RegelType], [WaardeMinuten], [Prioriteit], [Actief], [Opmerking], [ClubCode])
        VALUES ('AllStars Heren 1', 'BufferVoor', 60, 10, 1,
                '1 uur voor de wedstrijd geen andere wedstrijden op hetzelfde veld', @DemoClub);

    -- #856 (architectuurbesluit "Optie B", 2026-08-30): his.teams/his.matches worden niet door dit
    -- script aangemaakt maar door de ETL bij de eerste Sportlink-sync. Op een verse clubinstallatie
    -- bestaan ze dus nog niet op het moment dat dit script draait. De team-/teambegeleiding-/
    -- wedstrijddemo staat daarom niet meer in dit script (dat gaf voorheen een stille PRINT+RETURN
    -- zonder enige foutmelding, #856) maar in het losse, expliciet aan te roepen
    -- scripts/migrations/003-seed-allstars-demo-matches.sql — uit te voeren NA de eerste sync.
    -- RAISERROR (i.p.v. de vorige PRINT) is machineleesbaar: zichtbaar als "Msg 50000, Level 10" in
    -- elke sqlcmd-uitvoer, dezelfde greppable vorm als andere gerapporteerde fouten in dit project.
    IF OBJECT_ID('his.teams') IS NULL OR OBJECT_ID('his.matches') IS NULL
        RAISERROR('AllStars-demodata (#856): his.teams/his.matches bestaan nog niet (eerste Sportlink-sync nog niet gelopen) — voer scripts/migrations/003-seed-allstars-demo-matches.sql uit zodra die sync gelopen heeft.', 10, 1) WITH NOWAIT;
    ELSE
        RAISERROR('AllStars-demodata (#856): his.teams/his.matches bestaan al — voer scripts/migrations/003-seed-allstars-demo-matches.sql uit om team-/wedstrijddemo te (her)seeden.', 10, 1) WITH NOWAIT;
END
GO

-- ============================================================
-- v2 — #666: standaard voorkeurstijd per leeftijdscategorie
-- ------------------------------------------------------------
-- De planner gebruikt deze tijd als een team géén eigen rij in dbo.TeamVoorkeurTijden heeft voor de
-- speeldag. Zonder deze kolom viel zo'n team terug op "het eerst beschikbare gat", zonder tijdsdoel.
-- NULL blijft toegestaan en betekent nog steeds: geen streeftijd.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Speeltijden') AND name = 'StandaardVoorkeurTijd')
    ALTER TABLE [dbo].[Speeltijden] ADD [StandaardVoorkeurTijd] TIME NULL;
GO

-- Initiële waarden — uitsluitend voor rijen die nog geen tijd hebben, zodat een beheerder die de
-- tijden zelf heeft aangepast niet overschreven wordt. Per club, voor ALLE clubs in deze database.
-- Bewust géén waarde voor JO6/JO7/MO7 (jongste jeugd) en JO23/MO20/MO23: daarvoor is geen beleid
-- vastgesteld. Die categorieën houden NULL en dus het bestaande gedrag (eerst beschikbare slot).
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Speeltijden') AND name = 'StandaardVoorkeurTijd')
BEGIN
    UPDATE s
    SET s.[StandaardVoorkeurTijd] = d.[Tijd]
    FROM [dbo].[Speeltijden] s
    INNER JOIN (VALUES
        ('JO8',  CAST('09:00' AS TIME)), ('JO9',  CAST('09:00' AS TIME)),
        ('MO8',  CAST('09:00' AS TIME)), ('MO9',  CAST('09:00' AS TIME)),
        ('JO10', CAST('10:00' AS TIME)), ('JO11', CAST('10:00' AS TIME)),
        ('JO12', CAST('10:00' AS TIME)), ('JO13', CAST('10:00' AS TIME)),
        ('MO10', CAST('10:00' AS TIME)), ('MO11', CAST('10:00' AS TIME)),
        ('MO12', CAST('10:00' AS TIME)), ('MO13', CAST('10:00' AS TIME)),
        ('JO14', CAST('11:00' AS TIME)), ('JO15', CAST('11:00' AS TIME)),
        ('MO14', CAST('11:00' AS TIME)), ('MO15', CAST('11:00' AS TIME)),
        ('JO16', CAST('12:00' AS TIME)), ('JO17', CAST('12:00' AS TIME)),
        ('JO18', CAST('12:00' AS TIME)), ('JO19', CAST('12:00' AS TIME)),
        ('MO16', CAST('12:00' AS TIME)), ('MO17', CAST('12:00' AS TIME)),
        ('MO18', CAST('12:00' AS TIME)), ('MO19', CAST('12:00' AS TIME)),
        ('G',    CAST('10:00' AS TIME)),
        ('VR',   CAST('14:30' AS TIME)), ('1-99', CAST('14:30' AS TIME))
    ) AS d([Leeftijd], [Tijd]) ON d.[Leeftijd] = s.[Leeftijd]
    WHERE s.[StandaardVoorkeurTijd] IS NULL;
END
GO

-- ============================================================
-- #1962 (WZ-ADR-014): aantal helften, totaal zonder buffer, en de KNVB-categorieën 35+ en VR30+.
-- Postgres-tegenhanger: Database.Postgres/migrations/054_speeltijden_helften.sql.
--   1. [WedstrijdHelften] (1 of 2, standaard 2). Toernooivormen zoals 35+ en VR30+ spelen één helft.
--   2. [WedstrijdTotaal] = helften × helft + rust, zonder buffer; de buffer staat op de optimalisatiepagina.
--      Rijen zonder helftduur (0) blijven ongemoeid. Idempotent: alleen afwijkende rijen.
--   3. 35+ en VR30+ voor elke club die al speeltijden heeft (ook de democlub, die hierboven zijn kopie kreeg):
--      1 × 20 min, geen rust, half veld, standaard voorkeurstijd 20:00. Een club die de categorie al heeft, houdt
--      zijn eigen rij. De kolom zelf wordt direct na CREATE TABLE dbo.Speeltijden toegevoegd.
-- ============================================================
UPDATE [dbo].[Speeltijden]
SET [WedstrijdTotaal] = [WedstrijdHelften] * [WedstrijdHelft] + [WedstrijdRust]
WHERE [WedstrijdHelft] > 0
  AND [WedstrijdTotaal] <> [WedstrijdHelften] * [WedstrijdHelft] + [WedstrijdRust];
GO
INSERT INTO [dbo].[Speeltijden]
    ([Leeftijd], [Veldafmeting], [WedstrijdTotaal], [WedstrijdHelft], [WedstrijdRust], [WedstrijdHelften],
     [StandaardVoorkeurTijd], [ClubCode])
SELECT v.[Leeftijd], 0.50, 20, 20, 0, 1, CAST('20:00' AS TIME), a.[ClubCode]
FROM (VALUES ('35+'), ('VR30+')) AS v([Leeftijd])
CROSS JOIN (SELECT DISTINCT [ClubCode] FROM [dbo].[Speeltijden]) AS a
WHERE NOT EXISTS (
    SELECT 1 FROM [dbo].[Speeltijden] t WHERE t.[Leeftijd] = v.[Leeftijd] AND t.[ClubCode] = a.[ClubCode]);
GO

-- #692/#696: canonieke teamidentiteit + aliassen voor de teamnaam-naar-ID vertaallaag.
-- Nog leeg op een verse deploy — vulling vanuit de nachtelijke Sportlink-sync volgt in #696.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.Teams'))
BEGIN
    CREATE TABLE [dbo].[Teams] (
        [TeamId]                 INT IDENTITY(1,1) NOT NULL,
        [ClubCode]               NVARCHAR(20)  NOT NULL,
        [Teamnaam]               NVARCHAR(100) NOT NULL,
        [TeamnaamGenormaliseerd] NVARCHAR(100) NOT NULL,
        [LeeftijdsCategorie]     NVARCHAR(50)  NULL,
        [LeeftijdNummer]         INT NULL,
        [TeamNummer]             INT NULL,
        [BkTeams]                NVARCHAR(100) NULL,
        [IsActief]               BIT NOT NULL CONSTRAINT [DF_Teams_IsActief] DEFAULT 1,
        [mta_inserted]           DATETIME NOT NULL CONSTRAINT [DF_Teams_Inserted] DEFAULT GETUTCDATE(),
        [mta_modified]           DATETIME NOT NULL CONSTRAINT [DF_Teams_Modified] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_Teams] PRIMARY KEY CLUSTERED ([TeamId] ASC),
        CONSTRAINT [UQ_Teams_Club_Teamnaam] UNIQUE ([ClubCode], [Teamnaam]),
        CONSTRAINT [UQ_Teams_Club_Genormaliseerd] UNIQUE ([ClubCode], [TeamnaamGenormaliseerd])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.TeamAliassen'))
BEGIN
    CREATE TABLE [dbo].[TeamAliassen] (
        [Id]                      INT IDENTITY(1,1) NOT NULL,
        [ClubCode]                NVARCHAR(20)  NOT NULL,
        [RuweTekst]               NVARCHAR(200) NOT NULL,
        [RuweTekstGenormaliseerd] NVARCHAR(200) NOT NULL,
        [TeamId]                  INT NOT NULL,
        [Bron]                    NVARCHAR(20)  NOT NULL,
        [Status]                  NVARCHAR(20)  NOT NULL CONSTRAINT [DF_TeamAliassen_Status] DEFAULT 'pending',
        [AantalKeerGebruikt]      INT NOT NULL CONSTRAINT [DF_TeamAliassen_AantalKeerGebruikt] DEFAULT 0,
        [mta_inserted]            DATETIME NOT NULL CONSTRAINT [DF_TeamAliassen_Inserted] DEFAULT GETUTCDATE(),
        [mta_modified]            DATETIME NOT NULL CONSTRAINT [DF_TeamAliassen_Modified] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_TeamAliassen] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_TeamAliassen_Teams] FOREIGN KEY ([TeamId]) REFERENCES [dbo].[Teams]([TeamId]),
        CONSTRAINT [UQ_TeamAliassen_Club_RuweTekst] UNIQUE ([ClubCode], [RuweTekst])
    );
END
GO

-- ============================================================
-- #712: planner.EmailVerwerking.Pogingen — pogingenteller voor de e-mailverwerking.
--
-- Waarom: een bericht waarvan de verwerking faalt (verzendfout, plannerfout, mislukte
-- AI-classificatie) blijft ongelezen in de inbox staan en komt bij elke poll terug. De Graph-query
-- pakt de 10 oudste ongelezen berichten, dus tien structureel falende berichten blokkeren de hele
-- wachtrij en kosten elke poll opnieuw een AI-call. Met deze teller geeft de processor na een vast
-- aantal pogingen op: bericht als gelezen markeren, status Fout, spoor in het email-log.
--
-- DEFAULT 0 en niet 1: bestaande rijen zijn al afgehandeld en mogen niet als "poging gedaan"
-- gelden. Nieuwe rijen worden door de code expliciet met Pogingen = 1 aangemaakt.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.EmailVerwerking') AND name = 'Pogingen')
    ALTER TABLE [planner].[EmailVerwerking] ADD [Pogingen] INT NOT NULL CONSTRAINT [DF_EmailVerwerking_Pogingen] DEFAULT 0;
GO

-- ============================================================
-- #707: dbo.AppSettings.ClubCode mag niet leeg zijn.
--
-- Waarom: LoadSettingsAsync zet een lege kolomwaarde als "" in de settings-cache. Code die alleen op
-- NULL controleerde (?? throw) liet die waarde door, waarna elke query met [ClubCode] = '' een lege
-- set opleverde. Voor de uitsluitingslijst van de e-mailverwerking betekende dat: uitgesloten
-- adressen werden alsnog verwerkt en beantwoord — fail-open op een AVG-maatregel. De C#-kant weigert
-- nu elke lege waarde (RequireClubCode); deze constraint is de tweede laag, ook voor handmatige
-- UPDATE's rechtstreeks op de database.
--
-- De ALTER mag de deploy niet laten falen: een bestaande rij met een lege ClubCode zou een
-- constraint-fout geven en daarmee de hele PostDeployment afbreken. Daarom eerst controleren —
-- schendende rij aanwezig, dan alleen waarschuwen (severity 10 = informatief, geen fout) en de
-- constraint overslaan. Zodra de beheerder de rij heeft gevuld legt de volgende deploy hem alsnog
-- aan. Idempotent: bestaat de constraint al (via het #598-blok hierboven, of via de dacpac uit
-- Database/dbo/Tables/AppSettings.sql), dan doet dit blok niets.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_AppSettings_ClubCode')
BEGIN
    IF EXISTS (SELECT 1 FROM [dbo].[AppSettings] WHERE LEN(LTRIM(RTRIM([ClubCode]))) = 0)
        RAISERROR('#707 WAARSCHUWING: dbo.AppSettings bevat een rij met een lege ClubCode. CK_AppSettings_ClubCode is NIET aangemaakt. Vul de ClubCode en voer de deploy opnieuw uit.', 10, 1) WITH NOWAIT;
    ELSE
        ALTER TABLE [dbo].[AppSettings] ADD CONSTRAINT [CK_AppSettings_ClubCode] CHECK (LEN(LTRIM(RTRIM([ClubCode]))) > 0);
END
GO
-- ============================================================
-- #700: dbo.TeamAliassen — uniciteit van de genormaliseerde sleutel naar de RUWE tekst.
--
-- Waarom: de sync koppelt nu elke schrijfwijze die in his.matches/his.teams voorkomt aan zijn
-- canonieke team, zodat het zoeken van een wedstrijd een exacte join op de ruwe naam wordt in plaats
-- van een LIKE-patroon. Meerdere ruwe schrijfwijzen horen dan juist naar dezelfde genormaliseerde
-- sleutel te wijzen ("[club] JO10-1" en "[club] O10-1" zijn hetzelfde team) — uniciteit op die
-- sleutel zou de tweede schrijfwijze weigeren.
--
-- Veilig voor bestaande installaties: de tabel is in de vorige release aangemaakt en wordt pas door
-- deze release gevuld, dus er kan geen bestaande rij zijn die de nieuwe constraint schendt. Mocht er
-- toch data staan met dubbele (ClubCode, RuweTekst), dan slaagt de ALTER niet en blijft de oude
-- constraint staan; dat wordt hieronder expliciet gemeld in plaats van de deploy te laten klappen.
-- ============================================================
IF EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.TeamAliassen'))
BEGIN
    IF EXISTS (SELECT 1 FROM sys.key_constraints
               WHERE name = 'UQ_TeamAliassen_Club_Genormaliseerd'
                 AND parent_object_id = OBJECT_ID('dbo.TeamAliassen'))
        ALTER TABLE [dbo].[TeamAliassen] DROP CONSTRAINT [UQ_TeamAliassen_Club_Genormaliseerd];

    IF NOT EXISTS (SELECT 1 FROM sys.key_constraints
                   WHERE name = 'UQ_TeamAliassen_Club_RuweTekst'
                     AND parent_object_id = OBJECT_ID('dbo.TeamAliassen'))
    BEGIN
        IF EXISTS (SELECT 1 FROM [dbo].[TeamAliassen]
                   GROUP BY [ClubCode], [RuweTekst] HAVING COUNT(*) > 1)
            PRINT 'WAARSCHUWING: dbo.TeamAliassen bevat dubbele (ClubCode, RuweTekst) — UQ_TeamAliassen_Club_RuweTekst NIET aangemaakt. Ruim de duplicaten op en draai dit script opnieuw.';
        ELSE
            ALTER TABLE [dbo].[TeamAliassen]
                ADD CONSTRAINT [UQ_TeamAliassen_Club_RuweTekst] UNIQUE ([ClubCode], [RuweTekst]);
    END

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = 'IX_TeamAliassen_Club_Genormaliseerd'
                     AND object_id = OBJECT_ID('dbo.TeamAliassen'))
        CREATE NONCLUSTERED INDEX [IX_TeamAliassen_Club_Genormaliseerd]
            ON [dbo].[TeamAliassen] ([ClubCode], [RuweTekstGenormaliseerd])
            INCLUDE ([TeamId], [Status]);
END
GO

-- ============================================================
-- #1280: expressie-gebaseerde indexen voor de UPPER()-sleutelvergelijkingen (vervolg op #1232).
--
-- De teamherkenning vergelijkt drie sleutelkolommen expliciet via UPPER() in plaats van te leunen
-- op de collatie (#820, zie het klassecommentaar in FunctionApp/TeamResolution/TeamCandidateRepository.cs).
-- De bestaande indexen liggen op de KALE kolommen en kunnen zo'n predicaat niet bedienen: SQL Server
-- laat een overbodige UPPER() staan, ook onder de case-insensitieve modelcollatie (1033, CI). De
-- vergelijking wordt dan een residueel predicaat ná de seek — of de seek vervalt helemaal.
--
-- Gemeten op SQL Server 2022, SQL_Latin1_General_CP1_CI_AS, 200.000 aliasrijen, met de echte
-- queryvorm uit FindValidatedAliasAsync (een OR over beide aliaskolommen):
--   voor : Clustered Index Scan, 3181 logische leesbewerkingen, ~40 ms CPU
--   na   : twee Index Seeks met de expressie IN het SEEK-predicaat, 6 leesbewerkingen, <1 ms CPU
--
-- Een persisted computed column is de SQL Server-tegenhanger van Postgres' expressie-index
-- (Database.Postgres/migrations/007 en 024). SQL Server matcht UPPER(kolom) uit de query
-- automatisch tegen de computed column, dus de C#-querytekst wijzigt niet en blijft gelijk aan die
-- van de Postgres-tier. Volledige afweging: docs/ARCHITECTUUR-DATABASE-TIERS.md §75.
--
-- Zuiver additief (§57): geen kolom, type of constraint wijzigt, dus de vorige codeversie blijft
-- werken op dit schema. De bestaande kale indexen blijven staan — TeamAliasLearningService en
-- PlannerMatchRepository vergelijken deze kolommen kaal en gebruiken ze wél.
--
-- SET QUOTED_IDENTIFIER ON is hier VERPLICHT en geen overbodige netheid: sqlcmd zet hem standaard
-- OFF, en SQL Server weigert dan zowel het aanmaken van een persisted computed column als het
-- indexeren ervan met Msg 1934. Zonder deze regel faalt de CI-job 'PostDeployment op verse
-- database' en daarmee de deploy. Alle dubbele aanhalingstekens in dit script staan in commentaar,
-- dus het omzetten raakt verder niets.
-- ============================================================
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.Teams'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns
                   WHERE object_id = OBJECT_ID('dbo.Teams') AND name = 'TeamnaamGenormaliseerdUpper')
        ALTER TABLE [dbo].[Teams]
            ADD [TeamnaamGenormaliseerdUpper] AS UPPER([TeamnaamGenormaliseerd]) PERSISTED;
END
GO

IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID('dbo.Teams') AND name = 'TeamnaamGenormaliseerdUpper')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = 'IX_Teams_Club_GenormaliseerdUpper'
                     AND object_id = OBJECT_ID('dbo.Teams'))
    CREATE NONCLUSTERED INDEX [IX_Teams_Club_GenormaliseerdUpper]
        ON [dbo].[Teams] ([ClubCode], [TeamnaamGenormaliseerdUpper])
        INCLUDE ([Teamnaam], [LeeftijdsCategorie], [IsActief]);
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.TeamAliassen'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns
                   WHERE object_id = OBJECT_ID('dbo.TeamAliassen') AND name = 'RuweTekstUpper')
        ALTER TABLE [dbo].[TeamAliassen]
            ADD [RuweTekstUpper] AS UPPER([RuweTekst]) PERSISTED;

    IF NOT EXISTS (SELECT 1 FROM sys.columns
                   WHERE object_id = OBJECT_ID('dbo.TeamAliassen') AND name = 'RuweTekstGenormaliseerdUpper')
        ALTER TABLE [dbo].[TeamAliassen]
            ADD [RuweTekstGenormaliseerdUpper] AS UPPER([RuweTekstGenormaliseerd]) PERSISTED;
END
GO

IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID('dbo.TeamAliassen') AND name = 'RuweTekstUpper')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = 'IX_TeamAliassen_Club_RuweTekstUpper'
                     AND object_id = OBJECT_ID('dbo.TeamAliassen'))
    CREATE NONCLUSTERED INDEX [IX_TeamAliassen_Club_RuweTekstUpper]
        ON [dbo].[TeamAliassen] ([ClubCode], [RuweTekstUpper])
        INCLUDE ([TeamId], [Status]);
GO

IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID('dbo.TeamAliassen') AND name = 'RuweTekstGenormaliseerdUpper')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = 'IX_TeamAliassen_Club_GenormaliseerdUpper'
                     AND object_id = OBJECT_ID('dbo.TeamAliassen'))
    CREATE NONCLUSTERED INDEX [IX_TeamAliassen_Club_GenormaliseerdUpper]
        ON [dbo].[TeamAliassen] ([ClubCode], [RuweTekstGenormaliseerdUpper])
        INCLUDE ([TeamId], [Status]);
GO

-- ============================================================
-- #718: planner.EmailVerwerking.IsBeantwoord — "wij hebben geantwoord" los van het adres.
--
-- Waarom: de AVG-retentie zet VerstuurdNaar na 30 dagen op NULL. Diezelfde kolom was óók het
-- criterium voor de replydetectie ("hoort deze inkomende mail bij een bericht dat wij beantwoord
-- hebben?") en sinds #712 de harde grens tegen een tweede antwoord. Eén kolom met twee betekenissen,
-- waarvan er één per definitie na 30 dagen verdwijnt: een reply op dag 31 — normaal bij een verzoek
-- dat weken vooruit ligt — werd niet meer als reply herkend, dus werd er ook geen leermoment meer
-- vastgelegd. Het zelflerende deel werkte daarmee alleen binnen 30 dagen, en dat stond nergens.
--
-- Backfill: elke rij waarvan we nog kunnen zien dat er geantwoord is, krijgt de vlag. Voor rijen die
-- al geanonimiseerd zijn én geen status 'AntwoordVerstuurd' hebben is dat niet meer te achterhalen;
-- die blijven 0. Dat is de veilige kant op: de statuslijst in EmailIdempotentie blijft een tweede,
-- onafhankelijke grens tegen een dubbel antwoord.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.EmailVerwerking') AND name = 'IsBeantwoord')
BEGIN
    ALTER TABLE [planner].[EmailVerwerking]
        ADD [IsBeantwoord] BIT NOT NULL CONSTRAINT [DF_EmailVerwerking_IsBeantwoord] DEFAULT 0;
END
GO

-- Aparte batch: de kolom moet bestaan vóór de UPDATE gecompileerd wordt.
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.EmailVerwerking') AND name = 'IsBeantwoord')
BEGIN
    UPDATE [planner].[EmailVerwerking]
    SET [IsBeantwoord] = 1
    WHERE [IsBeantwoord] = 0
      AND ([VerstuurdNaar] IS NOT NULL OR [Status] = 'AntwoordVerstuurd');
END
GO

-- ============================================================
-- #716: planner.EmailVerwerking.VerzendPogingOpUtc — verzendintentie vóór het versturen.
--
-- Waarom: de volgorde was versturen → vastleggen → als gelezen markeren. De grens die een tweede
-- antwoord moet voorkomen werd dus geschreven NÁDAT de mail al de deur uit was. Wordt de invocatie
-- precies daartussen hard afgebroken (functie-time-out van tien minuten, host-recycle, scale-in),
-- dan is het antwoord verstuurd, is VerstuurdNaar leeg, staat de status niet op definitief en is het
-- bericht nog ongelezen — en stuurt de volgende poll een tweede antwoord.
--
-- Deze kolom wordt gezet vlak vóór de verzendpoging en gewist zodra die aantoonbaar mislukt. Een
-- gevulde waarde bij IsBeantwoord = 0 betekent daarom precies: "verstuurd of misschien verstuurd,
-- uitkomst onbekend". De verwerking gaat dan naar Review in plaats van opnieuw te versturen, zodat
-- de coördinator beslist. De twee bekende varianten (databasefout bij het vastleggen, fout bij het
-- als-gelezen-markeren) waren al gedekt; dit dicht specifiek de harde afbreking.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.EmailVerwerking') AND name = 'VerzendPogingOpUtc')
BEGIN
    ALTER TABLE [planner].[EmailVerwerking] ADD [VerzendPogingOpUtc] DATETIME2 NULL;
END
GO

-- ============================================================
-- #715: één leermoment per (origineel, correctie)-paar.
--
-- Waarom: InsertClassificatieCorrectieAsync was een kale INSERT en de tabel had geen uniciteit op
-- het paar. Sinds de idempotentiefix van #712 wordt een niet-afgeronde verwerking op dezelfde rij
-- hervat, dus draait de correctiedetectie opnieuw en levert hetzelfde paar een tweede rij op — bij
-- drie toegestane pogingen tot drie identieke leermomenten. De beheerder moet die allemaal apart
-- valideren, en meervoudig goedgekeurd weegt hetzelfde voorbeeld onbedoeld zwaarder in de AI-prompt.
--
-- Bestaande duplicaten worden eerst opgeruimd: de oudste rij van elk paar blijft staan (laagste Id),
-- inclusief een eventueel al gezette validatiebeslissing. Zijn er duplicaten waarvan er één is
-- goedgekeurd en een andere niet, dan is "de oudste houden" een keuze — daarom wordt het aantal
-- opgeruimde rijen expliciet gemeld in de deploy-output in plaats van stil te verdwijnen.
-- ============================================================
IF EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('planner.ClassificatieCorrectie'))
   AND NOT EXISTS (SELECT 1 FROM sys.key_constraints
                   WHERE name = 'UQ_ClassificatieCorrectie_Paar'
                     AND parent_object_id = OBJECT_ID('planner.ClassificatieCorrectie'))
   -- #1568 deel C: sinds de gefilterde index UX_ClassificatieCorrectie_Paar (zie het blok bij de tabel) bestaat
   -- de UNIQUE-constraint bewust niet meer. Zonder deze guard zou elke deploy hem opnieuw aanleggen — en het
   -- ontdubbelen hieronder zou admin-leermomenten (paar NULL, NULL) als duplicaten verwijderen.
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = 'UX_ClassificatieCorrectie_Paar'
                     AND object_id = OBJECT_ID('planner.ClassificatieCorrectie'))
BEGIN
    DECLARE @DubbeleLeermomenten INT = 0;

    ;WITH Gerangschikt AS (
        SELECT [Id],
               ROW_NUMBER() OVER (
                   PARTITION BY [OrigineleVerwerkingId], [CorrectionVerwerkingId]
                   ORDER BY [Id]) AS Rang
        FROM [planner].[ClassificatieCorrectie]
    )
    DELETE FROM Gerangschikt WHERE Rang > 1;

    SET @DubbeleLeermomenten = @@ROWCOUNT;

    IF @DubbeleLeermomenten > 0
        RAISERROR('#715: %d dubbele leermomenten opgeruimd vóór het aanleggen van UQ_ClassificatieCorrectie_Paar (oudste rij per paar behouden).', 10, 1, @DubbeleLeermomenten) WITH NOWAIT;

    ALTER TABLE [planner].[ClassificatieCorrectie]
        ADD CONSTRAINT [UQ_ClassificatieCorrectie_Paar] UNIQUE ([OrigineleVerwerkingId], [CorrectionVerwerkingId]);
END
GO

-- ============================================================
-- #765: "Email Aan" op /teambegeleiding is nu bewerkbaar en bepaalt zelf de ontvangers van de
-- doorstuur-mail (tot 15, "naam" <adres>; ... ), in plaats van het ene server-side opgezochte
-- coach-adres. planner.EmailVerwerking.VerstuurdNaar (NVARCHAR(200)) was daar te krap voor —
-- 15 adressen van gemiddelde lengte passen daar niet in, en een stille kortwiek zou de audit-trail
-- corrumperen (INSERT/UPDATE zou falen op stringafkap of de waarde onopgemerkt afkappen).
-- ============================================================
IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('planner.EmailVerwerking')
      AND name = 'VerstuurdNaar'
      AND max_length < 2000 -- NVARCHAR: 2 bytes per teken, dus 2000 = 1000 tekens
)
    ALTER TABLE [planner].[EmailVerwerking] ALTER COLUMN [VerstuurdNaar] NVARCHAR(1000) NULL;
GO

-- ============================================================
-- #581: VeldPeriode — veldbeschikbaarheid per periode (zomerstop vs. competitie).
--
-- Een periode is een herbruikbaar regime met een vaste geldigheidsrange (bijv. "Zomerstop"
-- 2026-07-01 t/m 2026-08-16). VeldBeschikbaarheid.PeriodeId koppelt een venster aan zo'n periode;
-- NULL blijft het standaardregime. Achterwaartse compatibiliteit is de harde eis uit #581: een
-- club zonder periodes heeft alleen NULL-rijen en het gedrag is exact hetzelfde als vóór deze
-- feature. FunctionApp\Planner\Repositories\PlannerAvailabilityRepository.GetAvailableFieldsAsync
-- bepaalt per datum welke periode (indien aanwezig) actief is en gebruikt dán uitsluitend de
-- rijen met dat PeriodeId, anders uitsluitend de NULL-rijen — nooit een samenvoeging van beide,
-- want zomerstop en competitie zijn in dit issue expliciet tegengestelde regimes, geen aanvulling
-- op elkaar. Overlappende periodes voor dezelfde club worden bij het aanmaken/bijwerken al op
-- applicatieniveau geweigerd (AdminVeldPeriodeRepository) zodat er nooit meer dan één periode
-- tegelijk actief kan zijn.
-- ============================================================
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.VeldPeriode'))
BEGIN
    CREATE TABLE [dbo].[VeldPeriode] (
        [Id]       INT          IDENTITY(1,1) NOT NULL,
        [Naam]     NVARCHAR(50) NOT NULL,
        [DatumVan] DATE         NOT NULL,
        [DatumTot] DATE         NOT NULL,
        [Actief]   BIT          NOT NULL CONSTRAINT [DF_VeldPeriode_Actief] DEFAULT 1,
        [ClubCode] NVARCHAR(20) NOT NULL, -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
        CONSTRAINT [PK_VeldPeriode] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [CK_VeldPeriode_Datums] CHECK ([DatumTot] >= [DatumVan])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.VeldBeschikbaarheid') AND name = 'PeriodeId')
    ALTER TABLE [dbo].[VeldBeschikbaarheid] ADD [PeriodeId] INT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_VeldBeschikbaarheid_VeldPeriode')
    ALTER TABLE [dbo].[VeldBeschikbaarheid]
        ADD CONSTRAINT [FK_VeldBeschikbaarheid_VeldPeriode] FOREIGN KEY ([PeriodeId]) REFERENCES [dbo].[VeldPeriode]([Id]);
GO

-- #1138: SyncJobs — status van een sync-job op de "sync-jobs" Storage Queue. Vervangt de
-- fire-and-forget Task.Run in AdminSyncFunction.Trigger; SyncJobProcessor (QueueTrigger) werkt de
-- status bij naar running/succeeded/failed.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.SyncJobs'))
BEGIN
    CREATE TABLE [dbo].[SyncJobs] (
        [Id]             UNIQUEIDENTIFIER NOT NULL,
        [ClubCode]       NVARCHAR(20)     NOT NULL,
        [Status]         NVARCHAR(20)     NOT NULL CONSTRAINT [DF_SyncJobs_Status] DEFAULT ('pending'),
        [WeekOffsetFrom] INT              NOT NULL,
        [WeekOffsetTo]   INT              NOT NULL,
        [CreatedAt]      DATETIME2        NOT NULL CONSTRAINT [DF_SyncJobs_CreatedAt] DEFAULT (GETUTCDATE()),
        [StartedAt]      DATETIME2        NULL,
        [CompletedAt]    DATETIME2        NULL,
        [ErrorMessage]   NVARCHAR(1000)   NULL,
        CONSTRAINT [PK_SyncJobs] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
    CREATE NONCLUSTERED INDEX [IX_SyncJobs_ClubCode_CreatedAt] ON [dbo].[SyncJobs] ([ClubCode], [CreatedAt] DESC);
END
GO

-- #1839: pogingsteller voor het begrensde herstel van onderbroken sync-jobs. De claim telt een poging;
-- een afronding is aan het pogingnummer gebonden. Bestaande rijen krijgen 0. Additief en idempotent.
-- Postgres-tegenhanger: Database.Postgres/migrations/052_syncjobs_attempt.sql.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.SyncJobs') AND name = 'Attempt')
    ALTER TABLE [dbo].[SyncJobs] ADD [Attempt] INT NOT NULL CONSTRAINT [DF_SyncJobs_Attempt] DEFAULT (0);
GO
-- Een bestaande running-job is al één keer gestart en telt als poging 1 (anders krijgt hij bij herstel een
-- extra poging boven de limiet); pending-jobs blijven 0. Idempotent: raakt alleen running met teller 0.
UPDATE [dbo].[SyncJobs] SET [Attempt] = 1 WHERE [Status] = 'running' AND [Attempt] = 0;
GO

-- #1912: privacyveilige fasevoortgang van sync-jobs, met 30 dagen bewaartermijn.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SyncJobs') AND name = 'UX_SyncJobs_Id_ClubCode')
    CREATE UNIQUE NONCLUSTERED INDEX [UX_SyncJobs_Id_ClubCode] ON [dbo].[SyncJobs] ([Id], [ClubCode]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.SyncJobPhaseLog'))
BEGIN
    CREATE TABLE [dbo].[SyncJobPhaseLog] (
        [JobId]       UNIQUEIDENTIFIER NOT NULL,
        [ClubCode]    NVARCHAR(20)     NOT NULL,
        [Attempt]     INT              NOT NULL,
        [Phase]       NVARCHAR(30)     NOT NULL,
        [StartedAt]   DATETIME2        NOT NULL,
        [CompletedAt] DATETIME2        NULL,
        [Status]      NVARCHAR(20)     NOT NULL,
        [Fetched]     INT              NULL,
        [Added]       INT              NULL,
        [Updated]     INT              NULL,
        [Failed]      INT              NULL,
        [Progress]    INT              NULL,
        [Total]       INT              NULL,
        [ReasonCode]  NVARCHAR(40)     NULL,
        CONSTRAINT [PK_SyncJobPhaseLog] PRIMARY KEY CLUSTERED ([JobId], [Attempt], [Phase]),
        CONSTRAINT [FK_SyncJobPhaseLog_SyncJobs] FOREIGN KEY ([JobId], [ClubCode]) REFERENCES [dbo].[SyncJobs] ([Id], [ClubCode]) ON DELETE CASCADE,
        CONSTRAINT [CK_SyncJobPhaseLog_Attempt] CHECK ([Attempt] > 0),
        CONSTRAINT [CK_SyncJobPhaseLog_Phase] CHECK ([Phase] IN ('teams', 'programma', 'uitslagen', 'matchdetails', 'planner-view', 'canonicalisatie', 'reconciliatie', 'configuratie')),
        CONSTRAINT [CK_SyncJobPhaseLog_Status] CHECK ([Status] IN ('pending', 'running', 'succeeded', 'partial', 'failed', 'skipped')),
        CONSTRAINT [CK_SyncJobPhaseLog_ReasonCode] CHECK ([ReasonCode] IS NULL OR [ReasonCode] IN ('operation_failed', 'partial_failure', 'configuration_missing', 'egress_blocked', 'programme_truncated', 'reconciliation_skipped', 'source_failed', 'not_applicable')),
        CONSTRAINT [CK_SyncJobPhaseLog_Dates] CHECK ([CompletedAt] IS NULL OR [CompletedAt] >= [StartedAt]),
        CONSTRAINT [CK_SyncJobPhaseLog_Counts] CHECK (([Fetched] IS NULL OR [Fetched] >= 0) AND ([Added] IS NULL OR [Added] >= 0) AND ([Updated] IS NULL OR [Updated] >= 0) AND ([Failed] IS NULL OR [Failed] >= 0) AND ([Progress] IS NULL OR [Progress] >= 0) AND ([Total] IS NULL OR [Total] >= 0) AND ([Progress] IS NULL OR [Total] IS NULL OR [Progress] <= [Total]))
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SyncJobPhaseLog') AND name = 'IX_SyncJobPhaseLog_ClubCode_StartedAt')
    CREATE NONCLUSTERED INDEX [IX_SyncJobPhaseLog_ClubCode_StartedAt] ON [dbo].[SyncJobPhaseLog] ([ClubCode], [StartedAt] DESC);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SyncJobPhaseLog') AND name = 'IX_SyncJobPhaseLog_StartedAt')
    CREATE NONCLUSTERED INDEX [IX_SyncJobPhaseLog_StartedAt] ON [dbo].[SyncJobPhaseLog] ([StartedAt]);
GO

-- #1320: testnotitie gekoppeld aan een Sportlink-mutatiepoging — eigenaar-gestuurde
-- productieproef met trace van validatie en bevestiging. Postgres-tegenhanger:
-- Database.Postgres/migrations/028_sportlinkmutationaudit_notitie.sql.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.SportlinkMutationAudit') AND name = 'Notitie')
    ALTER TABLE [dbo].[SportlinkMutationAudit] ADD [Notitie] NVARCHAR(1000) NULL;
GO

-- #1437: teller voor het wedstrijdnummer van zelf aangemaakte oefenwedstrijden (YYMMDD + volgnummer per speeldag).
-- Postgres-tegenhanger: Database.Postgres/migrations/031_wedstrijdnummerteller.sql.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.WedstrijdnummerTeller'))
BEGIN
    CREATE TABLE [dbo].[WedstrijdnummerTeller] (
        [ClubCode]          NVARCHAR(20) NOT NULL,
        [Datum]             DATE         NOT NULL,
        [LaatsteVolgnummer] INT          NOT NULL,
        CONSTRAINT [PK_WedstrijdnummerTeller] PRIMARY KEY CLUSTERED ([ClubCode] ASC, [Datum] ASC)
    );
END
GO

-- #1437: clubinstelling Spelactiviteit (omschrijving of IdTag uit Sportlinks lijst). Postgres: migratie 032.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'SportlinkSpelactiviteit')
    ALTER TABLE [dbo].[AppSettings] ADD [SportlinkSpelactiviteit] NVARCHAR(100) NULL;
GO

-- #1459: PDF-export (QuestPDF Community) per club; standaard UIT tot een beheerder de voorwaarden bevestigt. Postgres: migratie 034.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'PdfExportIngeschakeld')
    ALTER TABLE [dbo].[AppSettings] ADD [PdfExportIngeschakeld] BIT NOT NULL CONSTRAINT [DF_AppSettings_PdfExportIngeschakeld] DEFAULT 0;
GO

-- #1568 deel D: zekerheidspoort per club; standaard AAN (onzekere antwoorden gaan ter review). Postgres: migratie 040.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'ZekerheidspoortActief')
    ALTER TABLE [dbo].[AppSettings] ADD [ZekerheidspoortActief] BIT NOT NULL CONSTRAINT [DF_AppSettings_ZekerheidspoortActief] DEFAULT 1;
GO

-- #1360: Functie (bijv. "Trainer/coach") naast Teamrol voor de badge op /teambegeleiding. Postgres: migratie 033.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('avg.Teambegeleiding') AND name = 'Functie')
    ALTER TABLE [avg].[Teambegeleiding] ADD [Functie] NVARCHAR(150) NULL;
GO

-- #764/#1476/#1478: feedbackmeldingen van alle gebruikers + technische context + inzagelog (avg-schema).
-- Postgres-tegenhanger: Database.Postgres/migrations/035_avg_feedback.sql. Bron: Database/avg/Tables/Feedback*.sql
-- en Database/avg/System Stored Procedures/sp_CleanupFeedback.sql.
-- QUOTED_IDENTIFIER ON: vereist voor de gefilterde index IX_avg_Feedback_Melder_Datum (zie #1280).
SET QUOTED_IDENTIFIER ON;
GO
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'avg')
    EXEC('CREATE SCHEMA [avg]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('avg.Feedback'))
BEGIN
    CREATE TABLE [avg].[Feedback] (
        [Id]                            INT              IDENTITY (1, 1) NOT NULL,
        [FeedbackId]                    UNIQUEIDENTIFIER NOT NULL,
        [ClubCode]                      NVARCHAR (20)    NOT NULL CONSTRAINT [CK_avg_Feedback_ClubCode] CHECK (LEN([ClubCode]) > 0),
        [Type]                          NVARCHAR (20)    NOT NULL,
        [Onderwerp]                     NVARCHAR (200)   NOT NULL,
        [Beschrijving]                  NVARCHAR (MAX)   NOT NULL,
        [VragenAntwoorden]              NVARCHAR (MAX)   NULL,
        [IssueBody]                     NVARCHAR (MAX)   NOT NULL,
        [MelderObjectId]                NVARCHAR (64)    NULL,
        [MelderNaam]                    NVARCHAR (200)   NULL,
        [MelderRol]                     NVARCHAR (20)    NOT NULL CONSTRAINT [DF_avg_Feedback_MelderRol] DEFAULT ('user'),
        [Pagina]                        NVARCHAR (200)   NULL,
        [AppVersie]                     NVARCHAR (20)    NULL,
        [IssueNummer]                   INT              NULL,
        [IssueUrl]                      NVARCHAR (300)   NULL,
        [Status]                        NVARCHAR (30)    NOT NULL CONSTRAINT [DF_avg_Feedback_Status] DEFAULT ('wacht-op-publicatie'),
        [IssueGeslotenOpUtc]            DATETIME2        NULL,
        [IssueStatusGecontroleerdOpUtc] DATETIME2        NULL,
        [IsGeanonimiseerd]              BIT              NOT NULL CONSTRAINT [DF_avg_Feedback_IsGeanonimiseerd] DEFAULT (0),
        [GeanonimiseerdOpUtc]           DATETIME2        NULL,
        [PublicatieGestartOpUtc]        DATETIME2        NULL,
        [mta_inserted]                  DATETIME2        NOT NULL CONSTRAINT [DF_avg_Feedback_mta_inserted] DEFAULT (GETUTCDATE()),
        [mta_modified]                  DATETIME2        NOT NULL CONSTRAINT [DF_avg_Feedback_mta_modified] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_avg_Feedback] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [UQ_avg_Feedback_FeedbackId] UNIQUE NONCLUSTERED ([FeedbackId])
    );
    CREATE NONCLUSTERED INDEX [IX_avg_Feedback_Club_Datum]
        ON [avg].[Feedback] ([ClubCode] ASC, [mta_inserted] DESC);
    CREATE NONCLUSTERED INDEX [IX_avg_Feedback_Club_Status]
        ON [avg].[Feedback] ([ClubCode] ASC, [Status] ASC, [mta_inserted] DESC);
    CREATE NONCLUSTERED INDEX [IX_avg_Feedback_Melder_Datum]
        ON [avg].[Feedback] ([ClubCode] ASC, [MelderObjectId] ASC, [mta_inserted] DESC)
        WHERE [MelderObjectId] IS NOT NULL;
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('avg.FeedbackTelemetrie'))
BEGIN
    CREATE TABLE [avg].[FeedbackTelemetrie] (
        [Id]           INT              IDENTITY (1, 1) NOT NULL,
        [FeedbackId]   UNIQUEIDENTIFIER NOT NULL,
        [ClubCode]     NVARCHAR (20)    NOT NULL,
        [Bron]         NVARCHAR (30)    NOT NULL,
        [Payload]      NVARCHAR (MAX)   NULL,
        [mta_inserted] DATETIME2        NOT NULL CONSTRAINT [DF_avg_FeedbackTelemetrie_mta_inserted] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_avg_FeedbackTelemetrie] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_avg_FeedbackTelemetrie_Feedback] FOREIGN KEY ([FeedbackId]) REFERENCES [avg].[Feedback] ([FeedbackId]) ON DELETE CASCADE
    );
    CREATE NONCLUSTERED INDEX [IX_avg_FeedbackTelemetrie_FeedbackId] ON [avg].[FeedbackTelemetrie] ([FeedbackId] ASC);
    CREATE NONCLUSTERED INDEX [IX_avg_FeedbackTelemetrie_Inserted] ON [avg].[FeedbackTelemetrie] ([mta_inserted] ASC);
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('avg.FeedbackInzageLog'))
BEGIN
    CREATE TABLE [avg].[FeedbackInzageLog] (
        [Id]                 INT              IDENTITY (1, 1) NOT NULL,
        [ClubCode]           NVARCHAR (20)    NOT NULL,
        [InzienDoorObjectId] NVARCHAR (64)    NULL,
        [InzienDoorNaam]     NVARCHAR (200)   NULL,
        [Actie]              NVARCHAR (20)    NOT NULL,
        [FeedbackId]         UNIQUEIDENTIFIER NULL,
        [Filter]             NVARCHAR (300)   NULL,
        [mta_inserted]       DATETIME2        NOT NULL CONSTRAINT [DF_avg_FeedbackInzageLog_mta_inserted] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_avg_FeedbackInzageLog] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
    CREATE NONCLUSTERED INDEX [IX_avg_FeedbackInzageLog_Club_Datum] ON [avg].[FeedbackInzageLog] ([ClubCode] ASC, [mta_inserted] DESC);
END
GO
-- Bron: Database/avg/System Stored Procedures/sp_CleanupFeedback.sql  (#764)
CREATE OR ALTER PROCEDURE [avg].[sp_CleanupFeedback]
    @NuUtc               DATETIME2,
    @IdentiteitMaanden   INT,
    @TelemetrieDagen     INT,
    @InzageMaanden       INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Geanonimiseerd INT, @Telemetrie INT, @Inzage INT;
    DECLARE @Grens DATETIME2 = DATEADD(MONTH, -@IdentiteitMaanden, @NuUtc);

    UPDATE [avg].[Feedback]
    SET [MelderObjectId]      = NULL,
        [MelderNaam]          = NULL,
        [IsGeanonimiseerd]    = 1,
        [GeanonimiseerdOpUtc] = @NuUtc,
        [mta_modified]        = @NuUtc
    WHERE [IsGeanonimiseerd] = 0
      AND (([IssueGeslotenOpUtc] IS NOT NULL AND [IssueGeslotenOpUtc] < @Grens)
           OR ([IssueNummer] IS NULL AND [mta_inserted] < @Grens));
    SET @Geanonimiseerd = @@ROWCOUNT;

    DELETE FROM [avg].[FeedbackTelemetrie] WHERE [mta_inserted] < DATEADD(DAY, -@TelemetrieDagen, @NuUtc);
    SET @Telemetrie = @@ROWCOUNT;

    DELETE FROM [avg].[FeedbackInzageLog] WHERE [mta_inserted] < DATEADD(MONTH, -@InzageMaanden, @NuUtc);
    SET @Inzage = @@ROWCOUNT;

    SELECT @Geanonimiseerd AS [Geanonimiseerd], @Telemetrie AS [TelemetrieVerwijderd], @Inzage AS [InzageVerwijderd];
END;
GO

-- #1701: inzagelog van de contactgegevens van teambegeleiding (avg-schema). Wie (Entra object-ID +
-- naam-momentopname, uit het Easy Auth-principal) vroeg wanneer de begeleiders van welk team op, en hoeveel
-- kaarten dat opleverde; nooit gegevens van de ingeziene begeleiders. Bewaartermijn 12 maanden via de
-- maandelijkse timer CleanupTeambegeleiding. Postgres-tegenhanger:
-- Database.Postgres/migrations/042_avg_teambegeleidinginzagelog.sql. Bron: Database/avg/Tables/TeambegeleidingInzageLog.sql
-- en Database/avg/System Stored Procedures/sp_CleanupTeambegeleidingInzageLog.sql.
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'avg')
    EXEC('CREATE SCHEMA [avg]');
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('avg.TeambegeleidingInzageLog'))
BEGIN
    CREATE TABLE [avg].[TeambegeleidingInzageLog] (
        [Id]                 INT            IDENTITY (1, 1) NOT NULL,
        [ClubCode]           NVARCHAR (20)  NOT NULL,
        [InzienDoorObjectId] NVARCHAR (64)  NULL,
        [InzienDoorNaam]     NVARCHAR (200) NULL,
        [Team]               NVARCHAR (100) NOT NULL,
        [AantalRijen]        INT            NOT NULL,
        [mta_inserted]       DATETIME2      NOT NULL CONSTRAINT [DF_avg_TeambegeleidingInzageLog_mta_inserted] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_avg_TeambegeleidingInzageLog] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
    CREATE NONCLUSTERED INDEX [IX_avg_TeambegeleidingInzageLog_Club_Datum] ON [avg].[TeambegeleidingInzageLog] ([ClubCode] ASC, [mta_inserted] DESC);
END
GO
-- Bron: Database/avg/System Stored Procedures/sp_CleanupTeambegeleidingInzageLog.sql  (#1701)
CREATE OR ALTER PROCEDURE [avg].[sp_CleanupTeambegeleidingInzageLog]
    @NuUtc         DATETIME2,
    @InzageMaanden INT
AS
BEGIN
    SET NOCOUNT ON;

    DELETE FROM [avg].[TeambegeleidingInzageLog] WHERE [mta_inserted] < DATEADD(MONTH, -@InzageMaanden, @NuUtc);

    SELECT @@ROWCOUNT AS [InzageVerwijderd];
END;
GO

-- ============================================================
-- #1547: business key van his.matchdetails — WedstrijdCode -> InternCode.
--
-- /wedstrijd-informatie noemt het wedstrijdNUMMER "wedstrijdnummer" (kolom WedstrijdCode). Dat is niet
-- uniek: clubwedstrijden hebben vaak nummer 1, waardoor detailrijen van verschillende wedstrijden
-- elkaar overschreven. InternCode is gelijk aan his.matches.wedstrijdcode en wél uniek.
-- Idempotent; his.* bestaat pas na de eerste sync.
-- Dubbele InternCodes (dezelfde wedstrijd) worden teruggebracht tot de meest recente rij. Oude rijen
-- zonder InternCode blijven bewaard (review #1547 R1: geen verlies van historische details) en
-- krijgen -WedstrijdCode als sleutel: uniek omdat de oude sleutel uniek was, en nooit gelijk aan een
-- echte (positieve) InternCode. Zo blijven kolom (NOT NULL) en index gelijk aan een verse installatie.
-- Herstartbaar: het tweede blok vult de sleutel opnieuw en maakt de index zolang die ontbreekt.
-- ============================================================
UPDATE [mta].[source_target_mapping]
SET [source_pk] = '[InternCode]', [target_pk] = 'bk_InternCode INT'
WHERE [source_schema] = 'stg' AND [source_entity] = 'matchdetails'
  AND [target_schema] = 'his' AND [target_entity] = 'matchdetails'
  AND ([source_pk] <> '[InternCode]' OR [target_pk] <> 'bk_InternCode INT');
GO

IF OBJECT_ID('his.matchdetails') IS NOT NULL
   AND COL_LENGTH('his.matchdetails', 'bk_WedstrijdCode') IS NOT NULL
   AND COL_LENGTH('his.matchdetails', 'bk_InternCode') IS NULL
BEGIN
    EXEC(N'
        WITH r AS (
            SELECT ROW_NUMBER() OVER (PARTITION BY [InternCode]
                                      ORDER BY [mta_modified] DESC, [mta_inserted] DESC) AS rn
            FROM [his].[matchdetails]
            WHERE [InternCode] IS NOT NULL)
        DELETE FROM r WHERE rn > 1;');
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('his.matchdetails') AND name = 'UQ_matchdetails_bk')
        EXEC(N'DROP INDEX [UQ_matchdetails_bk] ON [his].[matchdetails];');
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('his.matchdetails') AND name = 'IX_matchdetails_bk')
        EXEC(N'DROP INDEX [IX_matchdetails_bk] ON [his].[matchdetails];');
    EXEC sp_rename N'his.matchdetails.bk_WedstrijdCode', N'bk_InternCode', N'COLUMN';
    PRINT 'his.matchdetails: bk-kolom hernoemd naar bk_InternCode (#1547).';
END
GO

-- Ook na een herstart: de #606-lus hierboven kan de index al op nog oude sleutelwaarden hebben
-- aangemaakt. Daarom kijkt dit blok naar afwijkende waarden, niet alleen naar een ontbrekende index.
IF OBJECT_ID('his.matchdetails') IS NOT NULL
   AND COL_LENGTH('his.matchdetails', 'bk_InternCode') IS NOT NULL
BEGIN
    DECLARE @afwijkend INT;
    EXEC sp_executesql
        N'SELECT @n = COUNT(*) FROM [his].[matchdetails] WHERE [bk_InternCode] <> COALESCE([InternCode], -[WedstrijdCode]);',
        N'@n INT OUTPUT', @n = @afwijkend OUTPUT;

    IF @afwijkend > 0
       OR NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('his.matchdetails')
                      AND name = 'UQ_matchdetails_bk')
    BEGIN
        IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('his.matchdetails') AND name = 'UQ_matchdetails_bk')
            EXEC(N'DROP INDEX [UQ_matchdetails_bk] ON [his].[matchdetails];');
        IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('his.matchdetails') AND name = 'IX_matchdetails_bk')
            EXEC(N'DROP INDEX [IX_matchdetails_bk] ON [his].[matchdetails];');
        EXEC(N'UPDATE [his].[matchdetails] SET [bk_InternCode] = COALESCE([InternCode], -[WedstrijdCode]);');
        EXEC(N'CREATE UNIQUE NONCLUSTERED INDEX [UQ_matchdetails_bk] ON [his].[matchdetails] ([bk_InternCode]);');
        PRINT 'his.matchdetails: business key gevuld uit InternCode en unieke index aangemaakt (#1547).';
    END
END
GO

-- ============================================================
-- #1547: herstel van gespeelde wedstrijden die hun kaledatum en veld kwijtraakten.
--
-- Spiegel van stap 1 en 3 van Postgres-migratie 036. Een gespeelde wedstrijd komt alleen nog via
-- /uitslagen binnen, zonder kaledatum en veld; sp_MergeStgToHis zette die kolommen dan op NULL
-- (WHEN MATCHED neemt elke niet-sleutelkolom uit stg over). Vanaf #1547 vult de sync ze aan, maar
-- wat al leeg is, repareert alleen dit blok:
--   - kaledatum uit het lokale datumdeel van wedstrijddatum (altijd correct, geen UTC-conversie);
--   - veld uit his.matchdetails.VeldNaam (via InternCode), UITSLUITEND voor al gespeelde
--     wedstrijden: voor toekomstige wedstrijden is /programma de bron en mag een oude waarde nooit
--     Sportlinks eigen (lege) veld overschrijven. Daardoor is dit blok bij elke deploy herhaalbaar.
-- Stap 2 van 036 (mta_deleted herstellen) bestaat hier niet als losse stap: sinds #1558 heeft de
-- SQL Server-tier reconciliatie en herstelt sp_MergeStgToHis zelf een rij die terugkeert in stg.
-- Idempotent; his.* bestaat pas na de eerste sync.
-- ============================================================
IF OBJECT_ID('his.matches') IS NOT NULL
BEGIN
    EXEC(N'
        UPDATE [his].[matches]
        SET [kaledatum] = LEFT([wedstrijddatum], 10) + N'' 00:00:00.00''
        WHERE [kaledatum] IS NULL
          AND [wedstrijddatum] LIKE N''[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]%'';');

    IF OBJECT_ID('his.matchdetails') IS NOT NULL
       AND COL_LENGTH('his.matchdetails', 'VeldNaam') IS NOT NULL
       AND COL_LENGTH('his.matchdetails', 'InternCode') IS NOT NULL
    BEGIN
        EXEC(N'
            UPDATE m
            SET m.[veld] = md.[VeldNaam]
            FROM [his].[matches] m
            INNER JOIN [his].[matchdetails] md ON md.[InternCode] = m.[wedstrijdcode]
            WHERE m.[veld] IS NULL
              AND COALESCE(md.[VeldNaam], N'''') <> N''''
              AND TRY_CONVERT(date, LEFT(m.[wedstrijddatum], 10)) < CAST(GETUTCDATE() AS date);');
    END
END
GO

-- ============================================================
-- #1561: herstel van de lege teamnaam bij gespeelde wedstrijden.
--
-- Spiegel van Postgres-migratie 037; zie daar de volledige onderbouwing. Een gespeelde wedstrijd kwam
-- alleen nog via /uitslagen binnen, zonder teamnaam, en sp_MergeStgToHis zette de kolom dan op leeg.
-- #1547 stopte dat voor de toekomst en herstelde kaledatum en veld (blok hierboven), maar niet de
-- teamnaam. De eigen teamnaam volgt uit de relatiecode van de eigen club, die uit de al gevulde rijen
-- van dezelfde club wordt afgeleid (geen club-specifieke waarde in de code). Minstens één van beide teams
-- draagt die code; bij een onderlinge wedstrijd is het thuisteam de teamnaam, zoals /programma zelf doet. Rijen met een gevulde teamnaam blijven
-- onaangeroerd, dus dit blok is bij elke deploy herhaalbaar. his.* bestaat pas na de eerste sync.
-- ============================================================
IF OBJECT_ID('his.matches') IS NOT NULL
   AND COL_LENGTH('his.matches', 'ClubCode') IS NOT NULL
   AND COL_LENGTH('his.matches', 'thuisteamclubrelatiecode') IS NOT NULL
   AND COL_LENGTH('his.matches', 'uitteamclubrelatiecode') IS NOT NULL
BEGIN
    EXEC(N'
        WITH gevuld AS (
            SELECT [ClubCode], [thuisteamclubrelatiecode] AS code
            FROM [his].[matches]
            WHERE COALESCE([teamnaam], N'''') <> N'''' AND [teamnaam] = [thuisteam]
              AND COALESCE([thuisteamclubrelatiecode], N'''') <> N''''
            UNION ALL
            SELECT [ClubCode], [uitteamclubrelatiecode]
            FROM [his].[matches]
            WHERE COALESCE([teamnaam], N'''') <> N'''' AND [teamnaam] = [uitteam]
              AND COALESCE([uitteamclubrelatiecode], N'''') <> N''''
        ),
        geteld AS (
            SELECT [ClubCode], code, COUNT(*) AS aantal,
                   ROW_NUMBER() OVER (PARTITION BY [ClubCode] ORDER BY COUNT(*) DESC) AS rang
            FROM gevuld
            GROUP BY [ClubCode], code
        )
        UPDATE m
        SET m.[teamnaam] = CASE WHEN COALESCE(m.[thuisteamclubrelatiecode], N'''') = e.code
                                THEN m.[thuisteam] ELSE m.[uitteam] END
        FROM [his].[matches] m
        INNER JOIN geteld e ON e.[ClubCode] = m.[ClubCode] AND e.rang = 1
        WHERE COALESCE(m.[teamnaam], N'''') = N''''
          AND (COALESCE(m.[thuisteamclubrelatiecode], N'''') = e.code
               OR COALESCE(m.[uitteamclubrelatiecode], N'''') = e.code)
          AND COALESCE(CASE WHEN COALESCE(m.[thuisteamclubrelatiecode], N'''') = e.code
                            THEN m.[thuisteam] ELSE m.[uitteam] END, N'''') <> N'''';');
END
GO

-- #1568 deel B: permanente, PII-arme beslissingstrace per verwerkt e-mailbericht.
-- Postgres-tegenhanger: Database.Postgres/migrations/038_planner_emailtrace.sql. Bron: Database/planner/Tables/EmailTrace.sql.
-- Bewust geen FK naar [planner].[EmailVerwerking]: de trace overleeft de cleanup van de verwerking.
SET QUOTED_IDENTIFIER ON;
GO
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('planner.EmailTrace'))
BEGIN
    CREATE TABLE [planner].[EmailTrace] (
        [Id]              BIGINT         IDENTITY (1, 1) NOT NULL,
        [VerwerkingId]    INT            NOT NULL,
        [ClubCode]        NVARCHAR (20)  NOT NULL CONSTRAINT [CK_EmailTrace_ClubCode] CHECK (LEN([ClubCode]) > 0),
        [Aangemaakt]      DATETIME2      NOT NULL CONSTRAINT [DF_EmailTrace_Aangemaakt] DEFAULT (GETUTCDATE()),
        [VerzoekType]     NVARCHAR (50)  NOT NULL,
        [Zekerheid]       NVARCHAR (10)  NOT NULL CONSTRAINT [CK_EmailTrace_Zekerheid] CHECK ([Zekerheid] IN (N'Zeker', N'Onzeker', N'Mislukt')),
        [SjabloonSleutel] NVARCHAR (60)  NULL,
        [TraceJson]       NVARCHAR (MAX) NOT NULL CONSTRAINT [CK_EmailTrace_TraceJson] CHECK (ISJSON([TraceJson]) = 1),
        [AppVersie]       NVARCHAR (20)  NOT NULL,
        CONSTRAINT [PK_EmailTrace] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [UQ_EmailTrace_VerwerkingId] UNIQUE ([VerwerkingId])
    );
END
GO

-- #1568 deel C: auditspoor op dbo.TeamAliassen voor aliassen die een beheerder aanmaakt of beoordeelt.
-- Postgres-tegenhanger: Database.Postgres/migrations/039_leren_van_de_trace.sql. Bron: Database/dbo/Tables/TeamAliassen.sql.
-- AangemaaktDoor/BeoordeeldDoor = Entra object-ID (pseudoniem), *Naam = momentopname van de weergavenaam,
-- uitsluitend uit het Easy Auth-principal. NULL = door het systeem (sync/AI) aangemaakt. Geen e-mailadres.
-- QUOTED_IDENTIFIER moet AAN zijn: de tabel heeft persisted computed columns (#1280) met indexen.
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID('dbo.TeamAliassen', 'U') IS NOT NULL AND COL_LENGTH('dbo.TeamAliassen', 'AangemaaktDoor') IS NULL
    ALTER TABLE [dbo].[TeamAliassen] ADD
        [AangemaaktDoor]       NVARCHAR(64)  NULL,
        [AangemaaktDoorNaam]   NVARCHAR(100) NULL,
        [AangemaaktOp]         DATETIME2     NULL,
        [HerkomstVerwerkingId] INT           NULL,
        [Reden]                NVARCHAR(200) NULL,
        [BeoordeeldDoor]       NVARCHAR(64)  NULL,
        [BeoordeeldDoorNaam]   NVARCHAR(100) NULL,
        [BeoordeeldOp]         DATETIME2     NULL;
GO

-- #1787: KNVB-verplaatsingscategorie per team (A of B), alvast voorbereid. NULL = onbekend; nog geen code
-- leest of schrijft de kolom en de teamcanonicalisatie laat haar ongemoeid. Additief en nullable (expand).
-- Postgres-tegenhanger: Database.Postgres/migrations/044_teams_categorie.sql. Bron: Database/dbo/Tables/Teams.sql.
-- De CHECK vergelijkt binair (BIN2): onder een hoofdletterongevoelige collatie zou a/b anders slagen (pariteit met Postgres).
-- QUOTED_IDENTIFIER moet AAN zijn: dbo.Teams heeft een persisted computed column met index (#1280).
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID('dbo.Teams', 'U') IS NOT NULL AND COL_LENGTH('dbo.Teams', 'Categorie') IS NULL
    ALTER TABLE [dbo].[Teams] ADD
        [Categorie] NVARCHAR(1) NULL CONSTRAINT [CK_Teams_Categorie] CHECK ([Categorie] COLLATE Latin1_General_100_BIN2 IN (N'A', N'B'));
GO

-- #1799: NULL means legacy unknown; new pipeline inserts explicitly NietGestart.
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('planner.EmailVerwerking') AND name = 'TeamContactDoorstuurStatus')
    ALTER TABLE [planner].[EmailVerwerking] ADD [TeamContactDoorstuurStatus] NVARCHAR(20) NULL;
GO

-- #1803: begin van de lopende publicatiepoging van een feedbackmelding. ClaimPublicatieAsync zet het vóór de eerste
-- GitHub-POST (ZetIssueBodyAsync ook, als een oudere melding haar referentie krijgt); een herclaim (automatisch
-- herstel) laat het staan, zodat het zoekvenster naar een al aangemaakt issue niet opschuift door een mislukte
-- herstelpoging. NULL = nog nooit geclaimd of geclaimd vóór deze kolom (de code valt dan terug op mta_modified).
-- Additief en nullable (expand). Postgres-tegenhanger:
-- Database.Postgres/migrations/048_avg_feedback_publicatiegestart.sql. Bron: Database/avg/Tables/Feedback.sql.
-- QUOTED_IDENTIFIER moet AAN zijn: avg.Feedback heeft een gefilterde index (#1280).
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID('avg.Feedback', 'U') IS NOT NULL AND COL_LENGTH('avg.Feedback', 'PublicatieGestartOpUtc') IS NULL
    ALTER TABLE [avg].[Feedback] ADD [PublicatieGestartOpUtc] DATETIME2 NULL;
GO
-- #1862: opzoeking van het eigen team via het e-mailadres van de afzender (AfzenderTeamBron). De query vergelijkt
-- LOWER(LTRIM(RTRIM([Emailadres]))) = @adres; een persisted computed column met index maakt dat een seek in plaats van een
-- scan (architectuurinvariant: LOWER()-vergelijking vraagt een persisted computed column + index). SQL Server matcht
-- de expressie uit de query automatisch, dus de querytekst wijzigt niet. Zuiver additief en niet uniek: de vorige
-- codeversie blijft werken. Postgres-tegenhanger: Database.Postgres/migrations/049_teambegeleiding_email_index.sql.
-- Bron: Database/avg/Tables/Teambegeleiding.sql. QUOTED_IDENTIFIER moet AAN zijn (Msg 1934 bij sqlcmd-standaard OFF).
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID('avg.Teambegeleiding', 'U') IS NOT NULL AND COL_LENGTH('avg.Teambegeleiding', 'EmailadresGenormaliseerd') IS NULL
    ALTER TABLE [avg].[Teambegeleiding]
        ADD [EmailadresGenormaliseerd] AS LOWER(LTRIM(RTRIM([Emailadres]))) PERSISTED;
GO
IF COL_LENGTH('avg.Teambegeleiding', 'EmailadresGenormaliseerd') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = 'IX_avg_Teambegeleiding_EmailadresGenormaliseerd'
                     AND object_id = OBJECT_ID('avg.Teambegeleiding'))
    CREATE NONCLUSTERED INDEX [IX_avg_Teambegeleiding_EmailadresGenormaliseerd]
        ON [avg].[Teambegeleiding] ([EmailadresGenormaliseerd])
        INCLUDE ([Team], [ClubCode]);
GO

-- #1915 (Postgres-migratie 050): SportlinkVeldplannerBlok.
-- Afgeleide kopie van de Sportlink-veldplanner, met PublicMatchId als sleutel per club; de Planning koppelt er niet meer
-- op teamnaam maar op deze sleutel. ExternalMatchId (het bondswedstrijdnummer) wordt eenmalig per sleutel opgevraagd.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.SportlinkVeldplannerBlok'))
BEGIN
    CREATE TABLE [dbo].[SportlinkVeldplannerBlok] (
        [ClubCode]        NVARCHAR(20)  NOT NULL,
        [PublicMatchId]   NVARCHAR(50)  NOT NULL,
        [Datum]           DATE          NOT NULL,
        [Label]           NVARCHAR(300) NOT NULL,
        [Veld]            NVARCHAR(100) NOT NULL,
        [StartTijd]       NVARCHAR(5)   NOT NULL,
        [Veldafmeting]    DECIMAL(4, 2) NOT NULL,
        [DuurMinuten]     INT           NOT NULL,
        [ExternalMatchId] BIGINT        NULL,
        [RijHash]         NVARCHAR(64)  NOT NULL,
        [BijgewerktOp]    DATETIME2     NOT NULL CONSTRAINT [DF_SportlinkVeldplannerBlok_BijgewerktOp] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_SportlinkVeldplannerBlok] PRIMARY KEY CLUSTERED ([ClubCode] ASC, [PublicMatchId] ASC)
    );
    CREATE NONCLUSTERED INDEX [IX_SportlinkVeldplannerBlok_ClubCode_Datum] ON [dbo].[SportlinkVeldplannerBlok] ([ClubCode], [Datum]);
    PRINT 'dbo.SportlinkVeldplannerBlok aangemaakt.';
END
GO

-- #1977: clubgebonden e-mailinstellingen; geen automatische overname van procesbrede waarden.
IF COL_LENGTH('[dbo].[AppSettings]', 'EmailVerwerkingIngeschakeld') IS NULL
    ALTER TABLE [dbo].[AppSettings] ADD [EmailVerwerkingIngeschakeld] BIT NOT NULL CONSTRAINT [DF_AppSettings_EmailVerwerkingIngeschakeld] DEFAULT 0;
IF COL_LENGTH('[dbo].[AppSettings]', 'EmailReviewModusActief') IS NULL
    ALTER TABLE [dbo].[AppSettings] ADD [EmailReviewModusActief] BIT NOT NULL CONSTRAINT [DF_AppSettings_EmailReviewModusActief] DEFAULT 1;
IF COL_LENGTH('[dbo].[AppSettings]', 'EmailReviewOntvanger') IS NULL
    ALTER TABLE [dbo].[AppSettings] ADD [EmailReviewOntvanger] NVARCHAR(320) NULL;
IF COL_LENGTH('[dbo].[AppSettings]', 'EmailInstellingenGeimporteerd') IS NULL
    ALTER TABLE [dbo].[AppSettings] ADD [EmailInstellingenGeimporteerd] BIT NOT NULL CONSTRAINT [DF_AppSettings_EmailInstellingenGeimporteerd] DEFAULT 0;
IF COL_LENGTH('[dbo].[AppSettings]', 'EmailInstellingenBeheerderGewijzigd') IS NULL
    ALTER TABLE [dbo].[AppSettings] ADD [EmailInstellingenBeheerderGewijzigd] BIT NOT NULL CONSTRAINT [DF_AppSettings_EmailInstellingenBeheerderGewijzigd] DEFAULT 0;
GO

-- #2032: schema voor het teamrooster (Postgres: migratie 057). Uitsluitend additief.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.KnvbKalenderSpoorDag'))
BEGIN
    CREATE TABLE [dbo].[KnvbKalenderSpoorDag] (
        [Seizoen] VARCHAR(9)  NOT NULL,
        [Regio]   VARCHAR(20) NOT NULL,
        [Spoor]   VARCHAR(30) NOT NULL,
        [Datum]   DATE        NOT NULL,
        [DagType] VARCHAR(20) NOT NULL,
        [Fase]    SMALLINT    NULL,
        CONSTRAINT [PK_KnvbKalenderSpoorDag] PRIMARY KEY CLUSTERED ([Seizoen] ASC, [Regio] ASC, [Spoor] ASC, [Datum] ASC),
        CONSTRAINT [CK_KnvbKalenderSpoorDag_DagType] CHECK ([DagType] IN ('Competitie','Beker','Inhaal','InhaalOfBeker','Vrij','NC')),
        CONSTRAINT [CK_KnvbKalenderSpoorDag_Fase] CHECK ([Fase] IS NULL OR [Fase] BETWEEN 1 AND 4)
    );
    PRINT 'dbo.KnvbKalenderSpoorDag aangemaakt.';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.KnvbKalenderVersie'))
BEGIN
    CREATE TABLE [dbo].[KnvbKalenderVersie] (
        [Seizoen]         VARCHAR(9)   NOT NULL,
        [Regio]           VARCHAR(20)  NOT NULL,
        [Spoor]           VARCHAR(30)  NOT NULL,
        [Status]          VARCHAR(20)  NOT NULL,
        [Startdatum]      DATE         NULL,
        [Bronversie]      VARCHAR(200) NULL,
        [GecontroleerdOp] DATE         NULL,
        CONSTRAINT [PK_KnvbKalenderVersie] PRIMARY KEY CLUSTERED ([Seizoen] ASC, [Regio] ASC, [Spoor] ASC),
        CONSTRAINT [CK_KnvbKalenderVersie_Status] CHECK ([Status] IN ('gecontroleerd','concept','alleen-startdatum'))
    );
    PRINT 'dbo.KnvbKalenderVersie aangemaakt.';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.TeamSnipperdag'))
BEGIN
    CREATE TABLE [dbo].[TeamSnipperdag] (
        [ClubCode]    NVARCHAR(20) NOT NULL,
        [TeamId]      INT          NOT NULL,
        [Seizoen]     VARCHAR(9)   NOT NULL,
        [Gebruikt]    BIT          NOT NULL CONSTRAINT [DF_TeamSnipperdag_Gebruikt] DEFAULT 0,
        [GewijzigdOp] DATETIME2    NOT NULL CONSTRAINT [DF_TeamSnipperdag_GewijzigdOp] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_TeamSnipperdag] PRIMARY KEY CLUSTERED ([ClubCode] ASC, [TeamId] ASC, [Seizoen] ASC),
        CONSTRAINT [FK_TeamSnipperdag_Teams] FOREIGN KEY ([TeamId]) REFERENCES [dbo].[Teams] ([TeamId]) ON DELETE CASCADE
    );
    PRINT 'dbo.TeamSnipperdag aangemaakt.';
END
GO

-- #2032: clubinstellingen speeldag (zaterdag/zondag) en doordeweeks tonen (standaard uit).
IF COL_LENGTH('[dbo].[AppSettings]', 'Speeldag') IS NULL
    ALTER TABLE [dbo].[AppSettings] ADD [Speeldag] VARCHAR(10) NOT NULL CONSTRAINT [DF_AppSettings_Speeldag] DEFAULT 'zaterdag' CONSTRAINT [CK_AppSettings_Speeldag] CHECK ([Speeldag] IN ('zaterdag','zondag'));
IF COL_LENGTH('[dbo].[AppSettings]', 'DoordeweeksToegestaan') IS NULL
    ALTER TABLE [dbo].[AppSettings] ADD [DoordeweeksToegestaan] BIT NOT NULL CONSTRAINT [DF_AppSettings_DoordeweeksToegestaan] DEFAULT 0;
GO

-- ============================================================
-- #2032: KnvbKalenderSpoorDag/-Versie seizoen 2026/2027 regio West (status 'concept') en de startdatums
-- van 2027/2028. Postgres: migratie 058. Bron: speeldagenkalender-veld-west-2026-2027.pdf, per kolom
-- (spoor) overgenomen en gecontroleerd tegen KnvbKalenderDag hierboven. Een ontbrekende rij is veilig,
-- een foute niet: onduidelijke cellen en de kolom meiden categorie A zijn bewust weggelaten.
-- Idempotent per spoor: de versierij wordt als laatste gezet en stuurt de IF NOT EXISTS.
-- ============================================================

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'senioren-a-schema14')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','senioren-a-schema14','2026-08-15','Vrij',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-08-22','Vrij',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-08-29','Beker',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-09-05','Beker',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-09-12','Beker',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-09-19','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-09-26','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-10-03','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-10-10','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-10-17','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-10-24','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-10-31','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-11-07','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-11-14','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-11-21','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-11-28','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-12-05','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-12-12','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2026-12-19','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-01-09','Vrij',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-01-16','Vrij',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-01-23','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-01-30','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-02-06','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-02-13','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-02-20','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-02-27','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-03-06','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-03-13','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-03-20','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-03-27','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-03-29','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-04-03','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-04-10','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-04-17','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-04-24','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-05-08','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-05-22','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-05-29','NC',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-06-05','NC',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-06-12','NC',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-06-19','NC',NULL);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','senioren-a-schema14','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'senioren-a-schema12')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','senioren-a-schema12','2026-08-15','Vrij',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-08-22','Vrij',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-08-29','Beker',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-09-05','Beker',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-09-12','Beker',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-09-19','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-09-26','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-10-03','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-10-10','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-10-17','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-10-24','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-10-31','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-11-07','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-11-14','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-11-21','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-11-28','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-12-05','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-12-12','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema12','2026-12-19','Vrij',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-01-09','Vrij',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-01-16','Vrij',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-01-23','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-01-30','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-02-06','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-02-13','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-02-20','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-02-27','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-03-06','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-03-13','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-03-20','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-03-27','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-03-29','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-04-03','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-04-10','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-04-17','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-04-24','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-05-08','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-05-22','Competitie',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-05-29','NC',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-06-05','NC',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-06-12','NC',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-06-19','NC',NULL);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','senioren-a-schema12','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'senioren-b-schema14')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','senioren-b-schema14','2026-08-15','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-08-22','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-08-29','Beker',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-09-05','Beker',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-09-12','Beker',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-09-19','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-09-26','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-10-03','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-10-10','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-10-17','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-10-24','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-10-31','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-11-07','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-11-14','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-11-21','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-11-28','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-12-05','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-12-12','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema14','2026-12-19','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-01-09','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-01-16','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-01-23','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-01-30','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-02-06','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-02-13','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-02-20','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-02-27','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-03-06','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-03-13','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-03-20','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-04-03','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-04-10','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-04-17','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-04-24','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-05-08','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-05-22','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-05-29','Inhaal',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-06-05','InhaalOfBeker',NULL);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','senioren-b-schema14','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'senioren-b-schema12')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','senioren-b-schema12','2026-08-15','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-08-22','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-08-29','Beker',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-09-05','Beker',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-09-12','Beker',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-09-19','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-09-26','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-10-03','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-10-10','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-10-17','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-10-24','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-10-31','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-11-07','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-11-14','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-11-21','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-11-28','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-12-05','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-12-12','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2026-12-19','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-01-09','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-01-16','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-01-23','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-01-30','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-02-06','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-02-13','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-02-20','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-02-27','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-03-06','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-03-13','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-03-20','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-04-03','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-04-10','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-04-17','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-04-24','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-05-08','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-05-15','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-05-17','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-05-22','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-05-29','Inhaal',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-06-05','InhaalOfBeker',NULL);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','senioren-b-schema12','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'o23-a')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','o23-a','2026-08-15','Vrij',NULL),
        ('2026/2027','West','o23-a','2026-08-22','Vrij',NULL),
        ('2026/2027','West','o23-a','2026-08-29','Beker',NULL),
        ('2026/2027','West','o23-a','2026-09-05','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-09-12','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-09-19','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-09-26','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-10-03','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-10-10','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-10-17','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-a','2026-10-24','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-10-31','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-11-07','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-11-14','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-11-21','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-11-28','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-12-05','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-12-12','Competitie',NULL),
        ('2026/2027','West','o23-a','2026-12-19','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-a','2027-01-09','Vrij',NULL),
        ('2026/2027','West','o23-a','2027-01-16','Beker',NULL),
        ('2026/2027','West','o23-a','2027-01-23','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-01-30','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-02-06','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-02-13','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-a','2027-02-20','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-a','2027-02-27','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-03-06','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-03-13','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-03-20','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-03-27','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-a','2027-03-29','Vrij',NULL),
        ('2026/2027','West','o23-a','2027-04-03','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-04-10','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-04-17','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-04-24','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-05-08','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-05-15','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-a','2027-05-17','Vrij',NULL),
        ('2026/2027','West','o23-a','2027-05-22','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-05-29','Competitie',NULL),
        ('2026/2027','West','o23-a','2027-06-05','Beker',NULL);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','o23-a','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'o23-b')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','o23-b','2026-08-15','Vrij',NULL),
        ('2026/2027','West','o23-b','2026-08-22','Vrij',NULL),
        ('2026/2027','West','o23-b','2026-08-29','Vrij',NULL),
        ('2026/2027','West','o23-b','2026-09-05','Beker',NULL),
        ('2026/2027','West','o23-b','2026-09-12','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-09-19','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-09-26','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-10-03','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-10-17','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-b','2026-10-31','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-11-07','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-11-14','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-11-21','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-11-28','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-12-05','Competitie',NULL),
        ('2026/2027','West','o23-b','2026-12-12','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-b','2026-12-19','Vrij',NULL),
        ('2026/2027','West','o23-b','2027-01-09','Vrij',NULL),
        ('2026/2027','West','o23-b','2027-01-16','Vrij',NULL),
        ('2026/2027','West','o23-b','2027-01-23','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-b','2027-01-30','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-02-06','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-02-13','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-02-20','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-b','2027-02-27','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-b','2027-03-06','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-03-13','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-03-20','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-03-29','Vrij',NULL),
        ('2026/2027','West','o23-b','2027-04-03','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-04-10','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-04-17','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-04-24','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-b','2027-05-08','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-05-15','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-b','2027-05-17','Vrij',NULL),
        ('2026/2027','West','o23-b','2027-05-22','Competitie',NULL),
        ('2026/2027','West','o23-b','2027-05-29','Inhaal',NULL),
        ('2026/2027','West','o23-b','2027-06-05','InhaalOfBeker',NULL);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','o23-b','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'junioren-a-divisie')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','junioren-a-divisie','2026-08-15','Vrij',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-08-22','Vrij',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-08-29','Beker',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-09-05','Beker',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-09-12','Beker',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-09-19','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-09-26','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-10-03','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-10-17','InhaalOfBeker',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-10-24','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-10-31','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-11-07','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-11-14','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-11-21','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-11-28','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-12-05','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-12-12','InhaalOfBeker',NULL),
        ('2026/2027','West','junioren-a-divisie','2026-12-19','Vrij',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-01-09','Vrij',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-01-16','Vrij',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-01-23','Beker',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-01-30','Beker',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-02-06','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-02-13','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-02-20','InhaalOfBeker',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-02-27','InhaalOfBeker',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-03-06','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-03-13','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-03-20','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-03-27','InhaalOfBeker',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-03-29','Vrij',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-04-03','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-04-10','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-04-17','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-04-24','InhaalOfBeker',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-05-08','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-05-15','InhaalOfBeker',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-05-17','InhaalOfBeker',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-05-22','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-05-29','Competitie',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-06-05','Beker',NULL);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','junioren-a-divisie','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'junioren-a')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','junioren-a','2026-08-15','Vrij',NULL),
        ('2026/2027','West','junioren-a','2026-08-22','Vrij',NULL),
        ('2026/2027','West','junioren-a','2026-08-29','Vrij',NULL),
        ('2026/2027','West','junioren-a','2026-09-05','Competitie',1),
        ('2026/2027','West','junioren-a','2026-09-12','Competitie',1),
        ('2026/2027','West','junioren-a','2026-09-19','Competitie',1),
        ('2026/2027','West','junioren-a','2026-09-26','Competitie',1),
        ('2026/2027','West','junioren-a','2026-10-03','Competitie',1),
        ('2026/2027','West','junioren-a','2026-10-10','Inhaal',1),
        ('2026/2027','West','junioren-a','2026-10-17','Vrij',NULL),
        ('2026/2027','West','junioren-a','2026-10-24','Competitie',2),
        ('2026/2027','West','junioren-a','2026-10-31','Competitie',2),
        ('2026/2027','West','junioren-a','2026-11-07','Competitie',2),
        ('2026/2027','West','junioren-a','2026-11-14','Competitie',2),
        ('2026/2027','West','junioren-a','2026-11-21','Competitie',2),
        ('2026/2027','West','junioren-a','2026-11-28','Competitie',2),
        ('2026/2027','West','junioren-a','2026-12-05','Competitie',2),
        ('2026/2027','West','junioren-a','2026-12-12','InhaalOfBeker',2),
        ('2026/2027','West','junioren-a','2026-12-19','Vrij',NULL),
        ('2026/2027','West','junioren-a','2027-01-09','Vrij',NULL),
        ('2026/2027','West','junioren-a','2027-01-16','Vrij',NULL),
        ('2026/2027','West','junioren-a','2027-01-23','Beker',NULL),
        ('2026/2027','West','junioren-a','2027-01-30','Beker',NULL),
        ('2026/2027','West','junioren-a','2027-02-06','Competitie',3),
        ('2026/2027','West','junioren-a','2027-02-13','Competitie',3),
        ('2026/2027','West','junioren-a','2027-02-20','InhaalOfBeker',3),
        ('2026/2027','West','junioren-a','2027-02-27','InhaalOfBeker',3),
        ('2026/2027','West','junioren-a','2027-03-06','Competitie',3),
        ('2026/2027','West','junioren-a','2027-03-13','Competitie',3),
        ('2026/2027','West','junioren-a','2027-03-20','Competitie',3),
        ('2026/2027','West','junioren-a','2027-03-27','InhaalOfBeker',3),
        ('2026/2027','West','junioren-a','2027-03-29','Vrij',NULL),
        ('2026/2027','West','junioren-a','2027-04-03','Competitie',3),
        ('2026/2027','West','junioren-a','2027-04-10','Competitie',3),
        ('2026/2027','West','junioren-a','2027-04-17','Competitie',3),
        ('2026/2027','West','junioren-a','2027-04-24','InhaalOfBeker',3),
        ('2026/2027','West','junioren-a','2027-05-08','Competitie',3),
        ('2026/2027','West','junioren-a','2027-05-15','InhaalOfBeker',3),
        ('2026/2027','West','junioren-a','2027-05-17','Vrij',NULL),
        ('2026/2027','West','junioren-a','2027-05-22','Competitie',3),
        ('2026/2027','West','junioren-a','2027-05-29','Competitie',3),
        ('2026/2027','West','junioren-a','2027-06-05','InhaalOfBeker',3);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','junioren-a','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'junioren-b')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','junioren-b','2026-08-15','Vrij',NULL),
        ('2026/2027','West','junioren-b','2026-08-22','Vrij',NULL),
        ('2026/2027','West','junioren-b','2026-08-29','Vrij',NULL),
        ('2026/2027','West','junioren-b','2026-09-05','Competitie',1),
        ('2026/2027','West','junioren-b','2026-09-12','Competitie',1),
        ('2026/2027','West','junioren-b','2026-09-19','Competitie',1),
        ('2026/2027','West','junioren-b','2026-09-26','Competitie',1),
        ('2026/2027','West','junioren-b','2026-10-03','Competitie',1),
        ('2026/2027','West','junioren-b','2026-10-10','Inhaal',1),
        ('2026/2027','West','junioren-b','2026-10-17','Vrij',NULL),
        ('2026/2027','West','junioren-b','2026-10-24','Vrij',NULL),
        ('2026/2027','West','junioren-b','2026-10-31','Competitie',2),
        ('2026/2027','West','junioren-b','2026-11-07','Competitie',2),
        ('2026/2027','West','junioren-b','2026-11-14','Competitie',2),
        ('2026/2027','West','junioren-b','2026-11-21','Competitie',2),
        ('2026/2027','West','junioren-b','2026-11-28','Competitie',2),
        ('2026/2027','West','junioren-b','2026-12-05','Competitie',2),
        ('2026/2027','West','junioren-b','2026-12-12','Competitie',2),
        ('2026/2027','West','junioren-b','2026-12-19','InhaalOfBeker',2),
        ('2026/2027','West','junioren-b','2027-01-09','Vrij',NULL),
        ('2026/2027','West','junioren-b','2027-01-16','Inhaal',2),
        ('2026/2027','West','junioren-b','2027-01-23','Beker',NULL),
        ('2026/2027','West','junioren-b','2027-01-30','Beker',NULL),
        ('2026/2027','West','junioren-b','2027-02-06','Competitie',3),
        ('2026/2027','West','junioren-b','2027-02-13','Competitie',3),
        ('2026/2027','West','junioren-b','2027-02-20','InhaalOfBeker',3),
        ('2026/2027','West','junioren-b','2027-02-27','InhaalOfBeker',3),
        ('2026/2027','West','junioren-b','2027-03-06','Competitie',3),
        ('2026/2027','West','junioren-b','2027-03-13','Competitie',3),
        ('2026/2027','West','junioren-b','2027-03-20','Competitie',3),
        ('2026/2027','West','junioren-b','2027-03-27','InhaalOfBeker',3),
        ('2026/2027','West','junioren-b','2027-03-29','Vrij',NULL),
        ('2026/2027','West','junioren-b','2027-04-03','Competitie',3),
        ('2026/2027','West','junioren-b','2027-04-10','Competitie',3),
        ('2026/2027','West','junioren-b','2027-04-17','Competitie',3),
        ('2026/2027','West','junioren-b','2027-04-24','InhaalOfBeker',3),
        ('2026/2027','West','junioren-b','2027-05-08','Competitie',3),
        ('2026/2027','West','junioren-b','2027-05-15','InhaalOfBeker',3),
        ('2026/2027','West','junioren-b','2027-05-17','Vrij',NULL),
        ('2026/2027','West','junioren-b','2027-05-22','Competitie',3),
        ('2026/2027','West','junioren-b','2027-05-29','Competitie',3),
        ('2026/2027','West','junioren-b','2027-06-05','InhaalOfBeker',3);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','junioren-b','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'meiden')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','meiden','2026-08-15','Vrij',NULL),
        ('2026/2027','West','meiden','2026-08-22','Vrij',NULL),
        ('2026/2027','West','meiden','2026-08-29','Vrij',NULL),
        ('2026/2027','West','meiden','2026-09-05','Competitie',1),
        ('2026/2027','West','meiden','2026-09-12','Competitie',1),
        ('2026/2027','West','meiden','2026-09-19','Competitie',1),
        ('2026/2027','West','meiden','2026-09-26','Competitie',1),
        ('2026/2027','West','meiden','2026-10-03','Competitie',1),
        ('2026/2027','West','meiden','2026-10-10','Inhaal',1),
        ('2026/2027','West','meiden','2026-10-17','Vrij',NULL),
        ('2026/2027','West','meiden','2026-10-24','Vrij',NULL),
        ('2026/2027','West','meiden','2026-10-31','Competitie',2),
        ('2026/2027','West','meiden','2026-11-07','Competitie',2),
        ('2026/2027','West','meiden','2026-11-14','Competitie',2),
        ('2026/2027','West','meiden','2026-11-21','Competitie',2),
        ('2026/2027','West','meiden','2026-11-28','Competitie',2),
        ('2026/2027','West','meiden','2026-12-05','Competitie',2),
        ('2026/2027','West','meiden','2026-12-12','Competitie',2),
        ('2026/2027','West','meiden','2026-12-19','Inhaal',2),
        ('2026/2027','West','meiden','2027-01-09','Vrij',NULL),
        ('2026/2027','West','meiden','2027-01-16','Vrij',NULL),
        ('2026/2027','West','meiden','2027-01-23','Competitie',3),
        ('2026/2027','West','meiden','2027-01-30','Competitie',3),
        ('2026/2027','West','meiden','2027-02-06','Competitie',3),
        ('2026/2027','West','meiden','2027-02-13','Competitie',3),
        ('2026/2027','West','meiden','2027-02-20','Inhaal',3),
        ('2026/2027','West','meiden','2027-02-27','Inhaal',3),
        ('2026/2027','West','meiden','2027-03-06','Competitie',3),
        ('2026/2027','West','meiden','2027-03-13','Competitie',3),
        ('2026/2027','West','meiden','2027-03-20','Competitie',3),
        ('2026/2027','West','meiden','2027-03-27','Inhaal',3),
        ('2026/2027','West','meiden','2027-03-29','Vrij',NULL),
        ('2026/2027','West','meiden','2027-04-03','Competitie',3),
        ('2026/2027','West','meiden','2027-04-10','Competitie',3),
        ('2026/2027','West','meiden','2027-04-17','Competitie',3),
        ('2026/2027','West','meiden','2027-04-24','Competitie',3),
        ('2026/2027','West','meiden','2027-05-08','Competitie',3),
        ('2026/2027','West','meiden','2027-05-15','Inhaal',3),
        ('2026/2027','West','meiden','2027-05-17','Vrij',NULL),
        ('2026/2027','West','meiden','2027-05-22','Competitie',3),
        ('2026/2027','West','meiden','2027-05-29','Competitie',3);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','meiden','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Spoor] = 'pupillen')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
    VALUES
        ('2026/2027','West','pupillen','2026-08-15','Vrij',NULL),
        ('2026/2027','West','pupillen','2026-08-22','Vrij',NULL),
        ('2026/2027','West','pupillen','2026-08-29','Vrij',NULL),
        ('2026/2027','West','pupillen','2026-09-05','Competitie',1),
        ('2026/2027','West','pupillen','2026-09-12','Competitie',1),
        ('2026/2027','West','pupillen','2026-09-19','Competitie',1),
        ('2026/2027','West','pupillen','2026-09-26','Competitie',1),
        ('2026/2027','West','pupillen','2026-10-03','Competitie',1),
        ('2026/2027','West','pupillen','2026-10-10','Vrij',NULL),
        ('2026/2027','West','pupillen','2026-10-17','Vrij',NULL),
        ('2026/2027','West','pupillen','2026-10-24','Competitie',2),
        ('2026/2027','West','pupillen','2026-10-31','Competitie',2),
        ('2026/2027','West','pupillen','2026-11-07','Competitie',2),
        ('2026/2027','West','pupillen','2026-11-14','Competitie',2),
        ('2026/2027','West','pupillen','2026-11-21','Competitie',2),
        ('2026/2027','West','pupillen','2026-11-28','Competitie',2),
        ('2026/2027','West','pupillen','2026-12-05','Competitie',2),
        ('2026/2027','West','pupillen','2026-12-19','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-01-09','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-01-16','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-01-23','Competitie',3),
        ('2026/2027','West','pupillen','2027-01-30','Competitie',3),
        ('2026/2027','West','pupillen','2027-02-06','Competitie',3),
        ('2026/2027','West','pupillen','2027-02-13','Competitie',3),
        ('2026/2027','West','pupillen','2027-02-20','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-02-27','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-03-06','Competitie',3),
        ('2026/2027','West','pupillen','2027-03-13','Competitie',3),
        ('2026/2027','West','pupillen','2027-03-20','Competitie',3),
        ('2026/2027','West','pupillen','2027-03-27','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-03-29','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-04-03','Competitie',4),
        ('2026/2027','West','pupillen','2027-04-10','Competitie',4),
        ('2026/2027','West','pupillen','2027-04-17','Competitie',4),
        ('2026/2027','West','pupillen','2027-04-24','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-05-08','Competitie',4),
        ('2026/2027','West','pupillen','2027-05-15','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-05-17','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-05-22','Competitie',4),
        ('2026/2027','West','pupillen','2027-05-29','Competitie',4),
        ('2026/2027','West','pupillen','2027-06-05','Competitie',4);
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES ('2026/2027','West','pupillen','concept',NULL,'speeldagenkalender-veld-west-2026-2027.pdf; overgenomen 2026-11-30',NULL);
    COMMIT TRANSACTION;
END
GO

-- #2032 aanvulling: negentien eenduidige cellen die de seed hierboven niet had (Codex-review ronde 4 op
-- PR #2042): 1 mei 2027, Hemelvaartsdag 6 mei 2027 (Vrij) en 10 oktober 2026 voor junioren-a-divisie.
-- Postgres: migratie 059. Idempotent per rij; alleen toevoegen, de status blijft 'concept'.
INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
SELECT v.[Seizoen], v.[Regio], v.[Spoor], v.[Datum], v.[DagType], v.[Fase]
FROM (VALUES
        ('2026/2027','West','junioren-a-divisie','2026-10-10','Competitie',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-05-01','InhaalOfBeker',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-05-01','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-a','2027-05-01','InhaalOfBeker',NULL),
        ('2026/2027','West','o23-b','2027-05-01','InhaalOfBeker',NULL),
        ('2026/2027','West','meiden','2027-05-01','Inhaal',3),
        ('2026/2027','West','junioren-a-divisie','2027-05-01','InhaalOfBeker',NULL),
        ('2026/2027','West','junioren-a','2027-05-01','InhaalOfBeker',3),
        ('2026/2027','West','junioren-b','2027-05-01','InhaalOfBeker',3),
        ('2026/2027','West','pupillen','2027-05-01','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema14','2027-05-06','Vrij',NULL),
        ('2026/2027','West','senioren-b-schema12','2027-05-06','Vrij',NULL),
        ('2026/2027','West','o23-a','2027-05-06','Vrij',NULL),
        ('2026/2027','West','o23-b','2027-05-06','Vrij',NULL),
        ('2026/2027','West','meiden','2027-05-06','Vrij',NULL),
        ('2026/2027','West','junioren-a-divisie','2027-05-06','Vrij',NULL),
        ('2026/2027','West','junioren-a','2027-05-06','Vrij',NULL),
        ('2026/2027','West','junioren-b','2027-05-06','Vrij',NULL),
        ('2026/2027','West','pupillen','2027-05-06','Vrij',NULL)
) AS v ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderSpoorDag] d
                  WHERE d.[Seizoen] = v.[Seizoen] AND d.[Regio] = v.[Regio] AND d.[Spoor] = v.[Spoor] AND d.[Datum] = v.[Datum]);
GO

-- #2045: de KNVB-speeldagenkalender veld West 2026/2027 is gecontroleerd (Codex volledige bronvergelijking,
-- review ronde 4 op PR #2042; eigenaar-steekproef 11 van 11 op 2026-12-01). Alleen rijen met status 'concept';
-- idempotent. Postgres: migratie 061.
UPDATE [dbo].[KnvbKalenderVersie]
   SET [Status] = 'gecontroleerd',
       [GecontroleerdOp] = '2026-12-01'
 WHERE [Seizoen] = '2026/2027' AND [Regio] = 'West' AND [Status] = 'concept';
GO

-- #2045 nacompetitie: de meerdaagse NC-blokken 1-3 en 8-10 juni 2027 van senioren categorie A (schema 14 en 12),
-- per dag (Codex-review ronde 1 op PR #2048). Postgres: migratie 062. Idempotent per rij; alleen toevoegen.
INSERT INTO [dbo].[KnvbKalenderSpoorDag] ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
SELECT v.[Seizoen], v.[Regio], v.[Spoor], v.[Datum], v.[DagType], v.[Fase]
FROM (VALUES
        ('2026/2027','West','senioren-a-schema14','2027-06-01','NC',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-06-02','NC',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-06-03','NC',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-06-08','NC',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-06-09','NC',NULL),
        ('2026/2027','West','senioren-a-schema14','2027-06-10','NC',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-06-01','NC',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-06-02','NC',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-06-03','NC',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-06-08','NC',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-06-09','NC',NULL),
        ('2026/2027','West','senioren-a-schema12','2027-06-10','NC',NULL)
) AS v ([Seizoen],[Regio],[Spoor],[Datum],[DagType],[Fase])
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderSpoorDag] d
                  WHERE d.[Seizoen] = v.[Seizoen] AND d.[Regio] = v.[Regio] AND d.[Spoor] = v.[Spoor] AND d.[Datum] = v.[Datum]);
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[KnvbKalenderVersie] WHERE [Seizoen] = '2027/2028' AND [Regio] = 'West')
BEGIN
    INSERT INTO [dbo].[KnvbKalenderVersie] ([Seizoen],[Regio],[Spoor],[Status],[Startdatum],[Bronversie],[GecontroleerdOp])
    VALUES
        ('2027/2028','West','junioren-a','alleen-startdatum','2027-09-04','KNVB-bericht startdata 2027/''28, 12 november 2026',NULL),
        ('2027/2028','West','junioren-b','alleen-startdatum','2027-09-04','KNVB-bericht startdata 2027/''28, 12 november 2026',NULL),
        ('2027/2028','West','meiden','alleen-startdatum','2027-09-04','KNVB-bericht startdata 2027/''28, 12 november 2026',NULL),
        ('2027/2028','West','pupillen','alleen-startdatum','2027-09-04','KNVB-bericht startdata 2027/''28, 12 november 2026',NULL),
        ('2027/2028','West','senioren-a','alleen-startdatum','2027-09-25','KNVB-bericht startdata 2027/''28, 12 november 2026',NULL),
        ('2027/2028','West','senioren-b','alleen-startdatum','2027-09-25','KNVB-bericht startdata 2027/''28, 12 november 2026',NULL);
END
GO

-- #2045: speelschema per poule (hoogste speelnummer uit /poule-indeling, alleen 12 of 14) voor het teamrooster
-- van seniorenteams. Postgres: migratie 060.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = OBJECT_ID('dbo.PouleSpeelschema'))
BEGIN
    CREATE TABLE [dbo].[PouleSpeelschema] (
        [ClubCode]    NVARCHAR(20) NOT NULL,
        [PouleCode]   BIGINT       NOT NULL,
        [Speelschema] SMALLINT     NULL CONSTRAINT [CK_PouleSpeelschema_Speelschema] CHECK ([Speelschema] IS NULL OR [Speelschema] IN (12, 14)),
        [AantalTeams] SMALLINT     NOT NULL,
        [OpgehaaldOp] DATETIME2    NOT NULL CONSTRAINT [DF_PouleSpeelschema_OpgehaaldOp] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_PouleSpeelschema] PRIMARY KEY CLUSTERED ([ClubCode] ASC, [PouleCode] ASC)
    );
    PRINT 'dbo.PouleSpeelschema aangemaakt.';
END
GO

-- #2052: teamregio per seizoen en brongegevens voor Oost, senioren B schema 12.
IF OBJECT_ID('dbo.TeamKalenderRegio', 'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TeamKalenderRegio] (
        [ClubCode] NVARCHAR(20) NOT NULL,
        [TeamId] INT NOT NULL,
        [Seizoen] VARCHAR(9) NOT NULL,
        [Regio] VARCHAR(20) NOT NULL,
        CONSTRAINT [PK_TeamKalenderRegio] PRIMARY KEY ([ClubCode], [TeamId], [Seizoen]),
        CONSTRAINT [FK_TeamKalenderRegio_Teams] FOREIGN KEY ([TeamId]) REFERENCES [dbo].[Teams] ([TeamId]) ON DELETE CASCADE,
        CONSTRAINT [CK_TeamKalenderRegio_Regio] CHECK ([Regio] IN ('West','Oost','Noord','Zuid','Landelijk','LandelijkJeugd'))
    );
END
GO

INSERT INTO dbo.KnvbKalenderSpoorDag (Seizoen,Regio,Spoor,Datum,Dagtype,Fase)
SELECT v.Seizoen,v.Regio,v.Spoor,v.Datum,v.Dagtype,NULL
FROM (VALUES
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-08-15', 'Vrij'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-08-22', 'Vrij'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-08-29', 'Beker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-09-05', 'Beker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-09-12', 'Beker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-09-19', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-09-26', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-03', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-10', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-17', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-24', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-31', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-11-07', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-11-14', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-11-21', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-11-28', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-12-05', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-12-12', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-12-19', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-01-09', 'Vrij'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-01-16', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-01-23', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-01-30', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-02-06', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-02-13', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-02-20', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-02-27', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-06', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-13', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-20', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-27', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-29', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-04-03', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-04-10', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-04-17', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-04-24', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-01', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-08', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-15', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-17', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-22', 'Competitie'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-29', 'InhaalOfBeker'),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-06-05', 'InhaalOfBeker')
) v(Seizoen,Regio,Spoor,Datum,Dagtype)
WHERE NOT EXISTS (SELECT 1 FROM dbo.KnvbKalenderSpoorDag d WHERE d.Seizoen=v.Seizoen AND d.Regio=v.Regio AND d.Spoor=v.Spoor AND d.Datum=v.Datum);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.KnvbKalenderVersie WHERE Seizoen='2026/2027' AND Regio='Oost' AND Spoor='senioren-b-schema12')
    INSERT INTO dbo.KnvbKalenderVersie (Seizoen,Regio,Spoor,Status,Startdatum,Bronversie) VALUES
    ('2026/2027','Oost','senioren-b-schema12','concept','2026-09-19','KNVB Oost 2026/2027, senioren categorie B schema 12');
GO

-- #2052: volledige bronvergelijking (43 datums) en eigenaarssteekproef op 1 december 2026:
-- 19 dec. inhaal/beker, 9 jan. vrij, 24 apr. competitie en pinkstermaandag 17 mei inhaal/beker.
UPDATE dbo.KnvbKalenderVersie
SET status='gecontroleerd', gecontroleerdop='2026-12-01'
WHERE seizoen='2026/2027' AND regio='Oost' AND spoor='senioren-b-schema12' AND status='concept';
GO

-- #2063: competitie-indeling en bronkeuze per seizoen.
IF OBJECT_ID('dbo.TeamFaseIndeling', 'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TeamFaseIndeling] (
        [ClubCode] NVARCHAR(20) NOT NULL,
        [TeamId] INT NOT NULL,
        [Seizoen] VARCHAR(9) NOT NULL,
        [DeelnameSleutel] VARCHAR(64) NOT NULL,
        [Versie] INT NOT NULL,
        [TeamCode] BIGINT NOT NULL,
        [PouleCode] BIGINT NULL,
        [Competitie] NVARCHAR(200) NULL,
        [Klasse] NVARCHAR(200) NULL,
        [Poule] NVARCHAR(50) NULL,
        [Fase] INT NULL,
        [Reeks] VARCHAR(16) NULL,
        [Categorie] VARCHAR(1) NULL,
        [CategorieBron] VARCHAR(16) NOT NULL,
        [OrganiserendDistrict] NVARCHAR(100) NULL,
        [KalenderRegio] VARCHAR(20) NULL,
        [RegioBron] VARCHAR(16) NOT NULL,
        [Definitief] BIT NOT NULL,
        [EersteDuel] DATE NULL,
        [LaatsteDuel] DATE NULL,
        [Wedstrijdcode] BIGINT NULL,
        [Wedstrijdnummer] BIGINT NULL,
        [GeldigVanafUtc] DATETIME2 NOT NULL,
        [GeldigTotUtc] DATETIME2 NULL,
        [Signatuur] VARCHAR(64) NOT NULL,
        CONSTRAINT [PK_TeamFaseIndeling] PRIMARY KEY ([ClubCode], [TeamId], [Seizoen], [DeelnameSleutel], [Versie]),
        CONSTRAINT [FK_TeamFaseIndeling_Teams] FOREIGN KEY ([TeamId]) REFERENCES [dbo].[Teams]([TeamId]) ON DELETE CASCADE,
        CONSTRAINT [CK_TeamFaseIndeling_Categorie] CHECK ([Categorie] IN ('A','B')),
        CONSTRAINT [CK_TeamFaseIndeling_CategorieBron] CHECK ([CategorieBron] IN ('sportlink','knvb','onbekend','conflict')),
        CONSTRAINT [CK_TeamFaseIndeling_RegioBron] CHECK ([RegioBron] IN ('sportlink','knvb','onbekend'))
    );
END
GO

IF OBJECT_ID('dbo.TeamFaseKeuze', 'U') IS NULL
BEGIN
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
END
GO

IF OBJECT_ID('dbo.TeamFaseDistrictCache', 'U') IS NULL
BEGIN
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
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.TeamFaseIndeling') AND name='UX_TeamFaseIndeling_Open')
    CREATE UNIQUE INDEX [UX_TeamFaseIndeling_Open] ON [dbo].[TeamFaseIndeling] ([ClubCode],[TeamId],[Seizoen],[DeelnameSleutel]) WHERE [GeldigTotUtc] IS NULL;
GO
