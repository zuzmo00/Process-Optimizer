using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Interface
{
	public interface IUserRepository : IRepository<User>
	{
		Task<User?> FindByEmailAsync(string normalizedEmail);
		Task<bool> IsEmailTakenAsync(string normalizedEmail);
	}
}
