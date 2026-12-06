using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerLib.DTO;

namespace ProjectOptimizerAPI.Lib.Interface
{
	public interface IDependencyMatrixBuilder
	{
		DependencyMatrix Build(ProcessGraph graph);
		DependencyMatrixDTO ToDto(DependencyMatrix matrix, ProjectContext context);
	}
}
