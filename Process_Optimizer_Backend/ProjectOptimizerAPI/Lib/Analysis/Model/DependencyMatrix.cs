namespace ProjectOptimizerAPI.Lib.Analysis.Model
{
	public sealed record DependencyMatrix(
		IReadOnlyList<FlowNode> Nodes,
		IReadOnlyList<IReadOnlyList<int>> Cells)
	{
		public int Size => Nodes.Count;

		public IReadOnlyList<int> Successors(int source) =>
			Enumerable.Range(0, Size).Where(target => target != source && Cells[source][target] == 1).ToList();

		public IReadOnlyList<int> Predecessors(int target) =>
			Enumerable.Range(0, Size).Where(source => source != target && Cells[source][target] == 1).ToList();
	}
}
