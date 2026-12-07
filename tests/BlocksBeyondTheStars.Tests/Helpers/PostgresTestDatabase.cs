// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Npgsql;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The real PostgreSQL database the PostgreSQL tests run against (#4296). Opt-in: without
/// <c>BBS_POSTGRES_TEST_CONNECTION_STRING</c> they return at once, so an ordinary run needs no database. The CI job
/// "PostgreSQL tests" also sets <c>BBS_POSTGRES_TESTS_REQUIRED=1</c>: then a missing connection string or a server that
/// does not answer fails every PostgreSQL test instead of letting it pass without having run.
/// </summary>
internal static class PostgresTestDatabase
{
    public const string ConnectionStringVariable = "BBS_POSTGRES_TEST_CONNECTION_STRING";
    public const string RequiredVariable = "BBS_POSTGRES_TESTS_REQUIRED";

    /// <summary>True when <c>BBS_POSTGRES_TESTS_REQUIRED=1</c>.</summary>
    public static bool Required => Environment.GetEnvironmentVariable(RequiredVariable) == "1";

    /// <summary>The connection string, or null when the PostgreSQL tests are not configured (the caller then returns).
    /// When they are required, a missing string or a server that does not answer fails the test here.</summary>
    public static string? ConnectionStringOrSkip()
    {
        string? connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            if (Required)
            {
                Assert.Fail($"{RequiredVariable}=1 but {ConnectionStringVariable} is not set: the PostgreSQL tests would pass without running.");
            }

            return null;
        }

        if (Required)
        {
            AssertServerResponds(connectionString);
        }

        return connectionString;
    }

    /// <summary>Fails with the host and port (never the password) when the server does not answer.</summary>
    public static void AssertServerResponds(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        string? version;
        try
        {
            using var conn = new NpgsqlConnection(connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SHOW server_version;";
            version = cmd.ExecuteScalar() as string;
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or TimeoutException)
        {
            Assert.Fail($"The PostgreSQL server at {builder.Host}:{builder.Port} does not answer: {ex.Message}");
            return;
        }

        Assert.False(string.IsNullOrWhiteSpace(version), $"The PostgreSQL server at {builder.Host}:{builder.Port} reported no version.");
    }

    /// <summary>The schema <c>PostgreSqlWorldRepository</c> uses for <paramref name="worldName"/>.</summary>
    public static string SchemaNameFor(string worldName)
    {
        char[] chars = worldName.ToLowerInvariant().ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            bool ok = (chars[i] >= 'a' && chars[i] <= 'z') || (chars[i] >= '0' && chars[i] <= '9');
            chars[i] = ok ? chars[i] : '_';
        }

        return "bbs_" + new string(chars).Trim('_');
    }

    public static string QuoteIdentifier(string value)
        => "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";

    /// <summary>Best-effort: drops a test world's schema; a schema left behind is unique and harmless.</summary>
    public static void DropSchema(string connectionString, string schema)
    {
        try
        {
            using var conn = new NpgsqlConnection(connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DROP SCHEMA IF EXISTS " + QuoteIdentifier(schema) + " CASCADE;";
            cmd.ExecuteNonQuery();
        }
        catch (NpgsqlException)
        {
            // Best-effort cleanup.
        }
    }
}
