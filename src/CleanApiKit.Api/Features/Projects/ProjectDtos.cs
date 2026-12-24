namespace CleanApiKit.Api.Features.Projects;

public sealed record CreateProjectRequest(string Name, string Slug, string? Description);

public sealed record UpdateProjectRequest(string? Name, string? Slug, string? Description);

public sealed record ProjectResponse(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static ProjectResponse From(Project project) =>
        new(project.Id, project.Name, project.Slug, project.Description, project.CreatedAt, project.UpdatedAt);
}
