using Mapster;
using Microsoft.EntityFrameworkCore;
using ProjectOptimizerAPI.Lib.Database;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Repository
{
	public sealed class ProjectRepository(ProjectOptimizerDbContext dbContext) : Repository<Project>(dbContext), IProjectRepository
	{
		public Task<List<ProjectListItemDTO>> ListAsync(Guid ownerId) =>
			Entities.AsNoTracking()
				.Where(project => project.OwnerId == ownerId)
				.OrderByDescending(project => project.UpdatedAt)
				.ThenBy(project => project.Id)
				.ProjectToType<ProjectListItemDTO>()
				.ToListAsync();

		public Task<Project?> FindOwnedAsync(Guid id, Guid ownerId) =>
			Entities.FirstOrDefaultAsync(project => project.Id == id && project.OwnerId == ownerId);

		public Task<bool> IsOwnedAsync(Guid id, Guid ownerId) =>
			Entities.AnyAsync(project => project.Id == id && project.OwnerId == ownerId);

		public Task<bool> IsNameTakenAsync(Guid ownerId, string normalizedName, Guid? excludedProjectId) =>
			Entities.AnyAsync(project => project.OwnerId == ownerId && project.NormalizedName == normalizedName && project.Id != excludedProjectId);
	}
}
