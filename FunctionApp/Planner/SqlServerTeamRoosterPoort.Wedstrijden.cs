using System.Globalization;
using Microsoft.Data.SqlClient;
using Planner.Shared;
using Planner.Shared.Email;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;

namespace SportlinkFunction.Planner;

// Wedstrijden, programmahorizon en de veldcontrole van de SQL Server-poort voor het teamrooster (#2032).
public sealed partial class SqlServerTeamRoosterPoort
{
    public async Task<IReadOnlyList<RoosterWedstrijd>> HaalWedstrijdenOpAsync(RoosterTeam team, DateOnly van, DateOnly totEnMet)
    {
        await using var conn = await OpenAsync();
        var schrijfwijzen = await PlannerMatchRepository.TeamSchrijfwijzenVoorIdAsync(conn, _clubCode, team.TeamId);
        if (schrijfwijzen.Count == 0)
            return [];

        var wedstrijden = await LeesSportlinkWedstrijdenAsync(conn, schrijfwijzen, van, totEnMet);
        wedstrijden.AddRange(await LeesZelfGeplandeOefenwedstrijdenAsync(conn, schrijfwijzen, van, totEnMet));
        return wedstrijden.OrderBy(w => w.Datum).ThenBy(w => w.Aanvang).ToList();
    }

    /// <summary>
    /// Elke status (ook afgelast en gestaakt), thuis én uit. Thuis herkent de poort aan het thuisteam: gelijk aan een
    /// van de schrijfwijzen van het team, net als het bestaande teamschema.
    /// </summary>
    private async Task<List<RoosterWedstrijd>> LeesSportlinkWedstrijdenAsync(
        SqlConnection conn, List<string> schrijfwijzen, DateOnly van, DateOnly totEnMet)
    {
        using var cmd = new SqlCommand { Connection = conn };
        var teamFilter = PlannerMatchRepository.BouwSchrijfwijzenFilter(cmd, "m.[teamnaam]", schrijfwijzen, "team");
        cmd.CommandText = $@"
            SELECT CAST(m.[kaledatum] AS DATE), m.[aanvangstijd], m.[thuisteam], m.[uitteam], m.[competitiesoort],
                   m.[status], m.[competitie], m.[klasse], m.[poule], m.[accommodatie], m.[veld], m.[wedstrijd],
                   CAST(m.[wedstrijdcode] AS BIGINT),
                   (SELECT CASE WHEN MIN(d.PouleCode)=MAX(d.PouleCode) THEN CAST(MIN(d.PouleCode) AS BIGINT) END
                      FROM his.matchdetails d WHERE d.InternCode=m.wedstrijdcode AND d.MatchDate=CAST(m.kaledatum AS DATE)
                       AND {ClubScope.HisFilter("d")}) AS PouleCode
            FROM [his].[matches] m
            WHERE CAST(m.[kaledatum] AS DATE) BETWEEN @van AND @tot
              AND {teamFilter}
              AND {ClubScope.HisFilter("m")}
            ORDER BY m.[kaledatum], m.[aanvangstijd]";
        cmd.Parameters.AddWithValue("@van", van.ToDateTime(TimeOnly.MinValue));
        cmd.Parameters.AddWithValue("@tot", totEnMet.ToDateTime(TimeOnly.MinValue));
        ClubScope.AddHisParams(cmd, _clubCode);

        var resultaat = new List<RoosterWedstrijd>();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var thuisTeam = Tekst(reader, 2) ?? "";
            var uitTeam = Tekst(reader, 3) ?? "";
            var isThuis = schrijfwijzen.Any(w => thuisTeam.Equals(w, StringComparison.OrdinalIgnoreCase));
            resultaat.Add(new RoosterWedstrijd(
                reader.IsDBNull(12) ? null : reader.GetInt64(12),
                DateOnly.FromDateTime(reader.GetDateTime(0)), Aanvang(Tekst(reader, 1)),
                isThuis ? ThuisUit.Thuis : ThuisUit.Uit, isThuis ? uitTeam : thuisTeam,
                SportlinkWedstrijdVertaling.Soort(Tekst(reader, 4)), SportlinkWedstrijdVertaling.Status(Tekst(reader, 5)),
                Tekst(reader, 6), Tekst(reader, 7), Tekst(reader, 8), Tekst(reader, 10), Tekst(reader, 9),
                Tekst(reader, 11), false) { PouleCode = reader.IsDBNull(13) ? null : reader.GetInt64(13) });
        }

        return resultaat;
    }

    /// <summary>Oefenwedstrijden die de planner zelf heeft vastgelegd: thuis, zonder wedstrijdcode, niet geannuleerd of vervallen.</summary>
    private async Task<List<RoosterWedstrijd>> LeesZelfGeplandeOefenwedstrijdenAsync(
        SqlConnection conn, List<string> schrijfwijzen, DateOnly van, DateOnly totEnMet)
    {
        using var cmd = new SqlCommand { Connection = conn };
        var teamFilter = PlannerMatchRepository.BouwSchrijfwijzenFilter(cmd, "gw.[TeamNaam]", schrijfwijzen, "gwteam");
        cmd.CommandText = $@"
            SELECT gw.[Datum], gw.[AanvangsTijd], gw.[Tegenstander], v.[VeldNaam], gw.[TeamNaam]
            FROM [planner].[GeplandeWedstrijden] gw
            LEFT JOIN [dbo].[Velden] v ON v.[VeldNummer] = gw.[VeldNummer] AND v.[ClubCode] = {ClubScope.ClubCodeParam}
            WHERE gw.[Datum] BETWEEN @van AND @tot
              AND gw.[Status] <> 'Geannuleerd' AND gw.[IsVervallen] = 0
              AND {teamFilter}
              AND gw.[ClubCode] = {ClubScope.ClubCodeParam}
            ORDER BY gw.[Datum], gw.[AanvangsTijd]";
        cmd.Parameters.AddWithValue("@van", van.ToDateTime(TimeOnly.MinValue));
        cmd.Parameters.AddWithValue("@tot", totEnMet.ToDateTime(TimeOnly.MinValue));
        ClubScope.AddClubParam(cmd, _clubCode);

        var resultaat = new List<RoosterWedstrijd>();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            resultaat.Add(new RoosterWedstrijd(
                null, DateOnly.FromDateTime(reader.GetDateTime(0)), TimeOnly.FromTimeSpan(reader.GetTimeSpan(1)),
                ThuisUit.Thuis, Tekst(reader, 2) ?? "", WedstrijdSoort.Oefenwedstrijd, WedstrijdStatus.Gepland,
                null, null, null, Tekst(reader, 3), null,
                // Zelfde vorm als de wedstrijdnaam in planner.AlleWedstrijdenOpVeld; zo herkent de uitsluiting deze rij.
                $"{Tekst(reader, 4)} - {Tekst(reader, 2)}", true));
        }

        return resultaat;
    }

    public async Task<DateOnly?> HaalClubProgrammaHorizonAsync()
    {
        await using var conn = await OpenAsync();
        await using var accommodatieCmd = Command(conn,
            "SELECT [Accommodatie] FROM [dbo].[AppSettings] WHERE [ClubCode] = @clubCode");
        var accommodatie = await accommodatieCmd.ExecuteScalarAsync() as string;
        if (string.IsNullOrWhiteSpace(accommodatie))
            return null;

        using var cmd = new SqlCommand($@"
            SELECT MAX(CAST(m.[kaledatum] AS DATE))
            FROM [his].[matches] m
            WHERE m.[accommodatie] LIKE @accommodatiePattern ESCAPE '\'
              AND ISNULL(m.[status], N'') <> N'Afgelast'
              AND LOWER(ISNULL(m.[competitiesoort], N'')) NOT LIKE N'%oefen%'
              AND {ClubScope.HisFilter("m")}", conn);
        cmd.Parameters.AddWithValue("@accommodatiePattern", LikePatroon.Bevat(accommodatie));
        ClubScope.AddHisParams(cmd, _clubCode);
        return await cmd.ExecuteScalarAsync() is DateTime laatste ? DateOnly.FromDateTime(laatste) : null;
    }

    public async Task<IAntwoordBeschikbaarheid> ControleerVeldAsync(VeldControleVraag vraag)
    {
        var request = new CheckAvailabilityRequest
        {
            Datum = vraag.Datum.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            AanvangsTijd = vraag.GewensteAanvang?.ToString("HH:mm", CultureInfo.InvariantCulture),
            Dagdeel = vraag.Dagdeel,
            LeeftijdsCategorie = vraag.LeeftijdsCategorie,
            TeamNaam = vraag.TeamNaam,
        };
        return await AvailabilityService.CheckAvailabilityAsync(request, _log, _clubCode, vraag.UitTeSluitenOefenwedstrijd, _vandaag);
    }

    private static string? Tekst(SqlDataReader reader, int kolom) =>
        reader.IsDBNull(kolom) ? null : reader.GetString(kolom).Trim();

    private static TimeOnly? Aanvang(string? tekst) =>
        TimeOnly.TryParse(tekst, CultureInfo.InvariantCulture, out var tijd) ? tijd : null;
}
