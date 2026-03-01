using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IExpenseService
{
    Task<IReadOnlyCollection<ExpenseCategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default);
    Task<OperationResult<ExpenseCategoryDto>> SaveCategoryAsync(SaveExpenseCategoryRequest request, long actorUserId, CancellationToken cancellationToken = default);
    Task<OperationResult<ExpenseDto>> CreateAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<ExpenseDto>> ListAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, long? categoryId, CancellationToken cancellationToken = default);
}
