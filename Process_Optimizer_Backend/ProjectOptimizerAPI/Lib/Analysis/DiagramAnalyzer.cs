using Microsoft.Extensions.Caching.Memory;
using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.Enum;

namespace ProjectOptimizerAPI.Lib.Analysis
{
	public sealed class DiagramAnalyzer(IBpmnGraphParser bpmnGraphParser, IDiagramValidator diagramValidator, IScenarioIndexer scenarioIndexer, IScenarioBuilder scenarioBuilder, IDependencyMatrixBuilder dependencyMatrixBuilder, IProcessOptimizer processOptimizer, IMemoryCache memoryCache) : IDiagramAnalyzer
	{
		private const string NotIndexableMessage = "The diagram has no scenario structure.";
		private const string IndexOutOfRangeMessage = "The scenario index is outside the scenario range.";
		private static readonly TimeSpan AnalysisSlidingExpiration = TimeSpan.FromMinutes(30);
		private static readonly TimeSpan ScenarioSlidingExpiration = TimeSpan.FromMinutes(10);

		public DiagramAnalysis Analyze(string contentSha256, string bpmnXml) =>
			GetOrCompute(
				$"analysis:{contentSha256}",
				() => CreateAnalysis(contentSha256, bpmnXml),
				analysis => analysis.Graph.Nodes.Count,
				AnalysisSlidingExpiration);

		public ScenarioComputation GetScenario(DiagramAnalysis analysis, long index)
		{
			var structure = EnsureIndexable(analysis);
			EnsureIndexInRange(analysis, index);
			return GetOrCompute(
				$"scn:{analysis.ContentSha256}:{AnalysisLimits.OrderingVersion}:{index}",
				() => ComputeScenario(analysis.Graph, structure, index),
				computation => computation.Activities.Count,
				ScenarioSlidingExpiration);
		}

		public DependencyMatrix GetMatrix(DiagramAnalysis analysis) =>
			GetOrCompute(
				$"mx:{analysis.ContentSha256}",
				() => dependencyMatrixBuilder.Build(analysis.Graph),
				matrix => matrix.Size,
				AnalysisSlidingExpiration);

		public ScenarioComputation Optimize(DiagramAnalysis analysis, EOptimizationObjective objective)
		{
			var structure = EnsureIndexable(analysis);
			return GetOrCompute(
				$"opt:{analysis.ContentSha256}:{AnalysisLimits.OrderingVersion}:{objective}",
				() => GetScenario(analysis, scenarioIndexer.Rank(structure, processOptimizer.Optimize(GetMatrix(analysis), objective))),
				computation => computation.Activities.Count,
				ScenarioSlidingExpiration);
		}

		private DiagramAnalysis CreateAnalysis(string contentSha256, string bpmnXml)
		{
			var graph = bpmnGraphParser.Parse(bpmnXml);
			var validation = diagramValidator.Validate(graph);
			return new DiagramAnalysis(contentSha256, graph, validation.Issues, validation.IsOptimizable, validation.Structure);
		}

		private ScenarioComputation ComputeScenario(ProcessGraph graph, StructureFragment structure, long index) =>
			scenarioBuilder.Build(graph, scenarioIndexer.Unrank(structure, index));

		private TValue GetOrCompute<TValue>(string cacheKey, Func<TValue> compute, Func<TValue, long> size, TimeSpan slidingExpiration) =>
			memoryCache.GetOrCreate(cacheKey, entry =>
			{
				var value = compute();
				entry.SetSize(Math.Max(1, size(value))).SetSlidingExpiration(slidingExpiration);
				return value;
			})!;

		private static StructureFragment EnsureIndexable(DiagramAnalysis analysis) =>
			analysis.Structure ?? throw new InvalidOperationException(NotIndexableMessage);

		private static void EnsureIndexInRange(DiagramAnalysis analysis, long index)
		{
			if (!AnalysisLimits.IsIndexInRange(index, analysis.ScenarioCount))
			{
				throw new InvalidOperationException(IndexOutOfRangeMessage);
			}
		}
	}
}
