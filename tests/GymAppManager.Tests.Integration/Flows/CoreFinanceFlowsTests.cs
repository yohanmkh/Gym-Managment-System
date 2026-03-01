using FluentAssertions;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure;
using GymAppManager.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GymAppManager.Tests.Integration.Flows;

public sealed class CoreFinanceFlowsTests
{
    [Fact]
    public async Task Should_Create_Subscription_Sale_Expense_And_Journal_Entries_Atomically()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"gymapp-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            await using var provider = BuildProvider(tempRoot);

            await provider.GetRequiredService<DatabaseInitializer>().InitializeAsync();

            var memberService = provider.GetRequiredService<IMemberService>();
            var subscriptionService = provider.GetRequiredService<ISubscriptionService>();
            var paymentService = provider.GetRequiredService<IPaymentService>();
            var journalService = provider.GetRequiredService<IFinanceJournalService>();
            var productService = provider.GetRequiredService<IProductService>();
            var stockService = provider.GetRequiredService<IStockService>();
            var salesService = provider.GetRequiredService<ISalesService>();
            var expenseService = provider.GetRequiredService<IExpenseService>();
            var backupService = provider.GetRequiredService<IBackupService>();
            var restoreService = provider.GetRequiredService<IRestoreService>();

            var memberResult = await memberService.SaveAsync(new SaveMemberRequest(
                null,
                "MEM-001",
                "Oussama",
                "Makhbouche",
                "055500001",
                "oss@example.com",
                null,
                null,
                null), actorUserId: 1);

            memberResult.Succeeded.Should().BeTrue();
            var member = memberResult.Data!;

            var subscriptionType = (await subscriptionService.ListTypesAsync()).First();
            var createSubscriptionResult = await subscriptionService.CreateAsync(new CreateSubscriptionRequest(
                member.Id,
                subscriptionType.Id,
                DateTimeOffset.UtcNow,
                null,
                EmployeeId: 1));

            createSubscriptionResult.Succeeded.Should().BeTrue();

            var categories = await productService.ListCategoriesAsync();
            var createProductResult = await productService.SaveProductAsync(new SaveProductRequest(
                null,
                "Whey Isolate",
                categories.First().Id,
                4000,
                5500,
                2,
                false), actorUserId: 1);

            createProductResult.Succeeded.Should().BeTrue();
            var product = createProductResult.Data!;

            var stockResult = await stockService.StockInAsync(new StockInRequest(product.Id, 10, EmployeeId: 1, "Initial stock"));
            stockResult.Succeeded.Should().BeTrue();

            var saleResult = await salesService.CreateSaleAsync(new CreateSaleRequest(
                [new SaleItemRequest(product.Id, 3)],
                EmployeeId: 1,
                Note: "Desk sale"));

            saleResult.Succeeded.Should().BeTrue();

            var expenseCategory = (await expenseService.ListCategoriesAsync()).First();
            var expenseResult = await expenseService.CreateAsync(new CreateExpenseRequest(
                expenseCategory.Id,
                500,
                "Cleaning",
                EmployeeId: 1));

            expenseResult.Succeeded.Should().BeTrue();

            var allPayments = await paymentService.ListAsync(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            allPayments.Should().Contain(p => p.Type == PaymentType.Subscription && p.MemberId == member.Id);
            allPayments.Should().Contain(p => p.Type == PaymentType.Product && p.SaleId == saleResult.Data!.Id);

            var journal = await journalService.ListAsync(new CashJournalFilter(
                DateTimeOffset.UtcNow.AddDays(-1),
                DateTimeOffset.UtcNow.AddDays(1),
                null));

            journal.Should().Contain(x => x.ReferenceType == "subscription_payment" && x.Amount > 0);
            journal.Should().Contain(x => x.ReferenceType == "product_sale" && x.Amount > 0);
            journal.Should().Contain(x => x.ReferenceType == "expense" && x.Amount < 0);

            var productsAfterSale = await productService.ListProductsAsync(false);
            productsAfterSale.Single(p => p.Id == product.Id).Quantity.Should().Be(7);

            var backupDir = Path.Combine(tempRoot, "backups");
            var backupPath = await backupService.BackupAsync(backupDir);
            File.Exists(backupPath).Should().BeTrue();

            var restoreResult = await restoreService.RestoreAsync(backupPath);
            restoreResult.Succeeded.Should().BeTrue();
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private static ServiceProvider BuildProvider(string dataDirectory)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
        services.AddGymAppInfrastructure(options =>
        {
            options.DataDirectory = dataDirectory;
            options.DatabaseFileName = "integration.db";
            options.SessionTimeoutMinutes = 60;
        });

        return services.BuildServiceProvider();
    }
}
