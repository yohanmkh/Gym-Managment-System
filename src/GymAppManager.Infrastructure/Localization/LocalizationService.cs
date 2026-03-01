using GymAppManager.Application.Contracts;
using GymAppManager.Domain.Enums;

namespace GymAppManager.Infrastructure.Localization;

public sealed class LocalizationService : ILocalizationService
{
    private readonly IReadOnlyDictionary<LanguageCode, IReadOnlyDictionary<string, string>> _resources;

    public LocalizationService()
    {
        _resources = new Dictionary<LanguageCode, IReadOnlyDictionary<string, string>>
        {
            [LanguageCode.French] = new Dictionary<string, string>
            {
                ["app.title"] = "GymAppManager",
                ["login.title"] = "Connexion",
                ["login.username"] = "Nom d'utilisateur",
                ["login.password"] = "Mot de passe",
                ["login.button"] = "Se connecter",
                ["dashboard.title"] = "Tableau de bord",
                ["common.logout"] = "Déconnexion",
                ["common.save"] = "Enregistrer",
                ["common.error"] = "Erreur",
                ["common.success"] = "Succès"
            },
            [LanguageCode.Arabic] = new Dictionary<string, string>
            {
                ["app.title"] = "مدير القاعة الرياضية",
                ["login.title"] = "تسجيل الدخول",
                ["login.username"] = "اسم المستخدم",
                ["login.password"] = "كلمة المرور",
                ["login.button"] = "دخول",
                ["dashboard.title"] = "لوحة التحكم",
                ["common.logout"] = "تسجيل الخروج",
                ["common.save"] = "حفظ",
                ["common.error"] = "خطأ",
                ["common.success"] = "نجاح"
            }
        };
    }

    public event EventHandler? LanguageChanged;

    public LanguageCode CurrentLanguage { get; private set; } = LanguageCode.French;

    public void SetLanguage(LanguageCode languageCode)
    {
        if (CurrentLanguage == languageCode)
        {
            return;
        }

        CurrentLanguage = languageCode;
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string Translate(string key)
    {
        if (_resources.TryGetValue(CurrentLanguage, out var languageValues) &&
            languageValues.TryGetValue(key, out var value))
        {
            return value;
        }

        if (_resources.TryGetValue(LanguageCode.French, out var frenchValues) &&
            frenchValues.TryGetValue(key, out var fallback))
        {
            return fallback;
        }

        return key;
    }
}
