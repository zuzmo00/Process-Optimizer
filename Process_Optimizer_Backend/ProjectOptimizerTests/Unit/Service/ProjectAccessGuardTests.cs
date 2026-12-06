using Microsoft.EntityFrameworkCore;
using ProjectOptimizerAPI.Lib.Exceptions;
using ProjectOptimizerTests.Infrastructure;

namespace ProjectOptimizerTests.Unit.Service
{
	public sealed class ProjectAccessGuardTests : ServiceTestBase
	{
		[Fact]
		public async Task GetProjectAsync_GuardUnknownProject_ThrowsNotFound()
		{
			var unknownId = Guid.NewGuid();

			var exception = await Assert.ThrowsAsync<NotFoundException>(() => ProjectAccessGuard.GetProjectAsync(unknownId));

			Assert.Equal($"Project with id '{unknownId}' was not found.", exception.Message);
		}

		[Fact]
		public async Task GetProjectAsync_GuardExistingProject_ReturnsTrackedProject()
		{
			var project = await TestData.AddProjectAsync("Launch");
			DbContext.ChangeTracker.Clear();

			var loaded = await ProjectAccessGuard.GetProjectAsync(project.Id);

			Assert.Equal(project.Id, loaded.Id);
			Assert.Equal("Launch", loaded.Name);
			Assert.Equal(EntityState.Unchanged, DbContext.Entry(loaded).State);
		}

		[Fact]
		public async Task GetProjectAsync_ProjectOfAnotherUser_ThrowsTheSameNotFound()
		{
			var otherUser = await TestData.AddUserAsync();
			var project = await TestData.AddProjectAsync("Theirs", ownerId: otherUser.Id);

			var exception = await Assert.ThrowsAsync<NotFoundException>(() => ProjectAccessGuard.GetProjectAsync(project.Id));

			Assert.Equal($"Project with id '{project.Id}' was not found.", exception.Message);
		}

		[Fact]
		public async Task EnsureExistsAsync_ProjectOfAnotherUser_ThrowsNotFound()
		{
			var otherUser = await TestData.AddUserAsync();
			var project = await TestData.AddProjectAsync("Theirs", ownerId: otherUser.Id);

			await Assert.ThrowsAsync<NotFoundException>(() => ProjectAccessGuard.EnsureExistsAsync(project.Id));
		}

		[Fact]
		public async Task EnsureExistsAsync_OwnProject_Passes()
		{
			var project = await TestData.AddProjectAsync("Mine");

			await ProjectAccessGuard.EnsureExistsAsync(project.Id);
		}
	}
}
