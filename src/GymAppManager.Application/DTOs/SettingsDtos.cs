namespace GymAppManager.Application.DTOs;

public sealed record SettingDto(string Key, string Value);

public sealed record SaveSettingRequest(string Key, string Value);
