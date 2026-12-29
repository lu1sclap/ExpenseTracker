using ExpenseTracker.Api.DTOs;

namespace ExpenseTracker.Api.Services;

public interface ICurrentUserService
{
    int? UserId { get; }
}
