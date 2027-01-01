using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Database.Postgres.Tests;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Newtonsoft.Json;
using Npgsql;
using Planner.Endpoints.Http;
using FunctionApp.Postgres;
using FunctionApp.Postgres.Admin;
using Xunit;

namespace FunctionApp.Postgres.Tests.Admin;

public class TeambegeleidingImportRequestLimitTests : IAsyncLifetime
{
    // #2089: eigen club in plaats van de geseede ALLSTARS-rij. Andere testklassen legen public.appsettings
    // en laten soms geen syncenabled club achter; de import gaf dan 500 voordat de body werd gecontroleerd.
    // Met syncenabled = true is er altijd een primaire club, ook als de gecachete clublijst deze club nog niet kent.
    private const string Club = "testclub-2089-import";

    // #2017: Import laadt via AdminEndpoint.ExecuteAsync de instellingen uit de database in de procesbrede
    // cache, nog voordat de body wordt gecontroleerd. Ruim die cache op zodat andere testklassen hem niet gevuld erven.
    public async Task InitializeAsync()
    {
        PostgresAppSettings.ResetForTests();
        await ExecAsync("INSERT INTO public.appsettings (clubcode, syncenabled) VALUES (@club, true) " +
            "ON CONFLICT (clubcode) DO UPDATE SET syncenabled = true");
    }

    public async Task DisposeAsync()
    {
        PostgresAppSettings.ResetForTests();
        await ExecAsync("DELETE FROM public.appsettings WHERE clubcode = @club");
    }

    private static async Task ExecAsync(string sql)
    {
        // Zonder testdatabase slaat [PostgresFact] de tests over.
        if (PostgresTestEnvironment.ConnectionStringOrNull is not { } connectionString) return;

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("club", Club);
        await command.ExecuteNonQueryAsync();
    }

    [PostgresFact]
    public async Task CsvExactlyFiveMiB_ReachesParserAndReturnsBadRequest()
    {
        var result = await InvokeImportAsync(new string('a', TeambegeleidingImportRequestBodyLimits.CsvFileMaxBytes));

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [PostgresFact]
    public async Task CsvOneAsciiByteOverFiveMiB_ReturnsGenericPayloadTooLarge()
    {
        var csv = new string('a', TeambegeleidingImportRequestBodyLimits.CsvFileMaxBytes + 1);

        var result = await InvokeImportAsync(csv);

        AssertGenericPayloadTooLarge(result);
    }

    [PostgresFact]
    public async Task CsvUtf8BytesOverFiveMiB_ReturnsGenericPayloadTooLarge()
    {
        var csv = new string('é', TeambegeleidingImportRequestBodyLimits.CsvFileMaxBytes / 2) + "a";

        Encoding.UTF8.GetByteCount(csv).Should().Be(TeambegeleidingImportRequestBodyLimits.CsvFileMaxBytes + 1);
        var result = await InvokeImportAsync(csv);

        AssertGenericPayloadTooLarge(result);
    }

    private static async Task<IActionResult> InvokeImportAsync(string csv)
    {
        var json = JsonConvert.SerializeObject(new { CsvContent = csv, Bestandsnaam = "synthetisch.csv" });
        var requestContext = new DefaultHttpContext();
        var request = requestContext.Request;
        request.ContentType = "application/json";
        request.Body = new MemoryStream(Encoding.UTF8.GetBytes(json));
        request.ContentLength = request.Body.Length;
        request.Headers["X-MS-CLIENT-PRINCIPAL"] = Principal("admin");
        request.Headers["X-Club-Code"] = Club;

        var services = new ServiceCollection();
        services.AddLogging();
        using var provider = services.BuildServiceProvider();
        var functionContext = new Mock<FunctionContext>();
        functionContext.Setup(context => context.InstanceServices).Returns(provider);

        return await AdminTeambegeleidingFunction.Import(request, functionContext.Object);
    }

    private static string Principal(string role)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { claims = new[] { new { typ = "roles", val = role } } },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    private static void AssertGenericPayloadTooLarge(IActionResult result)
    {
        var response = result.Should().BeOfType<ObjectResult>().Subject;
        response.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        JsonConvert.SerializeObject(response.Value).Should().Be("{\"error\":\"Request body is te groot.\"}");
    }
}
