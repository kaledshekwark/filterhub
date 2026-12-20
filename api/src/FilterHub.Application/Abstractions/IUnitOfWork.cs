namespace FilterHub.Application.Abstractions;

/// <summary>Commits every change tracked during the request in one database transaction.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct);
}
