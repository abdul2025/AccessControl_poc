using AccessControl.Domain.Catalog;

namespace AccessControl.Application.Features.CardFormats.DTOs;

/// <param name="FacilityCode">Null = the facility code is not checked (1102 facility −1).</param>
public sealed record CardFormatDto(
    Guid Id,
    short Number,
    string Name,
    int? FacilityCode,
    int Offset,
    short Flags,
    WiegandLayout Layout,
    DateTimeOffset CreatedAtUtc,
    string? CreatedBy,
    DateTimeOffset? UpdatedAtUtc,
    string? UpdatedBy,
    byte[] RowVersion);

public sealed record CardFormatWriteDto(string Name, int? FacilityCode, int Offset, short Flags, WiegandLayout Layout);
