using ProjectOptimizerAPI.Lib.Analysis;
using ProjectOptimizerAPI.Lib.Exceptions;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Service;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Enum;
using ProjectOptimizerLib.Model;
using ProjectOptimizerLib.Model.Process;
using ProjectOptimizerTests.Infrastructure;

namespace ProjectOptimizerTests.Unit.Service
{
	public sealed class OptimizationServiceTests : ServiceTestBase
	{
		private static readonly string[] FastestElementIds = ["S", "A", "G1", "B", "C", "G2", "D", "G3", "F", "G4", "End"];

		private readonly OptimizationService _service;

		public OptimizationServiceTests()
		{
			_service = new OptimizationService(ScenarioCatalog, Analysis.Analyzer, Analysis.MatrixBuilder, Analysis.ScenarioBuilder, Analysis.Optimizer, Analysis.JsonConverter);
		}

		[Fact]
		public async Task GetMatrixAsync_WorkedExample_ReturnsTwelveNodesInProjectUnits()
		{
			var project = await AddWorkedExampleProjectAsync();

			var matrix = await _service.GetMatrixAsync(project.Id);

			Assert.Equal(project.Id, matrix.ProjectId);
			Assert.Equal(ETimeUnit.Days, matrix.TimeUnit);
			Assert.Equal("EUR", matrix.Currency);
			Assert.Equal(12, matrix.Nodes.Count);
			Assert.All(matrix.Matrix, row => Assert.Equal(12, row.Count));
		}

		[Fact]
		public async Task GetMatrixAsync_DiagramWithErrors_ThrowsConflict()
		{
			var project = await TestData.AddProjectAsync();

			var exception = await Assert.ThrowsAsync<ConflictException>(() => _service.GetMatrixAsync(project.Id));

			Assert.Equal(ErrorMessages.DiagramHasErrors, exception.Message);
		}

		[Fact]
		public async Task OptimizeAsync_ChoiceWithTwoFlowsToTheSameJoin_ThrowsConflict()
		{
			var xml = new BpmnDiagramBuilder()
				.StartEvent("S").Gateway("Split", EFlowNodeKind.ExclusiveGateway).Gateway("Join", EFlowNodeKind.ExclusiveGateway).EndEvent("End")
				.Flow("F1", "S", "Split").Flow("F2", "Split", "Join").Flow("F3", "Split", "Join").Flow("F4", "Join", "End")
				.Build();
			var project = await TestData.AddProjectAsync(bpmnXml: xml);

			var exception = await Assert.ThrowsAsync<ConflictException>(() => _service.OptimizeAsync(project.Id, Query(EOptimizationObjective.Time)));

			Assert.Equal(ErrorMessages.DiagramHasErrors, exception.Message);
		}

		[Fact]
		public async Task GetMatrixAsync_UnknownProject_ThrowsNotFound()
		{
			await Assert.ThrowsAsync<NotFoundException>(() => _service.GetMatrixAsync(Guid.NewGuid()));
		}

		[Fact]
		public async Task OptimizeAsync_Time_ReturnsTheFastestPlan()
		{
			var project = await AddWorkedExampleProjectAsync();

			var result = await _service.OptimizeAsync(project.Id, Query(EOptimizationObjective.Time));

			Assert.Equal(project.Id, result.ProjectId);
			Assert.Equal(EOptimizationObjective.Time, result.Objective);
			Assert.Equal(ProcessOptimizer.SolverId, result.Solver);
			Assert.Equal(20m, result.TotalDuration);
			Assert.Equal(25000m, result.TotalCost);
			Assert.Equal(ETimeUnit.Days, result.TimeUnit);
			Assert.Equal("EUR", result.Currency);
			Assert.Equal("G3=F", result.Scenario.Key);
			Assert.Equal(1, result.Scenario.Index);
			Assert.Equal(2, result.Scenario.Count);
		}

		[Fact]
		public async Task OptimizeAsync_Cost_ReturnsTheCheapestPlan()
		{
			var project = await AddWorkedExampleProjectAsync();

			var result = await _service.OptimizeAsync(project.Id, Query(EOptimizationObjective.Cost));

			Assert.Equal(21m, result.TotalDuration);
			Assert.Equal(23000m, result.TotalCost);
			Assert.Equal("G3=E", result.Scenario.Key);
		}

		[Fact]
		public async Task OptimizeAsync_Time_ReturnsTheOptimizedProcessInFrontendFormat()
		{
			var project = await AddWorkedExampleProjectAsync();

			var result = await _service.OptimizeAsync(project.Id, Query(EOptimizationObjective.Time));

			Assert.Equal(FastestElementIds, result.Process.States.Select(state => state.Id));
			Assert.Equal(result.Scenario.SequenceFlowIds, result.Process.Branches.Select(branch => branch.Id));
			Assert.DoesNotContain(result.Process.States, state => state.Id == "E");
			var cloud = result.Process.States.Single(state => state.Id == "F");
			Assert.Equal("bpmn:Task", cloud.Type);
			Assert.Equal("Deploy to cloud", cloud.Name);
			Assert.Equal("1", cloud.Time);
			Assert.Equal("5000", cloud.Price);
			Assert.Equal(new[] { "G3" }, cloud.DependsOn);
			Assert.Equal(new[] { "G4" }, cloud.ConnectsTo);
			Assert.Equal("bpmn:ExclusiveGateway", result.Process.States.Single(state => state.Id == "G3").Type);
			Assert.Equal(ProcessBranchTypes.Xor, result.Process.Branches.Single(branch => branch.Source == "G3").Type);
			Assert.Equal(ProcessBranchTypes.And, result.Process.Branches.First(branch => branch.Source == "G1").Type);
			Assert.Equal(ProcessBranchTypes.Sequence, result.Process.Branches.Single(branch => branch.Source == "S").Type);
		}

		[Fact]
		public async Task OptimizeAsync_Time_ReturnsBpmnXmlThatAnalysesToTheSameScenario()
		{
			var project = await AddWorkedExampleProjectAsync();

			var result = await _service.OptimizeAsync(project.Id, Query(EOptimizationObjective.Time));

			var analysis = Analysis.Analyze(result.BpmnXml);
			Assert.Equal(FastestElementIds.Length, analysis.Graph.Nodes.Count);
			Assert.Contains("bpmndi:BPMNShape", result.BpmnXml);
			Assert.Equal(20m, Analysis.CriticalPathCalculator.Calculate(TopologicalOrder.Sort(analysis.Graph.Nodes, analysis.Graph.Edges)!, analysis.Graph.Edges).Makespan);
		}

		[Fact]
		public async Task OptimizeAsync_MissingObjective_ThrowsInvalidRequest()
		{
			var project = await AddWorkedExampleProjectAsync();

			await Assert.ThrowsAsync<InvalidRequestException>(() => _service.OptimizeAsync(project.Id, new OptimizationQueryDTO()));
		}

		[Fact]
		public async Task OptimizeAsync_DiagramWithErrors_ThrowsConflict()
		{
			var project = await TestData.AddProjectAsync();

			var exception = await Assert.ThrowsAsync<ConflictException>(() => _service.OptimizeAsync(project.Id, Query(EOptimizationObjective.Cost)));

			Assert.Equal(ErrorMessages.DiagramHasErrors, exception.Message);
		}

		[Fact]
		public async Task OptimizeAsync_TooManyScenarios_ThrowsConflict()
		{
			var project = await TestData.AddProjectAsync(bpmnXml: BpmnDiagramBuilder.SequentialExclusiveChoices(54));

			var exception = await Assert.ThrowsAsync<ConflictException>(() => _service.OptimizeAsync(project.Id, Query(EOptimizationObjective.Time)));

			Assert.Equal(ErrorMessages.TooManyScenarios, exception.Message);
		}

		[Fact]
		public async Task OptimizeAsync_ManyChoicesBelowIndexLimit_ReturnsTheFastestWithoutEnumerating()
		{
			var project = await TestData.AddProjectAsync(bpmnXml: BpmnDiagramBuilder.SequentialExclusiveChoices(40));

			var result = await _service.OptimizeAsync(project.Id, Query(EOptimizationObjective.Time));

			Assert.Equal(Enumerable.Range(1, 40).Sum(), result.TotalDuration);
			Assert.Equal(4000m, result.TotalCost);
			Assert.Equal(40, result.Scenario.Choices.Count);
		}

		[Fact]
		public async Task OptimizeAsync_UnknownProject_ThrowsNotFound()
		{
			await Assert.ThrowsAsync<NotFoundException>(() => _service.OptimizeAsync(Guid.NewGuid(), Query(EOptimizationObjective.Time)));
		}

		private static OptimizationQueryDTO Query(EOptimizationObjective objective) => new() { Objective = objective };

		private Task<Project> AddWorkedExampleProjectAsync() => TestData.AddProjectAsync(bpmnXml: BpmnFixtures.WorkedExample);
	}
}
