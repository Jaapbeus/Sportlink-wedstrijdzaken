namespace Planner.Shared.Planning;

/// <summary>De bronstatus en het foutcontract die bepalen of Planning bevroren blijft.</summary>
public static class PlanningUitval
{
    public const string Melding = "Synchronisatie mislukt - planning mogelijk niet actueel";
    public const string NietActueelCode = "PlanningNietActueel";
    public const string QueryDatum = "planningDatum";
    public const string QueryBevriezen = "bevriezen";

    public const string Democlub = "Democlub";
    public const string ExtensieUit = "ExtensieUit";
    public const string EgressGeblokkeerd = "EgressGeblokkeerd";

    public const string GeenAccommodatie = "GeenAccommodatie";
    public const string ClientNietGeconfigureerd = "ClientNietGeconfigureerd";

    public static bool BevriestPlanning(bool geraadpleegd, string? reden)
        => !geraadpleegd && reden is not (Democlub or ExtensieUit or EgressGeblokkeerd or GeenAccommodatie or ClientNietGeconfigureerd);
}
