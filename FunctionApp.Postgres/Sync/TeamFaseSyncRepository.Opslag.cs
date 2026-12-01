namespace FunctionApp.Postgres.Sync;

internal static partial class TeamFaseSyncRepository
{
    private const string InvoerSql = """
        CREATE TEMP TABLE fase_slot ON COMMIT DROP AS SELECT 1 AS vast FROM pg_advisory_xact_lock(2063,hashtext(@clubcode));
        CREATE TEMP TABLE fase_invoer ON COMMIT DROP AS
            SELECT (jsonb_populate_record(null::public.teamfaseindeling,element)).*,
                   (element->>'verwachteversie')::int AS verwacht
            FROM jsonb_array_elements(@indelingen::jsonb) AS element;
        SELECT count(*) FROM fase_invoer b LEFT JOIN public.teamfaseindeling h
            ON h.clubcode=@clubcode AND h.teamid=b.teamid AND h.seizoen=b.seizoen
            AND h.deelnamesleutel=b.deelnamesleutel AND h.geldigtotutc IS NULL
        LEFT JOIN public.teams eigenaar ON eigenaar.teamid=b.teamid AND eigenaar.clubcode=@clubcode
        WHERE eigenaar.teamid IS NULL OR coalesce(h.versie,0)<>b.verwacht OR h.geldigvanafutc>@nu;
        """;

    private const string OpslagSql = """
        UPDATE public.teamfaseindeling h
        SET eersteduel=coalesce(b.eersteduel,h.eersteduel),laatsteduel=coalesce(b.laatsteduel,h.laatsteduel),
            wedstrijdcode=coalesce(b.wedstrijdcode,h.wedstrijdcode),wedstrijdnummer=coalesce(b.wedstrijdnummer,h.wedstrijdnummer)
        FROM fase_invoer b WHERE h.clubcode=@clubcode AND (h.teamid,h.seizoen,h.deelnamesleutel,h.signatuur)
            =(b.teamid,b.seizoen,b.deelnamesleutel,b.signatuur) AND h.geldigtotutc IS NULL;

        UPDATE public.teamfaseindeling h SET geldigtotutc=@nu
        FROM fase_invoer b WHERE h.clubcode=@clubcode AND (h.teamid,h.seizoen,h.deelnamesleutel)=(b.teamid,b.seizoen,b.deelnamesleutel)
            AND h.geldigtotutc IS NULL AND h.signatuur<>b.signatuur;

        INSERT INTO public.teamfaseindeling (clubcode,teamid,seizoen,deelnamesleutel,versie,teamcode,poulecode,competitie,
            klasse,poule,fase,reeks,categorie,categoriebron,organiserenddistrict,kalenderregio,regiobron,definitief,
            eersteduel,laatsteduel,wedstrijdcode,wedstrijdnummer,geldigvanafutc,signatuur)
        SELECT @clubcode,b.teamid,b.seizoen,b.deelnamesleutel,b.verwacht+1,b.teamcode,b.poulecode,b.competitie,
            b.klasse,b.poule,b.fase,b.reeks,b.categorie,b.categoriebron,b.organiserenddistrict,b.kalenderregio,b.regiobron,b.definitief,
            b.eersteduel,b.laatsteduel,b.wedstrijdcode,b.wedstrijdnummer,@nu,b.signatuur
        FROM fase_invoer b WHERE NOT EXISTS (
            SELECT 1 FROM public.teamfaseindeling h WHERE h.clubcode=@clubcode AND h.geldigtotutc IS NULL
            AND (h.teamid,h.seizoen,h.deelnamesleutel)=(b.teamid,b.seizoen,b.deelnamesleutel));

        INSERT INTO public.teamfasedistrictcache (clubcode,seizoen,poulecode,bronsleutel,district,status,gecontroleerdoputc,opnieuwvanafutc,
            bewijswedstrijdcode,bewijswedstrijdnummer,bewijsdatum)
        SELECT @clubcode,c.seizoen,c.poulecode,c.bronsleutel,c.district,c.status,c.gecontroleerdoputc,c.opnieuwvanafutc,
            c.bewijswedstrijdcode,c.bewijswedstrijdnummer,c.bewijsdatum
        FROM jsonb_populate_recordset(null::public.teamfasedistrictcache,@controles::jsonb) c
        ON CONFLICT (clubcode,seizoen,poulecode,bronsleutel) DO UPDATE SET district=excluded.district,status=excluded.status,
            gecontroleerdoputc=excluded.gecontroleerdoputc,opnieuwvanafutc=excluded.opnieuwvanafutc,
            bewijswedstrijdcode=excluded.bewijswedstrijdcode,bewijswedstrijdnummer=excluded.bewijswedstrijdnummer,bewijsdatum=excluded.bewijsdatum;
        """;
}
