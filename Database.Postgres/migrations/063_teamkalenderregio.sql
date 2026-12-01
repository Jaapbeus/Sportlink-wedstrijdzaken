-- #2052: de ingestelde regio geldt voor één club, team en seizoen.
CREATE TABLE IF NOT EXISTS public.teamkalenderregio (
    clubcode VARCHAR(20) NOT NULL,
    teamid INTEGER NOT NULL REFERENCES public.teams(teamid) ON DELETE CASCADE,
    seizoen VARCHAR(9) NOT NULL,
    regio VARCHAR(20) NOT NULL,
    PRIMARY KEY (clubcode, teamid, seizoen),
    CHECK (regio IN ('West','Oost','Noord','Zuid','Landelijk','LandelijkJeugd'))
);
ALTER TABLE public.teamkalenderregio ENABLE ROW LEVEL SECURITY;

-- Derde seniorenkolom uit de speeldagenkalender Oost. Lege cellen en het streepje op 17–19 november zijn geen speeldag.
INSERT INTO public.knvbkalenderspoordag (seizoen, regio, spoor, datum, dagtype, fase) VALUES
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-08-15', 'Vrij', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-08-22', 'Vrij', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-08-29', 'Beker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-09-05', 'Beker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-09-12', 'Beker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-09-19', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-09-26', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-03', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-10', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-17', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-24', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-10-31', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-11-07', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-11-14', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-11-21', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-11-28', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-12-05', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-12-12', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2026-12-19', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-01-09', 'Vrij', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-01-16', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-01-23', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-01-30', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-02-06', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-02-13', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-02-20', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-02-27', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-06', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-13', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-20', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-27', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-03-29', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-04-03', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-04-10', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-04-17', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-04-24', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-01', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-08', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-15', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-17', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-22', 'Competitie', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-05-29', 'InhaalOfBeker', NULL),
    ('2026/2027', 'Oost', 'senioren-b-schema12', '2027-06-05', 'InhaalOfBeker', NULL)
ON CONFLICT DO NOTHING;

INSERT INTO public.knvbkalenderversie (seizoen,regio,spoor,status,startdatum,bronversie) VALUES
    ('2026/2027','Oost','senioren-b-schema12','concept','2026-09-19','KNVB Oost 2026/2027, senioren categorie B schema 12')
ON CONFLICT DO NOTHING;
