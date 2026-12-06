using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.DTO;

namespace ProjectOptimizerAPI.Lib.Analysis
{
	public sealed class DependencyMatrixBuilder : IDependencyMatrixBuilder
	{
		public const string Convention = "matrix[i][j] = 1 means node j depends on node i (i finishes before j starts). Rows and columns are in topological order.";
		public const string DiagonalMeaning = "matrix[i][i] = 1 if node i may overlap in time with other activities, 0 if it needs exclusive execution.";
		private const string CyclicGraphMessage = "The process graph contains a cycle.";

		public DependencyMatrix Build(ProcessGraph graph)
		{
			var nodes = TopologicalOrder.Sort(graph.Nodes, graph.Edges) ?? throw new InvalidOperationException(CyclicGraphMessage);
			var network = NodeNetwork.Create(nodes, graph.Edges);
			var cells = nodes.Select((node, row) => CreateRow(network, row, node.Parallelizable)).ToList();
			return new DependencyMatrix(nodes, cells);
		}

		public DependencyMatrixDTO ToDto(DependencyMatrix matrix, ProjectContext context) => new()
		{
			ProjectId = context.ProjectId,
			Convention = Convention,
			DiagonalMeaning = DiagonalMeaning,
			TimeUnit = context.TimeUnit,
			Currency = context.Currency,
			Nodes = matrix.Nodes.Select(ToNodeDto).ToList(),
			Duration = matrix.Nodes.Select(node => DecimalNormalizer.Normalize(node.Duration)).ToList(),
			Cost = matrix.Nodes.Select(node => DecimalNormalizer.Normalize(node.Cost)).ToList(),
			Parallelizable = matrix.Nodes.Select(node => node.Parallelizable).ToList(),
			Matrix = matrix.Cells.Select(row => row.ToList()).ToList()
		};

		private static IReadOnlyList<int> CreateRow(NodeNetwork network, int row, bool parallelizable)
		{
			var cells = new int[network.Nodes.Count];
			foreach (var successor in network.Successors[row])
			{
				cells[successor] = 1;
			}

			cells[row] = parallelizable ? 1 : 0;
			return cells;
		}

		private static MatrixNodeDTO ToNodeDto(FlowNode node, int index) => new()
		{
			Index = index,
			BpmnId = node.BpmnId,
			Name = node.Name,
			Kind = node.Kind,
			GatewayDirection = node.GatewayDirection
		};
	}
}
