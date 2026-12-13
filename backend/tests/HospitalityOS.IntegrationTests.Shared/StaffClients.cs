using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HospitalityOS.IntegrationTests;

/// <summary>The status and JSON body of an API call (body <c>default</c> when empty).</summary>
public sealed record ApiResponse(HttpStatusCode Status, JsonElement Body, HttpResponseHeaders Headers)
{
    /// <summary>The ProblemDetails <c>code</c>, or null.</summary>
    public string? Code => Body.ValueKind == JsonValueKind.Object && Body.TryGetProperty("code", out var code) ? code.GetString() : null;

    public override string ToString() => $"{(int)Status} {Body}";
}

/// <summary>
/// Signed-in staff clients for feature tests: a real user with a real role, logged in through <c>/api/sessions</c>, so
/// permission resolution, tenant context and RLS run exactly as in production.
/// </summary>
public static class StaffClients
{
    /// <summary>
    /// A client (of <paramref name="api"/>, default the shared API) of a new user holding <paramref name="roleCode"/> for the tenant's property (property scope) or the
    /// tenant (organisation scope; <paramref name="selectProperty"/> then picks the property after login).
    /// </summary>
    public static async Task<HttpClient> SignInAsync(
        this PostgresFixture database,
        SeededTenant tenant,
        string roleCode,
        CancellationToken cancellationToken,
        bool propertyScoped = true,
        bool selectProperty = true,
        ApiFactory? api = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(tenant);
        var user = await database.CreateStaffAsync(tenant, roleCode, cancellationToken, propertyScoped);
        var client = (api ?? database.Api).CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = TestTokens.BaseAddress, HandleCookies = false });

        var login = await client.SendJsonAsync(HttpMethod.Post, "/api/sessions", new { email = user.Email, password = user.Password }, cancellationToken);
        if (login.Status != HttpStatusCode.OK)
        {
            throw new InvalidOperationException($"Login failed: {login}");
        }

        client.WithBearer(login.Body.GetProperty("accessToken").GetString()!);
        if (!propertyScoped && selectProperty)
        {
            var selected = await client.SendJsonAsync(
                HttpMethod.Post,
                "/api/sessions/current/select-property",
                new { tenantId = tenant.TenantId.Value, propertyId = tenant.PropertyId.Value },
                cancellationToken);
            if (selected.Status != HttpStatusCode.OK)
            {
                throw new InvalidOperationException($"Property selection failed: {selected}");
            }

            client.WithBearer(selected.Body.GetProperty("accessToken").GetString()!);
        }

        return client;
    }

    public static async Task<ApiResponse> SendJsonAsync(
        this HttpClient client,
        HttpMethod method,
        string uri,
        object? body,
        CancellationToken cancellationToken,
        string? idempotencyKey = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        using var request = new HttpRequestMessage(method, uri);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        var json = content.Length == 0 ? default : JsonDocument.Parse(content).RootElement.Clone();
        return new ApiResponse(response.StatusCode, json, response.Headers);
    }

    public static Task<ApiResponse> GetJsonAsync(this HttpClient client, string uri, CancellationToken cancellationToken) =>
        client.SendJsonAsync(HttpMethod.Get, uri, null, cancellationToken);

    public static Task<ApiResponse> PostJsonAsync(this HttpClient client, string uri, object body, CancellationToken cancellationToken, string? idempotencyKey = null) =>
        client.SendJsonAsync(HttpMethod.Post, uri, body, cancellationToken, idempotencyKey);

    public static Task<ApiResponse> PutJsonAsync(this HttpClient client, string uri, object body, CancellationToken cancellationToken) =>
        client.SendJsonAsync(HttpMethod.Put, uri, body, cancellationToken);

    public static Task<ApiResponse> DeleteJsonAsync(this HttpClient client, string uri, CancellationToken cancellationToken) =>
        client.SendJsonAsync(HttpMethod.Delete, uri, null, cancellationToken);
}
