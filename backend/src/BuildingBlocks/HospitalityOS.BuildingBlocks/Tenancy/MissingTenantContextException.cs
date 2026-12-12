namespace HospitalityOS.BuildingBlocks.Tenancy;

/// <summary>
/// Tenant-scoped work was attempted without a tenant context. Always a bug or a misconfigured caller, never an expected
/// business outcome, so it is an exception (HTTP 500) and not a <c>Result</c>. Fails closed: nothing is read or written.
/// </summary>
public sealed class MissingTenantContextException : InvalidOperationException
{
    public MissingTenantContextException()
        : base("Tenant-scoped work requires a tenant context, but none is set for this scope.")
    {
    }

    public MissingTenantContextException(string message)
        : base(message)
    {
    }

    public MissingTenantContextException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
