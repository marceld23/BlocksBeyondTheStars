// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Data.Common;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>Provider-neutral parameter binding for <see cref="SqlWorldRepository"/>.</summary>
internal static class SqlCommandExtensions
{
    /// <summary>Adds a parameter whose type the provider infers from <paramref name="value"/> — what <c>AddWithValue</c>
    /// does on Microsoft.Data.Sqlite's and on Npgsql's parameter collections, which <see cref="DbParameterCollection"/>
    /// does not offer.</summary>
    public static void AddParameter(this DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
