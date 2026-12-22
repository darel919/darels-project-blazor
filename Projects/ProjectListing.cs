using dpOnDotnet.Data;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Projects;

internal static class ProjectListing
{
    private const int MaxPageSize = 100;

    public static async Task<Page<Project>> ListAsync(SqliteConnection connection, ProjectQuery query, CancellationToken ct)
    {
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var pageNumber = Math.Max(1, query.PageNumber);
        var (where, parameters) = BuildWhere(query);
        var total = await CountAsync(connection, where, parameters, ct);
        var direction = query.Sort == ProjectSort.Oldest ? "ASC" : "DESC";
        var offset = (long)(pageNumber - 1) * pageSize;
        var sql = ProjectRows.SelectSql($"{where} ORDER BY created_at {direction}, id {direction} LIMIT @limit OFFSET @offset");
        var items = await ReadAllAsync(connection, sql, [.. parameters, ("@limit", pageSize), ("@offset", offset)], ct);
        return new Page<Project>(items, total, pageNumber, pageSize);
    }

    public static async Task<List<Project>> ReadAllAsync(SqliteConnection connection, string sql, IEnumerable<(string Name, object? Value)> parameters, CancellationToken ct)
    {
        await using var command = connection.Command(sql);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.Bind(name, value);
        }

        var projects = new List<Project>();
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                projects.Add(ProjectRows.Read(reader));
            }
        }

        if (projects.Count == 0)
        {
            return projects;
        }

        var hydrated = await ProjectRows.HydrateCategoriesAsync(connection, null, projects, ct);
        return [.. hydrated];
    }

    private static (string Where, List<(string Name, object? Value)> Parameters) BuildWhere(ProjectQuery query)
    {
        var conditions = new List<string> { "projects.archived_at IS NULL" };
        var parameters = new List<(string Name, object? Value)>();
        if (!query.IncludeHidden)
        {
            conditions.Add(ProjectRows.PublicPredicate);
        }

        if (!string.IsNullOrEmpty(query.CategoryId))
        {
            conditions.Add("EXISTS (SELECT 1 FROM project_categories pc WHERE pc.project_id = projects.id AND pc.category_id = @categoryId)");
            parameters.Add(("@categoryId", query.CategoryId));
        }

        var term = query.Search?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(term))
        {
            conditions.Add($"projects.search_text LIKE @search {SqliteLike.EscapeClause}");
            parameters.Add(("@search", SqliteLike.Contains(term)));
        }

        return ($"WHERE {string.Join(" AND ", conditions)}", parameters);
    }

    private static async Task<int> CountAsync(SqliteConnection connection, string where, List<(string Name, object? Value)> parameters, CancellationToken ct)
    {
        await using var command = connection.Command($"SELECT COUNT(*) FROM projects {where}");
        foreach (var (name, value) in parameters)
        {
            command.Parameters.Bind(name, value);
        }

        return Convert.ToInt32(await command.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture);
    }
}
