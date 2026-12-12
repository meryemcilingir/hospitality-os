using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.IntegrationTests;

public static class HttpClientTestAuthExtensions
{
    /// <summary>Authenticates every request of <paramref name="client"/> as a staff user of the given tenant.</summary>
    public static HttpClient AsTenant(this HttpClient client, TenantId tenantId, PropertyId? propertyId = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "test-user");
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenantId.ToString());
        if (propertyId is { } property)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.PropertyHeader, property.ToString());
        }

        return client;
    }
}
