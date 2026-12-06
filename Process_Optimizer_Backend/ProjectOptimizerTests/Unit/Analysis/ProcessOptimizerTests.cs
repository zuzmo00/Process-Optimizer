using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerLib.Enum;
using ProjectOptimizerTests.Infrastructure;

namespace ProjectOptimizerTests.Unit.Analysis
{
	public sealed class ProcessOptimizerTests
	{
		private const int RandomSeedCount = 30;
		private const int SeedSearchLimit = 5000;
		private const long MaxCrossCheckedScenarios = 256;

		private readonly AnalysisTestComponents _components = AnalysisTestComponents.Create();

		public static TheoryData<int> CrossCheckSeeds()
		{
			var components = AnalysisTestComponents.Create();
			var seeds = new TheoryData<int>();
			var found = 0;
			for (var seed = 1; seed <= SeedSearchLimit && found < RandomSeedCount; seed++)
			{
				var analysis = components.Analyze(RandomDiagramGenerator.Generate(seed));
				if (analysis.HasOptimizableStructure && analysis.ScenarioCount > 1 && analysis.ScenarioCount <= MaxCrossCheckedScenarios)
				{
					seeds.Add(seed);
					found++;
				}
			}

			return seeds;
		}

		[Fact]
		public void Optimize_WorkedExampleForTime_ChoosesTheCloudDeployment()
		{
			var analysis = _components.Analyze(BpmnFixtures.WorkedExample);

			var choices = _components.Optimizer.Optimize(_components.Analyzer.GetMatrix(analysis), EOptimizationObjective.Time);

			var choice = Assert.Single(choices);
			Assert.Equal("G3", choice.GatewayId);
			Assert.Equal(new[] { "F" }, choice.ChosenTargetIds);
		}

		[Fact]
		public void Optimize_WorkedExampleForTime_ReturnsScenarioOneWithTwentyDays()
		{
			var result = Optimize(BpmnFixtures.WorkedExample, EOptimizationObjective.Time);

			Assert.Equal(1, result.Selection.Index);
			Assert.Equal("G3=F", result.Selection.Key);
			Assert.Equal(20m, result.TotalDuration);
			Assert.Equal(25000m, result.TotalCost);
		}

		[Fact]
		public void Optimize_WorkedExampleForCost_ReturnsScenarioZeroWithTwentyThreeThousand()
		{
			var result = Optimize(BpmnFixtures.WorkedExample, EOptimizationObjective.Cost);

			Assert.Equal(0, result.Selection.Index);
			Assert.Equal("G3=E", result.Selection.Key);
			Assert.Equal(21m, result.TotalDuration);
			Assert.Equal(23000m, result.TotalCost);
		}

		[Fact]
		public void Optimize_CostTie_ChoosesTheShorterBranch()
		{
			var diagram = ExclusiveDiagram(("Slow", 5, 100), ("Quick", 2, 100), ("Pricey", 1, 300));

			var result = Optimize(diagram, EOptimizationObjective.Cost);

			Assert.Equal("X=Quick", result.Selection.Key);
			Assert.Equal(2m, result.TotalDuration);
			Assert.Equal(100m, result.TotalCost);
		}

		[Fact]
		public void Optimize_TimeTie_ChoosesTheCheaperBranch()
		{
			var diagram = ExclusiveDiagram(("Dear", 3, 500), ("Cheap", 3, 200), ("Long", 4, 50));

			var result = Optimize(diagram, EOptimizationObjective.Time);

			Assert.Equal("X=Cheap", result.Selection.Key);
			Assert.Equal(3m, result.TotalDuration);
			Assert.Equal(200m, result.TotalCost);
		}

		[Fact]
		public void Optimize_FractionalValues_KeepsTheExactTieBreak()
		{
			var diagram = ExclusiveDiagram(("P", 0.1m, 0.3m), ("Q", 0.05m, 0.3m), ("R", 0.01m, 0.31m));

			var result = Optimize(diagram, EOptimizationObjective.Cost);

			Assert.Equal("X=Q", result.Selection.Key);
			Assert.Equal(0.05m, result.TotalDuration);
			Assert.Equal(0.3m, result.TotalCost);
		}

		[Theory]
		[InlineData(EOptimizationObjective.Time)]
		[InlineData(EOptimizationObjective.Cost)]
		public void Optimize_InclusiveSplit_ChoosesOnlyTheBestBranch(EOptimizationObjective objective)
		{
			var result = Optimize(BpmnFixtures.InclusiveSplitDiagram(), objective);

			Assert.Equal("Or=A", result.Selection.Key);
			Assert.Equal(1m, result.TotalDuration);
			Assert.Equal(100m, result.TotalCost);
		}

		[Fact]
		public void Optimize_DiagramWithoutChoices_ReturnsTheOnlyScenario()
		{
			var result = Optimize(BpmnDiagramBuilder.Chain(3), EOptimizationObjective.Time);

			Assert.Equal(0, result.Selection.Index);
			Assert.Equal(string.Empty, result.Selection.Key);
			Assert.Equal(3m, result.TotalDuration);
			Assert.Equal(300m, result.TotalCost);
		}

		[Fact]
		public void Optimize_SameDiagramTwice_ReturnsTheCachedResult()
		{
			var analysis = _components.Analyze(BpmnFixtures.WorkedExample);

			var first = _components.Analyzer.Optimize(analysis, EOptimizationObjective.Time);
			var second = _components.Analyzer.Optimize(analysis, EOptimizationObjective.Time);

			Assert.Same(first, second);
		}

		[Theory]
		[MemberData(nameof(CrossCheckSeeds))]
		public void Optimize_RandomDiagram_MatchesTheLexicographicMinimumOfAllScenarios(int seed)
		{
			var analysis = _components.Analyze(RandomDiagramGenerator.Generate(seed));
			var scenarios = Enumerable.Range(0, (int)analysis.ScenarioCount)
				.Select(index => _components.Analyzer.GetScenario(analysis, index))
				.ToList();

			var fastest = _components.Analyzer.Optimize(analysis, EOptimizationObjective.Time);
			var cheapest = _components.Analyzer.Optimize(analysis, EOptimizationObjective.Cost);

			var expectedFastest = scenarios.OrderBy(scenario => scenario.TotalDuration).ThenBy(scenario => scenario.TotalCost).First();
			var expectedCheapest = scenarios.OrderBy(scenario => scenario.TotalCost).ThenBy(scenario => scenario.TotalDuration).First();
			Assert.Equal((expectedFastest.TotalDuration, expectedFastest.TotalCost), (fastest.TotalDuration, fastest.TotalCost));
			Assert.Equal((expectedCheapest.TotalCost, expectedCheapest.TotalDuration), (cheapest.TotalCost, cheapest.TotalDuration));
		}

		[Fact]
		public void CrossCheckSeeds_FindsThirtyDiagrams()
		{
			Assert.Equal(RandomSeedCount, CrossCheckSeeds().Count());
		}

		private ScenarioComputation Optimize(string bpmnXml, EOptimizationObjective objective)
		{
			var analysis = _components.Analyze(bpmnXml);
			Assert.True(analysis.HasOptimizableStructure);
			return _components.Analyzer.Optimize(analysis, objective);
		}

		private static string ExclusiveDiagram(params (string Id, decimal Duration, decimal Cost)[] tasks)
		{
			var builder = new BpmnDiagramBuilder()
				.StartEvent("Start")
				.EndEvent("End")
				.Gateway("X", EFlowNodeKind.ExclusiveGateway)
				.Gateway("XJoin", EFlowNodeKind.ExclusiveGateway)
				.Flow("FlowStart", "Start", "X")
				.Flow("FlowEnd", "XJoin", "End");
			foreach (var (id, duration, cost) in tasks)
			{
				builder.Task(id, id, duration, cost).Flow($"FlowTo{id}", "X", id).Flow($"FlowFrom{id}", id, "XJoin");
			}

			return builder.Build();
		}
	}
}
