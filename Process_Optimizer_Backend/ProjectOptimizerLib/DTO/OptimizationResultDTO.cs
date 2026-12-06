using ProjectOptimizerLib.Enum;
using ProjectOptimizerLib.Model.Process;

namespace ProjectOptimizerLib.DTO
{
	public sealed class OptimizationResultDTO
	{
		public Guid ProjectId { get; init; }
		public EOptimizationObjective Objective { get; init; }
		public string Solver { get; init; } = string.Empty;
		public decimal TotalDuration { get; init; }
		public decimal TotalCost { get; init; }
		public ETimeUnit TimeUnit { get; init; }
		public string Currency { get; init; } = string.Empty;
		public ScenarioDTO Scenario { get; init; } = new();
		public ProcessDiagram Process { get; init; } = new();
		public string BpmnXml { get; init; } = string.Empty;
	}
}
