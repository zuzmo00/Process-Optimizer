using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerAPI.Lib.Exceptions;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Interface;

namespace ProjectOptimizerAPI.Lib.Service
{
	public sealed class ScenarioCatalog(IDiagramResolver diagramResolver, IDiagramAnalyzer diagramAnalyzer) : IScenarioCatalog
	{
		public async Task<AnalyzedDiagram> GetOptimizableDiagramAsync(Guid projectId)
		{
			var diagram = await diagramResolver.ResolveAsync(projectId);
			var analysis = diagramAnalyzer.Analyze(diagram.ContentSha256, diagram.BpmnXml);
			return analysis.HasOptimizableStructure
				? new AnalyzedDiagram(diagram, analysis)
				: throw new ConflictException(ErrorMessages.DiagramHasErrors);
		}

		public async Task<IndexedDiagram> GetIndexedDiagramAsync(Guid projectId)
		{
			var (diagram, analysis) = await GetOptimizableDiagramAsync(projectId);
			return analysis.IsIndexable
				? new IndexedDiagram(diagram, analysis, (long)analysis.ScenarioCount)
				: throw new ConflictException(ErrorMessages.TooManyScenarios);
		}
	}
}
