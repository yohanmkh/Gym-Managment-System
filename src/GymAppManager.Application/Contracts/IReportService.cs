namespace GymAppManager.Application.Contracts;

public interface IReportService
{
    Task<string> BuildSubscriptionSummaryAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default);
}
