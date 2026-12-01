namespace FunctionApp.Postgres.Sync;

internal static partial class TeamFaseSyncRepository
{
    private const string BronSql = """
        WITH primaire AS (
            SELECT min(clubcode) AS clubcode FROM public.appsettings WHERE syncenabled HAVING count(*)=1
        ), seizoenen AS (
            SELECT concat(extract(year FROM datefrom)::int,'/',extract(year FROM dateuntil)::int) AS seizoen,
                   daterange(datefrom,dateuntil,'[]') AS periode
            FROM public.clubseason WHERE clubcode=@clubcode
        ), aanbod AS (
            SELECT h.* FROM his.teams h
            WHERE coalesce(h.clubcode,(SELECT clubcode FROM primaire))=@clubcode AND h.mta_deleted IS NULL AND h.teamcode>0 AND h.teamsoort='bond'
              AND h.competitiesoort='regulier' AND h.kalespelsoort='VE'
        ), namen AS (
            SELECT t.teamid,t.teamnaam AS naam
            FROM public.teams t WHERE t.clubcode=@clubcode AND t.isactief
            UNION
            SELECT a.teamid,a.ruwetekst AS naam FROM public.teamaliassen a
            JOIN public.teams t USING (teamid,clubcode)
            WHERE t.clubcode=@clubcode AND t.isactief AND a.status='validated'
        ), codes AS (
            SELECT h.teamcode,min(n.teamid) AS teamid FROM aanbod h JOIN namen n ON h.teamnaam=n.naam
            GROUP BY h.teamcode HAVING count(DISTINCT n.teamid)=1
        ), deelnemers AS (
            SELECT t.teamid,h.* FROM aanbod h JOIN (
                SELECT teamid,min(teamcode) AS teamcode FROM codes GROUP BY teamid HAVING count(*)=1
            ) t USING (teamcode)
        ), historie AS (
            SELECT teamid,teamcode,seizoen,deelnamesleutel,versie,poulecode,competitie,klasse,definitief,categorie,
                categoriebron,signatuur,eersteduel,laatsteduel,wedstrijdcode,wedstrijdnummer
            FROM public.teamfaseindeling WHERE clubcode=@clubcode AND geldigtotutc IS NULL
        ), duels AS (
            SELECT DISTINCT z.teamcode,z.poulecode,s.seizoen,d.categorie,d.interncode,d.wedstrijdcode,d.matchdate,c.publicmatchid,
                d.interncode=oud.wedstrijdcode AS gebruikt,
                d.accommodatienaam=(SELECT accommodatie FROM public.appsettings WHERE clubcode=@clubcode) AS eigenlocatie,
                z.teamcode=d.thuisteamid AS thuis
            FROM (SELECT DISTINCT teamcode,poulecode FROM deelnemers) z
            JOIN his.matchdetails d ON d.poulecode=z.poulecode AND z.teamcode IN (d.thuisteamid,d.uitteamid)
            JOIN seizoenen s ON s.periode @> d.matchdate
            LEFT JOIN historie oud ON oud.teamcode=z.teamcode AND oud.poulecode=z.poulecode AND oud.seizoen=s.seizoen
            LEFT JOIN public.sportlinkpublicmatchidcache c ON c.clubcode=@clubcode
                AND c.wedstrijdcode=d.interncode AND c.verifiedpublicmatchid=c.publicmatchid
            WHERE coalesce(d.clubcode,(SELECT clubcode FROM primaire))=@clubcode AND d.mta_deleted IS NULL AND d.wedstrijdtype='Nederlandse reguliere competitie'
                AND d.wedstrijdcode>0 AND d.interncode>0
        ), voorbeeld AS (
            SELECT DISTINCT ON (teamcode,poulecode,seizoen) teamcode,poulecode,seizoen,
                interncode AS wedstrijdcode,wedstrijdcode AS wedstrijdnummer,matchdate AS bewijsdatum,publicmatchid AS geverifieerdpublicmatchid
            FROM duels ORDER BY teamcode,poulecode,seizoen,(categorie IN ('A','B')) DESC NULLS LAST,gebruikt DESC NULLS LAST,
                (publicmatchid IS NOT NULL) DESC,eigenlocatie DESC NULLS LAST,thuis DESC,matchdate,interncode
        ), detail AS (
            SELECT teamcode,poulecode,seizoen,min(matchdate) AS eersteduel,max(matchdate) AS laatsteduel,
                min(categorie) FILTER (WHERE categorie IN ('A','B')) AS categoriemin,
                max(categorie) FILTER (WHERE categorie IN ('A','B')) AS categoriemax
            FROM duels GROUP BY teamcode,poulecode,seizoen
        ), laatste AS (
            SELECT DISTINCT ON (teamcode,poulecode) * FROM detail ORDER BY teamcode,poulecode,seizoen DESC
        ), anker AS (
            SELECT poulecode,min(seizoen) AS seizoen FROM detail GROUP BY poulecode HAVING min(seizoen)=max(seizoen)
        ), bronnen AS (
            SELECT DISTINCT h.teamid,h.teamcode,coalesce(l.seizoen,a.seizoen,'') AS seizoen,h.poulecode,
                h.competitienaam AS competitie,h.klasse,h.poule,h.leeftijdscategorie AS leeftijd,h.geslacht,h.kalespelsoort AS spelsoort,
                l.categoriemin,l.categoriemax,l.eersteduel,l.laatsteduel,v.wedstrijdcode,v.wedstrijdnummer,v.bewijsdatum,v.geverifieerdpublicmatchid,
                (SELECT min(seizoen) FROM seizoenen WHERE periode @> @vandaag HAVING count(*)=1) AS huidigseizoen
            FROM deelnemers h LEFT JOIN laatste l USING (teamcode,poulecode)
            LEFT JOIN voorbeeld v ON v.teamcode=l.teamcode AND v.poulecode=l.poulecode AND v.seizoen=l.seizoen
            LEFT JOIN anker a ON a.poulecode=h.poulecode
        ), controles AS (
            SELECT * FROM public.teamfasedistrictcache WHERE clubcode=@clubcode
        )
        SELECT json_build_object(
            'bronnen',coalesce((SELECT json_agg(b ORDER BY teamid,poulecode) FROM bronnen b),'[]'),
            'vorige',coalesce((SELECT json_agg(h) FROM historie h),'[]'),
            'cache',coalesce((SELECT json_agg(c) FROM controles c),'[]')
        )::text;
        """;
}
