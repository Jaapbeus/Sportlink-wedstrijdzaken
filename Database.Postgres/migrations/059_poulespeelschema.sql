-- 059_poulespeelschema.sql — #2045: speelschema per poule voor het teamrooster (senioren).
--
-- Uitsluitend additief (expand/contract, docs/ARCHITECTUUR-DATABASE-TIERS.md): de vorige code merkt er niets van.
-- Identifier-casing: lowercase, ongequote (§3). SQL Server-tegenhanger: Database/dbo/Tables/PouleSpeelschema.sql
-- en Database/Script.PostDeployment1.sql.
--
-- De sync haalt per poulecode van een seniorenteam in de reguliere competitie /poule-indeling op en bewaart hier
-- het speelschema: het hoogste speelnummer in de poule, alleen 12 of 14 (anders NULL = geen schema). Sleutel is de
-- poulecode, dus een team in een nieuwe poule erft nooit een oude waarde. Geen persoonsgegevens.
--
-- Nieuwe tabel: RLS aan, bewust zonder policies (de app-rol omzeilt RLS; RLS sluit anon/authenticated buiten, #985/#1198).
CREATE TABLE IF NOT EXISTS public.poulespeelschema (
    clubcode VARCHAR(20) NOT NULL,
    poulecode BIGINT NOT NULL,
    speelschema SMALLINT NULL,
    aantalteams SMALLINT NOT NULL,
    opgehaaldop TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT pk_poulespeelschema PRIMARY KEY (clubcode, poulecode),
    CONSTRAINT ck_poulespeelschema_speelschema CHECK (speelschema IS NULL OR speelschema IN (12, 14))
);
ALTER TABLE public.poulespeelschema ENABLE ROW LEVEL SECURITY;
