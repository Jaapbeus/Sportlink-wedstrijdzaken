-- 057_teamrooster.sql — #2032: schema voor het teamrooster (KNVB-kalender per spoor, snipperdag per team
-- en twee clubinstellingen).
--
-- Uitsluitend additief (expand/contract, docs/ARCHITECTUUR-DATABASE-TIERS.md): de vorige code, die vóór
-- deze code draait, merkt er niets van. Identifier-casing: lowercase, ongequote (§3).
-- SQL Server-tegenhanger: Database/dbo/Tables/KnvbKalenderSpoorDag.sql, KnvbKalenderVersie.sql,
-- TeamSnipperdag.sql, AppSettings.sql en Database/Script.PostDeployment1.sql.
--
-- Nieuwe tabellen: RLS aan, bewust zonder policies (de app-rol omzeilt RLS; RLS sluit anon/authenticated
-- buiten, #985/#1198). De vulling van de kalender staat in 058_knvbkalenderspoor_seed.sql.

-- Landelijke KNVB-gegevens per seizoen, regio en spoor (kolom van de speeldagenkalender); geen clubcode,
-- net als public.knvbkalenderdag. Een spoor is bijvoorbeeld 'senioren-a-schema14' of 'pupillen'. fase is
-- alleen gevuld bij fasevoetbal (junioren, meiden, pupillen).
CREATE TABLE IF NOT EXISTS public.knvbkalenderspoordag (
    seizoen VARCHAR(9) NOT NULL,
    regio VARCHAR(20) NOT NULL,
    spoor VARCHAR(30) NOT NULL,
    datum DATE NOT NULL,
    dagtype VARCHAR(20) NOT NULL,
    fase SMALLINT NULL,
    CONSTRAINT pk_knvbkalenderspoordag PRIMARY KEY (seizoen, regio, spoor, datum),
    CONSTRAINT ck_knvbkalenderspoordag_dagtype CHECK (dagtype IN ('Competitie','Beker','Inhaal','InhaalOfBeker','Vrij','NC')),
    CONSTRAINT ck_knvbkalenderspoordag_fase CHECK (fase IS NULL OR fase BETWEEN 1 AND 4)
);
ALTER TABLE public.knvbkalenderspoordag ENABLE ROW LEVEL SECURITY;

-- Versie en betrouwbaarheid van de kalender van één seizoen + regio + spoor. Geen rij = kalender ontbreekt.
-- status: gecontroleerd | concept (overgenomen, nog niet gecontroleerd) | alleen-startdatum.
CREATE TABLE IF NOT EXISTS public.knvbkalenderversie (
    seizoen VARCHAR(9) NOT NULL,
    regio VARCHAR(20) NOT NULL,
    spoor VARCHAR(30) NOT NULL,
    status VARCHAR(20) NOT NULL,
    startdatum DATE NULL,
    bronversie VARCHAR(200) NULL,
    gecontroleerdop DATE NULL,
    CONSTRAINT pk_knvbkalenderversie PRIMARY KEY (seizoen, regio, spoor),
    CONSTRAINT ck_knvbkalenderversie_status CHECK (status IN ('gecontroleerd','concept','alleen-startdatum'))
);
ALTER TABLE public.knvbkalenderversie ENABLE ROW LEVEL SECURITY;

-- Snipperdag per team en seizoen: is hij gebruikt. Er wordt niet bewaard wie het vakje zette (AVG).
CREATE TABLE IF NOT EXISTS public.teamsnipperdag (
    clubcode VARCHAR(20) NOT NULL,
    teamid INTEGER NOT NULL REFERENCES public.teams(teamid) ON DELETE CASCADE,
    seizoen VARCHAR(9) NOT NULL,
    gebruikt BOOLEAN NOT NULL DEFAULT FALSE,
    gewijzigdop TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT pk_teamsnipperdag PRIMARY KEY (clubcode, teamid, seizoen)
);
ALTER TABLE public.teamsnipperdag ENABLE ROW LEVEL SECURITY;

-- Clubinstellingen: dag waarop de club speelt en of doordeweekse dagen getoond worden.
ALTER TABLE public.appsettings
    ADD COLUMN IF NOT EXISTS speeldag VARCHAR(10) NOT NULL DEFAULT 'zaterdag'
        CONSTRAINT ck_appsettings_speeldag CHECK (speeldag IN ('zaterdag','zondag')),
    ADD COLUMN IF NOT EXISTS doordeweekstoegestaan BOOLEAN NOT NULL DEFAULT FALSE;
