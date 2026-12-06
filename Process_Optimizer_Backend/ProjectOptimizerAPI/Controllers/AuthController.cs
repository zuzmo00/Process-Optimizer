using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.DTO;

namespace ProjectOptimizerAPI.Controllers
{
	[Route("api/auth")]
	public sealed class AuthController(IAuthService authService) : ApiControllerBase
	{
		/// <summary>Registers a new account. The e-mail address is stored trimmed and lower-case and must be unique.</summary>
		/// <param name="request">The display name (2–100 characters), e-mail address and password (15–128 characters, no composition rules).</param>
		/// <returns>The registered user, without the password.</returns>
		/// <response code="201">The account was created; the Location header points to /api/auth/me.</response>
		/// <response code="400">The request body is invalid.</response>
		/// <response code="409">An account with this e-mail address already exists.</response>
		[HttpPost("register")]
		[AllowAnonymous]
		[ProducesResponseType(typeof(ApiResponse<UserDTO>), StatusCodes.Status201Created)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
		public async Task<IActionResult> Register([FromBody] RegisterDTO request)
		{
			var user = await authService.RegisterAsync(request);
			return Created(nameof(GetCurrentUser), new { }, user);
		}

		/// <summary>Logs a user in and issues a JWT bearer token valid for 60 minutes. To log out, discard the token.</summary>
		/// <param name="request">The e-mail address and password.</param>
		/// <returns>The access token, its type and expiry, and the user.</returns>
		/// <response code="200">The credentials are valid.</response>
		/// <response code="400">The request body is invalid.</response>
		/// <response code="401">The e-mail address or the password is wrong.</response>
		[HttpPost("login")]
		[AllowAnonymous]
		[ProducesResponseType(typeof(ApiResponse<LoginResultDTO>), StatusCodes.Status200OK)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
		public async Task<IActionResult> Login([FromBody] LoginDTO request) => Success(await authService.LoginAsync(request));

		/// <summary>Returns the user the bearer token belongs to.</summary>
		/// <returns>The logged-in user.</returns>
		/// <response code="200">The logged-in user.</response>
		/// <response code="401">No valid bearer token was sent.</response>
		/// <response code="404">The account of the token no longer exists.</response>
		[HttpGet("me")]
		[ProducesResponseType(typeof(ApiResponse<UserDTO>), StatusCodes.Status200OK)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
		public async Task<IActionResult> GetCurrentUser() => Success(await authService.GetCurrentUserAsync());
	}
}
