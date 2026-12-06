using System.Globalization;
using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerLib.Enum;
using ProjectOptimizerLib.Model.Process;

namespace ProjectOptimizerAPI.Lib.Analysis
{
	public static class OptimizedProcessExporter
	{
		private const string BpmnTypePrefix = "bpmn:";

		public static ProcessDiagram Export(ProcessGraph graph, ScenarioComputation computation)
		{
			var edgesById = graph.Edges.ToDictionary(edge => edge.BpmnId, StringComparer.Ordinal);
			var edges = computation.SequenceFlowIds.Select(id => edgesById[id]).ToList();
			return new ProcessDiagram
			{
				States = computation.ElementIds.Select(id => ToState(graph.NodesById[id], edges)).ToList(),
				Branches = edges.Select(edge => ToBranch(edge, graph.NodesById[edge.SourceId])).ToList()
			};
		}

		private static ProcessState ToState(FlowNode node, IReadOnlyList<SequenceFlowEdge> edges) => new()
		{
			Id = node.BpmnId,
			Name = node.Name,
			Type = BpmnTypePrefix + char.ToUpperInvariant(node.BpmnType[0]) + node.BpmnType[1..],
			Time = node.HasDuration ? FormatNumber(node.Duration) : string.Empty,
			Price = node.HasCost ? FormatNumber(node.Cost) : string.Empty,
			DependsOn = edges.Where(edge => edge.TargetId == node.BpmnId).Select(edge => edge.SourceId).ToList(),
			ConnectsTo = edges.Where(edge => edge.SourceId == node.BpmnId).Select(edge => edge.TargetId).ToList()
		};

		private static ProcessBranch ToBranch(SequenceFlowEdge edge, FlowNode source) => new()
		{
			Id = edge.BpmnId,
			Name = edge.Name,
			Source = edge.SourceId,
			Target = edge.TargetId,
			Type = BranchTypeOf(edge, source),
			Condition = edge.ConditionExpression
		};

		private static string BranchTypeOf(SequenceFlowEdge edge, FlowNode source) => source.Kind switch
		{
			_ when edge.IsDefault => ProcessBranchTypes.Nor,
			EFlowNodeKind.ExclusiveGateway or EFlowNodeKind.EventBasedGateway => ProcessBranchTypes.Xor,
			EFlowNodeKind.InclusiveGateway => ProcessBranchTypes.Or,
			EFlowNodeKind.ParallelGateway => ProcessBranchTypes.And,
			_ => ProcessBranchTypes.Sequence
		};

		private static string FormatNumber(decimal value) => value.ToString(CultureInfo.InvariantCulture);
	}
}
