using Planner.Shared.Knvb;

namespace Planner.Shared.Teamrooster;

/// <summary>Wat alle rijen van één rooster gemeen hebben.</summary>
internal sealed class RijContext
{
    public RoosterWedstrijd? Gekozen { get; init; }
    public KnvbWedstrijdContext? Knvb { get; init; }
    public bool KnvbBeslist { get; init; }
    public List<DateOnly> VeldNogTeControleren { get; } = [];
}

/// <summary>Bouwt één rij van het raster: bezetting, vrij of niet, en bij een gekozen wedstrijd veld en KNVB (#2032).</summary>
internal static class RoosterRijBouwer
{
    public static RoosterDag Bouw(TeamRoosterInvoer invoer, DateOnly datum, bool doordeweeks, RijContext ctx)
    {
        var opDatum = invoer.Wedstrijden.Where(w => w.Datum == datum && w.Status == WedstrijdStatus.Gepland).ToList();
        var oefen = opDatum.FirstOrDefault(w => w.Soort == WedstrijdSoort.Oefenwedstrijd);
        var fase = invoer.Perioden.FirstOrDefault(p => p.Van <= datum && datum <= p.TotEnMet)?.Fase;

        if (opDatum.Any(w => w.Soort != WedstrijdSoort.Oefenwedstrijd))
            return new RoosterDag(datum, doordeweeks, DagStatus.Bezet, "Het team speelt deze dag al.", opDatum, oefen, fase,
                null, null, false, ctx.Gekozen is null ? null : "Het team speelt deze dag al.", null);

        var onbekendReden = OnbekendReden(invoer, datum);
        if (onbekendReden is not null)
            return new RoosterDag(datum, doordeweeks, DagStatus.ProgrammaOnbekend, onbekendReden, opDatum, oefen, fase,
                null, null, false, ctx.Gekozen is null ? null : onbekendReden, null);

        var vrij = new RoosterDag(datum, doordeweeks, DagStatus.Vrij,
            oefen is null ? null : "Alleen een oefenwedstrijd gepland; die telt niet als bezetting.",
            opDatum, oefen, fase, null, null, false, null, null);
        return ctx.Gekozen is null || ctx.KnvbBeslist ? Zonder(vrij, ctx) : MetBeoordeling(invoer, vrij, ctx);
    }

    private static RoosterDag Zonder(RoosterDag dag, RijContext ctx) =>
        ctx.Gekozen is null ? dag : dag with { NietVoorstelbaarReden = "De KNVB plant deze wedstrijd opnieuw in." };

    private static string? OnbekendReden(TeamRoosterInvoer invoer, DateOnly datum)
    {
        if (invoer.Wedstrijden.All(w => w.Soort != WedstrijdSoort.Competitie))
            return "Voor dit team zijn geen competitiewedstrijden bekend.";
        var dekking = DekkingRegel.Beoordeel(invoer.Jobs, datum, invoer.NuUtc, invoer.MaxDekkingsLeeftijd);
        if (!dekking.Gedekt)
            return dekking.Reden ?? "De gegevens voor deze datum zijn niet volledig opgehaald.";
        if (!RoosterPublicatie.IsGepubliceerd(invoer, datum))
            return "Het programma voor deze periode is nog niet gepubliceerd.";
        return null;
    }

    private static RoosterDag MetBeoordeling(TeamRoosterInvoer invoer, RoosterDag dag, RijContext ctx)
    {
        if (dag.Datum <= invoer.Vandaag)
            return dag with { NietVoorstelbaarReden = "Deze datum ligt niet in de toekomst." };

        var veld = BepaalVeld(invoer, dag.Datum, ctx);
        var knvb = BepaalKnvb(invoer, dag.Datum, ctx);
        if (dag.Doordeweeks)
            knvb = knvb with { Akkoord = knvb.Akkoord | AkkoordNodig.Tegenstander };

        var reden = NietVoorstelbaarReden(veld, knvb);
        return dag with { Veld = veld, Knvb = knvb, Voorstelbaar = reden is null, NietVoorstelbaarReden = reden };
    }

    private static VeldUitkomst BepaalVeld(TeamRoosterInvoer invoer, DateOnly datum, RijContext ctx)
    {
        if (ctx.Gekozen!.ThuisUit == ThuisUit.Uit)
            return new VeldUitkomst(VeldOordeel.Uitwedstrijd, null, false, "De thuisclub bevestigt veld en tijd.");
        if (invoer.VeldUitkomsten.TryGetValue(datum, out var uitkomst))
            return uitkomst;
        ctx.VeldNogTeControleren.Add(datum);
        return new VeldUitkomst(VeldOordeel.NietGecontroleerd, null, false, "Het veld is nog niet gecontroleerd.");
    }

    private static KnvbUitkomst BepaalKnvb(TeamRoosterInvoer invoer, DateOnly datum, RijContext ctx) =>
        invoer.Regelset is null || ctx.Knvb is null
            ? new KnvbUitkomst(DatumOordeel.Onbekend, WieBeslist.Onbekend, AkkoordNodig.Geen, null,
                "Voor dit seizoen zijn de verplaatsingsregels nog niet bekend.", false)
            : invoer.Regelset.Beoordeel(ctx.Knvb, datum, invoer.Kalender, invoer.Perioden, invoer.Vandaag);

    private static string? NietVoorstelbaarReden(VeldUitkomst veld, KnvbUitkomst knvb)
    {
        var veldReden = veld.Oordeel switch
        {
            VeldOordeel.Slot or VeldOordeel.Uitwedstrijd => null,
            VeldOordeel.Vol => veld.Reden ?? "Geen veld beschikbaar op deze dag.",
            VeldOordeel.Voorlopig => veld.Reden ?? "De veldbezetting is nog niet zeker.",
            _ => veld.Reden ?? "Het veld is nog niet gecontroleerd.",
        };
        if (veldReden is not null)
            return veldReden;
        if (knvb.Oordeel != DatumOordeel.Past)
            return string.IsNullOrWhiteSpace(knvb.Reden) ? "De KNVB-regels staan deze datum niet toe." : knvb.Reden;
        if (knvb.WieBeslist != WieBeslist.ClubsOnderling)
            return "De clubs kiezen deze datum niet zelf.";
        return null;
    }
}
