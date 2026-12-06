using ProjectOptimizerLib.DTO;

namespace ProjectOptimizerAPI.Lib.Interface
{
	public interface IOptimizationService
	{
		Task<DependencyMatrixDTO> GetMatrixAsync(Guid projectId);
		Task<OptimizationResultDTO> OptimizeAsync(Guid projectId, OptimizationQueryDTO query);
	}
}
