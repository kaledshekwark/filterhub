using FilterHub.Application.Settings;
using FilterHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FilterHub.Infrastructure.Persistence.Repositories;

public class SettingRepository(AppDbContext db) : ISettingRepository
{
    public Task<string?> GetAsync(string key, CancellationToken ct) =>
        db.Settings.Where(s => s.Key == key).Select(s => (string?)s.Value).FirstOrDefaultAsync(ct);

    public async Task SetAsync(string key, string value, CancellationToken ct)
    {
        var setting = await db.Settings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (setting is null)
        {
            db.Settings.Add(new Setting { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
        }
    }
}
