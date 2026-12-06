using System.Net;
using System.Net.Http.Json;
using System.Text;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerTests.Infrastructure;

namespace ProjectOptimizerTests.Integration.Controller
{
	public sealed class OwnershipTests(ApiWebApplicationFactory factory) : IClassFixture<ApiWebApplicationFactory>
	{
		private const string ProjectsUrl = "/api/projects";
		private const string AuthenticationRequired = "Authentication is required.";

		private readonly HttpClient _alice = factory.CreateAuthenticatedClient();
		private readonly HttpClient _bob = factory.CreateAuthenticatedClient();
		private readonly HttpClient _anonymous = factory.CreateAnonymousClient();

		public static TheoryData<string, string> ProjectEndpoints => new()
		{
			{ "GET", "" },
			{ "PUT", "" },
			{ "DELETE", "" },
			{ "GET", "/diagram" },
			{ "PUT", "/diagram" },
			{ "PUT", "/diagram/json" },
			{ "GET", "/diagram/file" },
			{ "GET", "/scenario-count" },
			{ "GET", "/scenarios" },
			{ "GET", "/scenarios/0" },
			{ "GET", "/resource-limits" },
			{ "GET", "/matrix" },
			{ "GET", "/optimization?objective=Time" }
		};

		public static TheoryData<string, string> CollectionEndpoints => new()
		{
			{ "GET", ProjectsUrl },
			{ "POST", ProjectsUrl },
			{ "GET", "/api/auth/me" }
		};

		private static HttpRequestMessage Request(string method, string url) =>
			new(new HttpMethod(method), url) { Content = BodyFor(method, url) };

		private static HttpContent? BodyFor(string method, string url) => method switch
		{
			"POST" => JsonContent.Create(new { Name = $"Project {Guid.NewGuid():N}" }),
			"PUT" when url.EndsWith("/diagram/json") => new StringContent(ProcessJsonFixtures.FrontendReadmeExportJson, Encoding.UTF8, "application/json"),
			"PUT" when url.EndsWith("/diagram") => JsonContent.Create(new { BpmnXml = BpmnFixtures.WorkedExample }),
			"PUT" => JsonContent.Create(new { Name = "Taken over", TimeUnit = "Days", Currency = "EUR" }),
			_ => null
		};

		private Task<Guid> CreateBobsProjectAsync() => _bob.CreateProjectWithDiagramAsync(BpmnFixtures.WorkedExample);

		[Theory]
		[MemberData(nameof(ProjectEndpoints))]
		public async Task ProjectEndpoint_WithoutToken_ReturnsUnauthorizedEnvelope(string method, string suffix)
		{
			var projectId = await CreateBobsProjectAsync();

			var response = await _anonymous.SendAsync(Request(method, $"{ProjectsUrl}/{projectId}{suffix}"));

			await response.AssertApiErrorAsync(HttpStatusCode.Unauthorized, AuthenticationRequired);
			Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
		}

		[Theory]
		[MemberData(nameof(CollectionEndpoints))]
		public async Task CollectionEndpoint_WithoutToken_ReturnsUnauthorizedEnvelope(string method, string url)
		{
			var response = await _anonymous.SendAsync(Request(method, url));

			await response.AssertApiErrorAsync(HttpStatusCode.Unauthorized, AuthenticationRequired);
		}

		[Theory]
		[MemberData(nameof(ProjectEndpoints))]
		public async Task ProjectEndpoint_AnotherUsersProject_ReturnsNotFoundAndChangesNothing(string method, string suffix)
		{
			var projectId = await CreateBobsProjectAsync();
			var before = await GetBobsStateAsync(projectId);

			var response = await _alice.SendAsync(Request(method, $"{ProjectsUrl}/{projectId}{suffix}"));

			await response.AssertApiErrorAsync(HttpStatusCode.NotFound, $"Project with id '{projectId}' was not found.");
			Assert.Equal(before, await GetBobsStateAsync(projectId));
		}

		private async Task<(string Name, DateTime ProjectUpdatedAt, string ContentSha256, DateTime DiagramUpdatedAt)> GetBobsStateAsync(Guid projectId)
		{
			var project = (await (await _bob.GetAsync($"{ProjectsUrl}/{projectId}")).ReadApiResponseAsync<ProjectDetailsDTO>()).Data!;
			var diagram = (await (await _bob.GetAsync($"{ProjectsUrl}/{projectId}/diagram")).ReadApiResponseAsync<DiagramDTO>()).Data!;
			return (project.Name, project.UpdatedAt, diagram.ContentSha256, diagram.UpdatedAt);
		}

		[Fact]
		public async Task ProjectEndpoint_InvalidToken_ReturnsUnauthorized()
		{
			var projectId = await CreateBobsProjectAsync();
			using var client = factory.CreateAnonymousClient();
			client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "not-a-token");

			var response = await client.GetAsync($"{ProjectsUrl}/{projectId}");

			await response.AssertApiErrorAsync(HttpStatusCode.Unauthorized, AuthenticationRequired);
		}

		[Fact]
		public async Task ListProjects_TwoUsers_EachSeesOnlyTheirOwnProjects()
		{
			var alicesProject = await _alice.CreateProjectAsync();
			var bobsProject = await _bob.CreateProjectAsync();

			var alicesList = (await (await _alice.GetAsync(ProjectsUrl)).ReadApiResponseAsync<List<ProjectListItemDTO>>()).Data!;
			var bobsList = (await (await _bob.GetAsync(ProjectsUrl)).ReadApiResponseAsync<List<ProjectListItemDTO>>()).Data!;

			Assert.Equal([alicesProject.Id], alicesList.Select(project => project.Id));
			Assert.Equal([bobsProject.Id], bobsList.Select(project => project.Id));
		}

		[Fact]
		public async Task CreateProject_NameUsedByAnotherUser_ReturnsCreated()
		{
			var name = $"Shared name {Guid.NewGuid():N}";
			await _bob.CreateProjectAsync(name);

			var response = await _alice.PostAsJsonAsync(ProjectsUrl, new { Name = name.ToUpperInvariant() });

			Assert.Equal(HttpStatusCode.Created, response.StatusCode);
		}

		[Fact]
		public async Task CreateProject_NameUsedBySameUser_ReturnsConflict()
		{
			var name = $"Own name {Guid.NewGuid():N}";
			await _alice.CreateProjectAsync(name);

			var response = await _alice.PostAsJsonAsync(ProjectsUrl, new { Name = name });

			await response.AssertApiErrorAsync(HttpStatusCode.Conflict, "A project with this name already exists.");
		}
	}
}
