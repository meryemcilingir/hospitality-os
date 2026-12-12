using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.Modules.Platform;
using Microsoft.Extensions.DependencyInjection;

// Deliberate samples for RuleVerificationTests. They live in the test assembly, outside every real module, and are
// only checked by the tests that expect them to fail (or pass).
namespace HospitalityOS.ArchitectureTests.Samples.Violating
{
    /// <summary>Uses a type from the Platform module project instead of Platform.Contracts.</summary>
    internal static class ReferencesPlatformInternals
    {
        public static IServiceCollection Register(IServiceCollection services) => services.AddPlatformModule();
    }

    /// <summary>A business query that claims to need no tenant (ADR-0013 forbids it).</summary>
    internal sealed record TenantlessReport : IQuery<Result>, ITenantlessRequest;
}

namespace HospitalityOS.ArchitectureTests.Samples.Compliant
{
    /// <summary>Uses only building blocks, like a module that talks to others through Contracts.</summary>
    internal static class ReferencesOnlyBuildingBlocks
    {
        public static Result Check() => Result.Success();
    }
}
