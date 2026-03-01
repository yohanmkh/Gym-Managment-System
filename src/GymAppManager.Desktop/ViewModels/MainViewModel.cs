using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Domain.Enums;
using System.Collections.ObjectModel;

namespace GymAppManager.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IAuthService _authService;
    private readonly IRoleGuardService _roleGuardService;
    private readonly IUserService _userService;
    private readonly IMemberService _memberService;
    private readonly ISubscriptionService _subscriptionService;
    private readonly IProductService _productService;
    private readonly IStockService _stockService;
    private readonly ISalesService _salesService;
    private readonly IExpenseService _expenseService;
    private readonly IDashboardService _dashboardService;
    private readonly IBackupService _backupService;
    private readonly IRestoreService _restoreService;
    private readonly ISettingsService _settingsService;
    private readonly ILocalizationService _localizationService;
    private readonly INotificationService _notificationService;

    private AuthResponse? _auth;

    public MainViewModel(
        IAuthService authService,
        IRoleGuardService roleGuardService,
        IUserService userService,
        IMemberService memberService,
        ISubscriptionService subscriptionService,
        IProductService productService,
        IStockService stockService,
        ISalesService salesService,
        IExpenseService expenseService,
        IDashboardService dashboardService,
        IBackupService backupService,
        IRestoreService restoreService,
        ISettingsService settingsService,
        ILocalizationService localizationService,
        INotificationService notificationService)
    {
        _authService = authService;
        _roleGuardService = roleGuardService;
        _userService = userService;
        _memberService = memberService;
        _subscriptionService = subscriptionService;
        _productService = productService;
        _stockService = stockService;
        _salesService = salesService;
        _expenseService = expenseService;
        _dashboardService = dashboardService;
        _backupService = backupService;
        _restoreService = restoreService;
        _settingsService = settingsService;
        _localizationService = localizationService;
        _notificationService = notificationService;

        _localizationService.LanguageChanged += (_, _) => RaiseLocalizedTextChanges();

        AppTitle = _localizationService.Translate("app.title");
        CurrentLanguage = _localizationService.CurrentLanguage;
        NewUserRole = UserRole.Employee;
    }

    public ObservableCollection<UserDto> Users { get; } = [];
    public ObservableCollection<MemberDto> Members { get; } = [];
    public ObservableCollection<SubscriptionTypeDto> SubscriptionTypes { get; } = [];
    public ObservableCollection<ProductCategoryDto> ProductCategories { get; } = [];
    public ObservableCollection<ProductDto> Products { get; } = [];
    public ObservableCollection<ExpenseCategoryDto> ExpenseCategories { get; } = [];
    public ObservableCollection<SaleDto> Sales { get; } = [];
    public IReadOnlyList<UserRole> UserRoles { get; } = Enum.GetValues<UserRole>();

    [ObservableProperty] private string appTitle = "GymAppManager";
    [ObservableProperty] private string loginUsername = string.Empty;
    [ObservableProperty] private string loginPassword = string.Empty;
    [ObservableProperty] private string loginError = string.Empty;
    [ObservableProperty] private bool isAuthenticated;
    [ObservableProperty] private string currentUserDisplay = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;

    [ObservableProperty] private int activeMembers;
    [ObservableProperty] private int expiringSoonMembers;
    [ObservableProperty] private int expiredMembers;
    [ObservableProperty] private decimal todayRevenue;
    [ObservableProperty] private decimal currentMonthExpenses;
    [ObservableProperty] private string lowStockSummary = "-";

    [ObservableProperty] private string newUserUsername = string.Empty;
    [ObservableProperty] private string newUserDisplayName = string.Empty;
    [ObservableProperty] private string newUserPassword = string.Empty;
    [ObservableProperty] private UserRole newUserRole;

    [ObservableProperty] private string memberNumber = string.Empty;
    [ObservableProperty] private string memberFirstName = string.Empty;
    [ObservableProperty] private string memberLastName = string.Empty;
    [ObservableProperty] private string memberPhone = string.Empty;
    [ObservableProperty] private string memberEmail = string.Empty;

    [ObservableProperty] private MemberDto? selectedMember;
    [ObservableProperty] private SubscriptionTypeDto? selectedSubscriptionType;
    [ObservableProperty] private string subscriptionOverridePrice = string.Empty;

    [ObservableProperty] private string productName = string.Empty;
    [ObservableProperty] private ProductCategoryDto? selectedProductCategory;
    [ObservableProperty] private string productPurchasePrice = string.Empty;
    [ObservableProperty] private string productSalePrice = string.Empty;
    [ObservableProperty] private string productAlertThreshold = string.Empty;

    [ObservableProperty] private ProductDto? selectedStockProduct;
    [ObservableProperty] private string stockInQuantity = string.Empty;

    [ObservableProperty] private ProductDto? selectedSaleProduct;
    [ObservableProperty] private string saleQuantity = string.Empty;

    [ObservableProperty] private ExpenseCategoryDto? selectedExpenseCategory;
    [ObservableProperty] private string expenseAmount = string.Empty;
    [ObservableProperty] private string expenseDescription = string.Empty;

    [ObservableProperty] private string backupDirectory = string.Empty;
    [ObservableProperty] private string restoreFilePath = string.Empty;

    [ObservableProperty] private LanguageCode currentLanguage;

    public bool IsAdmin => _auth?.Role == UserRole.Administrator;

    public string LoginTitleText => _localizationService.Translate("login.title");
    public string LoginButtonText => _localizationService.Translate("login.button");
    public string UsernameText => _localizationService.Translate("login.username");
    public string PasswordText => _localizationService.Translate("login.password");

    [RelayCommand]
    private async Task LoginAsync()
    {
        LoginError = string.Empty;
        var result = await _authService.LoginAsync(new LoginRequest(LoginUsername.Trim(), LoginPassword));
        if (!result.Succeeded || result.Data is null)
        {
            LoginError = result.Error ?? "Login failed.";
            return;
        }

        _auth = result.Data;
        IsAuthenticated = true;
        CurrentUserDisplay = $"{_auth.DisplayName} ({_auth.Role})";
        LoginPassword = string.Empty;
        StatusMessage = "Authenticated.";

        await LoadDataAsync();
        await RefreshDashboardAsync();
        OnPropertyChanged(nameof(IsAdmin));
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (_auth is not null)
        {
            await _authService.LogoutAsync(_auth.SessionToken);
        }

        _auth = null;
        IsAuthenticated = false;
        CurrentUserDisplay = string.Empty;
        StatusMessage = "Logged out.";

        Users.Clear();
        Members.Clear();
        SubscriptionTypes.Clear();
        ProductCategories.Clear();
        Products.Clear();
        ExpenseCategories.Clear();
        Sales.Clear();

        OnPropertyChanged(nameof(IsAdmin));
    }

    [RelayCommand]
    private async Task RefreshDashboardAsync()
    {
        if (!IsAuthenticated)
        {
            return;
        }

        var snapshot = await _dashboardService.GetSnapshotAsync();
        ActiveMembers = snapshot.ActiveMembers;
        ExpiringSoonMembers = snapshot.ExpiringSoonMembers;
        ExpiredMembers = snapshot.ExpiredMembers;
        TodayRevenue = snapshot.TodayRevenue;
        CurrentMonthExpenses = snapshot.CurrentMonthExpenses;
        LowStockSummary = snapshot.LowStockProducts.Count == 0
            ? "-"
            : string.Join(", ", snapshot.LowStockProducts.Take(5));
    }

    [RelayCommand]
    private async Task LoadDataAsync()
    {
        if (!IsAuthenticated)
        {
            return;
        }

        var members = await _memberService.ListAsync(new MemberFilter(null, false, null));
        ReplaceCollection(Members, members);

        var subTypes = await _subscriptionService.ListTypesAsync();
        ReplaceCollection(SubscriptionTypes, subTypes);

        var categories = await _productService.ListCategoriesAsync();
        ReplaceCollection(ProductCategories, categories);

        var products = await _productService.ListProductsAsync(false);
        ReplaceCollection(Products, products);

        var expenseCategories = await _expenseService.ListCategoriesAsync();
        ReplaceCollection(ExpenseCategories, expenseCategories);

        var sales = await _salesService.ListAsync(DateTimeOffset.UtcNow.AddDays(-7), DateTimeOffset.UtcNow);
        ReplaceCollection(Sales, sales);

        if (IsAdmin)
        {
            var users = await _userService.ListAsync();
            ReplaceCollection(Users, users);
        }

        if (ProductCategories.Count > 0)
        {
            SelectedProductCategory ??= ProductCategories.First();
        }

        if (ExpenseCategories.Count > 0)
        {
            SelectedExpenseCategory ??= ExpenseCategories.First();
        }

        if (SubscriptionTypes.Count > 0)
        {
            SelectedSubscriptionType ??= SubscriptionTypes.First();
        }

        if (Members.Count > 0)
        {
            SelectedMember ??= Members.First();
        }

        if (Products.Count > 0)
        {
            SelectedStockProduct ??= Products.First();
            SelectedSaleProduct ??= Products.First();
        }

        StatusMessage = "Data refreshed.";
    }

    [RelayCommand]
    private async Task CreateUserAsync()
    {
        if (!EnsurePermission("users.manage"))
        {
            return;
        }

        var result = await _userService.CreateAsync(
            new CreateUserRequest(NewUserUsername.Trim(), NewUserDisplayName.Trim(), NewUserPassword, NewUserRole),
            CurrentUserId);

        if (!result.Succeeded)
        {
            _notificationService.NotifyError(result.Error ?? "Could not create user.");
            return;
        }

        NewUserUsername = string.Empty;
        NewUserDisplayName = string.Empty;
        NewUserPassword = string.Empty;

        await LoadDataAsync();
        _notificationService.NotifySuccess("User created.");
    }

    [RelayCommand]
    private async Task SaveMemberAsync()
    {
        if (!EnsurePermission("members.manage"))
        {
            return;
        }

        var result = await _memberService.SaveAsync(new SaveMemberRequest(
            null,
            MemberNumber.Trim(),
            MemberFirstName.Trim(),
            MemberLastName.Trim(),
            MemberPhone.Trim(),
            string.IsNullOrWhiteSpace(MemberEmail) ? null : MemberEmail.Trim(),
            null,
            null,
            null), CurrentUserId);

        if (!result.Succeeded)
        {
            _notificationService.NotifyError(result.Error ?? "Could not save member.");
            return;
        }

        MemberNumber = string.Empty;
        MemberFirstName = string.Empty;
        MemberLastName = string.Empty;
        MemberPhone = string.Empty;
        MemberEmail = string.Empty;

        await LoadDataAsync();
        await RefreshDashboardAsync();
        _notificationService.NotifySuccess("Member saved.");
    }

    [RelayCommand]
    private async Task CreateSubscriptionAsync()
    {
        if (!EnsurePermission("subscriptions.manage") || SelectedMember is null || SelectedSubscriptionType is null)
        {
            return;
        }

        decimal? overrideAmount = null;
        if (!string.IsNullOrWhiteSpace(SubscriptionOverridePrice))
        {
            if (!decimal.TryParse(SubscriptionOverridePrice, out var parsed))
            {
                _notificationService.NotifyError("Invalid override amount.");
                return;
            }

            overrideAmount = parsed;
        }

        var result = await _subscriptionService.CreateAsync(new CreateSubscriptionRequest(
            SelectedMember.Id,
            SelectedSubscriptionType.Id,
            DateTimeOffset.UtcNow,
            overrideAmount,
            CurrentUserId));

        if (!result.Succeeded)
        {
            _notificationService.NotifyError(result.Error ?? "Could not create subscription.");
            return;
        }

        SubscriptionOverridePrice = string.Empty;
        await LoadDataAsync();
        await RefreshDashboardAsync();
        _notificationService.NotifySuccess("Subscription created.");
    }

    [RelayCommand]
    private async Task SaveProductAsync()
    {
        if (!EnsurePermission("products.manage") || SelectedProductCategory is null)
        {
            return;
        }

        if (!decimal.TryParse(ProductPurchasePrice, out var purchasePrice) ||
            !decimal.TryParse(ProductSalePrice, out var salePrice) ||
            !int.TryParse(ProductAlertThreshold, out var threshold))
        {
            _notificationService.NotifyError("Invalid product prices or threshold.");
            return;
        }

        var result = await _productService.SaveProductAsync(new SaveProductRequest(
            null,
            ProductName.Trim(),
            SelectedProductCategory.Id,
            purchasePrice,
            salePrice,
            threshold,
            false), CurrentUserId);

        if (!result.Succeeded)
        {
            _notificationService.NotifyError(result.Error ?? "Could not save product.");
            return;
        }

        ProductName = string.Empty;
        ProductPurchasePrice = string.Empty;
        ProductSalePrice = string.Empty;
        ProductAlertThreshold = string.Empty;

        await LoadDataAsync();
        await RefreshDashboardAsync();
        _notificationService.NotifySuccess("Product saved.");
    }

    [RelayCommand]
    private async Task StockInAsync()
    {
        if (!EnsurePermission("products.manage") || SelectedStockProduct is null)
        {
            return;
        }

        if (!int.TryParse(StockInQuantity, out var qty) || qty <= 0)
        {
            _notificationService.NotifyError("Invalid stock quantity.");
            return;
        }

        var result = await _stockService.StockInAsync(new StockInRequest(SelectedStockProduct.Id, qty, CurrentUserId, "Manual supply"));
        if (!result.Succeeded)
        {
            _notificationService.NotifyError(result.Error ?? "Could not stock in.");
            return;
        }

        StockInQuantity = string.Empty;
        await LoadDataAsync();
        await RefreshDashboardAsync();
        _notificationService.NotifySuccess("Stock updated.");
    }

    [RelayCommand]
    private async Task CreateSaleAsync()
    {
        if (!EnsurePermission("sales.process") || SelectedSaleProduct is null)
        {
            return;
        }

        if (!int.TryParse(SaleQuantity, out var qty) || qty <= 0)
        {
            _notificationService.NotifyError("Invalid sale quantity.");
            return;
        }

        var result = await _salesService.CreateSaleAsync(new CreateSaleRequest(
            [new SaleItemRequest(SelectedSaleProduct.Id, qty)],
            CurrentUserId,
            null));

        if (!result.Succeeded)
        {
            _notificationService.NotifyError(result.Error ?? "Could not create sale.");
            return;
        }

        SaleQuantity = string.Empty;
        await LoadDataAsync();
        await RefreshDashboardAsync();
        _notificationService.NotifySuccess("Sale recorded.");
    }

    [RelayCommand]
    private async Task CreateExpenseAsync()
    {
        if (!EnsurePermission("expenses.manage") || SelectedExpenseCategory is null)
        {
            return;
        }

        if (!decimal.TryParse(ExpenseAmount, out var amount) || amount <= 0)
        {
            _notificationService.NotifyError("Invalid expense amount.");
            return;
        }

        var result = await _expenseService.CreateAsync(new CreateExpenseRequest(
            SelectedExpenseCategory.Id,
            amount,
            ExpenseDescription.Trim(),
            CurrentUserId));

        if (!result.Succeeded)
        {
            _notificationService.NotifyError(result.Error ?? "Could not create expense.");
            return;
        }

        ExpenseAmount = string.Empty;
        ExpenseDescription = string.Empty;
        await RefreshDashboardAsync();
        _notificationService.NotifySuccess("Expense recorded.");
    }

    [RelayCommand]
    private async Task BackupAsync()
    {
        if (!EnsurePermission("system.backup_restore"))
        {
            return;
        }

        var destination = string.IsNullOrWhiteSpace(BackupDirectory)
            ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            : BackupDirectory.Trim();

        try
        {
            var backupFile = await _backupService.BackupAsync(destination);
            _notificationService.NotifySuccess($"Backup created: {backupFile}");
        }
        catch (Exception ex)
        {
            _notificationService.NotifyError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task RestoreAsync()
    {
        if (!EnsurePermission("system.backup_restore"))
        {
            return;
        }

        var result = await _restoreService.RestoreAsync(RestoreFilePath.Trim());
        if (!result.Succeeded)
        {
            _notificationService.NotifyError(result.Error ?? "Restore failed.");
            return;
        }

        await LoadDataAsync();
        await RefreshDashboardAsync();
        _notificationService.NotifySuccess("Restore completed.");
    }

    [RelayCommand]
    private async Task SetFrenchAsync()
    {
        CurrentLanguage = LanguageCode.French;
        _localizationService.SetLanguage(LanguageCode.French);
        AppTitle = _localizationService.Translate("app.title");
        if (IsAuthenticated)
        {
            await _settingsService.SetAsync(new SaveSettingRequest("language", "fr"), CurrentUserId);
        }
    }

    [RelayCommand]
    private async Task SetArabicAsync()
    {
        CurrentLanguage = LanguageCode.Arabic;
        _localizationService.SetLanguage(LanguageCode.Arabic);
        AppTitle = _localizationService.Translate("app.title");
        if (IsAuthenticated)
        {
            await _settingsService.SetAsync(new SaveSettingRequest("language", "ar"), CurrentUserId);
        }
    }

    private bool EnsurePermission(string permission)
    {
        if (_auth is null)
        {
            _notificationService.NotifyWarning("Please log in first.");
            return false;
        }

        if (!_roleGuardService.HasPermission(_auth.Role, permission))
        {
            _notificationService.NotifyWarning("You are not allowed to perform this action.");
            return false;
        }

        return true;
    }

    private long CurrentUserId => _auth?.UserId ?? 0;

    private void RaiseLocalizedTextChanges()
    {
        AppTitle = _localizationService.Translate("app.title");
        OnPropertyChanged(nameof(LoginTitleText));
        OnPropertyChanged(nameof(LoginButtonText));
        OnPropertyChanged(nameof(UsernameText));
        OnPropertyChanged(nameof(PasswordText));
    }

    private static void ReplaceCollection<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source)
        {
            target.Add(item);
        }
    }
}
