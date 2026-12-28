using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Server.Engines.MLQuests;
using Server.Engines.MLQuests.Definitions;
using Server.Engines.Spawners;
using Server.Items;
using Server.Mobiles;
using Server.Network;
using Server.QuestGivers;
using Server.Tests.Network;
using Xunit;
using Command = Server.QuestGivers.QuestGivers;

namespace Server.Tests.QuestGivers;

/// <summary>An empty stretch of the test map with the quests switched on, and all of it cleared away afterwards.</summary>
public abstract class QuestGiversTestBase : IDisposable
{
    private static readonly PropertyInfo _enabled = typeof(MLQuestSystem).GetProperty(nameof(MLQuestSystem.Enabled))!;

    // Flat, empty ground on the test map
    protected static readonly Point3D Here = new(1500, 1500, 0);
    protected static readonly Point3D Beside = new(1510, 1500, 0);

    private readonly bool _wasEnabled = MLQuestSystem.Enabled;
    private readonly string[] _facets = Command.Facets;
    private readonly HashSet<Serial> _before = World.Items.Keys.Concat(World.Mobiles.Keys).ToHashSet();
    private readonly List<NetState> _states = [];
    private readonly TimerWheelScope _clock = new(1000);

    protected QuestGiversTestBase()
    {
        _enabled.SetValue(null, true);
        Command.Facets = Command.FacetsWithData; // whatever the server's own settings say
    }

    public void Dispose()
    {
        foreach (var ns in _states)
        {
            ns.Mobile?.NetState = null;
            ns.Mobile = null;
            ns.Dispose();
        }

        foreach (var pm in MLQuestSystem.Contexts.Keys.ToList())
        {
            MLQuestSystem.HandleDeletion(pm);
        }

        // Spawners first: a creature that dies before its spawner starts the spawner's timer.
        foreach (var item in World.Items.Values.Where(i => !_before.Contains(i.Serial)).OrderByDescending(i => i is BaseSpawner).ToList())
        {
            item.Delete();
        }

        foreach (var mobile in World.Mobiles.Values.Where(m => !_before.Contains(m.Serial)).ToList())
        {
            mobile.Delete();
        }

        Command.Facets = _facets;
        _enabled.SetValue(null, _wasEnabled);
        _clock.Dispose();
    }


    protected static SpawnerDataDto Plan(string type, Point3D at, int count = 1, Map map = null) => new()
    {
        Guid = new Guid(at.X, (short)at.Y, 1, 1, 2, 3, 4, 5, 6, 7, 8),
        Name = $"{Command.NamePrefix}{type}",
        Location = at,
        Map = map ?? Map.Trammel,
        Count = count,
        MinDelay = TimeSpan.FromSeconds(10),
        MaxDelay = TimeSpan.FromSeconds(10),
        HomeRange = 1,
        Entries = [new SpawnerEntry(type, 100, count)]
    };

    // Two spawners. Made anew for each call, as the command reads its files anew.
    protected static List<SpawnerDto> TwoPlanned() => [Plan(nameof(Emilio), Here), Plan(nameof(ABauble), Beside, 3)];

    protected static BaseSpawner SpawnerOf(SpawnerDto dto) =>
        World.Items.Values.OfType<BaseSpawner>().SingleOrDefault(s => s.Guid == dto.Guid);

    protected static BaseSpawner PlaceOne(SpawnerDto dto)
    {
        Assert.Equal(1, Command.Place([dto]));
        return SpawnerOf(dto);
    }

    protected static int Live<T>() where T : IEntity =>
        World.Mobiles.Values.OfType<T>().Count(e => !e.Deleted) + World.Items.Values.OfType<T>().Count(e => !e.Deleted);

    protected static PlayerMobile NewPlayer(Point3D at)
    {
        var pm = new PlayerMobile { Player = true };
        pm.RawStr = pm.RawDex = pm.RawInt = 90;
        pm.Hits = pm.HitsMax;
        pm.AddItem(new Backpack { Movable = false });
        pm.MoveToWorld(at, Map.Trammel);
        return pm;
    }

    protected void Connect(PlayerMobile pm)
    {
        var ns = PacketTestUtilities.CreateTestNetState();
        _states.Add(ns);
        ns.Mobile = pm;
        pm.NetState = ns;
    }

    /// <summary>Picks an item up off the ground as a player does, and puts it in the pack.</summary>
    protected static void Take(PlayerMobile pm, Item item)
    {
        pm.MoveToWorld(item.Location, item.Map);
        pm.Lift(item, item.Amount, out var rejected, out var reason);
        Assert.False(rejected, $"{item.GetType().Name} can't be picked up: {reason}");
        pm.Holding = null;
        pm.Backpack.DropItem(item);
    }

    protected static MLQuestInstance InstanceOf(PlayerMobile pm, Type quest) => MLQuestSystem.GetContext(pm)?.FindInstance(quest);

    protected static MLQuestInstance Accept(PlayerMobile pm, IQuestGiver giver, Type quest)
    {
        MLQuestSystem.FindQuest(quest).OnAccept(giver, pm);
        return InstanceOf(pm, quest);
    }
}
