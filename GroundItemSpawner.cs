using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using ModernUO.Serialization;
using Server.Engines.Spawners;
using Server.Json;

namespace Server.QuestGivers;

/// <summary>
/// A spawner of things to pick up that never puts two of them on one tile: they look alike, so a player would see only the
/// upper one.
/// </summary>
[SerializationGenerator(0)]
public partial class GroundItemSpawner : Spawner
{
    private const int MaxTries = 50;

    [Constructible(AccessLevel.Developer)]
    public GroundItemSpawner()
    {
    }

    public override string DefaultName => "Ground Item Spawner";

    public override Point3D GetSpawnPosition(ISpawnable spawned, Map map)
    {
        var p = base.GetSpawnPosition(spawned, map);

        // When the area is full the last one tried has to do: a missing item is worse than a covered one.
        for (var i = 1; i < MaxTries && HoldsOneOfOurs(p, spawned, map); i++)
        {
            p = base.GetSpawnPosition(spawned, map);
        }

        return p;
    }

    private bool HoldsOneOfOurs(Point3D p, ISpawnable spawned, Map map)
    {
        foreach (var other in Spawned.Keys)
        {
            if (other != spawned && other is Item { Deleted: false, Parent: null } item && item.Map == map &&
                item.X == p.X && item.Y == p.Y)
            {
                return true;
            }
        }

        return false;
    }

    public override SpawnerDto ToDto()
    {
        var homeRange = DtoHomeRange;
        return new GroundItemSpawnerDto
        {
            Guid = Guid,
            Name = DtoName,
            Location = Location,
            Map = Map,
            Count = Count,
            MinDelay = MinDelay,
            MaxDelay = MaxDelay,
            Team = Team,
            WalkingRange = DtoWalkingRange,
            Entries = [..Entries],
            SpawnLocationIsHome = SpawnLocationIsHome,
            Group = Group,
            SpawnPositionMode = DtoSpawnPositionMode,
            MaxSpawnAttempts = DtoMaxSpawnAttempts,
            HomeRange = homeRange,
            SpawnBounds = homeRange >= 0 ? default : SpawnBounds
        };
    }
}

[JsonDiscoverableType("GroundItemSpawner")]
public sealed record GroundItemSpawnerDto : SpawnerDto
{
    [JsonPropertyName("spawnBounds")]
    [JsonPropertyOrder(8)]
    public Rectangle3D SpawnBounds { get; init; }

    [JsonPropertyName("entries")]
    [JsonPropertyOrder(10)]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<SpawnerEntry> Entries { get; init; }

    [JsonIgnore]
    public override IReadOnlyList<SpawnerEntry> EntryView => Entries;

    protected override BaseSpawner CreateEmpty() => new GroundItemSpawner();

    public override BaseSpawner ToSpawner()
    {
        var spawner = (GroundItemSpawner)base.ToSpawner();

        if (SpawnBounds != default)
        {
            spawner.SpawnBounds = SpawnBounds;
        }

        return spawner;
    }
}
