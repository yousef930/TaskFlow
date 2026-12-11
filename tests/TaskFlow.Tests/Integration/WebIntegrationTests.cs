using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using TaskFlow.Business.DTOs;
using TaskFlow.Core.Enums;
using Xunit;

namespace TaskFlow.Tests.Integration;

public class TaskFlowWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _dbPath;

    public TaskFlowWebFactory()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"taskflow_test_{Guid.NewGuid():N}.db");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:SqliteConnection", $"Data Source={_dbPath}");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try
        {
            if (File.Exists(_dbPath))
                File.Delete(_dbPath);
        }
        catch { }
    }
}

public class WebIntegrationTests : IClassFixture<TaskFlowWebFactory>
{
    private readonly TaskFlowWebFactory _factory;

    public WebIntegrationTests(TaskFlowWebFactory factory)
    {
        _factory = factory;
    }

    private static string ExtractAntiForgeryToken(string html)
    {
        var inputMatch = Regex.Match(html, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""");
        if (inputMatch.Success) return inputMatch.Groups[1].Value;

        var metaMatch = Regex.Match(html, @"<meta name=""csrf-token"" content=""([^""]+)""");
        if (metaMatch.Success) return metaMatch.Groups[1].Value;

        throw new InvalidOperationException("Anti-forgery token not found in HTML response.");
    }

    private HttpClient CreateCookieClient(bool allowRedirects = true)
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = allowRedirects,
            HandleCookies = true
        });
    }

    private async Task<string> RegisterUserAsync(HttpClient client, string fullName, string email, string password)
    {
        var getReg = await client.GetAsync("/Account/Register");
        getReg.EnsureSuccessStatusCode();
        var html = await getReg.Content.ReadAsStringAsync();
        var token = ExtractAntiForgeryToken(html);

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["FullName"] = fullName,
            ["Email"] = email,
            ["JobTitle"] = "Software Engineer",
            ["Password"] = password,
            ["ConfirmPassword"] = password
        });

        var postReg = await client.PostAsync("/Account/Register", form);
        postReg.EnsureSuccessStatusCode();

        // Fetch fresh CSRF token for authenticated session
        var csrfRes = await client.GetFromJsonAsync<JsonElement>("/api/settings/csrf-token");
        return csrfRes.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task PublicLandingPage_ReturnsSuccess_AndProtectedRoutesRequireAuth()
    {
        var client = CreateCookieClient(allowRedirects: false);

        var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);

        var dash = await client.GetAsync("/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, dash.StatusCode);
        Assert.Contains("/Account/Login", dash.Headers.Location?.ToString());

        // API endpoints must return 401 Unauthorized (never HTML redirect)
        var apiProjects = await client.GetAsync("/api/projects");
        Assert.Equal(HttpStatusCode.Unauthorized, apiProjects.StatusCode);

        var apiKanban = await client.GetAsync("/api/kanban/board");
        Assert.Equal(HttpStatusCode.Unauthorized, apiKanban.StatusCode);
    }

    [Fact]
    public async Task EndToEnd_Auth_ProjectTaskKanban_Authorization_AndCsrfEnforcement()
    {
        var ownerClient = CreateCookieClient();
        var ownerEmail = $"owner_{Guid.NewGuid():N}@taskflow.test";
        var ownerCsrf = await RegisterUserAsync(ownerClient, "Alice Architect", ownerEmail, "StrongPass!123");

        // 1. CSRF enforcement: POST without token must fail with 400 BadRequest
        var noTokenRes = await ownerClient.PostAsJsonAsync("/api/projects", new CreateProjectDto { Name = "Should Fail CSRF" });
        Assert.Equal(HttpStatusCode.BadRequest, noTokenRes.StatusCode);

        // 2. Create project via REST API with CSRF token
        using var createProjReq = new HttpRequestMessage(HttpMethod.Post, "/api/projects")
        {
            Content = JsonContent.Create(new CreateProjectDto
            {
                Name = "Enterprise Migration",
                Description = "SQL Server rollout",
                Status = ProjectStatus.Active
            })
        };
        createProjReq.Headers.Add("RequestVerificationToken", ownerCsrf);

        var createProjRes = await ownerClient.SendAsync(createProjReq);
        Assert.Equal(HttpStatusCode.Created, createProjRes.StatusCode);
        var createdProjJson = await createProjRes.Content.ReadFromJsonAsync<JsonElement>();
        var projectId = createdProjJson.GetProperty("id").GetInt32();

        // 3. Create task via REST API
        using var createTaskReq = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
        {
            Content = JsonContent.Create(new CreateTaskDto
            {
                Title = "Configure EF Core Migrations",
                ProjectId = projectId,
                Priority = TaskPriority.High,
                Status = TaskItemStatus.ToDo
            })
        };
        createTaskReq.Headers.Add("RequestVerificationToken", ownerCsrf);
        var createTaskRes = await ownerClient.SendAsync(createTaskReq);
        Assert.Equal(HttpStatusCode.Created, createTaskRes.StatusCode);
        var taskId = (await createTaskRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        // 4. Move task on Kanban board from ToDo -> Done
        using var moveReq = new HttpRequestMessage(HttpMethod.Post, "/api/kanban/move")
        {
            Content = JsonContent.Create(new MoveKanbanTaskDto
            {
                TaskId = taskId,
                TargetStatus = TaskItemStatus.Done,
                TargetOrderIndex = 0
            })
        };
        moveReq.Headers.Add("RequestVerificationToken", ownerCsrf);
        var moveRes = await ownerClient.SendAsync(moveReq);
        Assert.Equal(HttpStatusCode.OK, moveRes.StatusCode);

        // 5. Verify Dashboard Analytics API reflects real database counts
        var analytics = await ownerClient.GetFromJsonAsync<JsonElement>("/api/dashboard/analytics");
        Assert.Equal(1, analytics.GetProperty("totalProjects").GetInt32());
        Assert.Equal(1, analytics.GetProperty("totalTasks").GetInt32());
        Assert.Equal(1, analytics.GetProperty("completedTasks").GetInt32());

        // 6. Verify second user CANNOT access owner's project or task (403 Forbidden)
        var otherClient = CreateCookieClient(allowRedirects: true);
        var otherEmail = $"other_{Guid.NewGuid():N}@taskflow.test";
        await RegisterUserAsync(otherClient, "Bob Unauthorized", otherEmail, "StrongPass!123");

        var forbiddenProject = await otherClient.GetAsync($"/api/projects/{projectId}");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenProject.StatusCode);

        var forbiddenTask = await otherClient.GetAsync($"/api/tasks/{taskId}");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenTask.StatusCode);

        // 7. Verify all authenticated MVC pages render 200 OK
        foreach (var route in new[] { "/Dashboard", "/Projects", "/Projects/Create", "/Projects/Team", "/Tasks", "/Kanban", "/Notifications", "/Profile", "/Settings" })
        {
            var pageRes = await ownerClient.GetAsync(route);
            Assert.Equal(HttpStatusCode.OK, pageRes.StatusCode);
        }
    }
}
