using AccessControl.Application.Features.Locations.Ports;
using AccessControl.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.Locations;

/// <summary>A SQL Server application lock, held until the surrounding transaction ends. It blocks no readers.</summary>
internal sealed class LocationUsageLock(AccessControlDbContext dbContext) : ILocationUsageLock
{
    private const string AcquireSql =
        """
        DECLARE @granted int;
        EXEC @granted = sp_getapplock @Resource = N'AccessControl.Locations', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000;
        IF @granted < 0 THROW 50001, N'The location lock was not granted in time.', 1;
        """;

    public Task<Result> RunAsync(Func<Task<Result>> work, CancellationToken cancellationToken) =>
        RunAsync(work, result => result.IsSuccess, cancellationToken);

    public Task<Result<T>> RunAsync<T>(Func<Task<Result<T>>> work, CancellationToken cancellationToken) =>
        RunAsync(work, result => result.IsSuccess, cancellationToken);

    private async Task<TResult> RunAsync<TResult>(
        Func<Task<TResult>> work,
        Func<TResult, bool> succeeded,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync(AcquireSql, cancellationToken);

        var result = await work();
        if (succeeded(result))
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return result;   // not committed = rolled back when the transaction is disposed
    }
}
