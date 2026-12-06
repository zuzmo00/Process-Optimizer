using ProjectOptimizerAPI.Lib.Analysis;
using ProjectOptimizerAPI.Lib.Exceptions;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Enum;

namespace ProjectOptimizerAPI.Lib.Service
{
	public sealed class OptimizationService(
		IScenarioCatalog scenarioCatalog,
		IDiagramAnalyzer diagramAnalyzer,
		IDependencyMatrixBuilder dependencyMatrixBuilder,
		IScenarioBuilder scenarioBuilder,
		IProcessOptimizer processOptimizer,
		IProcessJsonConverter processJsonConverter) : IOptimizationService
	{
		private const string ObjectiveRequiredMessage = "The objective is required.";

		public async Task<DependencyMatrixDTO> GetMatrixAsync(Guid projectId)
		{
			var analyzed = await scenarioCatalog.GetOptimizableDiagramAsync(projectId);
			return dependencyMatrixBuilder.ToDto(diagramAnalyzer.GetMatrix(analyzed.Analysis), analyzed.Diagram.Context);
		}

		public async Task<OptimizationResultDTO> OptimizeAsync(Guid projectId, OptimizationQueryDTO query)
		{
			var objective = EnsureObjective(query);
			var indexed = await scenarioCatalog.GetIndexedDiagramAsync(projectId);
			var computation = diagramAnalyzer.Optimize(indexed.Analysis, objective);
			var context = indexed.Diagram.Context;
			var process = OptimizedProcessExporter.Export(indexed.Analysis.Graph, computation);
			return new OptimizationResultDTO
			{
				ProjectId = context.ProjectId,
				Objective = objective,
				Solver = processOptimizer.SolverName,
				TotalDuration = computation.TotalDuration,
				TotalCost = computation.TotalCost,
				TimeUnit = context.TimeUnit,
				Currency = context.Currency,
				Scenario = scenarioBuilder.ToDto(computation, context, indexed.Count),
				Process = process,
				BpmnXml = processJsonConverter.ToBpmnXml(process, context.TimeUnit, context.Currency)
			};
		}

		private static EOptimizationObjective EnsureObjective(OptimizationQueryDTO query) =>
			query.Objective ?? throw new InvalidRequestException(ObjectiveRequiredMessage);
	}
}
