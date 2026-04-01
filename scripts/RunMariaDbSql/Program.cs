using MySqlConnector;

if (args.Length < 1)
{
    Console.Error.WriteLine("Usage: dotnet run -- <connectionString>");
    Console.Error.WriteLine("Adds customers.lt_tay and customers.note if missing (same as add_customer_lt_tay_note.sql).");
    Environment.Exit(1);
}

var connectionString = args[0];

await using var conn = new MySqlConnection(connectionString);
await conn.OpenAsync();

static async Task<bool> ColumnExistsAsync(MySqlConnection conn, string table, string column)
{
    await using var cmd = new MySqlCommand(
        """
        SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t AND COLUMN_NAME = @c
        """,
        conn);
    cmd.Parameters.AddWithValue("@t", table);
    cmd.Parameters.AddWithValue("@c", column);
    var n = Convert.ToInt64(await cmd.ExecuteScalarAsync());
    return n > 0;
}

if (!await ColumnExistsAsync(conn, "customers", "lt_tay"))
{
    await using var alter = new MySqlCommand(
        """
        ALTER TABLE customers
        ADD COLUMN lt_tay DECIMAL(10,2) NULL DEFAULT NULL COMMENT 'LT người nhập (đối soát)' AFTER lt_real
        """,
        conn);
    alter.CommandTimeout = 120;
    await alter.ExecuteNonQueryAsync();
    Console.WriteLine("Added column customers.lt_tay");
}
else
    Console.WriteLine("Column customers.lt_tay already exists — skipped.");

if (!await ColumnExistsAsync(conn, "customers", "note"))
{
    await using var alter = new MySqlCommand(
        """
        ALTER TABLE customers
        ADD COLUMN note TEXT NULL COMMENT 'Ghi chú đối soát LT' AFTER lt_tay
        """,
        conn);
    alter.CommandTimeout = 120;
    await alter.ExecuteNonQueryAsync();
    Console.WriteLine("Added column customers.note");
}
else
    Console.WriteLine("Column customers.note already exists — skipped.");

Console.WriteLine("Done.");
