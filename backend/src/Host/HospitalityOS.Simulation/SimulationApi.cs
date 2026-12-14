using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HospitalityOS.Simulation;

/// <summary>A staff user the simulation acts as: every call goes through login, permissions and validation like a person's.</summary>
public sealed record SimulationActor(string Email, string Password);

/// <summary>The answer of one call: status and JSON body (<see cref="JsonValueKind.Undefined"/> without one).</summary>
public sealed record SimulationResponse(HttpStatusCode Status, JsonElement Body)
{
    public bool IsSuccess => (int)Status is >= 200 and < 300;

    public string? ErrorCode => Body.ValueKind == JsonValueKind.Object && Body.TryGetProperty("code", out var code) ? code.GetString() : null;
}

/// <summary>A call the scenario needed failed: the run stops (no silent partial data).</summary>
public sealed class SimulationStepException(string message) : Exception(message);

/// <summary>
/// Calls the API's real HTTP endpoints as <see cref="SimulationActor"/>s. Sessions are opened on first use and renewed
/// when the (virtual) access token runs out or the API answers 401. Idempotency keys are derived from a scenario name
/// and a step key, so a repeated run sends the same key for the same step.
/// </summary>
public sealed class SimulationApi(HttpClient http, VirtualClock clock, string scenario)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private const string RefreshCookie = "hos_refresh";

    private readonly Dictionary<string, (string Token, DateTimeOffset ExpiresAt, string? Refresh)> _sessions = new(StringComparer.OrdinalIgnoreCase);

    public VirtualClock Clock => clock;

    public Task<SimulationResponse> GetAsync(SimulationActor actor, string path, CancellationToken cancellationToken) =>
        SendAsync(actor, HttpMethod.Get, path, null, null, cancellationToken);

    public Task<SimulationResponse> PostAsync(SimulationActor actor, string path, object? body, string? stepKey, CancellationToken cancellationToken) =>
        SendAsync(actor, HttpMethod.Post, path, body, stepKey, cancellationToken);

    public Task<SimulationResponse> PutAsync(SimulationActor actor, string path, object? body, CancellationToken cancellationToken) =>
        SendAsync(actor, HttpMethod.Put, path, body, null, cancellationToken);

    public Task<SimulationResponse> DeleteAsync(SimulationActor actor, string path, CancellationToken cancellationToken) =>
        SendAsync(actor, HttpMethod.Delete, path, null, null, cancellationToken);

    /// <summary>Like <see cref="SendAsync"/>, but a non-success answer stops the run.</summary>
    public static async Task<JsonElement> RequireAsync(Task<SimulationResponse> call, string what)
    {
        ArgumentNullException.ThrowIfNull(call);
        var response = await call.ConfigureAwait(false);
        return response.IsSuccess
            ? response.Body
            : throw new SimulationStepException($"{what} failed: {(int)response.Status} {response.ErrorCode} {response.Body}");
    }

    public async Task<SimulationResponse> SendAsync(SimulationActor actor, HttpMethod method, string path, object? body, string? stepKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        for (var attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(actor, attempt > 0, cancellationToken).ConfigureAwait(false));
            if (stepKey is not null)
            {
                request.Headers.Add("Idempotency-Key", IdempotencyKey(stepKey));
            }

            if (body is not null)
            {
                request.Content = JsonContent.Create(body, options: Json);
            }

            using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                continue;
            }

            return new SimulationResponse(response.StatusCode, await ReadAsync(response, cancellationToken).ConfigureAwait(false));
        }
    }

    /// <summary>A stable key per scenario and step (UUID format, derived with SHA-256).</summary>
    public string IdempotencyKey(string stepKey)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{scenario}/{stepKey}"));
        return new Guid(hash.AsSpan(0, 16)).ToString();
    }

    /// <summary>
    /// The actor's access token: kept while valid in virtual time, renewed with the refresh cookie (as the browser does),
    /// and only without a usable refresh token by signing in again.
    /// </summary>
    private async Task<string> TokenAsync(SimulationActor actor, bool renew, CancellationToken cancellationToken)
    {
        _sessions.TryGetValue(actor.Email, out var session);
        if (!renew && session.Token is not null && session.ExpiresAt > clock.UtcNow.AddMinutes(1))
        {
            return session.Token;
        }

        if (session.Refresh is { } refresh)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/sessions/current/refresh");
            request.Headers.Add("Cookie", $"{RefreshCookie}={refresh}");
            using var refreshed = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (refreshed.IsSuccessStatusCode)
            {
                return await RememberAsync(actor, refreshed, cancellationToken).ConfigureAwait(false);
            }
        }

        using var response = await http.PostAsJsonAsync("/api/sessions", new { email = actor.Email, password = actor.Password }, Json, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new SimulationStepException($"Sign-in of {actor.Email} failed: {(int)response.StatusCode} {await ReadAsync(response, cancellationToken).ConfigureAwait(false)}");
        }

        return await RememberAsync(actor, response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> RememberAsync(SimulationActor actor, HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await ReadAsync(response, cancellationToken).ConfigureAwait(false);
        var token = body.GetProperty("accessToken").GetString()!;
        var expiresAt = DateTimeOffset.Parse(body.GetProperty("accessTokenExpiresAt").GetString()!, CultureInfo.InvariantCulture);
        var refresh = response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Select(cookie => cookie.Split(';')[0]).FirstOrDefault(cookie => cookie.StartsWith(RefreshCookie + "=", StringComparison.Ordinal))?[(RefreshCookie.Length + 1)..]
            : null;
        _sessions[actor.Email] = (token, expiresAt, refresh);
        return token;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }
}
