using FilterHub.Application.Abstractions;
using FilterHub.Domain.Entities;
using FluentValidation;

namespace FilterHub.Application.Settings;

/// <summary>The store's settings. WhatsAppNumber is in international format, digits only.</summary>
public sealed record SettingsDto(string? WhatsAppNumber);

public sealed record UpdateSettingsRequest(string WhatsAppNumber);

public sealed class UpdateSettingsRequestValidator : AbstractValidator<UpdateSettingsRequest>
{
    public UpdateSettingsRequestValidator() =>
        RuleFor(x => x.WhatsAppNumber).NotEmpty()
            .Matches("^[1-9][0-9]{7,14}$").WithMessage("Use the international number with digits only, for example 12025550123.");
}

public interface ISettingRepository
{
    Task<string?> GetAsync(string key, CancellationToken ct);

    /// <summary>Adds or changes the setting; the caller saves.</summary>
    Task SetAsync(string key, string value, CancellationToken ct);
}

public interface ISettingsService
{
    Task<SettingsDto> GetAsync(CancellationToken ct);
    Task<SettingsDto> UpdateAsync(UpdateSettingsRequest request, CancellationToken ct);
}

public sealed class SettingsService(ISettingRepository settings, IUnitOfWork unitOfWork) : ISettingsService
{
    public async Task<SettingsDto> GetAsync(CancellationToken ct) => new(await settings.GetAsync(Setting.WhatsAppNumber, ct));

    public async Task<SettingsDto> UpdateAsync(UpdateSettingsRequest request, CancellationToken ct)
    {
        await settings.SetAsync(Setting.WhatsAppNumber, request.WhatsAppNumber, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return new SettingsDto(request.WhatsAppNumber);
    }
}
