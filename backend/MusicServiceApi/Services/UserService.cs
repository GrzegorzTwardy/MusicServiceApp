using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MusicServiceApi.Data;
using MusicServiceApi.Enums;
using MusicServiceApi.Models;

namespace MusicServiceApi.Services;

public interface IUserService
{
    Task<ServiceResult> MarkUserAsDeletedAsync(int userId, string rawPassword);
}

public class UserService : IUserService
{
    private readonly MusicServiceDbContext _context;
    private readonly ILogger<UserService> _logger;
    private readonly IPasswordHasher<User> _hasher;

    public UserService(
        MusicServiceDbContext context,
        ILogger<UserService> logger,
        IPasswordHasher<User> hasher
    )
    {
        _context = context;
        _logger = logger;
        _hasher = hasher;
    }

    // setting DeletedAt value for user as UtcNow
    public async Task<ServiceResult> MarkUserAsDeletedAsync(int userId, string rawPassword)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);

        if (user is null)
        {
            return ServiceResult.Failure(
                ErrorType.NotFound,
                "User not found."
            );
        }

        // verifying password and user status
        var verificationResult = _hasher.VerifyHashedPassword(user, user.PasswordHash, rawPassword);

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return ServiceResult.Failure(
                ErrorType.Validation,
                "Wrong password."
            );
        }
        else if (verificationResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _hasher.HashPassword(user, rawPassword);
        }

        // revoking all user's refersh tokens
        await using var transaction = await _context.Database.BeginTransactionAsync();

        await _context.RefreshTokens
            .Where(rt => rt.UserId == user.Id)
            .ExecuteDeleteAsync();

        // changing user status
        user.DeletedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return ServiceResult.Success();
    }
}
