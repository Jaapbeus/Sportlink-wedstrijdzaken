CREATE TABLE [dbo].[AppSettings](
	[ClubName]				NVARCHAR(100)	NOT NULL,
	-- NOT NULL alleen is niet genoeg: een lege ClubCode komt als "" in de settings-cache terecht en
	-- maakt elke ClubCode-filter leeg (o.a. de uitsluitingslijst van de e-mailverwerking). (#707)
	[ClubCode]				NVARCHAR(20)	NOT NULL CONSTRAINT [CK_AppSettings_ClubCode] CHECK (LEN(LTRIM(RTRIM([ClubCode]))) > 0),
	[SportlinkApiUrl]		NVARCHAR(100)	NOT NULL,
	[SportlinkClientId]		NVARCHAR(50)	NOT NULL,
	[SeasonStartMonth]		[int]			NOT NULL,
	-- #1979: clubbrede starttijd voor de veldoptimalisatie; leeg behoudt categorie-standaardtijden.
	[OptimalisatieAanvang]	TIME			NULL,
	[Accommodatie]			NVARCHAR(200)	NULL,
	[LastSyncTimestamp]		DATETIME2		NULL,
	[FetchSchedule]			NVARCHAR(50)	NOT NULL DEFAULT '0 0 4 * * *',
	[PlannerAfzenderNaam]	NVARCHAR(100)	NULL,
	[CoordinatorNaam]		NVARCHAR(100)	NULL,
	[CoordinatorFunctie]	NVARCHAR(100)	NULL,
	[PlannerEmailAdres]		NVARCHAR(200)	NULL,
	[HerplanDeadlineDagen]	INT				NULL,	-- default 8: herplanverzoek mag niet eerder dan X dagen voor wedstrijd
	[BufferMinuten]			INT				NULL,	-- default 15: buffer tussen wedstrijden op hetzelfde veld
	[EmailVoetnoot]			NVARCHAR(MAX)	NULL,	-- vrij te bewerken voettekst die onder alle uitgaande e-mails wordt geplaatst
	[AccommodatiePlaats]	NVARCHAR(100)	NULL,	-- plaatsnaam voor geocoding en zonsondergangsberekening
	[AccommodatieLatitude]	FLOAT			NULL,	-- breedtegraad WGS84 (decimaal)
	[AccommodatieLongitude]	FLOAT			NULL,	-- lengtegraad WGS84 (decimaal)
	[UseRealtimeApi]		BIT				NOT NULL DEFAULT 1,		-- 1=real-time Sportlink API raadplegen bij planner-checks, 0=alleen DB
	[ThemeColorPrimary]		NVARCHAR(7)		NULL,		-- hex kleur #rrggbb
	[ThemeColorSecondary]	NVARCHAR(7)		NULL,
	[ThemeColorAccent]		NVARCHAR(7)		NULL,
	[ThemeColorTextOnPrimary] NVARCHAR(7)	NULL,
	[ThemeClubWebsiteUrl]	NVARCHAR(300)	NULL,		-- URL van club-website voor kleurextractie
	-- #339: via Script.PostDeployment1.sql toegevoegd, maar nooit hier — die drift is met #1254
	-- gedicht zodat de tabeldefinitie de echte database weer beschrijft.
	[FaviconUrl]			NVARCHAR(2048)	NULL,		-- favicon van de clubwebsite
	[LogoUrl]				NVARCHAR(2048)	NULL,		-- logo van de clubwebsite
	-- #1254 (epic #1249): volledig kleurenpalet per modus, als JSON. Bewust geen kolom per kleur —
	-- het aantal kleuren groeit nog. De vier platte ThemeColor*-kolommen hierboven blijven staan als
	-- terugval voor clubs die nog geen licht/donker-set hebben ingesteld.
	[ThemeColorsLightJson]	NVARCHAR(MAX)	NULL,
	[ThemeColorsDarkJson]	NVARCHAR(MAX)	NULL,
	[SyncEnabled]			BIT				NOT NULL DEFAULT 1,	-- 0 = geen Sportlink API-sync voor deze club
	-- #561: verzet-zonder-datum flow — KNVB-speeldagenkalender als bijlage + BCC eigen team
	[KnvbPdfBijlageIngeschakeld] BIT			NOT NULL DEFAULT 1,	-- 1 = KNVB-kalender-PDF bijvoegen bij verzet-zonder-datum-antwoord
	[KnvbStandaardRegio]	NVARCHAR(20)	NULL,	-- KNVB-regio van deze club: West/Noord/Oost/Zuid/Landelijk/LandelijkJeugd. Geen default — ontbrekend = geen bijlage/vrije-zaterdagen-tekst
	-- #781 (AVG art. 5 lid 1 sub e): bewaartermijn voor dbo.AppSettingsAudit in dagen. Een numerieke
	-- default is geen club-specifieke string (die regel geldt voor namen/domeinen/URLs), dus 730
	-- dagen (24 maanden) als default is toegestaan. Dit is een gedocumenteerd UITGANGSPUNT, geen
	-- definitief beleid — zie de toelichting in sp_CleanupAppSettingsAudit.sql. Beheerder kan de
	-- waarde aanpassen via een directe UPDATE op deze tabel (nog geen GUI-veld).
	[AppSettingsAuditBewaarDagen] INT NOT NULL DEFAULT 730,
	-- #1114 (AVG art. 5 lid 1 sub e): bewaartermijn voor dbo.SportlinkMutationAudit in dagen. 365 is een
	-- gedocumenteerd UITGANGSPUNT (één seizoen plus marge), geen definitief beleid — zie de toelichting
	-- in sp_CleanupSportlinkMutationAudit.sql. Aanpassen via een directe UPDATE (nog geen GUI-veld).
	[SportlinkMutationAuditBewaarDagen] INT NOT NULL DEFAULT 365,
	-- #988: schakelaar voor de Sportlink Web Extension (epic #986) — standaard UIT, club kiest zelf
	[SportlinkExtensionEnabled] BIT NOT NULL DEFAULT 0,
	-- #1266 (tegenhanger van Postgres-migratie 016): slaat de daadwerkelijke PUT/POST naar Sportlink
	-- over. Standaard AAN (1) — een club die de extensie nog niet bewust heeft ingericht mag nooit
	-- per ongeluk echt schrijven. Dit is fail-safe: de waarde wordt per aanroep gelezen.
	[SportlinkDryRun] BIT NOT NULL DEFAULT 1,
	-- #1437: clubinstelling Spelactiviteit voor oefenwedstrijden (omschrijving of IdTag uit Sportlinks lijst); leeg = team/standaard. Postgres: migratie 032.
	[SportlinkSpelactiviteit] NVARCHAR(100) NULL,
	-- #1459: PDF-export (QuestPDF Community) per club; standaard UIT tot een beheerder de licentievoorwaarden bevestigt. Postgres: migratie 034.
	[PdfExportIngeschakeld] BIT NOT NULL DEFAULT 0,
	-- #1568 deel D: zekerheidspoort; standaard AAN — een onzeker antwoord gaat ter review i.p.v. naar de afzender. Postgres: migratie 040.
	[ZekerheidspoortActief] BIT NOT NULL DEFAULT 1,
	-- #1977: e-mailverwerking blijft uit tot expliciete eenmalige import of beheerderwijziging.
	[EmailVerwerkingIngeschakeld] BIT NOT NULL DEFAULT 0,
	[EmailReviewModusActief] BIT NOT NULL DEFAULT 1,
	[EmailReviewOntvanger] NVARCHAR(320) NULL,
	[EmailInstellingenGeimporteerd] BIT NOT NULL DEFAULT 0,
	[EmailInstellingenBeheerderGewijzigd] BIT NOT NULL DEFAULT 0,
	-- #2032: dag waarop de club speelt (zaterdag/zondag) en of doordeweekse dagen in het teamrooster staan. Postgres: migratie 057.
	[Speeldag] VARCHAR(10) NOT NULL CONSTRAINT [DF_AppSettings_Speeldag] DEFAULT 'zaterdag' CONSTRAINT [CK_AppSettings_Speeldag] CHECK ([Speeldag] IN ('zaterdag','zondag')),
	[DoordeweeksToegestaan] BIT NOT NULL CONSTRAINT [DF_AppSettings_DoordeweeksToegestaan] DEFAULT 0
	-- Geen primaire sleutel op ClubCode: die uniciteit wordt al sinds #324 afgedwongen door
	-- UQ_AppSettings_ClubCode in Script.PostDeployment1.sql. Het probleem dat Postgres-migratie 025
	-- (#1218) oploste — twee rijen met dezelfde ClubCode, waarna een TOP 1-query er stilzwijgend
	-- één kiest — kon op deze tier dus nooit optreden. Geverifieerd tegen een echte database bij
	-- #1266; een PK toevoegen zou alleen een tweede index op dezelfde kolom opleveren.
	)
