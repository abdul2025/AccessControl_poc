using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Application.Features.ScpProvisioning.Interfaces;
using AccessControl.Application.Features.Scps;
using AccessControl.Infrastructure.Aero.Configuration;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Compiles every newly published version into its SDK command list (docs/plans/step-4-publish-and-provisioning.md
/// step 10). Runs every few seconds in a fresh scope; it needs no controller connection, so the Commands page fills
/// as soon as the Gateway runs.
/// </summary>
/// <remarks>
/// A version that fails to compile is recorded with its error and not retried while this process runs (the same
/// snapshot would fail again). A Gateway restart — e.g. after a compiler fix — tries it once more.
/// </remarks>
internal sealed partial class ConfigurationCompileService(
    IServiceScopeFactory scopeFactory,
    ILogger<ConfigurationCompileService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    private const int BatchSize = 20;

    private readonly HashSet<Guid> _failedVersionIds = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await CompilePendingAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // E.g. the database is unreachable: log and try again on the next tick instead of stopping the host.
                LogCycleFailed(logger, exception);
            }
        }
        while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    private async Task CompilePendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var provisioning = scope.ServiceProvider.GetRequiredService<IScpProvisioningService>();

        var versions = await provisioning.ListUncompiledVersionsAsync(_failedVersionIds, BatchSize, cancellationToken);
        foreach (var version in versions)
        {
            await CompileAsync(provisioning, version, cancellationToken);
        }
    }

    private async Task CompileAsync(IScpProvisioningService provisioning, UncompiledVersionDto version, CancellationToken cancellationToken)
    {
        CompiledConfiguration compiled;
        try
        {
            compiled = ScpConfigurationCompiler.Compile(
                ScpSnapshotBuilder.FromJson(version.SnapshotJson),
                version.EarlierSnapshotsJson.Select(ScpSnapshotBuilder.FromJson).ToList());
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _failedVersionIds.Add(version.VersionId);
            LogCompileFailed(logger, version.ScpNumber, version.Version, exception);
            await provisioning.SaveCompileErrorAsync(version.VersionId, exception.Message, cancellationToken);
            return;
        }

        var commands = compiled.Commands
            .Select(command => new CompiledCommandDto(command.Phase, (short)command.Command, command.Target, command.Text))
            .ToList();
        var saved = await provisioning.SaveCompiledCommandsAsync(version.VersionId, commands, compiled.CommandHash, cancellationToken);
        if (saved.IsFailure)
        {
            _failedVersionIds.Add(version.VersionId);
            LogSaveFailed(logger, version.ScpNumber, version.Version, saved.ErrorMessage!);
            return;
        }

        LogCompiled(logger, version.ScpNumber, version.Version, compiled.Configuration.Count(), commands.Count, compiled.CommandHash);
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;  // host is stopping
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {ScpNumber} v{Version}: compiled {ConfigurationCount} configuration commands ({TotalCount} in the full sequence), hash {CommandHash}.")]
    private static partial void LogCompiled(ILogger logger, short scpNumber, int version, int configurationCount, int totalCount, string commandHash);

    [LoggerMessage(Level = LogLevel.Error, Message = "SCP {ScpNumber} v{Version}: the configuration could not be compiled; not retried until the Gateway restarts.")]
    private static partial void LogCompileFailed(ILogger logger, short scpNumber, int version, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {ScpNumber} v{Version}: the compiled command list was not saved: {Reason}")]
    private static partial void LogSaveFailed(ILogger logger, short scpNumber, int version, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Compile cycle failed; retrying in a few seconds.")]
    private static partial void LogCycleFailed(ILogger logger, Exception exception);
}
