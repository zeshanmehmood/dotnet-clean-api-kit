using System.Data;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CleanApiKit.Api.Features.Projects;
using CleanApiKit.Api.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace CleanApiKit.IntegrationTests;

public sealed class ProjectsApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public ProjectsApiTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_ReturnsHealthy()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("Healthy", document.RootElement.GetProperty("status").GetString());
        Assert.True(response.Headers.Contains("X-Correlation-ID"));
    }

    [Fact]
    public async Task Migrations_AreIdempotent()
    {
        await _factory.RunMigrationsTwiceAsync();

        using var scope = _factory.Services.CreateScope();
        var connectionFactory = scope.ServiceProvider.GetRequiredService<IDbConnectionFactory>();
        using var connection = connectionFactory.CreateConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM _schema_migrations";
        var count = Convert.ToInt64(command.ExecuteScalar());

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task Projects_CrudHappyPath()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/projects", new CreateProjectRequest(
            "Atlas Platform",
            "atlas-platform",
            "Reference service for delivery workflows."));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ProjectResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("atlas-platform", created.Slug);
        Assert.Equal($"/api/projects/{created.Id}", createResponse.Headers.Location?.ToString());

        var listResponse = await _client.GetAsync("/api/projects");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var listed = await listResponse.Content.ReadFromJsonAsync<List<ProjectResponse>>(JsonOptions);
        Assert.NotNull(listed);
        Assert.Contains(listed, p => p.Id == created.Id);

        var getResponse = await _client.GetAsync($"/api/projects/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<ProjectResponse>(JsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(created.Name, fetched.Name);

        var patchResponse = await _client.PatchAsJsonAsync(
            $"/api/projects/{created.Id}",
            new UpdateProjectRequest("Atlas Platform v2", null, "Updated description"));
        Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);
        var updated = await patchResponse.Content.ReadFromJsonAsync<ProjectResponse>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal("Atlas Platform v2", updated.Name);
        Assert.Equal("Updated description", updated.Description);

        var deleteResponse = await _client.DeleteAsync($"/api/projects/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var missingAfterDelete = await _client.GetAsync($"/api/projects/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, missingAfterDelete.StatusCode);
    }

    [Fact]
    public async Task Create_WithInvalidPayload_ReturnsValidationProblemDetails()
    {
        var response = await _client.PostAsJsonAsync("/api/projects", new CreateProjectRequest(
            "",
            "Invalid Slug!",
            null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = document.RootElement;
        Assert.Equal(400, root.GetProperty("status").GetInt32());
        Assert.Equal("validation_error", root.GetProperty("code").GetString());
        Assert.True(root.TryGetProperty("traceId", out _));
        Assert.True(root.TryGetProperty("errors", out var errors));
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("slug", out _));
    }

    [Fact]
    public async Task Create_WithDuplicateSlug_ReturnsConflictProblemDetails()
    {
        var slug = $"dup-{Guid.NewGuid():N}".Substring(0, 20).ToLowerInvariant();
        var first = await _client.PostAsJsonAsync("/api/projects", new CreateProjectRequest(
            "First Project",
            slug,
            null));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostAsJsonAsync("/api/projects", new CreateProjectRequest(
            "Second Project",
            slug,
            null));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var document = await JsonDocument.ParseAsync(await second.Content.ReadAsStreamAsync());
        var root = document.RootElement;
        Assert.Equal(409, root.GetProperty("status").GetInt32());
        Assert.Equal("project_slug_conflict", root.GetProperty("code").GetString());
        Assert.Equal("Conflict", root.GetProperty("title").GetString());
        Assert.True(root.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Get_UnknownProject_ReturnsNotFoundProblemDetails()
    {
        var id = Guid.NewGuid();
        var response = await _client.GetAsync($"/api/projects/{id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = document.RootElement;
        Assert.Equal(404, root.GetProperty("status").GetInt32());
        Assert.Equal("project_not_found", root.GetProperty("code").GetString());
        Assert.Equal("Not Found", root.GetProperty("title").GetString());
        Assert.True(root.TryGetProperty("traceId", out _));
    }
}
