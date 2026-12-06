using System.Security.Claims;
using System.Text;
using Mapster;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Service
{
	public sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider) : ITokenService
	{
		public const string Algorithm = SecurityAlgorithms.HmacSha256;

		private readonly JwtOptions _options = options.Value;

		public LoginResultDTO CreateToken(User user)
		{
			var issuedAt = timeProvider.UtcNow();
			var expiresAt = issuedAt.AddMinutes(_options.ExpirationMinutes);
			var descriptor = new SecurityTokenDescriptor
			{
				Issuer = _options.Issuer,
				Audience = _options.Audience,
				IssuedAt = issuedAt,
				NotBefore = issuedAt,
				Expires = expiresAt,
				Subject = new ClaimsIdentity(CreateClaims(user)),
				SigningCredentials = new SigningCredentials(CreateSigningKey(_options.SigningKey), Algorithm)
			};

			return new LoginResultDTO
			{
				AccessToken = new JsonWebTokenHandler().CreateToken(descriptor),
				ExpiresAt = expiresAt,
				User = user.Adapt<UserDTO>()
			};
		}

		public static SymmetricSecurityKey CreateSigningKey(string signingKey) => new(Encoding.UTF8.GetBytes(signingKey));

		private static IEnumerable<Claim> CreateClaims(User user) =>
		[
			new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
			new(JwtRegisteredClaimNames.Email, user.Email),
			new(JwtRegisteredClaimNames.Name, user.DisplayName)
		];
	}
}
