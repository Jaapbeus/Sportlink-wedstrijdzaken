namespace SportlinkFunction;

internal static partial class TeamFaseSyncRepository
{
    private const int BronGewijzigd = 52063;

    private const string SchrijfSql = """
        DECLARE @slot int, @naam nvarchar(255)=concat('teamfasen:',@clubcode);
        EXEC @slot=sys.sp_getapplock @Resource=@naam,@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
        IF @slot<0 THROW 51000, 'Fase-opslag bezet.', 1;
        SELECT * INTO #fase_invoer FROM OPENJSON(@indelingen) WITH (
            teamid int, seizoen nvarchar(9), deelnamesleutel nvarchar(64), teamcode bigint,
            poulecode bigint, competitie nvarchar(200), klasse nvarchar(200), poule nvarchar(50),
            fase int, reeks nvarchar(16), categorie nvarchar(1), categoriebron nvarchar(16),
            organiserenddistrict nvarchar(100), kalenderregio nvarchar(20), regiobron nvarchar(16), definitief bit,
            eersteduel date, laatsteduel date, wedstrijdcode bigint, wedstrijdnummer bigint,
            signatuur nvarchar(64), verwachteversie int);
        SELECT * INTO #fase_controle FROM OPENJSON(@controles) WITH (
            seizoen nvarchar(9), poulecode bigint, bronsleutel nvarchar(64), district nvarchar(100),
            status nvarchar(32), gecontroleerdoputc datetime2, opnieuwvanafutc datetime2,bewijswedstrijdcode bigint,bewijswedstrijdnummer bigint,bewijsdatum date);
        IF EXISTS (SELECT 1 FROM #fase_invoer b LEFT JOIN dbo.teamfaseindeling t ON t.clubcode=@clubcode AND t.teamid=b.teamid AND t.seizoen=b.seizoen AND t.deelnamesleutel=b.deelnamesleutel AND t.geldigtotutc IS NULL
        LEFT JOIN dbo.Teams eigenaar ON eigenaar.teamid=b.teamid AND eigenaar.clubcode=@clubcode
        WHERE eigenaar.teamid IS NULL OR coalesce(t.versie,0)<>b.verwachteversie OR t.geldigvanafutc>@nu)
            THROW 52063, 'Fase-invoer is verouderd.', 1;

        UPDATE t SET eersteduel=coalesce(b.eersteduel,t.eersteduel),
            laatsteduel=coalesce(b.laatsteduel,t.laatsteduel),
            wedstrijdcode=coalesce(b.wedstrijdcode,t.wedstrijdcode),
            wedstrijdnummer=coalesce(b.wedstrijdnummer,t.wedstrijdnummer)
        FROM dbo.teamfaseindeling t JOIN #fase_invoer b ON t.clubcode=@clubcode AND t.teamid=b.teamid AND t.seizoen=b.seizoen AND t.deelnamesleutel=b.deelnamesleutel AND t.geldigtotutc IS NULL
        WHERE t.signatuur=b.signatuur AND EXISTS (SELECT coalesce(b.eersteduel,t.eersteduel),coalesce(b.laatsteduel,t.laatsteduel),coalesce(b.wedstrijdcode,t.wedstrijdcode),coalesce(b.wedstrijdnummer,t.wedstrijdnummer)
                EXCEPT SELECT t.eersteduel,t.laatsteduel,t.wedstrijdcode,t.wedstrijdnummer);
        UPDATE t SET geldigtotutc=@nu
        FROM dbo.teamfaseindeling t JOIN #fase_invoer b ON t.clubcode=@clubcode AND t.teamid=b.teamid AND t.seizoen=b.seizoen AND t.deelnamesleutel=b.deelnamesleutel AND t.geldigtotutc IS NULL
        WHERE t.signatuur<>b.signatuur;
        INSERT INTO dbo.teamfaseindeling(clubcode,versie,geldigvanafutc,
            teamid,seizoen,deelnamesleutel,teamcode,poulecode,competitie,
            klasse,poule,fase,reeks,categorie,categoriebron,
            organiserenddistrict,kalenderregio,regiobron,definitief,eersteduel,laatsteduel,
            wedstrijdcode,wedstrijdnummer,signatuur)
        SELECT @clubcode,b.verwachteversie+1,@nu,
            b.teamid,b.seizoen,b.deelnamesleutel,b.teamcode,b.poulecode,b.competitie,
            b.klasse,b.poule,b.fase,b.reeks,b.categorie,b.categoriebron,
            b.organiserenddistrict,b.kalenderregio,b.regiobron,b.definitief,b.eersteduel,b.laatsteduel,
            b.wedstrijdcode,b.wedstrijdnummer,b.signatuur
        FROM #fase_invoer b WHERE NOT EXISTS (SELECT 1 FROM dbo.teamfaseindeling t WHERE t.clubcode=@clubcode AND t.teamid=b.teamid AND t.seizoen=b.seizoen AND t.deelnamesleutel=b.deelnamesleutel AND t.geldigtotutc IS NULL);
        UPDATE t SET district=b.district, status=b.status, gecontroleerdoputc=b.gecontroleerdoputc, opnieuwvanafutc=b.opnieuwvanafutc,
            bewijswedstrijdcode=b.bewijswedstrijdcode,bewijswedstrijdnummer=b.bewijswedstrijdnummer,bewijsdatum=b.bewijsdatum
        FROM dbo.teamfasedistrictcache t JOIN #fase_controle b ON t.clubcode=@clubcode AND t.seizoen=b.seizoen AND t.poulecode=b.poulecode AND t.bronsleutel=b.bronsleutel;
        INSERT INTO dbo.teamfasedistrictcache(clubcode,seizoen,poulecode,bronsleutel,district,status,gecontroleerdoputc,opnieuwvanafutc,
            bewijswedstrijdcode,bewijswedstrijdnummer,bewijsdatum)
        SELECT @clubcode,b.seizoen,b.poulecode,b.bronsleutel,b.district,b.status,b.gecontroleerdoputc,b.opnieuwvanafutc,
            b.bewijswedstrijdcode,b.bewijswedstrijdnummer,b.bewijsdatum
        FROM #fase_controle b WHERE NOT EXISTS (SELECT 1 FROM dbo.teamfasedistrictcache t WHERE t.clubcode=@clubcode AND t.seizoen=b.seizoen AND t.poulecode=b.poulecode AND t.bronsleutel=b.bronsleutel);
        DROP TABLE #fase_invoer;
        DROP TABLE #fase_controle;
        """;
}
