using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Interface
{
	public interface ITokenService
	{
		LoginResultDTO CreateToken(User user);
	}
}
