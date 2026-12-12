using HospitalityOS.ArchitectureTests.Samples.Violating;

namespace HospitalityOS.ArchitectureTests;

/// <summary>ADR-0013: <c>ITenantlessRequest</c> is reserved for login, refresh, logout and property selection.</summary>
public sealed class TenantlessRequestTests
{
    [Fact]
    public void T7_only_the_sign_in_flow_runs_without_a_tenant()
    {
        Assert.Empty(TenantlessRequestRules.FindViolations(TenantlessRequestRules.ProductAssemblies()));
    }

    [Fact]
    public void Every_allowed_tenantless_request_exists()
    {
        // Not vacuous: the allow list matches real types, so a rename cannot silently empty the rule.
        Assert.Equal(
            TenantlessRequestRules.Allowed.Order(StringComparer.Ordinal),
            TenantlessRequestRules.TenantlessRequests(TenantlessRequestRules.ProductAssemblies()));
    }

    [Fact]
    public void Rule_reports_a_tenantless_request_outside_the_allow_list()
    {
        var violations = TenantlessRequestRules.FindViolations([typeof(TenantlessRequestTests).Assembly]);

        Assert.Equal([typeof(TenantlessReport).FullName!], violations);
    }
}
