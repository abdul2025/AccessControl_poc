using AccessControl.Application.Common.Interfaces;
using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.DriverSettings;
using AccessControl.Application.Features.Locations.Ports;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Application.Features.Scps.Interfaces;
using AccessControl.Application.Features.Scps.Ports;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;
using ScpEntity = AccessControl.Domain.Entities.Scp;

namespace AccessControl.Application.Features.Scps;

public sealed class ScpService(
    IScpRepository repository,
    ILocationUsageLock locationUsageLock,
    DriverLimitCheck driverLimits,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IScpService
{
    public async Task<Result<PagedResponse<ScpListItemDto>>> ListAsync(
        ScpListFilter filter,
        PagedRequest request,
        CancellationToken cancellationToken) =>
        Result<PagedResponse<ScpListItemDto>>.Success(await repository.ListAsync(filter, request, cancellationToken));

    public async Task<Result<ScpDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var scp = await repository.GetByIdAsync(id, cancellationToken);
        if (scp is null)
        {
            return Result<ScpDto>.Failure(ScpErrors.NotFound, ScpErrors.NotFoundMessage);
        }

        // "Unpublished changes" = the draft would produce a different snapshot than the latest published one.
        if (scp.LatestVersion is { } latest
            && await repository.GetAggregateForReadAsync(id, cancellationToken) is { } aggregate)
        {
            var cardFormats = await repository.ListCardFormatsAsync(cancellationToken);
            var draftHash = ScpSnapshotBuilder.Hash(ScpSnapshotBuilder.Build(aggregate, latest.Version, cardFormats));
            scp = scp with { HasUnpublishedChanges = draftHash != latest.SnapshotHash };
        }

        scp = scp with { IsIdentityLocked = await repository.IsIdentityLockedAsync(id, scp.SerialNumber, cancellationToken) };
        return Result<ScpDto>.Success(scp);
    }

    public async Task<Result<ScpWorkspaceDto>> GetWorkspaceAsync(Guid id, CancellationToken cancellationToken)
    {
        var scp = await repository.GetByIdAsync(id, cancellationToken);
        var aggregate = scp is null ? null : await repository.GetAggregateForReadAsync(id, cancellationToken);
        if (scp is null || aggregate is null)
        {
            return Result<ScpWorkspaceDto>.Failure(ScpErrors.NotFound, ScpErrors.NotFoundMessage);
        }

        var draft = ScpSnapshotBuilder.Build(aggregate, (scp.PublishedVersion ?? 0) + 1, await repository.ListCardFormatsAsync(cancellationToken));
        var publishedJson = await repository.GetLatestSnapshotJsonAsync(id, cancellationToken);
        var published = publishedJson is null ? null : ScpSnapshotBuilder.FromJson(publishedJson);
        if (scp.LatestVersion is { } latest)
        {
            scp = scp with { HasUnpublishedChanges = ScpSnapshotBuilder.Hash(draft) != latest.SnapshotHash };
        }

        // Nothing published yet: there is no "before", every item is new.
        var changes = ScpDraftDiff.Compare(published, draft);
        var states = await repository.ListHardwareStatesAsync(id, cancellationToken);

        return Result<ScpWorkspaceDto>.Success(ScpWorkspaceBuilder.Build(scp, changes, states));
    }

    public Task<Result> SetEnclosureMonitoringAsync(Guid scpId, Guid sioId, bool monitored, byte[] rowVersion, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(scpId, rowVersion, scp =>
        {
            if (scp.SioPanels.FirstOrDefault(panel => panel.Id == sioId) is not { } panel)
            {
                return Result.Failure(ScpErrors.SioNotFound, "The SIO was not found on this controller.");
            }

            foreach (var input in panel.Inputs.Where(point => point.Dedicated != Domain.Enums.Scps.DedicatedInput.None))
            {
                var updated = scp.UpdateInput(input.Id, input.Name, input.Contact, input.Supervised, monitored);
                if (updated.IsFailure)
                {
                    return updated;
                }
            }

            return Result.Success();
        }, cancellationToken);

    public async Task<Result<int>> PublishAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken)
    {
        var scp = await repository.GetForUpdateAsync(id, cancellationToken);
        if (scp is null)
        {
            return Result<int>.Failure(ScpErrors.NotFound, ScpErrors.NotFoundMessage);
        }

        // Publishing an unchanged configuration is allowed on purpose: it is how a failed apply is retried.
        var version = scp.Publish();
        var snapshot = ScpSnapshotBuilder.Build(scp, version, await repository.ListCardFormatsAsync(cancellationToken));
        var configVersion = ScpConfigVersion.Create(
            scp.Id,
            version,
            ScpSnapshotBuilder.ToJson(snapshot),
            ScpSnapshotBuilder.Hash(snapshot),
            timeProvider.GetUtcNow(),
            currentUser.UserId);

        var saved = await repository.PublishAsync(scp, configVersion, rowVersion, cancellationToken);
        return saved.IsSuccess
            ? Result<int>.Success(version)
            : Result<int>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    public async Task<Result<ScpCommandListDto>> GetCommandsAsync(Guid id, int? version, CancellationToken cancellationToken)
    {
        var commands = await repository.GetCommandsAsync(id, version, cancellationToken);
        return commands is null
            ? Result<ScpCommandListDto>.Failure(ScpErrors.VersionNotFound, ScpErrors.VersionNotFoundMessage)
            : Result<ScpCommandListDto>.Success(commands);
    }

    public async Task<Result<IReadOnlyList<SiteOptionDto>>> ListSiteOptionsAsync(CancellationToken cancellationToken) =>
        Result<IReadOnlyList<SiteOptionDto>>.Success(await repository.ListSiteOptionsAsync(cancellationToken));

    public async Task<Result<IReadOnlyList<InstalledInOptionDto>>> ListInstalledInOptionsAsync(CancellationToken cancellationToken) =>
        Result<IReadOnlyList<InstalledInOptionDto>>.Success(await repository.ListInstalledInOptionsAsync(cancellationToken));

    public async Task<Result<IReadOnlyList<ScpLocationOptionDto>>> ListLocationOptionsAsync(Guid siteId, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<ScpLocationOptionDto>>.Success(await repository.ListLocationOptionsAsync(siteId, cancellationToken));

    public async Task<Result<short>> SuggestScpNumberAsync(int storedScpId, CancellationToken cancellationToken)
    {
        if (storedScpId is >= ScpEntity.MinScpNumber and <= ScpEntity.MaxScpNumber
            && !await repository.ScpNumberExistsAsync((short)storedScpId, excludeId: null, cancellationToken))
        {
            return Result<short>.Success((short)storedScpId);
        }

        return Result<short>.Success(await repository.GetNextFreeScpNumberAsync(cancellationToken) ?? ScpEntity.MinScpNumber);
    }

    public Task<Result<Guid>> CreateAsync(CreateScpDto dto, CancellationToken cancellationToken) =>
        locationUsageLock.RunAsync(() => CreateLockedAsync(dto, cancellationToken), cancellationToken);

    private async Task<Result<Guid>> CreateLockedAsync(CreateScpDto dto, CancellationToken cancellationToken)
    {
        // Identity comes from the controller's ID report, never from the posted form.
        if (await repository.GetAvailablePendingAsync(dto.PendingScpId, cancellationToken) is not { } controller)
        {
            return Result<Guid>.Failure(ScpErrors.PendingNotAvailable, ScpErrors.PendingNotAvailableMessage);
        }

        var created = ScpEntity.Create(
            dto.SiteId,
            dto.InstalledInId,
            dto.Name,
            dto.ScpNumber,
            ScpModel.X1100,   // the only model; an X1100C counts as one (open item 19)
            controller.ConnectionMode,
            controller.SerialNumber,
            controller.IpAddress,
            controller.Port,
            dto.Description,
            ScpAllocation.GmtOffsetSecondsFromUtcHours(dto.UtcOffsetHours),
            dto.PinDigits);

        if (created.IsFailure)
        {
            return Result<Guid>.Failure(created.ErrorCode!, created.ErrorMessage!);
        }

        var scp = created.Value!;
        var checkedRules = await CheckDatabaseRulesAsync(scp, excludeId: null, cancellationToken);
        if (checkedRules.IsFailure)
        {
            return Result<Guid>.Failure(checkedRules.ErrorCode!, checkedRules.ErrorMessage!);
        }

        var exceeded = await driverLimits.FindExceededLimitAsync(usage => AfterCreate(usage, scp.ConnectionMode), cancellationToken);
        if (exceeded is not null)
        {
            return Result<Guid>.Failure(ScpErrors.DriverLimitReached, ScpErrors.DriverLimitReachedMessage(exceeded));
        }

        var saved = await repository.AddAsync(scp, cancellationToken);

        return saved.IsSuccess
            ? Result<Guid>.Success(scp.Id)
            : Result<Guid>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    public Task<Result> UpdateAsync(Guid id, UpdateScpDto dto, CancellationToken cancellationToken) =>
        locationUsageLock.RunAsync(() => UpdateLockedAsync(id, dto, cancellationToken), cancellationToken);

    private async Task<Result> UpdateLockedAsync(Guid id, UpdateScpDto dto, CancellationToken cancellationToken)
    {
        var scp = await repository.GetForUpdateAsync(id, cancellationToken);
        if (scp is null)
        {
            return Result.Failure(ScpErrors.NotFound, ScpErrors.NotFoundMessage);
        }

        // Once the serial came from an available controller, or the Gateway matched it, serial and connection mode are
        // how the Gateway knows this physical controller; replacing the hardware is a separate, explicit action
        // (later), not a field edit.
        var serialChanges = dto.SerialNumber != scp.SerialNumber;
        if ((serialChanges || dto.ConnectionMode != scp.ConnectionMode)
            && await repository.IsIdentityLockedAsync(id, scp.SerialNumber, cancellationToken))
        {
            return serialChanges
                ? Result.Failure(ScpErrors.SerialLocked, ScpErrors.SerialLockedMessage)
                : Result.Failure(ScpErrors.ConnectionModeLocked, ScpErrors.ConnectionModeLockedMessage);
        }

        var becomesIpServer = scp.ConnectionMode != ConnectionMode.IpServer && dto.ConnectionMode == ConnectionMode.IpServer;

        var updated = scp.Update(
            dto.SiteId,
            dto.InstalledInId,
            dto.Name,
            dto.ScpNumber,
            dto.ConnectionMode,
            dto.SerialNumber,
            dto.IpAddress,
            dto.Port,
            dto.Description);

        if (updated.IsFailure)
        {
            return updated;
        }

        var checkedRules = await CheckDatabaseRulesAsync(scp, excludeId: id, cancellationToken);
        if (checkedRules.IsFailure)
        {
            return checkedRules;
        }

        // IP Client to IP Server needs a channel of its own; the other way round frees one. Other edits need no place.
        if (becomesIpServer)
        {
            var exceeded = await driverLimits.FindExceededLimitAsync(
                usage => usage with { IpClientRecords = usage.IpClientRecords - 1, IpServerRecords = usage.IpServerRecords + 1 },
                cancellationToken);
            if (exceeded is not null)
            {
                return Result.Failure(ScpErrors.DriverLimitReached, ScpErrors.DriverLimitReachedMessage(exceeded));
            }
        }

        return await repository.UpdateAsync(scp, dto.RowVersion, cancellationToken);
    }

    public async Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken)
    {
        var scp = await repository.GetForUpdateAsync(id, cancellationToken);
        if (scp is null)
        {
            return Result.Failure(ScpErrors.NotFound, ScpErrors.NotFoundMessage);
        }

        // Step 4 adds a confirmation rule for published controllers; nothing is published yet.
        return await repository.DeleteAsync(scp, rowVersion, cancellationToken);
    }

    public Task<Result> AddSioAsync(Guid scpId, AddSioDto dto, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(
            scpId,
            dto.RowVersion,
            scp => scp.AddSio(dto.Number, dto.Model, dto.Port, dto.Address, dto.Name, dto.InstalledInId),
            cancellationToken,
            scp => CheckInstalledInAsync(scp, dto.InstalledInId, cancellationToken));

    public Task<Result> UpdateSioAsync(Guid scpId, Guid sioId, UpdateSioDto dto, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(
            scpId,
            dto.RowVersion,
            scp => scp.UpdateSio(sioId, dto.Name, dto.InstalledInId),
            cancellationToken,
            scp => CheckInstalledInAsync(scp, dto.InstalledInId, cancellationToken));

    public Task<Result> RemoveSioAsync(Guid scpId, Guid sioId, byte[] rowVersion, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(scpId, rowVersion, scp => scp.RemoveSio(sioId), cancellationToken);

    public Task<Result> UpdateInputAsync(Guid scpId, Guid inputId, UpdateInputDto dto, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(
            scpId,
            dto.RowVersion,
            scp => scp.UpdateInput(inputId, dto.Name, dto.Contact, dto.Supervised, dto.Monitored),
            cancellationToken);

    public Task<Result> UpdateOutputAsync(Guid scpId, Guid outputId, UpdateOutputDto dto, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(scpId, dto.RowVersion, scp => scp.UpdateOutput(outputId, dto.Name, dto.PulseSeconds), cancellationToken);

    public Task<Result> AddReaderAsync(Guid scpId, ReaderWriteDto dto, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(
            scpId,
            dto.RowVersion,
            scp => scp.AddReader(dto.SioPanelId, dto.Number, dto.Name, dto.Model, dto.Interface, dto.OsdpAddress,
                dto.OsdpBaudRate, dto.SecureChannel, dto.HasKeypad, dto.Description),
            cancellationToken);

    public Task<Result> UpdateReaderAsync(Guid scpId, Guid readerId, ReaderWriteDto dto, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(
            scpId,
            dto.RowVersion,
            scp => scp.UpdateReader(readerId, dto.SioPanelId, dto.Number, dto.Name, dto.Model, dto.Interface,
                dto.OsdpAddress, dto.OsdpBaudRate, dto.SecureChannel, dto.HasKeypad, dto.Description),
            cancellationToken);

    public Task<Result> RemoveReaderAsync(Guid scpId, Guid readerId, byte[] rowVersion, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(scpId, rowVersion, scp => scp.RemoveReader(readerId), cancellationToken);

    public Task<Result> AddDoorAsync(Guid scpId, DoorWriteDto dto, CancellationToken cancellationToken) =>
        ChangeDoorAsync(
            scpId,
            doorId: null,
            dto,
            (scp, placement) => scp.AddDoor(dto.Number, dto.Name, dto.EntryReaderId, dto.ExitReaderId, dto.LockOutputId,
                dto.DoorContactInputId, dto.ExitButtonInputId, dto.StrikeMinSeconds, dto.StrikeMaxSeconds,
                dto.HeldOpenSeconds, dto.AccessMode, dto.ExitAccessMode, dto.Type, placement),
            cancellationToken);

    public Task<Result> UpdateDoorAsync(Guid scpId, Guid doorId, DoorWriteDto dto, CancellationToken cancellationToken) =>
        ChangeDoorAsync(
            scpId,
            doorId,
            dto,
            (scp, placement) => scp.UpdateDoor(doorId, dto.Number, dto.Name, dto.EntryReaderId, dto.ExitReaderId, dto.LockOutputId,
                dto.DoorContactInputId, dto.ExitButtonInputId, dto.StrikeMinSeconds, dto.StrikeMaxSeconds,
                dto.HeldOpenSeconds, dto.AccessMode, dto.ExitAccessMode, dto.Type, placement),
            cancellationToken);

    /// <summary>
    /// Both locations must be in the controller's site (spec §3.8 rule 4). The number into the location is kept while the
    /// access point leads to the same one, because it is part of the generated name.
    /// </summary>
    private Task<Result> ChangeDoorAsync(
        Guid scpId,
        Guid? doorId,
        DoorWriteDto dto,
        Func<ScpEntity, DoorPlacement, Result> change,
        CancellationToken cancellationToken)
    {
        short order = 0;

        return ChangeHardwareAsync(
            scpId,
            dto.RowVersion,
            scp => ThenWireDoorInputs(scp, dto, change(scp, new DoorPlacement(
                dto.LeadsToId, order, dto.FromId, dto.Purpose, dto.ExitMeaning, dto.CountsForAttendance))),
            cancellationToken,
            async scp =>
            {
                var options = await repository.ListLocationOptionsAsync(scp.SiteId, cancellationToken);
                if (options.FirstOrDefault(option => option.Id == dto.LeadsToId) is not { } leadsTo)
                {
                    return Result.Failure(ScpErrors.LeadsToNotInSite, ScpErrors.LocationNotInSiteMessage);
                }

                if (dto.FromId is { } fromId && options.All(option => option.Id != fromId))
                {
                    return Result.Failure(ScpErrors.FromNotInSite, ScpErrors.LocationNotInSiteMessage);
                }

                var current = scp.Doors.FirstOrDefault(door => door.Id == doorId);
                order = current?.LeadsToId == dto.LeadsToId && current.LeadsToOrder is { } kept ? kept : leadsTo.NextOrder;
                return Result.Success();
            });
    }

    /// <summary>After the door change succeeded: NC / NO and supervision onto the chosen inputs (one save, one row version).</summary>
    private static Result ThenWireDoorInputs(ScpEntity scp, DoorWriteDto dto, Result doorChange)
    {
        if (doorChange.IsFailure)
        {
            return doorChange;
        }

        foreach (var (inputId, wiring) in new[] { (dto.DoorContactInputId, dto.DoorContactWiring), (dto.ExitButtonInputId, dto.ExitButtonWiring) })
        {
            if (inputId is { } id && wiring is not null)
            {
                var wired = scp.SetInputWiring(id, wiring.Contact, wiring.Supervised);
                if (wired.IsFailure)
                {
                    return wired;
                }
            }
        }

        return Result.Success();
    }

    public Task<Result> RemoveDoorAsync(Guid scpId, Guid doorId, byte[] rowVersion, CancellationToken cancellationToken) =>
        ChangeHardwareAsync(scpId, rowVersion, scp => scp.RemoveDoor(doorId), cancellationToken);

    /// <summary>
    /// Load the whole controller aggregate, let the domain apply the change, then save against the row version the
    /// caller read — every hardware-layout change is concurrency-checked on the controller.
    /// </summary>
    /// <param name="databaseRules">Checks on the locations the change uses; they and the save then hold the location lock.</param>
    private Task<Result> ChangeHardwareAsync(
        Guid scpId,
        byte[] rowVersion,
        Func<ScpEntity, Result> change,
        CancellationToken cancellationToken,
        Func<ScpEntity, Task<Result>>? databaseRules = null) =>
        databaseRules is null
            ? LoadChangeAndSaveAsync(scpId, rowVersion, change, databaseRules, cancellationToken)
            : locationUsageLock.RunAsync(
                () => LoadChangeAndSaveAsync(scpId, rowVersion, change, databaseRules, cancellationToken),
                cancellationToken);

    private async Task<Result> LoadChangeAndSaveAsync(
        Guid scpId,
        byte[] rowVersion,
        Func<ScpEntity, Result> change,
        Func<ScpEntity, Task<Result>>? databaseRules,
        CancellationToken cancellationToken)
    {
        var scp = await repository.GetForUpdateAsync(scpId, cancellationToken);
        if (scp is null)
        {
            return Result.Failure(ScpErrors.NotFound, ScpErrors.NotFoundMessage);
        }

        if (databaseRules is not null)
        {
            var allowed = await databaseRules(scp);
            if (allowed.IsFailure)
            {
                return allowed;
            }
        }

        var changed = change(scp);
        if (changed.IsFailure)
        {
            return changed;
        }

        return await repository.UpdateAsync(scp, rowVersion, cancellationToken);
    }

    /// <summary>A controller or board is installed in a location of the controller's own site, or nowhere recorded.</summary>
    private async Task<Result> CheckInstalledInAsync(ScpEntity scp, Guid? installedInId, CancellationToken cancellationToken) =>
        installedInId is { } locationId && !await repository.IsLocationInSiteAsync(locationId, scp.SiteId, cancellationToken)
            ? Result.Failure(ScpErrors.InstalledInNotInSite, ScpErrors.InstalledInNotInSiteMessage)
            : Result.Success();

    /// <summary>
    /// Rules that need the database. Friendly early checks; the filtered unique indexes are the real guarantee.
    /// </summary>
    private async Task<Result> CheckDatabaseRulesAsync(ScpEntity scp, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (!await repository.SiteExistsAsync(scp.SiteId, cancellationToken))
        {
            return Result.Failure(ScpErrors.SiteNotFound, ScpErrors.SiteNotFoundMessage);
        }

        var installedIn = await CheckInstalledInAsync(scp, scp.InstalledInId, cancellationToken);
        if (installedIn.IsFailure)
        {
            return installedIn;
        }

        if (await repository.ScpNumberExistsAsync(scp.ScpNumber, excludeId, cancellationToken))
        {
            return Result.Failure(ScpErrors.DuplicateNumber, ScpErrors.DuplicateNumberMessage);
        }

        if (scp.SerialNumber is { } serialNumber
            && await repository.SerialNumberExistsAsync(serialNumber, excludeId, cancellationToken))
        {
            return Result.Failure(ScpErrors.DuplicateSerial, ScpErrors.DuplicateSerialMessage);
        }

        if (await repository.NameExistsInSiteAsync(scp.SiteId, scp.Name, excludeId, cancellationToken))
        {
            return Result.Failure(ScpErrors.DuplicateName, ScpErrors.DuplicateNameMessage);
        }

        return Result.Success();
    }

    /// <summary>
    /// A record is always created from an available controller. An IP Client one was counted as pending and only moves to
    /// the records; an IP Server one was disconnected after its ID report, so it needs a new place.
    /// </summary>
    private static DriverUsage AfterCreate(DriverUsage usage, ConnectionMode mode) =>
        mode == ConnectionMode.IpServer
            ? usage with { IpServerRecords = usage.IpServerRecords + 1 }
            : usage with { IpClientRecords = usage.IpClientRecords + 1, IpClientPending = Math.Max(0, usage.IpClientPending - 1) };
}
