using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server.Engines.MLQuests;
using Server.Engines.MLQuests.Definitions;
using Server.Engines.MLQuests.Objectives;
using Server.Engines.Spawners;
using Server.Items;
using Server.Json;
using Server.Mobiles;
using Server.QuestGivers;
using Xunit;
using Command = Server.QuestGivers.QuestGivers;

namespace Server.Tests.QuestGivers;

/// <summary>What the three QuestGivers.json files and the list of residents hold. Needs no patch, but ModernUO's own spawner files.</summary>
[Collection("Sequential UOContent Tests")]
public class QuestGiversDataTests
{
    private static readonly List<SpawnerDto> _ours = Command.FacetsWithData.SelectMany(Command.Load).ToList();

    private static readonly List<(string File, SpawnerDto Dto)> _others = LoadOthers();

    // Quests that no giver is registered for, and why.
    private static string ReasonForNoGiver(MLQuest quest) => quest switch
    {
        BaseEscort    => "each of the townsfolk to escort is given one when it is made (BaseEscortable)",
        ForkedTongues => "ModernUO registers nobody for it (MLQuestSystem), so it was never offered",
        _             => null
    };

    private static List<(string, SpawnerDto)> LoadOthers()
    {
        var list = new List<(string, SpawnerDto)>();
        var root = Path.Combine(Core.BaseDirectory, "Data", "Spawns");

        foreach (var file in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(file) != "QuestGivers.json")
            {
                foreach (var dto in JsonConfig.Deserialize<List<SpawnerDto>>(file, SpawnerJsonSerializer.Options))
                {
                    list.Add((Path.GetRelativePath(root, file), dto));
                }
            }
        }

        return list;
    }

    private static IEnumerable<Type> TypesIn(IEnumerable<SpawnerDto> dtos) =>
        dtos.SelectMany(d => d.EntryView).Select(e => AssemblyHandler.FindTypeByName(e.SpawnedName)).Where(t => t != null);

    private static HashSet<Type> PlacedByDefault() =>
        TypesIn(_ours.Concat(_others.Select(o => o.Dto).Where(d => d.Map != Map.Felucca)))
            .Concat(QuestGiverResidents.All.Select(r => r.Type))
            .ToHashSet();

    private static int CountOf(Type type) =>
        _ours.Where(d => AssemblyHandler.FindTypeByName(d.EntryView[0].SpawnedName) == type).Sum(d => d.Count);

    [Fact]
    public void EveryName_IsARealTypeTheSpawnerCanMake()
    {
        Assert.Equal(138, _ours.Count);

        foreach (var dto in _ours)
        {
            var entry = Assert.Single(dto.EntryView);
            var type = AssemblyHandler.FindTypeByName(entry.SpawnedName);

            Assert.True(type != null, $"{entry.SpawnedName} is no type");
            Assert.True(typeof(ISpawnable).IsAssignableFrom(type), $"{type.Name} can't be spawned");
            Assert.True(
                type.GetConstructors().Any(c => c.IsDefined(typeof(ConstructibleAttribute), false) && c.GetParameters().All(p => p.IsOptional)),
                $"{type.Name} has no constructor a spawner can use"
            );
            Assert.Equal(dto.Count, entry.SpawnedMaxCount);
            Assert.Equal($"{Command.NamePrefix}{type.Name}", dto.Name);
        }

        Assert.Equal(15, QuestGiverResidents.All.Select(r => r.Type).Distinct().Count());
    }

    [Fact]
    public void EachFile_HoldsItsOwnFacet_AndNothingIsOnFelucca()
    {
        foreach (var facet in Command.FacetsWithData)
        {
            Assert.All(Command.Load(facet), d => Assert.Equal(facet, d.Map.Name));
        }

        Assert.All(_ours, d => Assert.NotEqual(Map.Felucca, d.Map));
    }

    [Fact]
    public void NoTileOrGuid_IsUsedTwice()
    {
        var tiles = _ours.Select(d => (d.Map, d.Location.X, d.Location.Y))
            .Concat(QuestGiverResidents.All.Select(r => (Map.Trammel, r.Location.X, r.Location.Y)))
            .ToList();
        var guids = _ours.Select(d => d.Guid).Concat(QuestGiverResidents.All.Select(r => r.Guid)).ToList();

        Assert.Equal(tiles.Count, tiles.Distinct().Count());
        Assert.Equal(guids.Count, guids.Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, guids);

        // Tyeelor stands where TownsPeople.json puts him: if that file is loaded later, its spawner replaces ours.
        var resident = QuestGiverResidents.All.Single(r => r.Type == typeof(Tyeelor)).Location;

        foreach (var (file, dto) in _others)
        {
            Assert.DoesNotContain(dto.Guid, guids);

            var tile = (dto.Map, dto.Location.X, dto.Location.Y);
            Assert.True(
                !tiles.Contains(tile) || tile == (Map.Trammel, resident.X, resident.Y),
                $"{dto.Location} [{dto.Map}] is also in {file}"
            );
        }
    }

    private static Rectangle3D WrittenBounds(SpawnerDto dto) => dto switch
    {
        SpawnerDataDto d       => d.SpawnBounds,
        GroundItemSpawnerDto g => g.SpawnBounds,
        _                      => default
    };

    /// <summary>The spawners of things to pick up, each with the area it really uses.</summary>
    private static List<(SpawnerDto Dto, Rectangle3D Area)> GroundItems()
    {
        var list = new List<(SpawnerDto, Rectangle3D)>();

        foreach (var dto in _ours)
        {
            if (AssemblyHandler.FindTypeByName(dto.EntryView[0].SpawnedName).IsSubclassOf(typeof(Item)))
            {
                var spawner = dto.ToSpawner();
                list.Add((dto, spawner.SpawnBounds));
                spawner.Delete();
            }
        }

        return list;
    }

    [Fact]
    public void SpawnBounds_HoldTheSpawner_AndLimitTheHeight()
    {
        var bounded = _ours.Where(d => WrittenBounds(d) != default).ToList();
        Assert.NotEmpty(bounded);

        foreach (var dto in bounded)
        {
            Assert.True(WrittenBounds(dto).Contains(dto.Location), $"{dto.Name} is outside its bounds");

            // Rectangle3DConverter drops the heights of the "start"/"end" form; "x1" to "z2" keeps them.
            Assert.True(WrittenBounds(dto).Depth <= 21, $"{dto.Name} has no height limit");
        }
    }

    // Whether a tile is hidden by a wall needs the real map. A small area on one floor is what keeps that check good: a wide
    // one runs behind walls and into the next corridor.
    [Fact]
    public void WhatLiesOnTheGround_HasASmallAreaOfItsOwn_OnOneFloor_WithRoomForAll()
    {
        var ground = GroundItems();
        Assert.Equal(10, ground.Count); // water, crystal, sap, baubles, 3 of buckets, 3 of artifacts

        foreach (var (dto, area) in ground)
        {
            var where = $"{dto.Name} at {dto.Location}";

            Assert.True(area.Width <= 13 && area.Height <= 13 && area.Depth <= 6, $"{where} has too wide an area");
            Assert.True(dto.Count == 1 || dto is GroundItemSpawnerDto, $"{where} can put two on one tile");
            Assert.True(dto.Count == 1 || area.Width * area.Height >= dto.Count * 5, $"{where} has too little room");

            foreach (var (other, otherArea) in ground)
            {
                Assert.False(
                    other != dto && other.Map == dto.Map && area.Start.X < otherArea.End.X && otherArea.Start.X < area.End.X &&
                    area.Start.Y < otherArea.End.Y && otherArea.Start.Y < area.End.Y,
                    $"{where} shares ground with {other.Name} at {other.Location}"
                );
            }
        }
    }

    [Fact]
    public void NothingThatLiesOnTheGround_CanLandOnASpawnersTile()
    {
        // Minotaur artifacts are solid: one on the tile of a spawner that is still to be placed would block it.
        foreach (var (dto, area) in GroundItems())
        {
            foreach (var other in _ours)
            {
                Assert.False(
                    other != dto && other.Map == dto.Map && area.Contains(other.Location),
                    $"{dto.Name} at {dto.Location} can cover {other.Name} at {other.Location}"
                );
            }
        }
    }

    [Fact]
    public void EveryRegisteredQuest_HasAPlacedGiver_OrAReason()
    {
        var placed = PlacedByDefault();
        var missing = new List<string>();

        foreach (var quest in MLQuestSystem.Quests.Values.Where(q => q.Activated))
        {
            var givers = MLQuestSystem.QuestGivers.Where(g => g.Value.Contains(quest)).Select(g => g.Key).ToList();

            if (!givers.Any(g => placed.Any(g.IsAssignableFrom)) && (givers.Count > 0 || ReasonForNoGiver(quest) == null))
            {
                missing.Add($"{quest.GetType().Name} ({string.Join(", ", givers.Select(g => g.Name))})");
            }
        }

        Assert.True(missing.Count == 0, $"No giver placed: {string.Join("; ", missing)}");
    }

    [Fact]
    public void EveryDelivery_HasItsReceiver()
    {
        var placed = PlacedByDefault();

        foreach (var delivery in MLQuestSystem.Quests.Values.Where(q => q.Activated).SelectMany(q => q.Objectives).OfType<DeliverObjective>())
        {
            Assert.True(placed.Any(delivery.Destination.IsAssignableFrom), $"{delivery.Destination.Name} is nowhere");
        }
    }

    // The nine that could not be finished, by what they lacked: how many it asks for, and how many there now are at once.
    [Theory]
    [InlineData(typeof(SubContracting), typeof(SamplesOfCorruptedWater), 3, 5)]
    [InlineData(typeof(LostCivilization), typeof(MinotaurArtifact), 3, 15)]
    [InlineData(typeof(EmissaryToTheMinotaur), typeof(MinotaurArtifact), 3, 15)]
    [InlineData(typeof(PointyEars), typeof(ElfBrigand), 20, 20)]
    [InlineData(typeof(GoneNative), typeof(MasterTheophilus), 1, 1)]
    [InlineData(typeof(UnfadingMemoriesPartOne), typeof(PrismaticCrystal), 1, 1)]
    [InlineData(typeof(LostAndFound), typeof(BatteredBucket), 1, 12)]
    [InlineData(typeof(ParoxysmusArcaneDaemons), typeof(ArcaneDaemon), 10, 6)]
    public void WhatARepairedQuestLacked_IsPlaced(Type questType, Type source, int wanted, int atOnce)
    {
        var quest = MLQuestSystem.FindQuest(questType);
        Assert.True(quest.Activated);

        var asked = quest.Objectives[0] switch
        {
            CollectObjective c => c.DesiredAmount,
            KillObjective k    => k.DesiredAmount,
            DeliverObjective d => d.Amount,
            _                  => 0
        };

        Assert.Equal(wanted, asked);
        Assert.Equal(atOnce, CountOf(source));
    }

    [Theory]
    [InlineData(typeof(SapOfSosaria), 1)]
    [InlineData(typeof(ABauble), 6)]
    public void WhatOtherQuestsNeedFromTheGround_IsPlaced(Type source, int atOnce) => Assert.Equal(atOnce, CountOf(source));
}
