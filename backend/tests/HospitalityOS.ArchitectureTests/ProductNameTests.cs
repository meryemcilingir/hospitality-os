using System.Text.Json;

namespace HospitalityOS.ArchitectureTests;

/// <summary>
/// The user-visible product name is not final (ADR-0019 picked a working name). It lives in exactly one place in the
/// backend, <c>Product:Name</c> in the API's appsettings.json, so a rename is a one-line change. This test reads the
/// current name from there and fails when the literal appears in any other file under <c>backend/src</c>.
/// The internal code name (HospitalityOS, <c>hos</c>) is not the product name and is not checked.
/// </summary>
public sealed class ProductNameTests
{
    private static readonly string[] _scannedExtensions = [".cs", ".json", ".csproj", ".props", ".targets", ".sql", ".xml", ".resx", ".txt", ".html"];

    [Fact]
    public void Product_name_is_configured_once_in_appsettings()
    {
        Assert.False(string.IsNullOrWhiteSpace(ReadProductName()), "Product:Name is missing from the API's appsettings.json.");
    }

    [Fact]
    public void Product_name_literal_appears_nowhere_else_in_backend_src()
    {
        var source = Path.Combine(BackendRoot(), "src");
        var name = ReadProductName();

        var offenders = FindLiteral(source, name, SingleSourcePath());

        Assert.True(
            offenders.Count == 0,
            $"The product name '{name}' is hard-coded outside {SingleSourcePath()}. Read it from configuration "
            + $"(Product:Name) instead:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    /// <summary>Files under <paramref name="root"/> that contain <paramref name="literal"/> (case-insensitive), except <paramref name="allowed"/>.</summary>
    internal static List<string> FindLiteral(string root, string literal, string allowed) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path))
            .Where(path => _scannedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .Where(path => !string.Equals(Path.GetFullPath(path), Path.GetFullPath(allowed), StringComparison.OrdinalIgnoreCase))
            .Where(path => File.ReadAllText(path).Contains(literal, StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(root, path))
            .Order(StringComparer.Ordinal)
            .ToList();

    private static bool IsBuildOutput(string path)
    {
        var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
        return path.Split(separators).Any(segment => segment is "bin" or "obj");
    }

    private static string ReadProductName()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(SingleSourcePath()));
        return document.RootElement.GetProperty("Product").GetProperty("Name").GetString() ?? string.Empty;
    }

    private static string SingleSourcePath() =>
        Path.Combine(BackendRoot(), "src", "Host", "HospitalityOS.Api", "appsettings.json");

    private static string BackendRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HospitalityOS.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("backend/ (HospitalityOS.slnx) not found above the test output folder.");
    }
}
