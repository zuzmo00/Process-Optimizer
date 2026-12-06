using ProjectOptimizerAPI.Lib.Exceptions;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Service
{
	public sealed class ProjectAccessGuard(IUnitOfWork unitOfWork, ICurrentUserService currentUserService) : IProjectAccessGuard
	{
		public async Task<Project> GetProjectAsync(Guid projectId) =>
			await unitOfWork.ProjectRepository.FindOwnedAsync(projectId, currentUserService.UserId)
			?? throw NotFoundException.For<Project>(projectId);

		public async Task EnsureExistsAsync(Guid projectId)
		{
			if (!await unitOfWork.ProjectRepository.IsOwnedAsync(projectId, currentUserService.UserId))
			{
				throw NotFoundException.For<Project>(projectId);
			}
		}
	}
}
