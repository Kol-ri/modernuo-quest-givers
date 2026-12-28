using System;
using System.Collections.Generic;
using System.Linq;
using Server.Engines.MLQuests;
using Server.Engines.MLQuests.Definitions;
using Server.Engines.MLQuests.Items;
using Server.Engines.Spawners;
using Server.Items;
using Server.Mobiles;
using Server.QuestGivers;
using Xunit;
using Command = Server.QuestGivers.QuestGivers;

namespace Server.Tests.QuestGivers;

/// <summary>What [QuestGivers does, and how the people and things it places behave. Needs no patch.</summary>
[Collection("Sequential UOContent Tests")]
public class QuestGiversTests : QuestGiversTestBase
{
    // ---- confirm and remove ----

    [Fact]
    public void Looking_ChangesNothing_AndPlacingTwiceAddsNothing()
    {
        Assert.Equal(new QuestGiverCount(2, 0, 2, 0), Command.Count(TwoPlanned()));
        Assert.Equal(0, Live<Emilio>() + Live<ABauble>());

        Assert.Equal(2, Command.Place(TwoPlanned()));
        Assert.Equal(new QuestGiverCount(2, 2, 0, 0), Command.Count(TwoPlanned()));
        Assert.Equal((1, 3), (Live<Emilio>(), Live<ABauble>()));
        var serials = World.Items.Keys.ToHashSet();

        Assert.Equal(0, Command.Place(TwoPlanned()));
        Assert.True(serials.SetEquals(World.Items.Keys));
        Assert.Equal((1, 3), (Live<Emilio>(), Live<ABauble>()));
    }

    [Fact]
    public void ASpawnerMovedOrRenamedByAGm_IsStillOurs()
    {
        Command.Place(TwoPlanned());
        var spawner = SpawnerOf(TwoPlanned()[0]);
        spawner.Name = "something else";
        spawner.MoveToWorld(new Point3D(1530, 1530, 0), Map.Trammel);

        Assert.Equal(0, Command.Place(TwoPlanned()));
        Assert.Equal(2, Command.Remove(TwoPlanned()));
        Assert.True(spawner.Deleted);
    }

    [Fact]
    public void Remove_TakesOurSpawnersAndWhatTheyMade_AndNothingElse()
    {
        // The same name, the same kinds, but not ours
        var other = new Spawner(nameof(Emilio)) { Name = $"{Command.NamePrefix}{nameof(Emilio)}" };
        other.MoveToWorld(new Point3D(1501, 1500, 0), Map.Trammel);
        other.Respawn();
        var loose = new ABauble();
        loose.MoveToWorld(Beside, Map.Trammel);

        Command.Place(TwoPlanned());
        var pm = NewPlayer(Here);
        var taken = World.Items.Values.OfType<ABauble>().First(b => b.Spawner != null);
        Take(pm, taken);

        Assert.Equal(2, Command.Remove(TwoPlanned()));
        Assert.Equal(0, Command.Remove(TwoPlanned()));

        Assert.False(other.Deleted);
        Assert.Equal(1, Live<Emilio>());
        Assert.False(loose.Deleted);
        Assert.False(taken.Deleted);
        Assert.Equal(2, Live<ABauble>());
    }

    [Fact]
    public void AnotherSpawnersTile_AndFelucca_AreBlocked()
    {
        var other = new Spawner(nameof(Banker));
        other.MoveToWorld(Here, Map.Trammel);
        List<SpawnerDto> planned = [Plan(nameof(Emilio), Here), Plan(nameof(Emilio), Beside, 1, Map.Felucca)];
        var blocked = new List<string>();

        Assert.Equal(new QuestGiverCount(2, 0, 0, 2), Command.Count(planned, blocked));
        Assert.Contains("another spawner", blocked[0]);
        Assert.Contains("facet", blocked[1]);
        Assert.Equal(0, Command.Place(planned));
        Assert.False(other.Deleted);
        Assert.Equal(0, Live<Emilio>());
    }

    [Fact]
    public void AnEscortUnderWay_LeavesItsSpawner_WhichMakesAnother_AndRemoveLeavesTheEscort()
    {
        var plan = Plan(nameof(Bravehorn), Here);
        var spawner = PlaceOne(plan);
        var stag = World.Mobiles.Values.OfType<Bravehorn>().Single();
        var pm = NewPlayer(Here);

        Assert.NotNull(Accept(pm, stag, typeof(DefendingTheHerd)));
        Assert.Same(pm, stag.ControlMaster);
        Assert.Null(stag.Spawner);

        TimerWheelScope.RunFor(11000);
        Assert.Equal(2, Live<Bravehorn>());
        TimerWheelScope.RunFor(30000);
        Assert.Equal(2, Live<Bravehorn>());

        Assert.Equal(1, Command.Remove([Plan(nameof(Bravehorn), Here)]));
        Assert.True(spawner.Deleted);
        Assert.Same(stag, World.Mobiles.Values.OfType<Bravehorn>().Single());
    }

    // ---- The setting ----

    [Theory]
    [InlineData("Trammel, Ilshenar, Malas", "Trammel Ilshenar Malas", "")]
    [InlineData(" malas,TRAMMEL,,Malas ", "Trammel Malas", "")]
    [InlineData("Felucca, Ilshenar, Atlantis, felucca", "Ilshenar", "Felucca Atlantis")]
    [InlineData("Internal", "", "Internal")]
    [InlineData("", "", "")]
    [InlineData(null, "", "")]
    public void TheSetting_IsReadLoosely_AndNamesWithoutDataAreSkippedOnce(string setting, string facets, string skipped)
    {
        Assert.Equal(facets, string.Join(' ', Command.ParseFacets(setting, out var unknown)));
        Assert.Equal(skipped, string.Join(' ', unknown));
    }

    [Fact]
    public void AFacetThatIsNotInTheSetting_GetsNothing_ButRemoveStillClearsIt()
    {
        Command.Place(TwoPlanned());
        Command.Facets = ["Malas"];

        List<SpawnerDto> another = [Plan(nameof(Emilio), new Point3D(1540, 1500, 0))];
        var blocked = new List<string>();
        Assert.Equal(new QuestGiverCount(1, 0, 0, 1), Command.Count(another, blocked));
        Assert.Contains("questGivers.facets", blocked.Single());
        Assert.Equal(0, Command.Place(another));

        Assert.Equal(2, Command.Remove(TwoPlanned()));
        Assert.Equal(0, Live<Emilio>());
    }

    // ---- The residents ----

    private static readonly Resident[] _resident = [new(typeof(Tyeelor), new Guid("11111111-2222-3333-4444-555555555555"), Here, 2)];

    private static QuestGiverState ResidentState() => Command.StatesOf(_resident).Single().State;

    [Fact]
    public void AResidentNowhereToBeSeen_GetsOneSpawner_AndOnlyOne()
    {
        Assert.Equal(QuestGiverState.Missing, ResidentState());
        Assert.Equal(1, Command.PlaceResidents(_resident));
        Assert.Equal(1, Live<Tyeelor>());
        Assert.Equal(QuestGiverState.Present, ResidentState());
        Assert.Equal(0, Command.PlaceResidents(_resident));
        Assert.Equal(1, Live<Tyeelor>());

        // Waiting for the next one
        World.Mobiles.Values.OfType<Tyeelor>().Single().Delete();
        Assert.Equal(0, Command.PlaceResidents(_resident));

        Assert.Equal(1, Command.RemoveResidents(_resident));
        Assert.Equal(0, Live<Tyeelor>());
    }

    [Fact]
    public void AResidentWhoStandsThere_OrHasASpawner_GetsNone()
    {
        var person = new Tyeelor();
        person.MoveToWorld(new Point3D(1600, 1600, 0), Map.Trammel);
        Assert.Equal(QuestGiverState.Present, ResidentState());
        Assert.Equal(0, Command.PlaceResidents(_resident));
        Assert.Equal(0, Command.RemoveResidents(_resident));
        Assert.False(person.Deleted);
        person.Delete();

        var spawner = new Spawner("tyeelor"); // empty, and in another spelling
        spawner.MoveToWorld(new Point3D(1600, 1600, 0), Map.Trammel);
        Assert.Equal(QuestGiverState.Present, ResidentState());
        Assert.Equal(0, Command.PlaceResidents(_resident));
        spawner.Delete();

        var elsewhere = new Tyeelor();
        elsewhere.MoveToWorld(Here, Map.Felucca);
        Assert.Equal(QuestGiverState.Missing, ResidentState());
    }

    [Fact]
    public void Residents_ArePlacedOnlyWithTrammel_AndLookedForOnOurFacetsOnly()
    {
        Command.Facets = ["Ilshenar", "Malas"];
        Assert.Equal(0, Command.PlaceResidents(_resident));
        Assert.Equal(0, Live<Tyeelor>());

        var person = new Tyeelor();
        person.MoveToWorld(Here, Map.Malas);
        Command.Facets = ["Trammel"];
        Assert.Equal(QuestGiverState.Missing, ResidentState());
        Command.Facets = ["Trammel", "Malas"];
        Assert.Equal(QuestGiverState.Present, ResidentState());

        // Off the list, a resident we placed can still be removed.
        person.Delete();
        Assert.Equal(1, Command.PlaceResidents(_resident));
        Command.Facets = ["Malas"];
        Assert.Equal(1, Command.RemoveResidents(_resident));
        Assert.Equal(0, Live<Tyeelor>());
    }

    // ---- What lies on the ground ----

    [Theory]
    [InlineData(typeof(SamplesOfCorruptedWater), 5)]
    [InlineData(typeof(MinotaurArtifact), 5)]
    [InlineData(typeof(BatteredBucket), 4)]
    [InlineData(typeof(SapOfSosaria), 1)]
    [InlineData(typeof(ABauble), 6)]
    public void ATakenItem_NoLongerCounts_AndAnotherComes_ButNeverTooMany(Type type, int count)
    {
        var spawner = PlaceOne(Plan(type.Name, Here, count));
        int OnTheGround() => World.Items.Values.Count(i => i.GetType() == type && i.Parent == null && i.Map == Map.Trammel);

        Assert.Equal(count, OnTheGround());

        TimerWheelScope.RunFor(60000);
        Assert.Equal(count, OnTheGround());

        var pm = NewPlayer(Here);
        var taken = World.Items.Values.First(i => i.GetType() == type);
        Take(pm, taken);

        Assert.Null(taken.Spawner);
        Assert.False(spawner.Spawned.ContainsKey(taken));
        Assert.Equal(count - 1, OnTheGround());

        TimerWheelScope.RunFor(11000);
        Assert.Equal(count, OnTheGround());
        TimerWheelScope.RunFor(60000);
        Assert.Equal(count, OnTheGround());

        // Put down again, it is one more on the ground, but not the spawner's
        taken.MoveToWorld(Here, Map.Trammel);
        Assert.Equal(count, spawner.Spawned.Count);
        Command.Remove([Plan(type.Name, Here, count)]);
        Assert.False(taken.Deleted);
        Assert.Equal(1, OnTheGround());
    }

    [Theory]
    [InlineData(nameof(BatteredBucket), 4)]
    [InlineData(nameof(SamplesOfCorruptedWater), 5)]
    [InlineData(nameof(ABauble), 6)]
    public void AGroundItemSpawner_MakesTheFullNumber_EachOnItsOwnTile(string type, int count)
    {
        // Nine tiles: a plain spawner puts two of four on one of them in more than half of the respawns.
        var dto = new GroundItemSpawnerDto
        {
            Guid = new Guid(Here.X, (short)Here.Y, 1, 1, 2, 3, 4, 5, 6, 7, 8),
            Name = $"{Command.NamePrefix}{type}",
            Location = Here,
            Map = Map.Trammel,
            Count = count,
            MinDelay = TimeSpan.FromSeconds(10),
            MaxDelay = TimeSpan.FromSeconds(10),
            SpawnBounds = new Rectangle3D(Here.X - 1, Here.Y - 1, Here.Z, 3, 3, 1),
            Entries = [new SpawnerEntry(type, 100, count)]
        };

        var spawner = Assert.IsType<GroundItemSpawner>(PlaceOne(dto));

        for (var i = 0; i < 100; i++)
        {
            spawner.Respawn();
            Assert.Equal(count, spawner.Spawned.Count);
            Assert.Equal(count, spawner.Spawned.Keys.Cast<Item>().Select(item => (item.X, item.Y)).Distinct().Count());
        }

        // One more place for the one that comes back, and more items than tiles don't hang it.
        var taken = spawner.Spawned.Keys.Cast<Item>().First();
        Take(NewPlayer(Here), taken);
        TimerWheelScope.RunFor(11000);
        Assert.Equal(count, spawner.Spawned.Keys.Cast<Item>().Select(item => (item.X, item.Y)).Distinct().Count());

        spawner.Entries[0].SpawnedMaxCount = 12;
        spawner.Count = 12;
        spawner.Respawn();
        Assert.Equal(12, spawner.Spawned.Count);

        // [ExportSpawners writes it back as what it is
        var written = Assert.IsType<GroundItemSpawnerDto>(spawner.ToDto());
        Assert.Equal(dto.SpawnBounds, written.ToSpawner().SpawnBounds);
    }

    [Fact]
    public void TheCrystal_GivesOneAmber_ToAPlayerOnTheQuest_AndComesBack()
    {
        PlaceOne(Plan(nameof(PrismaticCrystal), Here));
        PrismaticCrystal Crystal() => World.Items.Values.OfType<PrismaticCrystal>().SingleOrDefault();
        var emilio = new Emilio();
        emilio.MoveToWorld(Beside, Map.Trammel);
        var pm = NewPlayer(Here);

        Crystal().OnDoubleClick(pm);
        Assert.Equal(0, Live<PrismaticAmber>());

        var instance = Accept(pm, emilio, typeof(UnfadingMemoriesPartOne));
        Crystal().OnDoubleClick(pm);
        Assert.Equal(1, Live<PrismaticAmber>());
        Assert.True(instance.IsCompleted());
        Assert.Null(Crystal());

        TimerWheelScope.RunFor(11000);
        Assert.NotNull(Crystal());
        Crystal().OnDoubleClick(pm);
        Assert.Equal(1, Live<PrismaticAmber>());
        Assert.NotNull(Crystal());
        TimerWheelScope.RunFor(60000);
        Assert.NotNull(Crystal());
    }

    [Fact]
    public void OneBucket_GivesOneReward()
    {
        PlaceOne(Plan(nameof(BatteredBucket), Here));
        var dallid = new Dallid();
        dallid.MoveToWorld(Beside, Map.Trammel);
        var pm = NewPlayer(Here);
        int Rewards() => pm.Backpack.Items.Count(i => i is BagOfTrinkets);

        // Everything a player can click, in any order, as often as they like
        void TryEverything(MLQuestInstance instance)
        {
            for (var i = 0; i < 3; i++)
            {
                MLQuestSystem.OnDoubleClick(dallid, pm);
                instance.ContinueReportBack(true);
                instance.ClaimRewards();
            }
        }

        for (var round = 1; round <= 2; round++)
        {
            var bucket = World.Items.Values.OfType<BatteredBucket>().Single();
            Take(pm, bucket);
            var instance = Accept(pm, bucket, typeof(LostAndFound));
            Assert.NotNull(instance);

            TryEverything(instance);
            Assert.True(bucket.Deleted);
            Assert.Equal(round, Rewards());
            Assert.Null(InstanceOf(pm, typeof(LostAndFound)));

            // The used bucket starts nothing, and neither does its receiver.
            Assert.Null(Accept(pm, bucket, typeof(LostAndFound)));
            TryEverything(instance);
            Assert.Equal(round, Rewards());

            Assert.Empty(World.Items.Values.OfType<BatteredBucket>());
            TimerWheelScope.RunFor(11000);
        }
    }

    [Fact]
    public void ABucketGivenAway_AfterTheQuestIsTaken_GivesNothing()
    {
        var dallid = new Dallid();
        dallid.MoveToWorld(Beside, Map.Trammel);
        var pm = NewPlayer(Here);
        var bucket = new BatteredBucket();
        pm.Backpack.DropItem(bucket);
        var instance = Accept(pm, bucket, typeof(LostAndFound));
        bucket.MoveToWorld(Here, Map.Trammel);

        MLQuestSystem.OnDoubleClick(dallid, pm);
        instance.ContinueReportBack(true);
        instance.ClaimRewards();
        Assert.DoesNotContain(pm.Backpack.Items, i => i is BagOfTrinkets);
    }
}
