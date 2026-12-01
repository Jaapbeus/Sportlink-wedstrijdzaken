-- #2063: versieerbare competitie-indeling, keuzes per seizoen en herbruikbaar districtbewijs.

CREATE TABLE IF NOT EXISTS public.teamfaseindeling (
    clubcode VARCHAR(20) NOT NULL,
    teamid INTEGER NOT NULL,
    seizoen VARCHAR(9) NOT NULL,
    deelnamesleutel VARCHAR(64) NOT NULL,
    versie INTEGER NOT NULL,
    teamcode BIGINT NOT NULL,
    poulecode BIGINT NULL,
    competitie VARCHAR(200) NULL,
    klasse VARCHAR(200) NULL,
    poule VARCHAR(50) NULL,
    fase INTEGER NULL,
    reeks VARCHAR(16) NULL,
    categorie VARCHAR(1) NULL,
    categoriebron VARCHAR(16) NOT NULL,
    organiserenddistrict VARCHAR(100) NULL,
    kalenderregio VARCHAR(20) NULL,
    regiobron VARCHAR(16) NOT NULL,
    definitief BOOLEAN NOT NULL,
    eersteduel DATE NULL,
    laatsteduel DATE NULL,
    wedstrijdcode BIGINT NULL,
    wedstrijdnummer BIGINT NULL,
    geldigvanafutc TIMESTAMPTZ NOT NULL,
    geldigtotutc TIMESTAMPTZ NULL,
    signatuur VARCHAR(64) NOT NULL,
    CONSTRAINT pk_teamfaseindeling PRIMARY KEY (clubcode, teamid, seizoen, deelnamesleutel, versie),
    CONSTRAINT fk_teamfaseindeling_teams FOREIGN KEY (teamid) REFERENCES public.teams(teamid) ON DELETE CASCADE,
    CONSTRAINT ck_teamfaseindeling_categorie CHECK (categorie IN ('A','B')),
    CONSTRAINT ck_teamfaseindeling_categoriebron CHECK (categoriebron IN ('sportlink','knvb','onbekend','conflict')),
    CONSTRAINT ck_teamfaseindeling_regiobron CHECK (regiobron IN ('sportlink','knvb','onbekend'))
);
ALTER TABLE public.teamfaseindeling ENABLE ROW LEVEL SECURITY;

CREATE TABLE IF NOT EXISTS public.teamfasekeuze (
    clubcode VARCHAR(20) NOT NULL,
    teamid INTEGER NOT NULL,
    seizoen VARCHAR(9) NOT NULL,
    categoriekeuze VARCHAR(16) NULL,
    regiokeuze VARCHAR(16) NULL,
    handmatigecategorie VARCHAR(1) NULL,
    CONSTRAINT pk_teamfasekeuze PRIMARY KEY (clubcode, teamid, seizoen),
    CONSTRAINT fk_teamfasekeuze_teams FOREIGN KEY (teamid) REFERENCES public.teams(teamid) ON DELETE CASCADE,
    CONSTRAINT ck_teamfasekeuze_categoriekeuze CHECK (categoriekeuze IN ('sportlink','handmatig')),
    CONSTRAINT ck_teamfasekeuze_regiokeuze CHECK (regiokeuze IN ('sportlink','handmatig','clubstandaard')),
    CONSTRAINT ck_teamfasekeuze_handmatigecategorie CHECK (handmatigecategorie IN ('A','B'))
);
ALTER TABLE public.teamfasekeuze ENABLE ROW LEVEL SECURITY;

CREATE TABLE IF NOT EXISTS public.teamfasedistrictcache (
    clubcode VARCHAR(20) NOT NULL,
    seizoen VARCHAR(9) NOT NULL,
    poulecode BIGINT NOT NULL,
    bronsleutel VARCHAR(64) NOT NULL,
    district VARCHAR(100) NULL,
    status VARCHAR(32) NOT NULL,
    gecontroleerdoputc TIMESTAMPTZ NOT NULL,
    opnieuwvanafutc TIMESTAMPTZ NULL,
    bewijswedstrijdcode BIGINT NULL,
    bewijswedstrijdnummer BIGINT NULL,
    bewijsdatum DATE NULL,
    CONSTRAINT pk_teamfasedistrictcache PRIMARY KEY (clubcode, seizoen, poulecode, bronsleutel)
);
ALTER TABLE public.teamfasedistrictcache ENABLE ROW LEVEL SECURITY;

CREATE UNIQUE INDEX IF NOT EXISTS ux_teamfaseindeling_open ON public.teamfaseindeling (clubcode,teamid,seizoen,deelnamesleutel) WHERE geldigtotutc IS NULL;
