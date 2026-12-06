using ProjectOptimizerLib.Enum;

namespace ProjectOptimizerLib.DTO
{
	public sealed class DependencyMatrixDTO
	{
		public Guid ProjectId { get; init; }
		public string Convention { get; init; } = string.Empty;
		public string DiagonalMeaning { get; init; } = string.Empty;
		public ETimeUnit TimeUnit { get; init; }
		public string Currency { get; init; } = string.Empty;
		public List<MatrixNodeDTO> Nodes { get; init; } = new();
		public List<decimal> Duration { get; init; } = new();
		public List<decimal> Cost { get; init; } = new();
		public List<bool> Parallelizable { get; init; } = new();
		public List<List<int>> Matrix { get; init; } = new();
	}
}
