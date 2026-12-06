using ProjectOptimizerLib.DTO;

namespace ProjectOptimizerAPI.Lib.Interface
{
	public interface IAuthService
	{
		Task<UserDTO> RegisterAsync(RegisterDTO request);
		Task<LoginResultDTO> LoginAsync(LoginDTO request);
		Task<UserDTO> GetCurrentUserAsync();
	}
}
