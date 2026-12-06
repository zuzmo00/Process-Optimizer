using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Interface
{
	public interface IProjectRepository : IRepository<Project>
	{
		Task<List<ProjectListItemDTO>> ListAsync(Guid ownerId);
		Task<Project?> FindOwnedAsync(Guid id, Guid ownerId);
		Task<bool> IsOwnedAsync(Guid id, Guid ownerId);
		Task<bool> IsNameTakenAsync(Guid ownerId, string normalizedName, Guid? excludedProjectId);
	}
}
