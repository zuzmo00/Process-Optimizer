using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerTests.Infrastructure;

namespace ProjectOptimizerTests.Integration.Controller
{
	public sealed class AuthControllerTests(ApiWebApplicationFactory factory) : IClassFixture<ApiWebApplicationFactory>
	{
		private const string RegisterUrl = "/api/auth/register";
		private const string LoginUrl = "/api/auth/login";
		private const string MeUrl = "/api/auth/me";
		private const string Password = "correct horse battery staple";

		private readonly HttpClient _client = factory.CreateAnonymousClient();

		private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

		private Task<HttpResponseMessage> RegisterAsync(string email, string displayName = "Ada Lovelace", string password = Password) =>
			_client.PostAsJsonAsync(RegisterUrl, new { DisplayName = displayName, Email = email, Password = password });

		private Task<HttpResponseMessage> LoginAsync(string email, string password = Password) =>
			_client.PostAsJsonAsync(LoginUrl, new { Email = email, Password = password });

		[Fact]
		public async Task Register_ValidBody_ReturnsCreatedUserWithoutPassword()
		{
			var email = UniqueEmail();

			var response = await RegisterAsync($"  {email.ToUpperInvariant()} ", "  Ada Lovelace ");

			Assert.Equal(HttpStatusCode.Created, response.StatusCode);
			Assert.EndsWith(MeUrl, response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
			var raw = await response.Content.ReadAsStringAsync();
			Assert.DoesNotContain("password", raw, StringComparison.OrdinalIgnoreCase);
			var user = (await response.ReadApiResponseAsync<UserDTO>()).Data!;
			Assert.NotEqual(Guid.Empty, user.Id);
			Assert.Equal(email, user.Email);
			Assert.Equal("Ada Lovelace", user.DisplayName);
		}

		[Fact]
		public async Task Register_EmailAlreadyRegistered_ReturnsConflict()
		{
			var email = UniqueEmail();
			await RegisterAsync(email);

			var response = await RegisterAsync(email.ToUpperInvariant());

			await response.AssertApiErrorAsync(HttpStatusCode.Conflict, "An account with this e-mail address already exists.");
		}

		[Theory]
		[InlineData("Ada", "not-an-email", Password, "Email")]
		[InlineData("Ada", "ada@example.com", "fourteen chars", "Password")]
		[InlineData("A", "ada@example.com", Password, "DisplayName")]
		[InlineData("", "ada@example.com", Password, "DisplayName")]
		public async Task Register_InvalidField_ReturnsValidationError(string displayName, string email, string password, string field)
		{
			var response = await _client.PostAsJsonAsync(RegisterUrl, new { DisplayName = displayName, Email = email, Password = password });

			await response.AssertValidationErrorAsync(field);
		}

		[Fact]
		public async Task Register_DisplayNameShortAfterTrimming_ReturnsBadRequest()
		{
			var response = await RegisterAsync(UniqueEmail(), " A ");

			await response.AssertApiErrorAsync(HttpStatusCode.BadRequest, "The display name must be 2 to 100 characters long.");
		}

		[Fact]
		public async Task Login_ValidCredentials_ReturnsTokenThatAuthenticatesMe()
		{
			var email = UniqueEmail();
			var registered = (await (await RegisterAsync(email)).ReadApiResponseAsync<UserDTO>()).Data!;

			var response = await LoginAsync(email.ToUpperInvariant());

			Assert.Equal(HttpStatusCode.OK, response.StatusCode);
			var result = (await response.ReadApiResponseAsync<LoginResultDTO>()).Data!;
			Assert.Equal("Bearer", result.TokenType);
			Assert.Equal(registered.Id, result.User.Id);
			Assert.InRange(result.ExpiresAt, DateTime.UtcNow.AddMinutes(59), DateTime.UtcNow.AddMinutes(61));

			using var request = new HttpRequestMessage(HttpMethod.Get, MeUrl);
			request.Headers.Authorization = new AuthenticationHeaderValue(result.TokenType, result.AccessToken);
			var me = await _client.SendAsync(request);
			Assert.Equal(HttpStatusCode.OK, me.StatusCode);
			Assert.Equal(registered.Id, (await me.ReadApiResponseAsync<UserDTO>()).Data!.Id);
		}

		[Fact]
		public async Task Login_WrongPassword_ReturnsGenericUnauthorized()
		{
			var email = UniqueEmail();
			await RegisterAsync(email);

			var response = await LoginAsync(email, "wrong horse battery staple");

			await response.AssertApiErrorAsync(HttpStatusCode.Unauthorized, "Invalid e-mail or password.");
		}

		[Fact]
		public async Task Login_UnknownEmail_ReturnsTheSameUnauthorized()
		{
			var response = await LoginAsync(UniqueEmail());

			await response.AssertApiErrorAsync(HttpStatusCode.Unauthorized, "Invalid e-mail or password.");
		}

		[Fact]
		public async Task Login_MissingPassword_ReturnsValidationError()
		{
			var response = await _client.PostAsJsonAsync(LoginUrl, new { Email = UniqueEmail() });

			await response.AssertValidationErrorAsync("Password");
		}

		[Fact]
		public async Task GetCurrentUser_WithoutToken_ReturnsUnauthorizedEnvelope()
		{
			var response = await _client.GetAsync(MeUrl);

			await response.AssertApiErrorAsync(HttpStatusCode.Unauthorized, "Authentication is required.");
		}

		[Fact]
		public async Task OpenApiDocument_DeclaresBearerSecurityScheme()
		{
			var document = await _client.GetStringAsync("/swagger/v1/swagger.json");

			Assert.Contains("\"securitySchemes\"", document);
			Assert.Contains("\"bearer\"", document);
		}
	}
}
