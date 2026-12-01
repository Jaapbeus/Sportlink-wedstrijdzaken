-- 062_knvbkalender_nacompetitie.sql — #2045: de meerdaagse nacompetitieblokken van senioren categorie A
-- (schema 14 en schema 12) in de KNVB-speeldagenkalender regio West 2026/2027, per dag (Codex-review ronde 1 op
-- PR #2048).
--
-- Bron: docs/knvb-speeldagenkalenders/2026-2027/speeldagenkalender-veld-west-2026-2027.pdf, rijen "1 - 3 juni 2027"
-- en "8 -10 juni 2027": in de kolommen senioren schema 14 en schema 12 categorie A staat "NC". Zonder deze rijen
-- kreeg een doordeweekse kandidaat in die blokken met een gecontroleerde kalender een positief oordeel; met
-- dagtype NC geeft de bestaande regel "Onbekend" (alleen in overleg met tegenstander en KNVB).
--
-- Alleen toevoegen (ON CONFLICT DO NOTHING); 058, 059 en 061 blijven ongewijzigd.
-- SQL Server-tegenhanger: Database/Script.PostDeployment1.sql (blok "#2045 nacompetitie").

INSERT INTO public.knvbkalenderspoordag (seizoen, regio, spoor, datum, dagtype, fase) VALUES
    ('2026/2027', 'West', 'senioren-a-schema14', '2027-06-01', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema14', '2027-06-02', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema14', '2027-06-03', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema14', '2027-06-08', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema14', '2027-06-09', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema14', '2027-06-10', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema12', '2027-06-01', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema12', '2027-06-02', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema12', '2027-06-03', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema12', '2027-06-08', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema12', '2027-06-09', 'NC', NULL),
    ('2026/2027', 'West', 'senioren-a-schema12', '2027-06-10', 'NC', NULL)
ON CONFLICT DO NOTHING;
