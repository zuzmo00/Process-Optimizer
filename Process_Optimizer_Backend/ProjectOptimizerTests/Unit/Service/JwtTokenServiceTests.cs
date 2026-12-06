using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Service;
using ProjectOptimizerTests.Infrastructure;

namespace ProjectOptimizerTests.Unit.Service
{
	public sealed class JwtTokenServiceTests
	{
		private static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

		private static readonly JwtOptions TokenOptions = new()
		{
			Issuer = "test-issuer",
			Audience = "test-audience",
			SigningKey = "test-signing-key-with-at-least-32-bytes",
			ExpirationMinutes = 60
		};

		private static JwtTokenService CreateService() => new(Options.Create(TokenOptions), new FakeTimeProvider(Now));

		[Fact]
		public void CreateToken_User_WritesIdentityClaimsIssuerAudienceAndLifetime()
		{
			var user = TestDataBuilder.NewUser("ada@example.com");

			var result = CreateService().CreateToken(user);

			var token = new JsonWebTokenHandler().ReadJsonWebToken(result.AccessToken);
			Assert.Equal(SecurityAlgorithms.HmacSha256, token.Alg);
			Assert.Equal(user.Id.ToString(), token.Subject);
			Assert.Equal("ada@example.com", token.GetClaim(JwtRegisteredClaimNames.Email).Value);
			Assert.Equal(user.DisplayName, token.GetClaim(JwtRegisteredClaimNames.Name).Value);
			Assert.Equal("test-issuer", token.Issuer);
			Assert.Equal(["test-audience"], token.Audiences);
			Assert.Equal(Now.UtcDateTime, token.IssuedAt);
			Assert.Equal(Now.UtcDateTime.AddMinutes(60), token.ValidTo);
			Assert.Equal(Now.UtcDateTime.AddMinutes(60), result.ExpiresAt);
		}

		[Fact]
		public async Task CreateToken_User_IsValidOnlyWithTheConfiguredKey()
		{
			var token = CreateService().CreateToken(TestDataBuilder.NewUser()).AccessToken;
			var handler = new JsonWebTokenHandler();

			var valid = await handler.ValidateTokenAsync(token, Parameters(TokenOptions.SigningKey));
			var forged = await handler.ValidateTokenAsync(token, Parameters("another-signing-key-with-at-least-32-bytes"));

			Assert.True(valid.IsValid);
			Assert.False(forged.IsValid);
		}

		private static TokenValidationParameters Parameters(string signingKey) => new()
		{
			ValidIssuer = TokenOptions.Issuer,
			ValidAudience = TokenOptions.Audience,
			IssuerSigningKey = JwtTokenService.CreateSigningKey(signingKey),
			ValidAlgorithms = [JwtTokenService.Algorithm],
			ValidateLifetime = false
		};
	}
}
