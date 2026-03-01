namespace GymAppManager.Application.DTOs;

public sealed record DashboardCashPointDto(DateTime Date, decimal Revenue, decimal Expense);

public sealed record DashboardSnapshotDto(
    int ActiveMembers,
    int ExpiringSoonMembers,
    int ExpiredMembers,
    decimal TodayRevenue,
    decimal CurrentMonthExpenses,
    IReadOnlyCollection<string> LowStockProducts,
    IReadOnlyCollection<DashboardCashPointDto> Last30DaysCash);
