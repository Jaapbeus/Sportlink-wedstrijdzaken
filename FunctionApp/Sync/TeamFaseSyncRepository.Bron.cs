namespace SportlinkFunction;

internal static partial class TeamFaseSyncRepository
{
    private const string BronSql = """
        WITH primaire AS (
            SELECT min(clubcode) AS clubcode FROM dbo.AppSettings WHERE SyncEnabled=1 HAVING count(*)=1
        ), seizoenen AS (
            SELECT datefrom,dateuntil,concat(YEAR(datefrom), '/', YEAR(dateuntil)) AS seizoen
            FROM dbo.clubseason WHERE clubcode=@clubcode
        ), deelnemers AS (
            SELECT teamcode,poulecode,teamnaam,competitienaam,klasse,poule,leeftijdscategorie,geslacht,kalespelsoort
            FROM his.teams h WHERE coalesce(h.clubcode,(SELECT clubcode FROM primaire))=@clubcode AND h.mta_deleted IS NULL AND teamsoort='bond'
                AND competitiesoort='regulier' AND kalespelsoort='VE' AND teamcode>0
        ), namen AS (
            SELECT t.teamid,t.teamnaam AS naam FROM dbo.teams t WHERE t.clubcode=@clubcode AND t.isactief=1
            UNION
            SELECT t.teamid,a.ruwetekst FROM dbo.teams t JOIN dbo.teamaliassen a
              ON a.teamid=t.teamid AND a.clubcode=t.clubcode AND a.status='validated'
            WHERE t.clubcode=@clubcode AND t.isactief=1
        ), koppelingen AS (
            SELECT h.teamcode,min(n.teamid) AS teamid FROM deelnemers h JOIN namen n ON n.naam=h.teamnaam
            GROUP BY h.teamcode HAVING count(DISTINCT n.teamid)=1
        ), teams AS (
            SELECT teamid,min(teamcode) AS teamcode FROM koppelingen GROUP BY teamid HAVING count(*)=1
        ), eigenpoules AS (
            SELECT DISTINCT t.teamcode,h.poulecode FROM teams t JOIN deelnemers h ON h.teamcode=t.teamcode
        ), accommodatie AS (
            SELECT accommodatie FROM dbo.appsettings WHERE clubcode=@clubcode
        ), duels AS (
            SELECT t.teamcode,t.poulecode,s.seizoen,d.categorie,d.interncode,d.wedstrijdcode,d.matchdate,c.publicmatchid,
                ROW_NUMBER() OVER (PARTITION BY t.teamcode,t.poulecode,s.seizoen
                    ORDER BY CASE WHEN d.categorie IN ('A','B') THEN 0 ELSE 1 END,
                        CASE WHEN oud.wedstrijdcode=d.interncode THEN 0 ELSE 1 END,
                        CASE WHEN c.publicmatchid IS NOT NULL THEN 0 ELSE 1 END,
                        CASE WHEN d.accommodatienaam=(SELECT accommodatie FROM accommodatie) THEN 0 ELSE 1 END,
                        CASE WHEN d.thuisteamid=t.teamcode THEN 0 ELSE 1 END,
                        d.matchdate,d.interncode) AS rang
            FROM eigenpoules t JOIN his.matchdetails d ON t.poulecode=d.poulecode
                AND (d.thuisteamid=t.teamcode OR d.uitteamid=t.teamcode)
            JOIN seizoenen s ON d.matchdate BETWEEN s.datefrom AND s.dateuntil
            LEFT JOIN (SELECT teamcode,poulecode,seizoen,min(wedstrijdcode) AS wedstrijdcode
                FROM dbo.teamfaseindeling WHERE clubcode=@clubcode AND geldigtotutc IS NULL
                GROUP BY teamcode,poulecode,seizoen) oud ON oud.teamcode=t.teamcode AND oud.poulecode=t.poulecode AND oud.seizoen=s.seizoen
        LEFT JOIN dbo.sportlinkpublicmatchidcache c ON c.clubcode=@clubcode AND c.wedstrijdcode=d.interncode
                AND c.publicmatchid=c.verifiedpublicmatchid
            WHERE coalesce(d.clubcode,(SELECT clubcode FROM primaire))=@clubcode AND d.mta_deleted IS NULL AND d.wedstrijdtype='Nederlandse reguliere competitie'
                AND d.wedstrijdcode>0 AND d.interncode>0
        ), bewijs AS (
            SELECT teamcode,poulecode,seizoen,
                min(CASE WHEN categorie IN ('A','B') THEN categorie END) AS categoriemin,
                max(CASE WHEN categorie IN ('A','B') THEN categorie END) AS categoriemax,
                min(matchdate) AS eersteduel,max(matchdate) AS laatsteduel,
                max(CASE WHEN rang=1 THEN interncode END) AS wedstrijdcode,
                max(CASE WHEN rang=1 THEN wedstrijdcode END) AS wedstrijdnummer,
                max(CASE WHEN rang=1 THEN matchdate END) AS bewijsdatum,
                max(CASE WHEN rang=1 THEN publicmatchid END) AS geverifieerdpublicmatchid
            FROM duels GROUP BY teamcode,poulecode,seizoen
        ), pouleseizoen AS (
            SELECT poulecode,min(seizoen) AS seizoen FROM bewijs GROUP BY poulecode HAVING count(DISTINCT seizoen)=1
        )
        SELECT (SELECT
            JSON_QUERY(ISNULL((
            SELECT DISTINCT t.teamid,h.teamcode,coalesce(b.seizoen,ps.seizoen,'') AS seizoen,h.poulecode,
                h.competitienaam AS competitie,h.klasse,h.poule,h.leeftijdscategorie AS leeftijd,h.geslacht,h.kalespelsoort AS spelsoort,
                b.categoriemin,b.categoriemax,b.eersteduel,b.laatsteduel,b.wedstrijdcode,b.wedstrijdnummer,b.bewijsdatum,b.geverifieerdpublicmatchid,
                (SELECT min(seizoen) FROM seizoenen WHERE @vandaag BETWEEN datefrom AND dateuntil HAVING count(*)=1) AS huidigseizoen
            FROM deelnemers h JOIN teams t ON t.teamcode=h.teamcode
            LEFT JOIN bewijs b ON b.teamcode=h.teamcode AND b.poulecode=h.poulecode
            LEFT JOIN pouleseizoen ps ON ps.poulecode=h.poulecode
            WHERE NOT EXISTS (SELECT 1 FROM bewijs later WHERE later.teamcode=b.teamcode
                AND later.poulecode=b.poulecode AND later.seizoen>b.seizoen)
            ORDER BY t.teamid,h.poulecode
            FOR JSON PATH),N'[]')) AS bronnen,
            JSON_QUERY(ISNULL((
            SELECT teamid,seizoen,deelnamesleutel,versie,poulecode,competitie,klasse,definitief,categorie,categoriebron,
                signatuur,eersteduel,laatsteduel,wedstrijdcode,wedstrijdnummer
            FROM dbo.teamfaseindeling WHERE clubcode=@clubcode AND geldigtotutc IS NULL
            FOR JSON PATH),N'[]')) AS vorige,
            JSON_QUERY(ISNULL((
            SELECT seizoen,poulecode,bronsleutel,district,status,TODATETIMEOFFSET(gecontroleerdoputc,'+00:00') AS gecontroleerdoputc,TODATETIMEOFFSET(opnieuwvanafutc,'+00:00') AS opnieuwvanafutc,
                bewijswedstrijdcode,bewijswedstrijdnummer,bewijsdatum
            FROM dbo.teamfasedistrictcache WHERE clubcode=@clubcode
            FOR JSON PATH),N'[]')) AS cache
        FOR JSON PATH, WITHOUT_ARRAY_WRAPPER);
        """;
}
