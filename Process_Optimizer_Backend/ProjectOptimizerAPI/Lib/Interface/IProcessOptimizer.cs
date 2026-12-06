using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerLib.Enum;

namespace ProjectOptimizerAPI.Lib.Interface
{
	public interface IProcessOptimizer
	{
		string SolverName { get; }
		IReadOnlyList<ScenarioChoice> Optimize(DependencyMatrix matrix, EOptimizationObjective objective);
	}
}
