// =====================================================================================
//  QuestGivers / QuestGivers.cs
//
//  [QuestGivers            (Administrator)  Reports, per facet, what is there and what is missing.
//  [QuestGivers confirm    Places what is missing. Running it again adds nothing.
//  [QuestGivers remove     Removes the command's own spawners and what they made, and nothing else.
//
//  WHY: ModernUO has the quests of Mondain's Legacy, but no spawners for the people who give
//  them, nor for some things and creatures the quests ask for.
//
//  THE DATA: Data/Spawns/shared/<facet>/QuestGivers.json, ordinary spawner files, so the
//  admin gump's "generate spawners" loads them too. Every spawner has a fixed guid, and that is
//  how the command knows its own. A spawner a GM has moved or renamed is still ours.
//
//  THE RESIDENTS of Heartwood (QuestGiverResidents.cs) are not in the files: most servers have
//  some of them already, some without a spawner, and the button would make doubles. "confirm"
//  gives a spawner only to those who neither stand in the world nor have one.
//
//  THE FACETS: the setting questGivers.facets. Nothing is placed on any other facet, or looked
//  for there. "remove" takes ours away from every facet, so that a facet can leave the setting.
//
//  See README.md.
// =====================================================================================

using System;
using System.Collections.Generic;
using System.IO;
using Server.Engines.Spawners;
using Server.Items;
using Server.Json;
using Server.Logging;
using Server.Multis;

namespace Server.QuestGivers;

/// <summary>Someone the server may already have without a spawner of ours.</summary>
public sealed record Resident(Type Type, Guid Guid, Point3D Location, int HomeRange);

/// <summary>How many of a facet's spawners are planned, there, missing and blocked.</summary>
public readonly record struct QuestGiverCount(int Planned, int Present, int Missing, int Blocked);

public enum QuestGiverState
{
    Present,
    Missing,
    Blocked
}

public static class QuestGivers
{
    public const string NamePrefix = "Quest giver: ";

    private const string FacetsSetting = "questGivers.facets";
    private const string ResidentsFacet = "Trammel";
    private const int PersonHeight = 16;

    private static readonly ILogger logger = LogFactory.GetLogger(typeof(QuestGivers));

    /// <summary>The facets there is a file for.</summary>
    public static readonly string[] FacetsWithData = ["Trammel", "Ilshenar", "Malas"];

    /// <summary>The facets in the setting that there is a file for.</summary>
    public static string[] Facets { get; internal set; } = FacetsWithData;

    public static void Configure()
    {
        Facets = ParseFacets(
            ServerConfiguration.GetSetting(FacetsSetting, string.Join(", ", FacetsWithData)),
            out var unknown
        );

        foreach (var name in unknown)
        {
            logger.Warning(
                "{Setting}: there are no quest givers for \"{Facet}\", so it is skipped. Known are {Known}.",
                FacetsSetting,
                name,
                string.Join(", ", FacetsWithData)
            );
        }

        CommandSystem.Register("QuestGivers", AccessLevel.Administrator, QuestGivers_OnCommand);
    }

    /// <summary>Reads a list of facets, separated by commas. Each comes once, in the order of <see cref="FacetsWithData"/>.</summary>
    internal static string[] ParseFacets(string setting, out List<string> unknown)
    {
        unknown = [];
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in (setting ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (wanted.Add(name) && !Array.Exists(FacetsWithData, f => f.InsensitiveEquals(name)))
            {
                unknown.Add(name);
            }
        }

        return Array.FindAll(FacetsWithData, wanted.Contains);
    }

    [Usage("QuestGivers [confirm | remove]")]
    [Description("The people who give Mondain's Legacy quests, and what the quests need. Without an argument it only reports; 'confirm' places what is missing, 'remove' takes away what it placed.")]
    private static void QuestGivers_OnCommand(CommandEventArgs e)
    {
        var from = e.Mobile;
        var argument = e.Length > 0 ? e.GetString(0) : "";

        if (argument.InsensitiveEquals("confirm"))
        {
            var placed = 0;

            foreach (var facet in Facets)
            {
                placed += Place(Load(facet));
            }

            var residents = PlaceResidents(QuestGiverResidents.All);

            Report(from);
            from.SendMessage(66, $"Placed {placed} spawners, and {residents} for residents. [save to keep them.");
            return;
        }

        if (argument.InsensitiveEquals("remove"))
        {
            var removed = 0;

            foreach (var facet in FacetsWithData)
            {
                removed += Remove(Load(facet));
            }

            var residents = RemoveResidents(QuestGiverResidents.All);

            from.SendMessage(66, $"Removed {removed} spawners, and {residents} of residents. [save to keep it that way.");
            return;
        }

        if (argument.Length > 0)
        {
            from.SendMessage(33, "Usage: [QuestGivers, [QuestGivers confirm or [QuestGivers remove.");
            return;
        }

        Report(from);
        from.SendMessage("Run [QuestGivers confirm to place what is missing.");
    }

    private static void Report(Mobile from)
    {
        var blocked = new List<string>();

        if (Facets.Length == 0)
        {
            from.SendMessage(33, $"The setting {FacetsSetting} names no facet there are quest givers for.");
            return;
        }

        foreach (var facet in Facets)
        {
            var planned = Load(facet);

            if (planned.Count == 0)
            {
                from.SendMessage(33, $"{facet}: nothing planned. Is {FileOf(facet)} there?");
                continue;
            }

            var count = Count(planned, blocked);

            from.SendMessage(
                $"{facet}: {count.Planned} planned, {count.Present} present, {count.Missing} missing, {count.Blocked} blocked."
            );
        }

        if (HasResidents)
        {
            from.SendMessage("Heartwood's residents:");

            foreach (var (resident, state) in StatesOf(QuestGiverResidents.All, blocked))
            {
                from.SendMessage(state == QuestGiverState.Present ? 0x3B2 : 33, $"  {resident.Type.Name}: {state:L}");
            }
        }

        foreach (var line in blocked)
        {
            from.SendMessage(33, line);
        }
    }

    public static string FileOf(string facet) =>
        Path.Combine(Core.BaseDirectory, "Data", "Spawns", "shared", facet.ToLowerInvariant(), "QuestGivers.json");

    /// <summary>The facet's spawners, read afresh: a spawner keeps the entries it was built from.</summary>
    public static List<SpawnerDto> Load(string facet) =>
        JsonConfig.Deserialize<List<SpawnerDto>>(FileOf(facet), SpawnerJsonSerializer.Options) ?? [];

    /// <summary>Counts what is there. Changes nothing. Each blocked spot is described in <paramref name="blocked"/>.</summary>
    public static QuestGiverCount Count(List<SpawnerDto> planned, List<string> blocked = null)
    {
        var known = SpawnersByGuid();
        int present = 0, missing = 0, blockedCount = 0;

        foreach (var dto in planned)
        {
            switch (StateOf(dto.Guid, dto.Map, dto.Location, known, out var reason))
            {
                case QuestGiverState.Present:
                    {
                        present++;
                        break;
                    }
                case QuestGiverState.Missing:
                    {
                        missing++;
                        break;
                    }
                default:
                    {
                        blockedCount++;
                        blocked?.Add($"  Blocked: {dto.Name} at {dto.Location} [{dto.Map}]: {reason}");
                        break;
                    }
            }
        }

        return new QuestGiverCount(planned.Count, present, missing, blockedCount);
    }

    /// <summary>Places the spawners that are missing and not blocked, and fills them. Returns how many.</summary>
    public static int Place(List<SpawnerDto> planned)
    {
        var known = SpawnersByGuid();
        var placed = 0;

        foreach (var dto in planned)
        {
            if (StateOf(dto.Guid, dto.Map, dto.Location, known, out _) == QuestGiverState.Missing)
            {
                known[dto.Guid] = Put(dto.ToSpawner(), dto.Location, dto.Map);
                placed++;
            }
        }

        return placed;
    }

    /// <summary>
    /// Deletes the planned spawners that are there, with the creatures and items they made. What has left its spawner (an
    /// item someone picked up, a tamed wolf, a stag being escorted) stays. Returns how many.
    /// </summary>
    public static int Remove(List<SpawnerDto> planned)
    {
        var guids = new HashSet<Guid>();

        foreach (var dto in planned)
        {
            guids.Add(dto.Guid);
        }

        return Remove(guids);
    }

    /// <summary>Whether each resident is there. Changes nothing.</summary>
    public static List<(Resident Resident, QuestGiverState State)> StatesOf(
        IReadOnlyList<Resident> residents, List<string> blocked = null
    )
    {
        var known = SpawnersByGuid();
        var there = TypesInTheWorld(residents);
        var states = new List<(Resident, QuestGiverState)>(residents.Count);

        foreach (var resident in residents)
        {
            if (there.Contains(resident.Type))
            {
                states.Add((resident, QuestGiverState.Present));
                continue;
            }

            var state = StateOf(resident.Guid, Map.Trammel, resident.Location, known, out var reason);
            states.Add((resident, state));

            if (state == QuestGiverState.Blocked)
            {
                blocked?.Add($"  Blocked: {resident.Type.Name} at {resident.Location} [Trammel]: {reason}");
            }
        }

        return states;
    }

    /// <summary>
    /// Gives a spawner to each resident who neither stands on one of our facets nor has one there. Returns how many: none
    /// if Trammel, where they live, is not one of the facets.
    /// </summary>
    public static int PlaceResidents(IReadOnlyList<Resident> residents)
    {
        if (!HasResidents)
        {
            return 0;
        }

        var placed = 0;

        foreach (var (resident, state) in StatesOf(residents))
        {
            if (state != QuestGiverState.Missing)
            {
                continue;
            }

            var dto = new SpawnerDataDto
            {
                Guid = resident.Guid,
                Name = $"{NamePrefix}{resident.Type.Name}",
                Location = resident.Location,
                Map = Map.Trammel,
                Count = 1,
                MinDelay = TimeSpan.FromMinutes(5),
                MaxDelay = TimeSpan.FromMinutes(10),
                HomeRange = resident.HomeRange,
                WalkingRange = resident.HomeRange,
                Entries = [new SpawnerEntry(resident.Type.Name)]
            };

            Put(dto.ToSpawner(), dto.Location, dto.Map);
            placed++;
        }

        return placed;
    }

    /// <summary>Deletes the spawners <see cref="PlaceResidents"/> placed, with their people. Returns how many.</summary>
    public static int RemoveResidents(IReadOnlyList<Resident> residents)
    {
        var guids = new HashSet<Guid>();

        foreach (var resident in residents)
        {
            guids.Add(resident.Guid);
        }

        return Remove(guids);
    }

    private static BaseSpawner Put(BaseSpawner spawner, Point3D location, Map map)
    {
        spawner.MoveToWorld(location, map);
        spawner.Respawn();
        return spawner;
    }

    private static int Remove(HashSet<Guid> guids)
    {
        var known = SpawnersByGuid();
        var removed = 0;

        foreach (var guid in guids)
        {
            if (known.TryGetValue(guid, out var spawner))
            {
                spawner.Delete();
                removed++;
            }
        }

        return removed;
    }

    // Looks at every item, and TypesInTheWorld at every creature: a GM may have moved a spawner anywhere, and nothing else
    // finds one by its guid. Only an administrator's command comes here.
    private static Dictionary<Guid, BaseSpawner> SpawnersByGuid()
    {
        var spawners = new Dictionary<Guid, BaseSpawner>();

        foreach (var item in World.Items.Values)
        {
            if (item is BaseSpawner { Deleted: false } spawner)
            {
                spawners[spawner.Guid] = spawner;
            }
        }

        return spawners;
    }

    /// <summary>Which of the residents stand on one of our facets, or have a spawner that names them.</summary>
    private static HashSet<Type> TypesInTheWorld(IReadOnlyList<Resident> residents)
    {
        var wanted = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);

        foreach (var resident in residents)
        {
            wanted[resident.Type.Name] = resident.Type;
        }

        var types = new HashSet<Type>(wanted.Values);
        var there = new HashSet<Type>();

        foreach (var mobile in World.Mobiles.Values)
        {
            if (!mobile.Deleted && IsOurFacet(mobile.Map) && types.Contains(mobile.GetType()))
            {
                there.Add(mobile.GetType());
            }
        }

        foreach (var item in World.Items.Values)
        {
            if (item is not BaseSpawner { Deleted: false } spawner || !IsOurFacet(spawner.Map))
            {
                continue;
            }

            foreach (var entry in spawner.Entries)
            {
                if (entry.SpawnedName != null && wanted.TryGetValue(entry.SpawnedName, out var type))
                {
                    there.Add(type);
                }
            }
        }

        return there;
    }

    // Heartwood's residents live on Trammel.
    private static bool HasResidents => Array.IndexOf(Facets, ResidentsFacet) >= 0;

    private static bool IsOurFacet(Map map) => map != null && Array.IndexOf(Facets, map.Name) >= 0;

    private static QuestGiverState StateOf(
        Guid guid, Map map, Point3D location, Dictionary<Guid, BaseSpawner> known, out string reason
    )
    {
        reason = null;

        if (known.ContainsKey(guid))
        {
            return QuestGiverState.Present;
        }

        if (!IsOurFacet(map))
        {
            reason = $"nothing is placed on this facet (see {FacetsSetting})";
            return QuestGiverState.Blocked;
        }

        // [ImportSpawners deletes any spawner on a tile it fills, so two on one tile don't last.
        foreach (var other in map.GetItemsAt<BaseSpawner>(location))
        {
            reason = $"another spawner is there ({other.Name ?? other.GetType().Name}, {other.Serial})";
            return QuestGiverState.Blocked;
        }

        if (BaseHouse.FindHouseAt(location, map, PersonHeight) != null)
        {
            reason = "a house stands there";
        }
        else if (!map.CanFit(location, PersonHeight, checkMobiles: false))
        {
            reason = "there is no room to stand";
        }

        return reason == null ? QuestGiverState.Missing : QuestGiverState.Blocked;
    }
}
