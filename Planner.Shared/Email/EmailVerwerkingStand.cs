namespace Planner.Shared.Email;

/// <summary>
/// Stand van een bestaande verwerkingsrij voor de idempotentiecontrole (#712).
/// <para>
/// <see cref="AntwoordVerstuurd"/> is de harde grens tegen een dubbel antwoord; de statuslijst is een tweede,
/// onafhankelijke grens. De rij verdwijnt na 30 dagen: daarna voorkomt het ontvangstfilter
/// (<see cref="EmailBewaartermijn"/>, #2107) dat een oud bericht opnieuw wordt verwerkt.
/// </para>
/// </summary>
/// <param name="VerzendPogingOnbeslist">
/// Er is een verzendintentie vastgelegd, maar geen uitkomst. Opnieuw versturen is dan niet veilig,
/// omdat het eerste antwoord al verzonden kan zijn.
/// </param>
public sealed record EmailVerwerkingStand(
    int VerwerkingId,
    string Status,
    int Pogingen,
    bool AntwoordVerstuurd,
    bool VerzendPogingOnbeslist = false);
