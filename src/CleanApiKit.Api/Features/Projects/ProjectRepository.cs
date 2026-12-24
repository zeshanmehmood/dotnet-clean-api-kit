using Dapper;
using CleanApiKit.Api.Infrastructure.Data;
using Microsoft.Data.Sqlite;

namespace CleanApiKit.Api.Features.Projects;

public sealed class ProjectRepository(IDbConnectionFactory connectionFactory)
{
    public async Task<IReadOnlyList<Project>> ListAsync(CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        var rows = await connection.QueryAsync<ProjectRow>(new CommandDefinition(
            """
            SELECT id AS Id,
                   name AS Name,
                   slug AS Slug,
                   description AS Description,
                   created_at AS CreatedAt,
                   updated_at AS UpdatedAt
            FROM projects
            ORDER BY created_at DESC
            """,
            cancellationToken: cancellationToken));

        return rows.Select(Map).ToList();
    }

    public async Task<Project?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<ProjectRow>(new CommandDefinition(
            """
            SELECT id AS Id,
                   name AS Name,
                   slug AS Slug,
                   description AS Description,
                   created_at AS CreatedAt,
                   updated_at AS UpdatedAt
            FROM projects
            WHERE id = @Id
            """,
            new { Id = id.ToString("D") },
            cancellationToken: cancellationToken));

        return row is null ? null : Map(row);
    }

    public async Task<Project?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<ProjectRow>(new CommandDefinition(
            """
            SELECT id AS Id,
                   name AS Name,
                   slug AS Slug,
                   description AS Description,
                   created_at AS CreatedAt,
                   updated_at AS UpdatedAt
            FROM projects
            WHERE slug = @Slug
            """,
            new { Slug = slug },
            cancellationToken: cancellationToken));

        return row is null ? null : Map(row);
    }

    public async Task InsertAsync(Project project, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        try
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO projects (id, name, slug, description, created_at, updated_at)
                VALUES (@Id, @Name, @Slug, @Description, @CreatedAt, @UpdatedAt)
                """,
                new
                {
                    Id = project.Id.ToString("D"),
                    project.Name,
                    project.Slug,
                    project.Description,
                    CreatedAt = project.CreatedAt.ToString("O"),
                    UpdatedAt = project.UpdatedAt.ToString("O")
                },
                cancellationToken: cancellationToken));
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new ProjectConflictException($"A project with slug '{project.Slug}' already exists.", ex);
        }
    }

    public async Task UpdateAsync(Project project, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        try
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE projects
                SET name = @Name,
                    slug = @Slug,
                    description = @Description,
                    updated_at = @UpdatedAt
                WHERE id = @Id
                """,
                new
                {
                    Id = project.Id.ToString("D"),
                    project.Name,
                    project.Slug,
                    project.Description,
                    UpdatedAt = project.UpdatedAt.ToString("O")
                },
                cancellationToken: cancellationToken));
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new ProjectConflictException($"A project with slug '{project.Slug}' already exists.", ex);
        }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        var rows = await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM projects WHERE id = @Id",
            new { Id = id.ToString("D") },
            cancellationToken: cancellationToken));

        return rows > 0;
    }

    private static Project Map(ProjectRow row) => new()
    {
        Id = Guid.Parse(row.Id),
        Name = row.Name,
        Slug = row.Slug,
        Description = row.Description,
        CreatedAt = DateTimeOffset.Parse(row.CreatedAt),
        UpdatedAt = DateTimeOffset.Parse(row.UpdatedAt)
    };

    private sealed class ProjectRow
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public required string Slug { get; init; }
        public string? Description { get; init; }
        public required string CreatedAt { get; init; }
        public required string UpdatedAt { get; init; }
    }
}

public sealed class ProjectConflictException(string message, Exception? inner = null)
    : Exception(message, inner);
