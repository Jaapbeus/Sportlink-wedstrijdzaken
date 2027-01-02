using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Endpoints.Email;
using Planner.Shared.Email;
using Planner.Shared.Planning;
using Xunit;

namespace Planner.Endpoints.Tests.Email;

/// <summary>
/// Fase-orkestratie van de e-mailverwerker (#1629, sinds #1716 slice 9 tier-onafhankelijk in
/// <see cref="EmailVerwerkerFasen"/>): volgorde, vroege stops, noodmails en foutafhandeling per bericht.
/// De tier-kant is een programmeerbare <see cref="FakePoort"/>; per tier bewijst een eigen omhulseltest
/// dat de echte poort aangesloten is.
/// </summary>
public class EmailVerwerkerFasenTests
{
    private static readonly DateTime Nu = new(2026, 7, 27, 12, 0, 0, DateTimeKind.Utc);

    private static HashSet<string> Lijst(params string[] adressen) => new(adressen, StringComparer.OrdinalIgnoreCase);

    private static Task VoerUitAsync(FakePoort poort, UitsluitingslijstCache? cache = null)
        => EmailVerwerkerFasen.VoerUitAsync(poort, cache ?? new UitsluitingslijstCache(), NullLogger.Instance);

    private static EmailClassificatieBatch<TestBericht> Batch(
        IEnumerable<(TestBericht, VerzoekType)> items, bool afgebroken = false, Exception? quota = null)
        => new(items.Select(i => (i.Item1, new BerichtClassificatie { Type = i.Item2 })).ToList(), afgebroken, quota);

    // ── Pure kern van fase 1 ─────────────────────────────────────────────────────────────────

    [Fact]
    public void BepaalMislukteClassificaties_BerichtZonderClassificatie_Telt()
    {
        TestBericht a = new("a"), b = new("b");

        var mislukt = EmailVerwerkerFasen.BepaalMislukteClassificaties([a, b], [(a, new BerichtClassificatie())], aiAborted: false);

        mislukt.Should().ContainSingle().Which.MessageId.Should().Be("b");
    }

    [Fact]
    public void BepaalMislukteClassificaties_AfgebrokenBatch_TeltNiemandMee()
    {
        TestBericht a = new("a"), b = new("b");

        EmailVerwerkerFasen.BepaalMislukteClassificaties([a, b], [(a, new BerichtClassificatie())], aiAborted: true)
            .Should().BeEmpty();
    }

    [Fact]
    public void BepaalMislukteClassificaties_AllesGeclassificeerd_IsLeeg()
    {
        TestBericht a = new("a");

        EmailVerwerkerFasen.BepaalMislukteClassificaties([a], [(a, new BerichtClassificatie())], aiAborted: false)
            .Should().BeEmpty();
    }

    // ── Uitsluitingslijst vóór de AI-stap (#709, #423) ───────────────────────────────────────

    private static List<TestBericht> FilterOpAfzender(List<TestBericht> e, IReadOnlySet<string> l)
        => e.Where(b => !l.Contains(b.Afzender)).ToList();

    [Fact]
    public async Task FilterMetVerseUitsluitingslijst_VerouderdeLijst_FiltertMetDeVerseLijst()
    {
        var cache = new UitsluitingslijstCache();
        await cache.HerlaadAsync(() => Task.FromResult(Lijst()), Nu - UitsluitingslijstCache.Ttl);
        var laadPogingen = 0;

        var resultaat = await EmailVerwerkerFasen.FilterMetVerseUitsluitingslijstAsync(
            [new TestBericht("m1", "netuitgesloten@voorbeeld.nl"), new TestBericht("m2")],
            cache,
            () => { laadPogingen++; return Task.FromResult(Lijst("netuitgesloten@voorbeeld.nl")); },
            FilterOpAfzender, Nu, NullLogger.Instance);

        laadPogingen.Should().Be(1);
        resultaat!.Select(e => e.MessageId).Should().Equal(["m2"]);
    }

    [Fact]
    public async Task FilterMetVerseUitsluitingslijst_BinnenGeldigheidsduur_RaaktDeDatabaseNiet()
    {
        var cache = new UitsluitingslijstCache();
        await cache.HerlaadAsync(() => Task.FromResult(Lijst("uitgesloten@voorbeeld.nl")), Nu);
        var laadPogingen = 0;
        var batch = new List<TestBericht> { new("m1") };

        var resultaat = await EmailVerwerkerFasen.FilterMetVerseUitsluitingslijstAsync(
            batch, cache, () => { laadPogingen++; return Task.FromResult(Lijst()); },
            (_, _) => throw new InvalidOperationException("geen filter zonder verse lijst"),
            Nu.AddMinutes(1), NullLogger.Instance);

        laadPogingen.Should().Be(0);
        resultaat.Should().BeSameAs(batch);
    }

    [Fact]
    public async Task FilterMetVerseUitsluitingslijst_ColdStartZonderDatabase_GeeftNull()
    {
        var cache = new UitsluitingslijstCache();

        var resultaat = await EmailVerwerkerFasen.FilterMetVerseUitsluitingslijstAsync(
            [new TestBericht("m1")], cache,
            () => throw new InvalidOperationException("database niet bereikbaar (gesimuleerd)"),
            FilterOpAfzender, Nu, NullLogger.Instance);

        resultaat.Should().BeNull();
        cache.IsGeladen.Should().BeFalse();
    }

    [Fact]
    public async Task FilterMetVerseUitsluitingslijst_VerversenMisluktNaEerderSucces_HoudtEerdereLijst()
    {
        var cache = new UitsluitingslijstCache();
        await cache.HerlaadAsync(() => Task.FromResult(Lijst("uitgesloten@voorbeeld.nl")), Nu - UitsluitingslijstCache.Ttl);
        var batch = new List<TestBericht> { new("m1") };

        var resultaat = await EmailVerwerkerFasen.FilterMetVerseUitsluitingslijstAsync(
            batch, cache, () => throw new InvalidOperationException("database niet bereikbaar (gesimuleerd)"),
            FilterOpAfzender, Nu, NullLogger.Instance);

        resultaat.Should().BeSameAs(batch);
        cache.Adressen.Should().Contain("uitgesloten@voorbeeld.nl");
    }

    // ── Fase 1: vroege stops, de database blijft slapen ──────────────────────────────────────

    [Fact]
    public async Task LegeInbox_StoptNaHetOphalen()
    {
        var poort = new FakePoort();

        await VoerUitAsync(poort);

        poort.Stappen.Should().Equal("haal");
    }

    [Fact]
    public async Task GraphFoutBijOphalen_PropageertEnWordtNietAlsLegeInboxGelogd()
    {
        var poort = new FakePoort { HaalOngelezenFout = new InvalidOperationException("synthetic Graph failure") };
        var logger = new OpnameLogger();

        var act = () => EmailVerwerkerFasen.VoerUitAsync(poort, new UitsluitingslijstCache(), logger);

        await act.Should().ThrowAsync<InvalidOperationException>();
        poort.Stappen.Should().Equal("haal");
        logger.Berichten.Should().NotContain(message => message.Contains("Geen ongelezen emails", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AllesWeggefilterdDoorVoorfilter_ContextVoorMutatiesGeenAi()
    {
        var poort = new FakePoort { Ongelezen = [new("m1")], PreFilter = _ => [] };

        await VoerUitAsync(poort);

        poort.Stappen.Should().Equal("haal", "ai", "fewshots", "prefilter");
    }

    [Fact]
    public async Task VerseUitsluitingslijstFiltertAlles_GeenAi()
    {
        var poort = new FakePoort
        {
            Ongelezen = [new("m1", "netuitgesloten@voorbeeld.nl")],
            UitsluitingslijstVoorAi = Lijst("netuitgesloten@voorbeeld.nl")
        };

        await VoerUitAsync(poort);

        poort.Stappen.Should().Equal("haal", "ai", "fewshots", "prefilter", "lijst-voor-ai", "filter");
    }

    [Fact]
    public async Task UitsluitingslijstNooitTeLaden_FailClosed_GeenAi()
    {
        var poort = new FakePoort { Ongelezen = [new("m1")], LijstVoorAiFout = new InvalidOperationException("database niet bereikbaar") };

        await VoerUitAsync(poort);

        poort.Stappen.Should().Equal("haal", "ai", "fewshots", "prefilter", "lijst-voor-ai");
    }

    [Fact]
    public async Task AiNietBeschikbaar_StoptVoorClassificatie()
    {
        var poort = new FakePoort { Ongelezen = [new("m1")], AiBeschikbaar = false };

        await VoerUitAsync(poort);

        poort.Stappen.Should().Equal("haal", "ai");
    }

    [Fact]
    public async Task AllesBuitenScope_AlleenLabelen_FaseTweeWordtOvergeslagen()
    {
        TestBericht m1 = new("m1");
        var poort = new FakePoort { Ongelezen = [m1], Classificeer = _ => Batch([(m1, VerzoekType.BuitenScope)]) };

        await VoerUitAsync(poort);

        poort.Stappen.Should().Equal("haal", "ai", "fewshots", "prefilter", "lijst-voor-ai", "filter", "classificeer", "label");
        poort.Geregistreerd.Should().ContainSingle().Which.Should().Match<(string MessageId, AfvalReden Reden, BerichtClassificatie? Classificatie)>(
            r => r.MessageId == "m1" && r.Reden == AfvalReden.BuitenScope && r.Classificatie != null);
    }

    [Fact]
    public async Task RegistratieMislukt_StoptDeVerwerkingNiet_EnLogtAlleenIdEnFouttype()
    {
        TestBericht m1 = new("m1"), m2 = new("m2");
        var poort = new FakePoort
        {
            Ongelezen = [m1, m2],
            Classificeer = _ => Batch([(m1, VerzoekType.BuitenScope), (m2, VerzoekType.HerplanVerzoek)]),
            RegistratieFout = new InvalidOperationException("trainer@voorbeeld.nl Test")
        };
        var logger = new OpnameLogger();

        await EmailVerwerkerFasen.VoerUitAsync(poort, new UitsluitingslijstCache(), logger);

        poort.Verwerkt.Should().ContainSingle().Which.MessageId.Should().Be("m2");
        logger.Berichten.Should().Contain(b => b.Contains("m1") && b.Contains(nameof(InvalidOperationException)));
        logger.Berichten.Should().NotContain(b => b.Contains("trainer@voorbeeld.nl"));
    }

    [Fact]
    public async Task UitgeslotenNaVerseLijst_WordtGeregistreerd_EnGaatNietNaarDeAi()
    {
        TestBericht geblokkeerd = new("m1", "ouder@voorbeeld.nl"), m2 = new("m2");
        var poort = new FakePoort { Ongelezen = [geblokkeerd, m2], UitsluitingslijstVoorAi = Lijst("ouder@voorbeeld.nl") };

        await VoerUitAsync(poort);

        poort.Geregistreerd.Should().ContainSingle(r => r.MessageId == "m1" && r.Reden == AfvalReden.UitgeslotenAdres && r.Classificatie == null);
        poort.Verwerkt.Should().ContainSingle().Which.MessageId.Should().Be("m2");
    }

    [Fact]
    public async Task UitgeslotenTussenFaseEenEnTwee_WordtGeregistreerd()
    {
        TestBericht m1 = new("m1", "ouder@voorbeeld.nl");
        var poort = new FakePoort { Ongelezen = [m1], UitsluitingslijstUitDatabase = Lijst("ouder@voorbeeld.nl") };

        await VoerUitAsync(poort);

        poort.Geregistreerd.Should().ContainSingle(r => r.MessageId == "m1" && r.Reden == AfvalReden.UitgeslotenAdres);
    }

    // #2107: vangnet naast het Graph-filter — na het verwijderen van de rij mag er nooit een tweede antwoord volgen.
    [Fact]
    public async Task BerichtOuderDanDeInnamegrens_WordtNooitVerwerkt()
    {
        var oud = new TestBericht("oud") { OntvangstDatum = DateTime.UtcNow.AddDays(-(EmailBewaartermijn.InnameDagen + 1)) };
        var nieuw = new TestBericht("nieuw") { OntvangstDatum = DateTime.UtcNow.AddDays(-(EmailBewaartermijn.InnameDagen - 1)) };
        var poort = new FakePoort { Ongelezen = [oud, nieuw] };

        await VoerUitAsync(poort);

        poort.Verwerkt.Should().ContainSingle().Which.MessageId.Should().Be("nieuw");
        poort.Stappen.Should().NotContain("verwerk:oud");
    }

    [Fact]
    public async Task AlleenVerlopenBerichten_DoetNiets()
    {
        var oud = new TestBericht("oud") { OntvangstDatum = DateTime.UtcNow.AddDays(-(EmailBewaartermijn.InnameDagen + 1)) };
        var poort = new FakePoort { Ongelezen = [oud] };

        await VoerUitAsync(poort);

        poort.Stappen.Should().Equal("haal");
    }

    [Fact]
    public async Task GoedgekeurdFewShotWordtVoorEersteClassificatieGebruikt_EnVoorkomtBuitenScopeVroegeStop()
    {
        TestBericht m1 = new("m1");
        var voorbeeld = new ClassificatieCorrectieVoorbeeld(
            "BuitenScope", "HerplanVerzoek", "Vraag over een wedstrijd", "Het verzoek is om te verplaatsen");
        var poort = new FakePoort
        {
            Ongelezen = [m1],
            FewShotVoorbeelden = [voorbeeld],
            ClassificeerMetVoorbeelden = (emails, fewShots) =>
            {
                fewShots.Should().ContainSingle().Which.Should().Be(voorbeeld);
                return Batch([(emails[0], VerzoekType.HerplanVerzoek)]);
            }
        };

        await VoerUitAsync(poort);

        poort.Stappen.Should().ContainInOrder("fewshots", "classificeer", "wacht", "verwerk:m1");
        poort.Verwerkt.Should().ContainSingle().Which.MessageId.Should().Be("m1");
    }

    [Fact]
    public async Task FewShotBronOnbeschikbaar_StoptVoorAiEnLabels_EnMeldtAlleenDatabaseUitval()
    {
        TestBericht bericht = new("m1");
        var poort = new FakePoort
        {
            Ongelezen = [bericht],
            FewShotFout = new TimeoutException("synthetic database failure"),
            Classificeer = _ => Batch([(bericht, VerzoekType.BuitenScope)])
        };

        await VoerUitAsync(poort);
        await VoerUitAsync(poort);

        poort.Stappen.Should().NotContain(s => s == "prefilter" || s == "classificeer" || s == "label" || s == "wacht"
            || s.StartsWith("verwerk:") || s.StartsWith("classificatiefout:") || s.StartsWith("fout:"));
        poort.Verwerkt.Should().BeEmpty();
        poort.VastgelegdeFouten.Should().BeEmpty();
        var melding = poort.FakeGraph.Verstuurd.Should().ContainSingle().Which;
        melding.Subject.Should().StartWith("URGENT: Database niet bereikbaar");
        (await poort.FakeThrottle.LaatsteKeerVerstuurdAsync(EmailNoodmailMelding.StructureleAiNoodmailSleutel)).Should().BeNull();
        (await poort.FakeThrottle.LaatsteKeerVerstuurdAsync(EmailNoodmailMelding.OpenAiQuotaNoodmailSleutel)).Should().BeNull();
    }

    [Fact]
    public async Task FewShotBronHersteldMetLegeSet_ClassificeertEnWistDatabaseUitval()
    {
        var poort = new FakePoort { Ongelezen = [new("m1")], FewShotFout = new TimeoutException() };
        await VoerUitAsync(poort);
        poort.FewShotFout = null;
        poort.ClassificeerMetVoorbeelden = (emails, voorbeelden) =>
        {
            voorbeelden.Should().BeEmpty();
            return Batch([(emails[0], VerzoekType.BuitenScope)]);
        };

        await VoerUitAsync(poort);

        poort.Stappen.Count(s => s == "classificeer").Should().Be(1);
        poort.Stappen.Count(s => s == "label").Should().Be(1);
        (await poort.FakeThrottle.LaatsteKeerVerstuurdAsync(EmailNoodmailMelding.DatabaseNoodmailSleutel)).Should().BeNull();
    }

    // ── OpenAI-quota ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task QuotaAfgebroken_StuurtEenmaligNoodmail_EnTeltRestNietAlsMislukt()
    {
        TestBericht m1 = new("m1"), m2 = new("m2");
        var poort = new FakePoort
        {
            Ongelezen = [m1, m2],
            Classificeer = _ => Batch([], afgebroken: true, quota: new InvalidOperationException("429 insufficient_quota"))
        };

        await VoerUitAsync(poort);
        await VoerUitAsync(poort);

        poort.FakeGraph.Verstuurd.Should().ContainSingle()
            .Which.Subject.Should().StartWith("URGENT: OpenAI quota overschreden");
        poort.Stappen.Should().NotContain("wacht", "zonder te verwerken berichten blijft de database slapen");
    }

    [Fact]
    public async Task AfgebrokenZonderQuotaFout_GeenNoodmail()
    {
        TestBericht m1 = new("m1");
        var poort = new FakePoort { Ongelezen = [m1], Classificeer = _ => Batch([], afgebroken: true) };

        await VoerUitAsync(poort);

        poort.FakeGraph.Verstuurd.Should().BeEmpty();
    }

    [Fact]
    public async Task MeerdereNietQuotaClassificatiefouten_SturenEenGethrottledeStructureleNoodmail()
    {
        TestBericht m1 = new("m1"), m2 = new("m2");
        var poort = new FakePoort
        {
            Ongelezen = [m1, m2],
            Classificeer = _ => new EmailClassificatieBatch<TestBericht>([], false, null, NietQuotaClassificatieFouten: 2)
        };

        await VoerUitAsync(poort);
        await VoerUitAsync(poort);

        poort.FakeGraph.Verstuurd.Should().ContainSingle();
        poort.FakeGraph.Verstuurd[0].Subject.Should().Be("URGENT: AI-classificatie mislukt — e-mail blijft ongelezen");
        poort.FakeGraph.Verstuurd[0].Body.Should().Contain("structurele fout")
            .And.NotContain("provider").And.NotContain("m1").And.NotContain("m2");
        (await poort.FakeThrottle.LaatsteKeerVerstuurdAsync(EmailNoodmailMelding.StructureleAiNoodmailSleutel)).Should().NotBeNull();
        (await poort.FakeThrottle.LaatsteKeerVerstuurdAsync(EmailNoodmailMelding.OpenAiQuotaNoodmailSleutel)).Should().BeNull();
    }

    // ── Fase 2 ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task VolledigePoll_VolgordeVanWekkenTotVerwerken()
    {
        TestBericht m1 = new("m1"), m2 = new("m2"), m3 = new("m3");
        var poort = new FakePoort
        {
            Ongelezen = [m1, m2, m3],
            // m2 faalt bij de AI-classificatie: in fase 2 alsnog geregistreerd (pogingenteller).
            Classificeer = _ => Batch([(m1, VerzoekType.HerplanVerzoek), (m3, VerzoekType.BuitenScope)])
        };

        await VoerUitAsync(poort);

        poort.Stappen.Should().Equal(
            "haal", "ai", "fewshots", "prefilter", "lijst-voor-ai", "filter", "classificeer", "label",
            "wacht", "instellingen", "lijst", "voorbereiding", "classificatiefout:m2", "verwerk:m1");
        poort.Verwerkt.Select(v => v.MessageId).Should().Equal(["m1"], "buiten scope gaat niet naar de verwerking");
    }

    [Fact]
    public async Task Verwerking_KrijgtDeInDezePollHerladenUitsluitingslijst()
    {
        TestBericht m1 = new("m1");
        var poort = new FakePoort { Ongelezen = [m1], UitsluitingslijstUitDatabase = Lijst("vers@voorbeeld.nl") };

        await VoerUitAsync(poort);

        poort.Verwerkt.Should().ContainSingle().Which.Uitgesloten.Should().Contain("vers@voorbeeld.nl");
    }

    [Fact]
    public async Task DatabaseOnbereikbaar_StuurtNoodmailMetAantalEnVerwerktNiets()
    {
        TestBericht m1 = new("m1"), m2 = new("m2");
        var poort = new FakePoort
        {
            Ongelezen = [m1, m2],
            Classificeer = _ => Batch([(m1, VerzoekType.HerplanVerzoek)]),
            DatabaseFout = new TimeoutException("db slaapt")
        };

        await VoerUitAsync(poort);
        await VoerUitAsync(poort);

        var mail = poort.FakeGraph.Verstuurd.Should().ContainSingle("de tweede uitval-poll blijft stil").Which;
        mail.Subject.Should().StartWith("URGENT: Database niet bereikbaar");
        mail.Body.Should().Contain("Onverwerkte emails: 2").And.EndWith(FakePoort.TestTeksten.DatabaseAdvies);
        poort.Stappen.Should().NotContain(s => s == "instellingen" || s.StartsWith("verwerk:") || s.StartsWith("classificatiefout:"));
    }

    [Fact]
    public async Task DatabaseWeerBereikbaar_WistDeNoodmailRegistratie()
    {
        var poort = new FakePoort { Ongelezen = [new("m1")] };
        await poort.FakeThrottle.RegistreerVerstuurdAsync(EmailNoodmailMelding.DatabaseNoodmailSleutel, Nu);

        await VoerUitAsync(poort);

        (await poort.FakeThrottle.LaatsteKeerVerstuurdAsync(EmailNoodmailMelding.DatabaseNoodmailSleutel)).Should().BeNull();
        poort.Verwerkt.Should().ContainSingle();
    }

    [Fact]
    public async Task VoorbereidingMislukt_GeenRegistratieEnGeenVerwerking()
    {
        TestBericht m1 = new("m1"), m2 = new("m2");
        var poort = new FakePoort
        {
            Ongelezen = [m1, m2],
            Classificeer = _ => Batch([(m1, VerzoekType.HerplanVerzoek)]),
            VerwerkingGereed = false
        };

        await VoerUitAsync(poort);

        poort.Stappen.Should().EndWith("voorbereiding");
    }

    [Fact]
    public async Task FoutBijEenBericht_LegtGesaneerdVastEnVerwerktDeRest()
    {
        TestBericht m1 = new("m1"), m2 = new("m2");
        var poort = new FakePoort
        {
            Ongelezen = [m1, m2],
            VerwerkFout = b => b.MessageId == "m1" ? new InvalidOperationException("kapot voor trainer@voorbeeld.nl") : null
        };

        await VoerUitAsync(poort);

        poort.VastgelegdeFouten.Should().ContainSingle()
            .Which.Should().Be(("m1", "kapot voor [e-mail]"));
        poort.Verwerkt.Select(v => v.MessageId).Should().Equal(["m2"]);
    }

    [Fact]
    public async Task PlanningDuurOnbekend_LegtFoutVastEnVerstuurtGeenPlannerantwoord()
    {
        TestBericht bericht = new("m1");
        var poort = new FakePoort
        {
            Ongelezen = [bericht],
            VerwerkFout = _ => new PlanningDuurOnbekendException()
        };

        await VoerUitAsync(poort);

        poort.VastgelegdeFouten.Should().ContainSingle()
            .Which.Should().Be(("m1", PlanningDuurOnbekendException.PubliekeMelding));
        poort.Verwerkt.Should().BeEmpty();
        poort.FakeGraph.Verstuurd.Should().BeEmpty();
    }
}
