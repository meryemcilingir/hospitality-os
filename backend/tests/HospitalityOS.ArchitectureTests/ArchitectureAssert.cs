using TestResult = NetArchTest.Rules.TestResult;

namespace HospitalityOS.ArchitectureTests;

internal static class ArchitectureAssert
{
    public static void Passes(TestResult result, string rule) =>
        Assert.True(
            result.IsSuccessful,
            $"{rule}{Environment.NewLine}Violating types:{Environment.NewLine}  " +
            string.Join($"{Environment.NewLine}  ", result.FailingTypeNames ?? []));
}
