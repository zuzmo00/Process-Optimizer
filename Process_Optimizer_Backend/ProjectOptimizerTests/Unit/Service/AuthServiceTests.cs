using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ProjectOptimizerAPI.Lib.Exceptions;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Service;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Model;
using ProjectOptimizerTests.Infrastructure;

namespace ProjectOptimizerTests.Unit.Service
{
	public sealed class AuthServiceTests : ServiceTestBase
	{
		private const string Password = "correct horse battery staple";
		private const int TestIterations = 1_000;

		private static readonly JwtOptions TokenOptions = new()
		{
			Issuer = "test-issuer",
			Audience = "test-audience",
			SigningKey = "test-signing-key-with-at-least-32-bytes",
			ExpirationMinutes = 60
		};

		private static PasswordHasher<User> Hasher(int iterations) =>
			new(Options.Create(new PasswordHasherOptions { IterationCount = iterations }));

		private AuthService CreateService(int iterations = TestIterations) =>
			new(UnitOfWork, Hasher(iterations), new JwtTokenService(Options.Create(TokenOptions), TimeProvider), CurrentUser, TimeProvider, NullLogger<AuthService>.Instance);

		private static RegisterDTO RegisterRequest(string email, string displayName = "Ada Lovelace") =>
			new() { DisplayName = displayName, Email = email, Password = Password };

		[Fact]
		public async Task RegisterAsync_ValidRequest_StoresNormalizedUserWithHashedPassword()
		{
			var result = await CreateService().RegisterAsync(RegisterRequest("  Ada@Example.COM ", "  Ada Lovelace "));

			var stored = await DbContext.Users.AsNoTracking().SingleAsync(user => user.Id == result.Id);
			Assert.Equal("ada@example.com", stored.Email);
			Assert.Equal("Ada Lovelace", stored.DisplayName);
			Assert.Equal(FixedNow.UtcDateTime, stored.CreatedAt);
			Assert.NotEqual(Password, stored.PasswordHash);
			Assert.NotEqual(PasswordVerificationResult.Failed, Hasher(TestIterations).VerifyHashedPassword(stored, stored.PasswordHash, Password));
			Assert.Equal("ada@example.com", result.Email);
		}

		[Fact]
		public async Task RegisterAsync_EmailOfExistingUserInOtherCasing_ThrowsConflictAndPersistsNothing()
		{
			var exception = await Assert.ThrowsAsync<ConflictException>(() => CreateService().RegisterAsync(RegisterRequest(" OWNER@test.local ")));

			Assert.Equal("An account with this e-mail address already exists.", exception.Message);
			Assert.Equal(1, await DbContext.Users.CountAsync());
		}

		[Fact]
		public async Task RegisterAsync_DisplayNameShortAfterTrimming_ThrowsInvalidRequest()
		{
			var exception = await Assert.ThrowsAsync<InvalidRequestException>(() => CreateService().RegisterAsync(RegisterRequest("ada@example.com", "  A  ")));

			Assert.Equal("The display name must be 2 to 100 characters long.", exception.Message);
			Assert.Equal(1, await DbContext.Users.CountAsync());
		}

		[Fact]
		public async Task LoginAsync_ValidCredentials_ReturnsBearerTokenExpiringAfterSixtyMinutes()
		{
			var service = CreateService();
			var registered = await service.RegisterAsync(RegisterRequest("ada@example.com"));

			var result = await service.LoginAsync(new LoginDTO { Email = " ADA@example.com", Password = Password });

			Assert.Equal("Bearer", result.TokenType);
			Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
			Assert.Equal(FixedNow.UtcDateTime.AddMinutes(60), result.ExpiresAt);
			Assert.Equal(registered.Id, result.User.Id);
		}

		[Fact]
		public async Task LoginAsync_WrongPassword_ThrowsGenericUnauthorized()
		{
			var service = CreateService();
			await service.RegisterAsync(RegisterRequest("ada@example.com"));

			var exception = await Assert.ThrowsAsync<UnauthorizedException>(() => service.LoginAsync(new LoginDTO { Email = "ada@example.com", Password = "wrong horse battery staple" }));

			Assert.Equal("Invalid e-mail or password.", exception.Message);
		}

		[Fact]
		public async Task LoginAsync_UnknownEmail_ThrowsTheSameUnauthorized()
		{
			var exception = await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService().LoginAsync(new LoginDTO { Email = "nobody@example.com", Password = Password }));

			Assert.Equal("Invalid e-mail or password.", exception.Message);
		}

		[Fact]
		public async Task LoginAsync_HashWithFewerIterations_RehashesThePassword()
		{
			var registered = await CreateService(TestIterations).RegisterAsync(RegisterRequest("ada@example.com"));
			var oldHash = (await DbContext.Users.AsNoTracking().SingleAsync(user => user.Id == registered.Id)).PasswordHash;

			await CreateService(TestIterations * 2).LoginAsync(new LoginDTO { Email = "ada@example.com", Password = Password });

			var stored = await DbContext.Users.AsNoTracking().SingleAsync(user => user.Id == registered.Id);
			Assert.NotEqual(oldHash, stored.PasswordHash);
			Assert.Equal(PasswordVerificationResult.Success, Hasher(TestIterations * 2).VerifyHashedPassword(stored, stored.PasswordHash, Password));
		}

		[Fact]
		public async Task GetCurrentUserAsync_LoggedInUser_ReturnsTheUser()
		{
			var result = await CreateService().GetCurrentUserAsync();

			Assert.Equal(Owner.Id, result.Id);
			Assert.Equal(Owner.Email, result.Email);
		}

		[Fact]
		public async Task GetCurrentUserAsync_DeletedUser_ThrowsNotFound()
		{
			CurrentUser.UserId = Guid.NewGuid();

			await Assert.ThrowsAsync<NotFoundException>(() => CreateService().GetCurrentUserAsync());
		}
	}
}
