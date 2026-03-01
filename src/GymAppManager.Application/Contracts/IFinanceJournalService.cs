using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IFinanceJournalService
{
    Task<IReadOnlyCollection<CashJournalEntryDto>> ListAsync(CashJournalFilter filter, CancellationToken cancellationToken = default);
}
