using Microsoft.EntityFrameworkCore;
using ProjectOptimizerAPI.Lib.Database;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Repository
{
	public sealed class UserRepository(ProjectOptimizerDbContext dbContext) : Repository<User>(dbContext), IUserRepository
	{
		public Task<User?> FindByEmailAsync(string normalizedEmail) => Entities.FirstOrDefaultAsync(user => user.Email == normalizedEmail);

		public Task<bool> IsEmailTakenAsync(string normalizedEmail) => Entities.AnyAsync(user => user.Email == normalizedEmail);
	}
}
