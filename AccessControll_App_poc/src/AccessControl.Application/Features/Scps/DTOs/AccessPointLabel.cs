namespace AccessControl.Application.Features.Scps.DTOs;

/// <summary>How one side of an access point is named: the name users gave it and the generated one ("SANS-HQ-B1-IN").</summary>
public sealed record AccessPointLabel(string Name, string Code, bool IsExit);
