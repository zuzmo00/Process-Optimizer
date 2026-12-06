using Microsoft.IdentityModel.JsonWebTokens;
using ProjectOptimizerAPI.Lib.Exceptions;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Interface;

namespace ProjectOptimizerAPI.Lib.Service
{
	public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
	{
		public Guid UserId =>
			Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
				? userId
				: throw new UnauthorizedException(ErrorMessages.AuthenticationRequired);
	}
}
