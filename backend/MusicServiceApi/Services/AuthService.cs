using Microsoft.EntityFrameworkCore;
using MusicServiceApi.Data;
using MusicServiceApi.Enums;
using MusicServiceApi.Models;
using MusicServiceApi.Dtos.AuthDtos;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;

namespace MusicServiceApi.Services;

public interface IAuthService
{
    Task<ServiceResult<int>> RegisterAsync(RegisterUserDto dto); // int - id
    Task<ServiceResult<TokenResult>> DefaultLoginAsync(LoginUserDto dto); // default -> via app account, not 3rd party via OAuth 2.0
    Task<ServiceResult<TokenResult>> RefreshTokensAsync(string rawRefreshToken);
    Task<ServiceResult<TokenResult>> ChangePasswordAsync(int userId, ChangePasswordDto dto); // returning tokens = keeping session alive
    Task<ServiceResult> LogoutUserAsync(int userId, string rawRefreshToken);
    Task<ServiceResult<TokenResult>> RecoverUserAsync(LoginUserDto dto);
}

public class AuthService : IAuthService
{
    private readonly MusicServiceDbContext _context;
    private readonly ITokenService _tokenService;
    private readonly IPasswordHasher<User> _hasher;
    private readonly ILogger<AuthService> _logger;
    private readonly int _refreshTokenExpirationDays;
    private readonly int _accountRecoveryDays;

    public AuthService(
        MusicServiceDbContext context,
        ITokenService jwtService,
        IPasswordHasher<User> hasher,
        ILogger<AuthService> logger,
        IConfiguration config
    )
    {
        _context = context;
        _tokenService = jwtService;
        _hasher = hasher;
        _logger = logger;
        _refreshTokenExpirationDays = _tokenService.GetRefreshTokenExpirationDays();
        _accountRecoveryDays = config.GetValue("AccountRecoveryDays", 30);
    }

    public async Task<ServiceResult<int>> RegisterAsync(RegisterUserDto dto)
    {
        try
        {
            if (dto.Username == "Deleted User")
            {
                return ServiceResult<int>.Failure(
                    ErrorType.Validation,
                    $"'{dto.Username}' is an invalid username."
                );
            }

            // checking if username or email is already in use
            if (await _context.Users.AnyAsync(u => u.Username == dto.Username))
            {
                return ServiceResult<int>.Failure(
                    ErrorType.Conflict,
                    $"Username '{dto.Username}' is already taken."
                );
            }

            if (await _context.Users.AnyAsync(u => u.Email == dto.Email))
            {
                return ServiceResult<int>.Failure(
                    ErrorType.Conflict,
                    $"Email '{dto.Email}' is already in use."
                );
            }

            // registering user
            User user = new()
            {
                Username = dto.Username,
                Email = dto.Email,
                Role = UserRole.Standard
            };

            // hashing password
            user.PasswordHash = _hasher.HashPassword(user, dto.Password);

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return ServiceResult<int>.Success(user.Id);
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException sqlEx
            && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
        {
            _logger.LogWarning(
                e,
                "Violation of unique key constraint in either Username or Email column."
            );

            return ServiceResult<int>.Failure(
                ErrorType.Conflict,
                "The provided username or email is already in use."
            );
        }
    }

    public async Task<ServiceResult<TokenResult>> DefaultLoginAsync(LoginUserDto dto)
    {
        // validating input and retrieving user for token generation
        var user = await _context.Users
            .Where(u => u.Username == dto.Identifier || u.Email == dto.Identifier)
            .FirstOrDefaultAsync();

        if (user is null)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Unauthorized,
                $"User with given identifier was not found in the database."
            );
        }

        // verifying password
        var verificationResult = _hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password);

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Unauthorized,
                "Wrong password."
            );
        }
        else if (verificationResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _hasher.HashPassword(user, dto.Password);
        }

        if (user.DeletedAt is not null)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Forbidden,
                $"This user's account has been deleted. Recover needed."
            );
        }

        // generating and returning access token
        var accessToken = _tokenService.GenerateAccessToken(user.Id, user.Role);
        var (rawRefreshToken, tokenEntity) = _tokenService.GenerateRefreshToken(user.Id);

        // saving refresh token to db
        _context.RefreshTokens.Add(tokenEntity);
        await _context.SaveChangesAsync();

        return ServiceResult<TokenResult>.Success(new TokenResult(
            accessToken,
            rawRefreshToken,
            DateTime.UtcNow.AddDays(_refreshTokenExpirationDays)
        ));
    }

    public async Task<ServiceResult<TokenResult>> RefreshTokensAsync(string rawRefreshToken)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Unauthorized,
                "Refresh denied: empty refresh token."
            );
        }

        string hashedToken = _tokenService.HashRefreshToken(rawRefreshToken);

        var tokenToRemove = await _context.RefreshTokens
            .Include(rt => rt.User)
            .Where(rt => rt.TokenHash == hashedToken)
            .FirstOrDefaultAsync();

        if (tokenToRemove is null)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Unauthorized,
                "Refresh denied: invalid refresh token."
            );
        }

        if (tokenToRemove.IsExpired)
        {
            _context.RefreshTokens.Remove(tokenToRemove);
            await _context.SaveChangesAsync();

            return ServiceResult<TokenResult>.Failure(
                ErrorType.Unauthorized,
                "Refresh denied: invalid or expired refresh token."
            );
        }

        if (tokenToRemove.User is null)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Unauthorized,
                "User not found in the database."
            );
        }

        // just to be safe in case of race condition with DeleteUserAccountAsync
        if (tokenToRemove.User.DeletedAt is not null)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Forbidden,
                "This user's account has been deleted."
            );
        }

        string accessToken = _tokenService.GenerateAccessToken(
            tokenToRemove.UserId,
            tokenToRemove.User.Role
        );

        var (newRefreshToken, newTokenEntity) = _tokenService.GenerateRefreshToken(tokenToRemove.UserId);

        // updating db
        _context.RefreshTokens.Remove(tokenToRemove);
        _context.RefreshTokens.Add(newTokenEntity);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Unauthorized,
                "Refresh denied: token has already been used."
            );
        }

        return ServiceResult<TokenResult>.Success(new TokenResult(
            accessToken,
            newRefreshToken,
            DateTime.UtcNow.AddDays(_refreshTokenExpirationDays)
        ));
    }

    public async Task<ServiceResult<TokenResult>> ChangePasswordAsync(int userId, ChangePasswordDto dto)
    {
        if (dto.NewRawPassword == dto.CurrentRawPassword)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Validation,
                "New password must be different from current password."
            );
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.NotFound,
                "User not found."
            );
        }

        var verificationResult = _hasher.VerifyHashedPassword(user, user.PasswordHash, dto.CurrentRawPassword);

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Validation,
                "Wrong password."
            );
        }

        user.PasswordHash = _hasher.HashPassword(user, dto.NewRawPassword);

        // revoking all of user's refresh tokens
        var existingUserTokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId)
            .ToListAsync();

        _context.RefreshTokens.RemoveRange(existingUserTokens);

        // new tokens
        var accessToken = _tokenService.GenerateAccessToken(userId, user.Role);
        var (rawRefreshToken, tokenEntity) = _tokenService.GenerateRefreshToken(userId);

        _context.RefreshTokens.Add(tokenEntity);
        await _context.SaveChangesAsync();

        return ServiceResult<TokenResult>.Success(
            new TokenResult(accessToken, rawRefreshToken, DateTime.UtcNow.AddDays(_refreshTokenExpirationDays))
        );
    }

    public async Task<ServiceResult> LogoutUserAsync(int userId, string rawRefreshToken)
    {
        var tokenHash = _tokenService.HashRefreshToken(rawRefreshToken);

        await _context.RefreshTokens
            .Where(rt => rt.TokenHash == tokenHash && rt.UserId == userId)
            .ExecuteDeleteAsync();

        return ServiceResult.Success();
    }

    public async Task<ServiceResult<TokenResult>> RecoverUserAsync(LoginUserDto dto)
    {
        // validating input and retrieving user for token generation
        var user = await _context.Users
            .Where(u => u.Username == dto.Identifier || u.Email == dto.Identifier)
            .FirstOrDefaultAsync();

        if (user is null)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Unauthorized,
                $"User with given identifier was not found in the database."
            );
        }

        // verifying password
        var verificationResult = _hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password);

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Unauthorized,
                "Wrong password."
            );
        }
        else if (verificationResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _hasher.HashPassword(user, dto.Password);
        }

        // activating user
        if (user.DeletedAt is null)
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Conflict,
                "This user's account is already active. Recover not needed."
            );
        }
        else if (user.DeletedAt <= DateTime.UtcNow.AddDays(-1 * _accountRecoveryDays))
        {
            return ServiceResult<TokenResult>.Failure(
                ErrorType.Forbidden,
                "The time for account recovery has expired."
            );
        }

        user.DeletedAt = null;

        // generating and returning access token
        var accessToken = _tokenService.GenerateAccessToken(user.Id, user.Role);
        var (rawRefreshToken, tokenEntity) = _tokenService.GenerateRefreshToken(user.Id);

        // saving refresh token to db
        _context.RefreshTokens.Add(tokenEntity);
        await _context.SaveChangesAsync();

        return ServiceResult<TokenResult>.Success(new TokenResult(
            accessToken,
            rawRefreshToken,
            DateTime.UtcNow.AddDays(_refreshTokenExpirationDays)
        ));
    }
}
