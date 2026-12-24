using System.Text.RegularExpressions;
using CleanApiKit.Api.Common.Results;

namespace CleanApiKit.Api.Features.Projects;

public sealed partial class ProjectService(ProjectRepository repository)
{
    public async Task<Result<IReadOnlyList<ProjectResponse>>> ListAsync(CancellationToken cancellationToken = default)
    {
        var projects = await repository.ListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<ProjectResponse>>(projects.Select(ProjectResponse.From).ToList());
    }

    public async Task<Result<ProjectResponse>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var project = await repository.GetByIdAsync(id, cancellationToken);
        return project is null
            ? Result.Failure<ProjectResponse>(Error.NotFound($"Project '{id}' was not found.", "project_not_found"))
            : Result.Success(ProjectResponse.From(project));
    }

    public async Task<Result<ProjectResponse>> CreateAsync(
        CreateProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateCreate(request);
        if (validation.IsFailure)
        {
            return Result.Failure<ProjectResponse>(validation.Error!);
        }

        var existing = await repository.GetBySlugAsync(request.Slug.Trim(), cancellationToken);
        if (existing is not null)
        {
            return Result.Failure<ProjectResponse>(
                Error.Conflict($"A project with slug '{request.Slug.Trim()}' already exists.", "project_slug_conflict"));
        }

        var now = DateTimeOffset.UtcNow;
        var project = new Project
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Slug = request.Slug.Trim(),
            Description = NormalizeDescription(request.Description),
            CreatedAt = now,
            UpdatedAt = now
        };

        try
        {
            await repository.InsertAsync(project, cancellationToken);
        }
        catch (ProjectConflictException)
        {
            return Result.Failure<ProjectResponse>(
                Error.Conflict($"A project with slug '{project.Slug}' already exists.", "project_slug_conflict"));
        }

        return Result.Success(ProjectResponse.From(project));
    }

    public async Task<Result<ProjectResponse>> UpdateAsync(
        Guid id,
        UpdateProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        var existing = await repository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return Result.Failure<ProjectResponse>(Error.NotFound($"Project '{id}' was not found.", "project_not_found"));
        }

        var validation = ValidateUpdate(request);
        if (validation.IsFailure)
        {
            return Result.Failure<ProjectResponse>(validation.Error!);
        }

        var nextSlug = request.Slug is null ? existing.Slug : request.Slug.Trim();
        if (!string.Equals(nextSlug, existing.Slug, StringComparison.Ordinal))
        {
            var slugOwner = await repository.GetBySlugAsync(nextSlug, cancellationToken);
            if (slugOwner is not null && slugOwner.Id != existing.Id)
            {
                return Result.Failure<ProjectResponse>(
                    Error.Conflict($"A project with slug '{nextSlug}' already exists.", "project_slug_conflict"));
            }
        }

        var updated = new Project
        {
            Id = existing.Id,
            Name = request.Name is null ? existing.Name : request.Name.Trim(),
            Slug = nextSlug,
            Description = request.Description is null
                ? existing.Description
                : NormalizeDescription(request.Description),
            CreatedAt = existing.CreatedAt,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        try
        {
            await repository.UpdateAsync(updated, cancellationToken);
        }
        catch (ProjectConflictException)
        {
            return Result.Failure<ProjectResponse>(
                Error.Conflict($"A project with slug '{updated.Slug}' already exists.", "project_slug_conflict"));
        }

        return Result.Success(ProjectResponse.From(updated));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var deleted = await repository.DeleteAsync(id, cancellationToken);
        return deleted
            ? Result.Success()
            : Result.Failure(Error.NotFound($"Project '{id}' was not found.", "project_not_found"));
    }

    private static Result ValidateCreate(CreateProjectRequest request)
    {
        var fieldErrors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        ValidateName(request.Name, fieldErrors);
        ValidateSlug(request.Slug, fieldErrors);

        return fieldErrors.Count == 0
            ? Result.Success()
            : Result.Failure(Error.Validation("One or more validation errors occurred.", fieldErrors));
    }

    private static Result ValidateUpdate(UpdateProjectRequest request)
    {
        var fieldErrors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (request.Name is not null)
        {
            ValidateName(request.Name, fieldErrors);
        }

        if (request.Slug is not null)
        {
            ValidateSlug(request.Slug, fieldErrors);
        }

        return fieldErrors.Count == 0
            ? Result.Success()
            : Result.Failure(Error.Validation("One or more validation errors occurred.", fieldErrors));
    }

    private static void ValidateName(string? name, Dictionary<string, string[]> fieldErrors)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            fieldErrors["name"] = ["Name is required."];
            return;
        }

        if (name.Trim().Length > 120)
        {
            fieldErrors["name"] = ["Name must be 120 characters or fewer."];
        }
    }

    private static void ValidateSlug(string? slug, Dictionary<string, string[]> fieldErrors)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            fieldErrors["slug"] = ["Slug is required."];
            return;
        }

        var trimmed = slug.Trim();
        if (trimmed.Length is < 2 or > 80)
        {
            fieldErrors["slug"] = ["Slug must be between 2 and 80 characters."];
            return;
        }

        if (!SlugRegex().IsMatch(trimmed))
        {
            fieldErrors["slug"] = ["Slug must use lowercase letters, numbers, and hyphens only."];
        }
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugRegex();
}
