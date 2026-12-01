using MySqlConnector;

namespace ShukeyuNet.Api.Data;

/// <summary>
/// 轻量 SQL 迁移执行器：沿用 Flyway 的 V{n}__name.sql 命名，
/// 用 IF NOT EXISTS 脚本保证与 Java 版已有表共存，执行记录写入 __shukeyu_schema_history。
/// </summary>
public sealed class SqlMigrationRunner(string connectionString, ILogger<SqlMigrationRunner> logger)
{
    public async Task ApplyAsync(CancellationToken cancellationToken = default)
    {
        var contentRoot = AppContext.BaseDirectory;
        var migrationDir = Path.Combine(contentRoot, "Database", "Migrations");
        if (!Directory.Exists(migrationDir))
        {
            logger.LogWarning("未找到迁移目录 {Dir}，跳过数据库初始化", migrationDir);
            return;
        }

        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await ExecuteAsync(connection, """
            CREATE TABLE IF NOT EXISTS `__shukeyu_schema_history` (
              `version` VARCHAR(64) NOT NULL PRIMARY KEY,
              `applied_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
            """, cancellationToken);

        var applied = new HashSet<string>(StringComparer.Ordinal);
        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT `version` FROM `__shukeyu_schema_history`";
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken)) applied.Add(reader.GetString(0));
        }

        var files = Directory.GetFiles(migrationDir, "V*__*.sql")
            .OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal)
            .ToList();

        foreach (var file in files)
        {
            var version = Path.GetFileName(file).Split("__")[0];
            if (applied.Contains(version)) continue;

            var sql = await File.ReadAllTextAsync(file, cancellationToken);
            await ExecuteAsync(connection, sql, cancellationToken);
            await ExecuteAsync(connection,
                "INSERT INTO `__shukeyu_schema_history` (`version`) VALUES (@version);",
                cancellationToken, ("@version", version));
            logger.LogInformation("已执行数据库迁移 {Version}", version);
        }
    }

    private static async Task ExecuteAsync(
        MySqlConnection connection,
        string sql,
        CancellationToken cancellationToken,
        params (string Name, object Value)[] parameters)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            cmd.Parameters.AddWithValue(name, value);
        }
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
