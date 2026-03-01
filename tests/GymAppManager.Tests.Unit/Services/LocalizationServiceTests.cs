using FluentAssertions;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure.Localization;

namespace GymAppManager.Tests.Unit.Services;

public sealed class LocalizationServiceTests
{
    [Fact]
    public void Should_Translate_To_Arabic_When_Language_Changes()
    {
        var service = new LocalizationService();

        service.SetLanguage(LanguageCode.Arabic);

        service.Translate("login.title").Should().Be("تسجيل الدخول");
    }
}
