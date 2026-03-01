using Dapper;
using FluentValidation;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Application.Validation;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class ExpenseService : IExpenseService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IClock _clock;
    private readonly IValidator<CreateExpenseRequest> _validator;

    public ExpenseService(ISqliteConnectionFactory connectionFactory, IClock clock)
    {
        _connectionFactory = connectionFactory;
        _clock = clock;
        _validator = new CreateExpenseRequestValidator();
    }

    public async Task<IReadOnlyCollection<ExpenseCategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CategoryRow>(@"
SELECT id AS Id,
       name AS Name,
       is_active AS IsActive,
       created_at AS CreatedAt,
       updated_at AS UpdatedAt
FROM expense_categories
ORDER BY id DESC;");

        return rows.Select(row => new ExpenseCategoryDto(
            row.Id,
            row.Name,
            row.IsActive == 1,
            SqlMapping.ParseIso(row.CreatedAt),
            SqlMapping.ParseIso(row.UpdatedAt))).ToList();
    }

    public async Task<OperationResult<ExpenseCategoryDto>> SaveCategoryAsync(SaveExpenseCategoryRequest request, long actorUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return OperationResult<ExpenseCategoryDto>.Failure("Category name is required.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var now = _clock.UtcNow;
        if (request.Id is null)
        {
            var id = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO expense_categories(name, is_active, created_at, updated_at)
VALUES(@Name, @IsActive, @Now, @Now)
RETURNING id;",
                new
                {
                    request.Name,
                    IsActive = request.IsActive ? 1 : 0,
                    Now = SqlMapping.ToIso(now)
                });

            await InsertAuditAsync(connection, actorUserId, "expenses", "category_create", $"Category #{id} created");
            return OperationResult<ExpenseCategoryDto>.Success(new ExpenseCategoryDto(id, request.Name, request.IsActive, now, now));
        }

        var affected = await connection.ExecuteAsync(@"
UPDATE expense_categories
SET name = @Name,
    is_active = @IsActive,
    updated_at = @Now
WHERE id = @Id;",
            new
            {
                Id = request.Id.Value,
                request.Name,
                IsActive = request.IsActive ? 1 : 0,
                Now = SqlMapping.ToIso(now)
            });

        if (affected == 0)
        {
            return OperationResult<ExpenseCategoryDto>.Failure("Category not found.");
        }

        await InsertAuditAsync(connection, actorUserId, "expenses", "category_update", $"Category #{request.Id.Value} updated");
        return OperationResult<ExpenseCategoryDto>.Success(new ExpenseCategoryDto(request.Id.Value, request.Name, request.IsActive, now, now));
    }

    public async Task<OperationResult<ExpenseDto>> CreateAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return OperationResult<ExpenseDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var categoryName = await connection.ExecuteScalarAsync<string?>(
            "SELECT name FROM expense_categories WHERE id = @Id AND is_active = 1",
            new { Id = request.CategoryId });

        if (string.IsNullOrWhiteSpace(categoryName))
        {
            return OperationResult<ExpenseDto>.Failure("Expense category not found or inactive.");
        }

        var now = _clock.UtcNow;
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var expenseId = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO expenses(category_id, amount, description, employee_id, created_at)
VALUES(@CategoryId, @Amount, @Description, @EmployeeId, @CreatedAt)
RETURNING id;",
                new
                {
                    request.CategoryId,
                    request.Amount,
                    request.Description,
                    request.EmployeeId,
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await connection.ExecuteAsync(@"
INSERT INTO cash_journal(entry_type, amount, reference_type, reference_id, employee_id, created_at)
VALUES(@EntryType, @Amount, @ReferenceType, @ReferenceId, @EmployeeId, @CreatedAt)",
                new
                {
                    EntryType = "OUT",
                    Amount = -request.Amount,
                    ReferenceType = "expense",
                    ReferenceId = expenseId,
                    request.EmployeeId,
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await InsertAuditAsync(connection, tx, request.EmployeeId, "expenses", "create", $"Expense #{expenseId}");

            await tx.CommitAsync(cancellationToken);

            return OperationResult<ExpenseDto>.Success(new ExpenseDto(
                expenseId,
                request.CategoryId,
                categoryName,
                request.Amount,
                request.Description,
                request.EmployeeId,
                now));
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyCollection<ExpenseDto>> ListAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, long? categoryId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ExpenseRow>(@"
SELECT e.id AS Id,
       e.category_id AS CategoryId,
       c.name AS CategoryName,
       e.amount AS Amount,
       e.description AS Description,
       e.employee_id AS EmployeeId,
       e.created_at AS CreatedAt
FROM expenses e
JOIN expense_categories c ON c.id = e.category_id
WHERE (@FromUtc IS NULL OR e.created_at >= @FromUtc)
  AND (@ToUtc IS NULL OR e.created_at <= @ToUtc)
  AND (@CategoryId IS NULL OR e.category_id = @CategoryId)
ORDER BY e.created_at DESC;",
            new
            {
                FromUtc = fromUtc.HasValue ? SqlMapping.ToIso(fromUtc.Value) : null,
                ToUtc = toUtc.HasValue ? SqlMapping.ToIso(toUtc.Value) : null,
                CategoryId = categoryId
            });

        return rows.Select(row => new ExpenseDto(
            row.Id,
            row.CategoryId,
            row.CategoryName,
            row.Amount,
            row.Description,
            row.EmployeeId,
            SqlMapping.ParseIso(row.CreatedAt))).ToList();
    }

    private async Task InsertAuditAsync(
        Microsoft.Data.Sqlite.SqliteConnection connection,
        long actorUserId,
        string area,
        string action,
        string details)
    {
        await connection.ExecuteAsync(@"
INSERT INTO app_audit_log(actor_user_id, area, action, details, created_at)
VALUES(@ActorUserId, @Area, @Action, @Details, @CreatedAt)",
            new
            {
                ActorUserId = actorUserId,
                Area = area,
                Action = action,
                Details = details,
                CreatedAt = SqlMapping.ToIso(_clock.UtcNow)
            });
    }

    private async Task InsertAuditAsync(
        Microsoft.Data.Sqlite.SqliteConnection connection,
        System.Data.Common.DbTransaction tx,
        long actorUserId,
        string area,
        string action,
        string details)
    {
        await connection.ExecuteAsync(@"
INSERT INTO app_audit_log(actor_user_id, area, action, details, created_at)
VALUES(@ActorUserId, @Area, @Action, @Details, @CreatedAt)",
            new
            {
                ActorUserId = actorUserId,
                Area = area,
                Action = action,
                Details = details,
                CreatedAt = SqlMapping.ToIso(_clock.UtcNow)
            }, tx);
    }

    private sealed record CategoryRow(long Id, string Name, long IsActive, string CreatedAt, string UpdatedAt);

    private sealed record ExpenseRow(long Id, long CategoryId, string CategoryName, decimal Amount, string Description, long EmployeeId, string CreatedAt);
}
