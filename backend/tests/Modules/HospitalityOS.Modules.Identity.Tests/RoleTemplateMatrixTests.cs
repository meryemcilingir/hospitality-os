using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.Modules.Identity.Domain.Roles;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary>
/// The documented permission matrix (security-and-authorization.md §4) is the source of truth; the system role
/// templates in code must match it cell by cell, so neither can drift.
/// </summary>
public sealed class RoleTemplateMatrixTests
{
    // ◐ cells that a template deliberately does not grant (see SystemRoleTemplates).
    private static readonly HashSet<(string Role, string Permission)> _conditionalCells =
    [
        ("REC", Permissions.NightAudit.Run),
        ("PA", Permissions.Audit.View),
    ];

    // Grouped rows name later items relative to the first; this one switches area mid-row.
    private static readonly Dictionary<string, string> _aliases = new(StringComparer.Ordinal) { ["logs.view"] = Permissions.Concierge.LogsView };

    [Fact]
    public void Every_role_of_the_matrix_has_a_template_with_exactly_its_permissions()
    {
        var matrix = ReadMatrix();

        Assert.Equal(12, matrix.Count);
        foreach (var (role, expected) in matrix)
        {
            var template = SystemRoleTemplates.Find(role);
            Assert.NotNull(template);
            Assert.Equal(expected.Order(StringComparer.Ordinal), template.Permissions.Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Matrix_and_permission_catalog_list_the_same_permissions()
    {
        var documented = ReadPermissionRows().SelectMany(row => row.Permissions).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(documented.Order(StringComparer.Ordinal), Permissions.All.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Templates_exist_only_for_documented_roles() =>
        Assert.Equal(ReadMatrix().Keys.Order(StringComparer.Ordinal), SystemRoleTemplates.All.Select(template => template.Code).Order(StringComparer.Ordinal));

    private static Dictionary<string, HashSet<string>> ReadMatrix()
    {
        var (roles, rows) = ParseTable();
        var matrix = roles.ToDictionary(role => role, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var (permissions, cells) in rows)
        {
            for (var index = 0; index < roles.Count; index++)
            {
                var granted = cells[index].StartsWith('●') || cells[index].StartsWith('◐');
                foreach (var permission in permissions.Where(permission => granted && !_conditionalCells.Contains((roles[index], permission))))
                {
                    matrix[roles[index]].Add(permission);
                }
            }
        }

        return matrix;
    }

    private static List<(List<string> Permissions, List<string> Cells)> ReadPermissionRows() => ParseTable().Rows;

    private static (List<string> Roles, List<(List<string> Permissions, List<string> Cells)> Rows) ParseTable()
    {
        var lines = File.ReadAllLines(Path.Combine(RepositoryRoot(), "docs", "01-architecture", "security-and-authorization.md"));
        var start = Array.FindIndex(lines, line => line.StartsWith("## 4. Permission matrix", StringComparison.Ordinal));
        var table = lines.Skip(start).SkipWhile(line => !line.StartsWith('|')).TakeWhile(line => line.StartsWith('|')).ToList();

        var roles = Cells(table[0]).Skip(1).ToList();
        var rows = table.Skip(2)
            .Select(Cells)
            .Select(cells => (Expand(cells[0]), cells.Skip(1).ToList()))
            .ToList();
        return (roles, rows);
    }

    private static List<string> Cells(string line) => [.. line.Trim().Trim('|').Split('|').Select(cell => cell.Trim())];

    /// <summary><c>reservations.create / modify / cancel</c> → three permissions; a parenthetical note is dropped.</summary>
    private static List<string> Expand(string cell)
    {
        var withoutNote = cell.Split(" (")[0];
        var items = withoutNote.Split(" / ").Select(item => item.Trim()).ToList();
        var prefix = items[0][..(items[0].LastIndexOf('.') + 1)];
        return [items[0], .. items.Skip(1).Select(item => _aliases.GetValueOrDefault(item) ?? (item.Contains('.', StringComparison.Ordinal) ? item : prefix + item))];
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CLAUDE.md")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Repository root (CLAUDE.md) not found above the test output folder.");
    }
}
