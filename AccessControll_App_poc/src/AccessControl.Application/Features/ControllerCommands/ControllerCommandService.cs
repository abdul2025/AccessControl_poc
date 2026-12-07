using AccessControl.Application.Common.Interfaces;
using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Application.Features.ControllerCommands.Interfaces;
using AccessControl.Application.Features.ControllerCommands.Ports;
using AccessControl.Application.Features.Scps;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.ControllerCommands;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.ControllerCommands;

public sealed class ControllerCommandService(
    IControllerCommandRepository repository,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IControllerCommandService
{
    private const int RecentCount = 10;
    private const string FormatKeyPrefix = "F:";
    private const string PresetKeyPrefix = "P:";

    private static readonly ControllerCommandKind[] ReaderLinkingKinds =
        [ControllerCommandKind.StartReaderLinking, ControllerCommandKind.AbortReaderLinking];

    private static readonly ControllerCommandKind[] SimulatedReadKinds =
        [ControllerCommandKind.SimulateCardReadRaw, ControllerCommandKind.SimulateCardRead];

    public async Task<Result> RequestReaderLinkingAsync(Guid scpId, Guid readerId, bool start, CancellationToken cancellationToken)
    {
        if (await repository.FindReaderLinkTargetAsync(scpId, readerId, cancellationToken) is not { } target)
        {
            return Result.Failure(ControllerCommandErrors.NotFound, ControllerCommandErrors.NotFoundMessage);
        }

        if (target.Interface != ReaderInterface.Osdp || !target.SecureChannel)
        {
            return Invalid("Only an OSDP reader with Secure Channel is linked. Turn Secure Channel on for this reader and publish first.");
        }

        if (target.AcrNumber is not { } acrNumber)
        {
            return Invalid("Linking runs on the access point that reads this reader. Add the reader to an access point and publish first.");
        }

        if (target.PublishedVersion is null)
        {
            return Invalid("Publish the configuration first: the controller must know the reader and its access point before it can link it.");
        }

        if (await repository.HasOpenCommandAsync(scpId, acrNumber, cancellationToken))
        {
            return Result.Failure(ControllerCommandErrors.AlreadyOpen, ControllerCommandErrors.AlreadyOpenMessage);
        }

        repository.Add(ControllerCommand.Request(
            scpId,
            start ? ControllerCommandKind.StartReaderLinking : ControllerCommandKind.AbortReaderLinking,
            acrNumber,
            target.ReaderName,
            timeProvider.GetUtcNow(),
            currentUser.UserId));
        await repository.SaveAsync(cancellationToken);
        return Result.Success();
    }

    public Task<IReadOnlyList<ControllerCommandDto>> ListRecentReaderLinkingAsync(Guid scpId, CancellationToken cancellationToken) =>
        repository.ListRecentAsync(scpId, ReaderLinkingKinds, RecentCount, cancellationToken);

    public async Task<Result<SimulationOptionsDto>> GetSimulationOptionsAsync(Guid scpId, CancellationToken cancellationToken)
    {
        if (await repository.FindSimulationTargetAsync(scpId, cancellationToken) is not { } target)
        {
            return Result<SimulationOptionsDto>.Failure(ControllerCommandErrors.NotFound, ControllerCommandErrors.ScpNotFoundMessage);
        }

        return Result<SimulationOptionsDto>.Success(BuildOptions(scpId, target, Applied(target)));
    }

    public async Task<Result<string>> RequestSimulatedCardReadAsync(Guid scpId, SimulateCardReadDto request, CancellationToken cancellationToken)
    {
        if (await repository.FindSimulationTargetAsync(scpId, cancellationToken) is not { } target)
        {
            return Result<string>.Failure(ControllerCommandErrors.NotFound, ControllerCommandErrors.ScpNotFoundMessage);
        }

        if (!target.IsOnline)
        {
            return InvalidText("The controller is offline. A simulated read is sent only to a controller that is connected and accepted.");
        }

        if (Applied(target) is not { } snapshot)
        {
            return InvalidText("Nothing is applied on this controller yet. Publish it and wait until it is In sync: the controller must know the access point.");
        }

        var options = BuildOptions(scpId, target, snapshot);
        if (options.AccessPoints.FirstOrDefault(point => point.AcrNumber == request.AcrNumber) is not { } accessPoint)
        {
            return InvalidText($"Access point {request.AcrNumber} is not in the configuration applied on the controller (v{target.AppliedVersion}). Publish it first.");
        }

        var card = BuildCard(request, snapshot);
        if (card.IsFailure)
        {
            return Result<string>.Failure(card.ErrorCode!, card.ErrorMessage!);
        }

        if (await repository.HasOpenCommandAsync(scpId, request.AcrNumber, cancellationToken))
        {
            return Result<string>.Failure(ControllerCommandErrors.AlreadyOpen, ControllerCommandErrors.AccessPointBusyMessage);
        }

        repository.Add(ControllerCommand.RequestSimulatedCardRead(
            scpId,
            request.AcrNumber,
            accessPoint.Name,
            card.Value!,
            timeProvider.GetUtcNow(),
            currentUser.UserId));
        await repository.SaveAsync(cancellationToken);
        return Result<string>.Success($"{(card.Value!.IsRaw ? "342" : "331")} at {accessPoint.Name}: {card.Value.Describe()}");
    }

    public Task<IReadOnlyList<ControllerCommandDto>> ListRecentSimulatedReadsAsync(Guid scpId, CancellationToken cancellationToken) =>
        repository.ListRecentAsync(scpId, SimulatedReadKinds, RecentCount, cancellationToken);

    private static ScpConfigurationSnapshot? Applied(SimulationTargetDto target) =>
        target.AppliedSnapshotJson is { } json ? ScpSnapshotBuilder.FromJson(json) : null;

    private static SimulationOptionsDto BuildOptions(Guid scpId, SimulationTargetDto target, ScpConfigurationSnapshot? snapshot)
    {
        var accessPoints = new List<SimulationAccessPointDto>();
        var layouts = new List<SimulationLayoutDto>();
        if (snapshot is not null)
        {
            foreach (var door in snapshot.Doors.OrderBy(door => door.Number))
            {
                accessPoints.Add(new SimulationAccessPointDto(door.Number, door.Name));
                if (door.ExitAcrNumber is { } exitAcr && door.ExitReader is not null)
                {
                    accessPoints.Add(new SimulationAccessPointDto(exitAcr, $"{door.Name} (exit reader)"));
                }
            }

            foreach (var format in snapshot.EffectiveCardFormats.OrderBy(format => format.Number))
            {
                layouts.Add(new SimulationLayoutDto(
                    FormatKeyPrefix + format.Number,
                    $"Format {format.Number} · {format.Name}",
                    format.FacilityLength > 0,
                    format.Number,
                    format.FacilityCode >= 0 && format.FacilityLength > 0 ? format.FacilityCode : null));
            }
        }

        // HID's presets that are not already a format on the controller: useful before any format is published (3:1).
        foreach (var preset in CardFormatPresets.All.Where(preset =>
                     snapshot is null || !snapshot.EffectiveCardFormats.Any(format => Layout(format) == preset.Layout && format.Flags == preset.Flags)))
        {
            layouts.Add(new SimulationLayoutDto(PresetKeyPrefix + preset.Key, preset.Name, preset.HasFacilityCode, FormatNumber: null, DefaultFacilityCode: null));
        }

        return new SimulationOptionsDto(scpId, target.ScpName, target.ScpNumber, target.IsOnline, target.AppliedVersion, accessPoints, layouts);
    }

    private static Result<SimulatedCard> BuildCard(SimulateCardReadDto request, ScpConfigurationSnapshot snapshot)
    {
        switch (request.Input)
        {
            case SimulatedReadInput.Layout:
            {
                if (request.CardNumber is not { } cardNumber)
                {
                    return InvalidCard("Enter the card number.");
                }

                (WiegandLayout Layout, short Flags)? layout = request.LayoutKey switch
                {
                    { } key when key.StartsWith(FormatKeyPrefix, StringComparison.Ordinal)
                        && short.TryParse(key[FormatKeyPrefix.Length..], out var number)
                        && snapshot.EffectiveCardFormats.FirstOrDefault(format => format.Number == number) is { } format
                        => (Layout(format), format.Flags),
                    { } key when key.StartsWith(PresetKeyPrefix, StringComparison.Ordinal)
                        && CardFormatPresets.Find(key[PresetKeyPrefix.Length..]) is { } preset
                        => (preset.Layout, preset.Flags),
                    _ => null,
                };
                if (layout is not { } chosen)
                {
                    return InvalidCard("Choose a card layout.");
                }

                var error = WiegandEncoder.TryEncode(chosen.Layout, chosen.Flags, request.FacilityCode, cardNumber, issueCode: null, out var bits);
                return error is null
                    ? SimulatedCard.Raw(chosen.Layout.Bits, WiegandEncoder.ToHex(bits))
                    : InvalidCard(error);
            }

            case SimulatedReadInput.CustomBits:
                return request.BitCount is { } bitCount
                    ? SimulatedCard.Raw(bitCount, request.RawHex)
                    : InvalidCard("Enter the number of bits.");

            case SimulatedReadInput.DecodedCard:
            {
                if (request.FormatNumber is not { } formatNumber
                    || snapshot.EffectiveCardFormats.FirstOrDefault(format => format.Number == formatNumber) is not { } format)
                {
                    return InvalidCard("Choose a card format the controller has (publish card formats first).");
                }

                if (request.CardNumber is not { } cardNumber)
                {
                    return InvalidCard("Enter the card number.");
                }

                var facilityCode = request.FacilityCode ?? (format.FacilityCode >= 0 ? format.FacilityCode : 0);
                return SimulatedCard.Decoded(formatNumber, facilityCode, cardNumber, issueCode: 0);
            }

            default:
                return InvalidCard("Choose how to describe the card.");
        }
    }

    private static WiegandLayout Layout(SnapshotCardFormat format) => new(
        format.Bits,
        format.EvenParityLength,
        format.EvenParityStart,
        format.OddParityLength,
        format.OddParityStart,
        format.FacilityLength,
        format.FacilityStart,
        format.CardNumberLength,
        format.CardNumberStart,
        format.IssueCodeLength,
        format.IssueCodeStart);

    private static Result Invalid(string message) => Result.Failure(ControllerCommandErrors.Validation, message);

    private static Result<string> InvalidText(string message) => Result<string>.Failure(ControllerCommandErrors.Validation, message);

    private static Result<SimulatedCard> InvalidCard(string message) => Result<SimulatedCard>.Failure(ControllerCommandErrors.Validation, message);
}
