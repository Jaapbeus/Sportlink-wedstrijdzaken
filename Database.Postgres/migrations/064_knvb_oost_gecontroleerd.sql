-- #2052: volledige bronvergelijking (43 datums) en eigenaarssteekproef op 1 december 2026:
-- 19 dec. inhaal/beker, 9 jan. vrij, 24 apr. competitie en pinkstermaandag 17 mei inhaal/beker.
UPDATE public.knvbkalenderversie
SET status='gecontroleerd', gecontroleerdop=DATE '2026-12-01'
WHERE seizoen='2026/2027' AND regio='Oost' AND spoor='senioren-b-schema12' AND status='concept';
