using System.Data.Common;
using HospitalityOS.BuildingBlocks.Security;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Writes the acting user into <c>app.user_id</c>, which the <c>own_rows_read</c> policies of user-owned tenant tables
/// read (ADR-0013). Transaction-local like <see cref="TenantSessionVariable"/>; set only in tenant-less units of work,
/// after the handler has verified the user.
/// </summary>
internal static class UserSessionVariable
{
    public const string Name = "app.user_id";

    public static async Task ApplyAsync(DbConnection connection, DbTransaction transaction, UserId userId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT set_config('" + Name + "', @user_id, true)";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "user_id";
        parameter.Value = userId.Value.ToString();
        command.Parameters.Add(parameter);

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
