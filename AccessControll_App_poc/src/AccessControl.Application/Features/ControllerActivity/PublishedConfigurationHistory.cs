using System.Text.Json;
using AccessControl.Application.Features.ControllerActivity.DTOs;
using AccessControl.Application.Features.Scps;
using AccessControl.Application.Features.Scps.DTOs;

namespace AccessControl.Application.Features.ControllerActivity;

/// <summary>
/// Reads an event back through the configuration of its time: the newest version published when it was received. The
/// controller may still have been running the one before if that version had not been applied yet.
/// </summary>
public sealed class PublishedConfigurationHistory(IEnumerable<PublishedSnapshotDto> versions)
{
    private readonly Dictionary<Guid, List<PublishedSnapshotDto>> _versions = versions
        .GroupBy(version => version.ScpId)
        .ToDictionary(group => group.Key, group => group.OrderByDescending(version => version.Version).ToList());
    private readonly Dictionary<(Guid ScpId, int Version), ScpConfigurationSnapshot?> _parsed = [];

    /// <summary>Controllers with at least one version.</summary>
    public IReadOnlyCollection<Guid> ScpIds => _versions.Keys;

    /// <summary>Empty when nothing was published yet, or when the snapshot no longer parses.</summary>
    public ScpConfigurationSnapshot? At(Guid scpId, DateTimeOffset receivedAtUtc, out int version)
    {
        version = 0;
        if (!_versions.TryGetValue(scpId, out var candidates)
            || candidates.FirstOrDefault(candidate => candidate.PublishedAtUtc <= receivedAtUtc) is not { } published)
        {
            return null;
        }

        version = published.Version;
        return Parse(published);
    }

    /// <summary>Parsed once per version; a snapshot that no longer parses only loses the names, never the page.</summary>
    private ScpConfigurationSnapshot? Parse(PublishedSnapshotDto version)
    {
        var key = (version.ScpId, version.Version);
        if (!_parsed.TryGetValue(key, out var snapshot))
        {
            try
            {
                snapshot = ScpSnapshotBuilder.FromJson(version.SnapshotJson);
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException or NotSupportedException)
            {
                snapshot = null;
            }

            _parsed[key] = snapshot;
        }

        return snapshot;
    }
}
