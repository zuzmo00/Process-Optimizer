namespace ProjectOptimizerAPI.Lib.Exceptions
{
	public sealed class UnauthorizedException(string message) : ApiException(StatusCodes.Status401Unauthorized, message);
}
