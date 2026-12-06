using Mapster;
using Microsoft.AspNetCore.Identity;
using ProjectOptimizerAPI.Lib.Exceptions;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Service
{
	public sealed class AuthService(
		IUnitOfWork unitOfWork,
		IPasswordHasher<User> passwordHasher,
		ITokenService tokenService,
		ICurrentUserService currentUserService,
		TimeProvider timeProvider,
		ILogger<AuthService> logger) : IAuthService
	{
		private static readonly User UnknownUser = new();

		public async Task<UserDTO> RegisterAsync(RegisterDTO request)
		{
			var displayName = EnsureDisplayName(request.DisplayName);
			var email = EmailNormalizer.Normalize(request.Email);
			await EnsureEmailIsAvailableAsync(email);

			var user = new User { Id = Guid.NewGuid(), DisplayName = displayName, Email = email, CreatedAt = timeProvider.UtcNow() };
			user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
			unitOfWork.UserRepository.Add(user);
			await unitOfWork.SaveChangesOrConflictAsync(ErrorMessages.EmailTaken);

			logger.LogInformation("Registered the user {UserId}.", user.Id);
			return user.Adapt<UserDTO>();
		}

		public async Task<LoginResultDTO> LoginAsync(LoginDTO request)
		{
			var email = EmailNormalizer.Normalize(request.Email);
			var user = await unitOfWork.UserRepository.FindByEmailAsync(email);
			var result = user is null ? RejectWithEqualCost(request.Password) : passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
			if (user is null || result == PasswordVerificationResult.Failed)
			{
				logger.LogWarning("Rejected a login for the e-mail hash {EmailHash}.", ContentHash.Sha256Hex(email));
				throw new UnauthorizedException(ErrorMessages.InvalidCredentials);
			}

			if (result == PasswordVerificationResult.SuccessRehashNeeded)
			{
				user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
				await unitOfWork.SaveChangesAsync();
			}

			return tokenService.CreateToken(user);
		}

		public Task<UserDTO> GetCurrentUserAsync() => unitOfWork.UserRepository.GetRequiredAsync<UserDTO>(currentUserService.UserId);

		private PasswordVerificationResult RejectWithEqualCost(string password)
		{
			passwordHasher.HashPassword(UnknownUser, password);
			return PasswordVerificationResult.Failed;
		}

		private static string EnsureDisplayName(string displayName)
		{
			var trimmed = displayName.Trim();
			return trimmed.Length >= FieldLimits.DisplayNameMinLength ? trimmed : throw new InvalidRequestException(ErrorMessages.DisplayNameTooShort);
		}

		private async Task EnsureEmailIsAvailableAsync(string email)
		{
			if (await unitOfWork.UserRepository.IsEmailTakenAsync(email))
			{
				throw new ConflictException(ErrorMessages.EmailTaken);
			}
		}
	}
}
