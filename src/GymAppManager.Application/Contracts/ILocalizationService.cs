using GymAppManager.Domain.Enums;

namespace GymAppManager.Application.Contracts;

public interface ILocalizationService
{
    event EventHandler? LanguageChanged;

    LanguageCode CurrentLanguage { get; }
    void SetLanguage(LanguageCode languageCode);
    string Translate(string key);
}
