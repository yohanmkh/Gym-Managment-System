using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IProductService
{
    Task<IReadOnlyCollection<ProductCategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default);
    Task<OperationResult<ProductCategoryDto>> SaveCategoryAsync(SaveProductCategoryRequest request, long actorUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<ProductDto>> ListProductsAsync(bool includeArchived, CancellationToken cancellationToken = default);
    Task<OperationResult<ProductDto>> SaveProductAsync(SaveProductRequest request, long actorUserId, CancellationToken cancellationToken = default);
}
