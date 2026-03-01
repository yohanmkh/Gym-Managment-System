using GymAppManager.Domain.Enums;

namespace GymAppManager.Application.DTOs;

public sealed record PaymentDto(
    long Id,
    PaymentType Type,
    decimal Amount,
    long EmployeeId,
    long? MemberId,
    long? SaleId,
    string? Reference,
    DateTimeOffset CreatedAt);

public sealed record ExpenseCategoryDto(long Id, string Name, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record SaveExpenseCategoryRequest(long? Id, string Name, bool IsActive);

public sealed record CreateExpenseRequest(long CategoryId, decimal Amount, string Description, long EmployeeId);

public sealed record ExpenseDto(
    long Id,
    long CategoryId,
    string CategoryName,
    decimal Amount,
    string Description,
    long EmployeeId,
    DateTimeOffset CreatedAt);

public sealed record CashJournalFilter(DateTimeOffset? FromUtc, DateTimeOffset? ToUtc, string? EntryType);

public sealed record CashJournalEntryDto(
    long Id,
    string EntryType,
    decimal Amount,
    string ReferenceType,
    long ReferenceId,
    long EmployeeId,
    DateTimeOffset CreatedAt);
