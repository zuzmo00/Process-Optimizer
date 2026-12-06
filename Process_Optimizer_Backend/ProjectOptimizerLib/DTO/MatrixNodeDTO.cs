using ProjectOptimizerLib.Enum;

namespace ProjectOptimizerLib.DTO
{
	public sealed class MatrixNodeDTO
	{
		public int Index { get; init; }
		public string BpmnId { get; init; } = string.Empty;
		public string Name { get; init; } = string.Empty;
		public EFlowNodeKind Kind { get; init; }
		public EGatewayDirection GatewayDirection { get; init; }
	}
}
