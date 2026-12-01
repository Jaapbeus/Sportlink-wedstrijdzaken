-- 061_knvbkalender_gecontroleerd.sql — #2045: de KNVB-speeldagenkalender veld West 2026/2027 is gecontroleerd.
--
-- Wie controleerde wat:
--   * Codex: volledige bronvergelijking van alle 11 sporen met de KNVB-PDF (review ronde 4 op PR #2042):
--     450 cellen correct, 19 ontbrekende cellen (toegevoegd in 059).
--   * Eigenaar: steekproef op 2026-12-01, 11 van 11 gecontroleerde cellen correct.
-- De bewust niet overgenomen cellen staan met reden in docs/knvb-speeldagenkalenders/README.md.
--
-- Alleen rijen met status 'concept' van seizoen 2026/2027, regio West; 'alleen-startdatum' en andere seizoenen
-- blijven ongemoeid. Idempotent: een tweede run vindt geen 'concept'-rij meer. 057-060 worden nooit gewijzigd.
-- SQL Server-tegenhanger: Database/Script.PostDeployment1.sql (blok "#2045 gecontroleerd").

UPDATE public.knvbkalenderversie
   SET status = 'gecontroleerd',
       gecontroleerdop = DATE '2026-12-01'
 WHERE seizoen = '2026/2027'
   AND regio = 'West'
   AND status = 'concept';
