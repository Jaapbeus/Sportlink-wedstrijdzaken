-- 059_knvbkalenderspoor_aanvulling.sql — #2032: negentien eenduidige cellen uit de KNVB-speeldagenkalender
-- regio West 2026/2027 die 058 niet had overgenomen (Codex-review ronde 4 op PR #2042).
--
-- Bron: docs/knvb-speeldagenkalenders/2026-2027/speeldagenkalender-veld-west-2026-2027.pdf (één pagina), rijen
-- "1 / 2 mei 2027", "Don. 6 mei 2027" (Hemelvaartsdag) en "10 / 11 okt. 2026", per spoorkolom zoals in 058.
-- Fasenummer bij een inhaaldag volgt de voorafgaande expliciete fase van dat spoor, zoals in 058.
--
-- Een ontbrekende rij is NIET altijd veilig: een doordeweekse kandidaat op een KNVB-vrije feestdag zonder rij
-- (6 mei 2027) kreeg met een gecontroleerde kalender een positief oordeel. Daarom deze aanvulling vóór de
-- statuswijziging naar 'gecontroleerd'. De overige, bewust niet overgenomen cellen staan met reden in
-- docs/knvb-speeldagenkalenders/README.md.
--
-- Alleen toevoegen (ON CONFLICT DO NOTHING); de status blijft 'concept'. 058 wordt nooit gewijzigd.
-- SQL Server-tegenhanger: Database/Script.PostDeployment1.sql (blok "#2032 aanvulling").

INSERT INTO public.knvbkalenderspoordag (seizoen, regio, spoor, datum, dagtype, fase) VALUES
    ('2026/2027', 'West', 'junioren-a-divisie', '2026-10-10', 'Competitie', NULL),
    ('2026/2027', 'West', 'senioren-b-schema14', '2027-05-01', 'InhaalOfBeker', NULL),
    ('2026/2027', 'West', 'senioren-b-schema12', '2027-05-01', 'InhaalOfBeker', NULL),
    ('2026/2027', 'West', 'o23-a', '2027-05-01', 'InhaalOfBeker', NULL),
    ('2026/2027', 'West', 'o23-b', '2027-05-01', 'InhaalOfBeker', NULL),
    ('2026/2027', 'West', 'meiden', '2027-05-01', 'Inhaal', 3),
    ('2026/2027', 'West', 'junioren-a-divisie', '2027-05-01', 'InhaalOfBeker', NULL),
    ('2026/2027', 'West', 'junioren-a', '2027-05-01', 'InhaalOfBeker', 3),
    ('2026/2027', 'West', 'junioren-b', '2027-05-01', 'InhaalOfBeker', 3),
    ('2026/2027', 'West', 'pupillen', '2027-05-01', 'Vrij', NULL),
    ('2026/2027', 'West', 'senioren-b-schema14', '2027-05-06', 'Vrij', NULL),
    ('2026/2027', 'West', 'senioren-b-schema12', '2027-05-06', 'Vrij', NULL),
    ('2026/2027', 'West', 'o23-a', '2027-05-06', 'Vrij', NULL),
    ('2026/2027', 'West', 'o23-b', '2027-05-06', 'Vrij', NULL),
    ('2026/2027', 'West', 'meiden', '2027-05-06', 'Vrij', NULL),
    ('2026/2027', 'West', 'junioren-a-divisie', '2027-05-06', 'Vrij', NULL),
    ('2026/2027', 'West', 'junioren-a', '2027-05-06', 'Vrij', NULL),
    ('2026/2027', 'West', 'junioren-b', '2027-05-06', 'Vrij', NULL),
    ('2026/2027', 'West', 'pupillen', '2027-05-06', 'Vrij', NULL)
ON CONFLICT DO NOTHING;
