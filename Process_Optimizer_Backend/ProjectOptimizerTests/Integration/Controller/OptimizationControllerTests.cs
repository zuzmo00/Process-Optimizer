using System.Net;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Enum;
using ProjectOptimizerTests.Infrastructure;

namespace ProjectOptimizerTests.Integration.Controller
{
	public sealed class OptimizationControllerTests(ApiWebApplicationFactory factory) : IClassFixture<ApiWebApplicationFactory>
	{
		private readonly HttpClient _client = factory.CreateAuthenticatedClient();

		[Fact]
		public async Task GetMatrix_WorkedExample_ReturnsTheMatrixInAnEnvelope()
		{
			var projectId = await _client.CreateProjectWithDiagramAsync(BpmnFixtures.WorkedExample);

			var response = await _client.GetAsync(MatrixUrl(projectId));

			Assert.Equal(HttpStatusCode.OK, response.StatusCode);
			var body = await response.ReadApiResponseAsync<DependencyMatrixDTO>();
			Assert.Equal((int)HttpStatusCode.OK, body.StatusCode);
			var matrix = body.Data!;
			Assert.Equal(projectId, matrix.ProjectId);
			Assert.Equal("S", matrix.Nodes[0].BpmnId);
			Assert.Equal("End", matrix.Nodes[^1].BpmnId);
			Assert.Equal(new[] { 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, matrix.Matrix[0]);
			Assert.False(matrix.Parallelizable[6]);
		}

		[Fact]
		public async Task GetMatrix_NewProject_ReturnsConflict()
		{
			var project = await _client.CreateProjectAsync();

			var response = await _client.GetAsync(MatrixUrl(project.Id));

			await response.AssertApiErrorAsync(HttpStatusCode.Conflict, ErrorMessages.DiagramHasErrors);
		}

		[Fact]
		public async Task GetMatrix_UnknownProject_ReturnsNotFound()
		{
			var response = await _client.GetAsync(MatrixUrl(Guid.NewGuid()));

			await response.AssertApiErrorAsync(HttpStatusCode.NotFound);
		}

		[Theory]
		[InlineData("Time", "G3=F", 20, 25000)]
		[InlineData("Cost", "G3=E", 21, 23000)]
		[InlineData("cost", "G3=E", 21, 23000)]
		public async Task Optimize_WorkedExample_ReturnsTheOptimalPlan(string objective, string key, decimal duration, decimal cost)
		{
			var projectId = await _client.CreateProjectWithDiagramAsync(BpmnFixtures.WorkedExample);

			var response = await _client.GetAsync(OptimizationUrl(projectId, objective));

			Assert.Equal(HttpStatusCode.OK, response.StatusCode);
			var result = (await response.ReadApiResponseAsync<OptimizationResultDTO>()).Data!;
			Assert.Equal(Enum.Parse<EOptimizationObjective>(objective, ignoreCase: true), result.Objective);
			Assert.Equal(key, result.Scenario.Key);
			Assert.Equal(duration, result.TotalDuration);
			Assert.Equal(cost, result.TotalCost);
			Assert.Equal(result.Scenario.ElementIds, result.Process.States.Select(state => state.Id));
			Assert.StartsWith("<?xml", result.BpmnXml);
		}

		[Fact]
		public async Task Optimize_ResponseUsesTheFrontendPropertyNames()
		{
			var projectId = await _client.CreateProjectWithDiagramAsync(BpmnFixtures.WorkedExample);

			var json = await (await _client.GetAsync(OptimizationUrl(projectId, "Time"))).Content.ReadAsStringAsync();

			Assert.Contains("\"states\":", json);
			Assert.Contains("\"branches\":", json);
			Assert.Contains("\"Depends_on\":", json);
			Assert.Contains("\"Connects_to\":", json);
			Assert.Contains("\"objective\":\"Time\"", json);
		}

		[Fact]
		public async Task Optimize_MissingObjective_ReturnsValidationError()
		{
			var projectId = await _client.CreateProjectWithDiagramAsync(BpmnFixtures.WorkedExample);

			var response = await _client.GetAsync($"/api/projects/{projectId}/optimization");

			await response.AssertValidationErrorAsync("Objective");
		}

		[Fact]
		public async Task Optimize_UnknownObjective_ReturnsValidationError()
		{
			var projectId = await _client.CreateProjectWithDiagramAsync(BpmnFixtures.WorkedExample);

			var response = await _client.GetAsync(OptimizationUrl(projectId, "Quality"));

			await response.AssertValidationErrorAsync("Objective");
		}

		[Fact]
		public async Task Optimize_NewProject_ReturnsConflict()
		{
			var project = await _client.CreateProjectAsync();

			var response = await _client.GetAsync(OptimizationUrl(project.Id, "Time"));

			await response.AssertApiErrorAsync(HttpStatusCode.Conflict, ErrorMessages.DiagramHasErrors);
		}

		[Fact]
		public async Task Optimize_TooManyScenarios_ReturnsConflict()
		{
			var projectId = await _client.CreateProjectWithDiagramAsync(BpmnDiagramBuilder.SequentialExclusiveChoices(54));

			var response = await _client.GetAsync(OptimizationUrl(projectId, "Time"));

			await response.AssertApiErrorAsync(HttpStatusCode.Conflict, ErrorMessages.TooManyScenarios);
		}

		[Fact]
		public async Task Optimize_UnknownProject_ReturnsNotFound()
		{
			var response = await _client.GetAsync(OptimizationUrl(Guid.NewGuid(), "Time"));

			await response.AssertApiErrorAsync(HttpStatusCode.NotFound);
		}

		private static string MatrixUrl(Guid projectId) => $"/api/projects/{projectId}/matrix";

		private static string OptimizationUrl(Guid projectId, string objective) => $"/api/projects/{projectId}/optimization?objective={objective}";
	}
}
