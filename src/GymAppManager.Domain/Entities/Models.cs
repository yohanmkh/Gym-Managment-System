using GymAppManager.Domain.Enums;

namespace GymAppManager.Domain.Entities;

public sealed record User(
    long Id,
    string Username,
    string DisplayName,
    string PasswordHash,
    UserRole Role,
    AccountStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record UserSession(
    string Token,
    long UserId,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset LastActivityAt,
    bool IsActive);

public sealed record Member(
    long Id,
    string MemberNumber,
    string FirstName,
    string LastName,
    string Phone,
    string? Email,
    string? PhotoPath,
    string? EmergencyContact,
    string? Notes,
    bool IsArchived,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record SubscriptionType(
    long Id,
    string Name,
    int DurationDays,
    decimal StandardPrice,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record Subscription(
    long Id,
    long MemberId,
    long SubscriptionTypeId,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    decimal StandardPrice,
    decimal CollectedPrice,
    long EmployeeId,
    DateTimeOffset CreatedAt);

public sealed record AttendanceEntry(
    long Id,
    long MemberId,
    long EmployeeId,
    DateTimeOffset CheckedInAt,
    string Direction,
    string Source);

public sealed record ProductCategory(
    long Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record Product(
    long Id,
    string Name,
    long CategoryId,
    decimal PurchasePrice,
    decimal SalePrice,
    int Quantity,
    int AlertThreshold,
    bool IsArchived,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record StockMovement(
    long Id,
    long ProductId,
    StockMovementType MovementType,
    int Quantity,
    string? Note,
    long EmployeeId,
    DateTimeOffset CreatedAt);

public sealed record Sale(
    long Id,
    decimal TotalAmount,
    string? Note,
    long EmployeeId,
    DateTimeOffset CreatedAt);

public sealed record SaleItem(
    long Id,
    long SaleId,
    long ProductId,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record Payment(
    long Id,
    PaymentType Type,
    decimal Amount,
    long EmployeeId,
    long? MemberId,
    long? SaleId,
    string? Reference,
    DateTimeOffset CreatedAt);

public sealed record ExpenseCategory(
    long Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record Expense(
    long Id,
    long CategoryId,
    decimal Amount,
    string Description,
    long EmployeeId,
    DateTimeOffset CreatedAt);

public sealed record CashJournalEntry(
    long Id,
    string EntryType,
    decimal Amount,
    string ReferenceType,
    long ReferenceId,
    long EmployeeId,
    DateTimeOffset CreatedAt);

public sealed record DashboardCashPoint(DateTime Date, decimal Revenue, decimal Expense);

public sealed record DashboardSnapshot(
    int ActiveMembers,
    int ExpiringSoonMembers,
    int ExpiredMembers,
    decimal TodayRevenue,
    decimal CurrentMonthExpenses,
    IReadOnlyList<string> LowStockProducts,
    IReadOnlyList<DashboardCashPoint> Last30DaysCash);
