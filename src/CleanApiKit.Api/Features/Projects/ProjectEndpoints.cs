using CleanApiKit.Api.Common.Results;

namespace CleanApiKit.Api.Features.Projects;

public static class ProjectEndpoints
{
    public static IEndpointRouteBuilder MapProjectEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/projects").WithTags("Projects");

        group.MapGet("/", async (ProjectService service, HttpContext httpContext, CancellationToken cancellationToken) =>
        {
            var result = await service.ListAsync(cancellationToken);
            return result.ToHttpResult(httpContext);
        });

        group.MapGet("/{id:guid}", async (
            Guid id,
            ProjectService service,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetAsync(id, cancellationToken);
            return result.ToHttpResult(httpContext);
        });

        group.MapPost("/", async (
            CreateProjectRequest request,
            ProjectService service,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateAsync(request, cancellationToken);
            return result.ToHttpResult(
                httpContext,
                project => Results.Created($"/api/projects/{project.Id}", project));
        });

        group.MapPatch("/{id:guid}", async (
            Guid id,
            UpdateProjectRequest request,
            ProjectService service,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateAsync(id, request, cancellationToken);
            return result.ToHttpResult(httpContext);
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ProjectService service,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteAsync(id, cancellationToken);
            return result.ToHttpResult(httpContext);
        });

        return app;
    }
}
