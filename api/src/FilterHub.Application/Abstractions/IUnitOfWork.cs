namespace FilterHub.Application.Abstractions;

/// <summary>Commits every change tracked during the request in one database transaction.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>
    /// Runs work that needs several statements in one transaction: all of it commits, or none of it.
    /// The work may run again after a transient database error, so it must not have effects outside the database.
    /// </summary>
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct);
}
