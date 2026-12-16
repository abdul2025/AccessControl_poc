using AccessControl.Application.Features.Locations.DTOs;
using AccessControl.Domain.Enums.Locations;
using LocationEntity = AccessControl.Domain.Entities.Location;

namespace AccessControl.Application.Features.Locations;

/// <summary>A location as stored, without its position in the tree.</summary>
public sealed record LocationNode(Guid Id, Guid? ParentId, LocationLevel Level, string Code, string Name, string? SecurityLevelName);

/// <summary>Paths, order and inherited security levels, worked out from the flat locations of one or more sites.</summary>
public sealed class LocationTree
{
    private readonly Dictionary<Guid, LocationNode> _nodes;
    private readonly ILookup<Guid?, LocationNode> _children;

    public LocationTree(IReadOnlyCollection<LocationNode> nodes)
    {
        _nodes = nodes.ToDictionary(node => node.Id);
        _children = nodes.ToLookup(node => node.ParentId);
    }

    public LocationNode this[Guid id] => _nodes[id];

    /// <summary>From the site down to the direct parent.</summary>
    public IReadOnlyList<LocationNode> AncestorsOf(LocationNode node)
    {
        var ancestors = new List<LocationNode>();
        for (var parent = ParentOf(node); parent is not null; parent = ParentOf(parent))
        {
            ancestors.Insert(0, parent);
        }

        return ancestors;
    }

    /// <summary>Codes from the site down to this location, e.g. "HQ / A / GF".</summary>
    public string PathOf(Guid id) => string.Join(" / ", CodesOf(id));

    /// <summary>Codes from the site down to this location.</summary>
    public IEnumerable<string> CodesOf(Guid id) => AncestorsOf(_nodes[id]).Append(_nodes[id]).Select(node => node.Code);

    /// <summary>Path and name, e.g. "HQ / B1 — Building One".</summary>
    public string LabelOf(Guid id) => $"{PathOf(id)} — {_nodes[id].Name}";

    public IEnumerable<LocationNode> Nodes => _nodes.Values;

    public IEnumerable<LocationNode> DirectlyInside(Guid id) => _children[id];

    /// <summary>Its own level, or the area's for a room that has none.</summary>
    public string? SecurityLevelNameOf(LocationNode node) => node.SecurityLevelName
        ?? (ParentOf(node) is { } parent && LocationEntity.CanInheritSecurityLevel(node.Level, parent.Level)
            ? parent.SecurityLevelName
            : null);

    public IReadOnlyList<LocationLevel> AllowedInside(LocationNode node) =>
        LocationEntity.AllowedInside(node.Level, parentIsSubArea: ParentOf(node) is { Level: LocationLevel.Area });

    /// <summary>Everything below a location, depth first, siblings by code.</summary>
    public IReadOnlyList<LocationTreeItemDto> Inside(Guid id)
    {
        var items = new List<LocationTreeItemDto>();
        AddChildren(items, id, depth: 0);
        return items;
    }

    private void AddChildren(List<LocationTreeItemDto> items, Guid parentId, int depth)
    {
        foreach (var node in _children[parentId].OrderBy(node => node.Code, StringComparer.Ordinal))
        {
            var securityLevel = SecurityLevelNameOf(node);
            items.Add(new LocationTreeItemDto(
                node.Id,
                depth,
                node.Level,
                node.Code,
                node.Name,
                securityLevel,
                InheritsSecurityLevel: node.SecurityLevelName is null && securityLevel is not null,
                AllowedInside(node)));
            AddChildren(items, node.Id, depth + 1);
        }
    }

    private LocationNode? ParentOf(LocationNode node) =>
        node.ParentId is { } parentId ? _nodes.GetValueOrDefault(parentId) : null;
}
