using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Server.Engines.MLQuests;
using Server.Engines.MLQuests.Definitions;
using Server.Engines.MLQuests.Gumps;
using Server.Engines.MLQuests.Objectives;
using Server.Engines.MLQuests.Rewards;
using Server.Items;
using Server.Mobiles;
using Xunit;
using Command = Server.QuestGivers.QuestGivers;

namespace Server.Tests.QuestGivers;

/// <summary>
/// What patches/modernuo-quest-givers.patch changes in ModernUO's own files. These fail without it: leave this folder out
/// then.
/// </summary>
[Collection("Sequential UOContent Tests")]
public class QuestGiversPatchTests : QuestGiversTestBase
{
    private static readonly FieldInfo _nextShout =
        typeof(BaseCreature).GetField("m_MLNextShout", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static void SaveAndLoad(PlayerMobile pm)
    {
        var writer = new BufferWriter(true);
        MLQuestSystem.GetContext(pm).Serialize(writer);
        var saved = writer.Buffer.AsSpan(0, (int)writer.Position).ToArray();

        MLQuestSystem.HandleDeletion(pm);
        var reader = new BufferReader(saved);
        MLQuestSystem.Contexts[pm] = new MLQuestContext(reader, 3);
        Assert.Equal(saved.Length, reader.Position);
    }

    // ---- An hour's wait ----

    [Theory]
    [InlineData(typeof(CulinaryCrisis), typeof(Emerillo))]
    [InlineData(typeof(BrokenShaft), typeof(Beotham))]
    public void ACheapQuest_IsOfferedAgainAfterAnHour(Type questType, Type giverType)
    {
        var quest = MLQuestSystem.FindQuest(questType);
        var giver = giverType.CreateInstance<BaseCreature>();
        giver.MoveToWorld(Beside, Map.Trammel);
        var pm = NewPlayer(Here);

        MLQuestInstance Finish()
        {
            var instance = Accept(pm, giver, questType);

            if (questType == typeof(CulinaryCrisis))
            {
                pm.Backpack.DropItem(new Dates(20) { QuestItem = true });
                pm.Backpack.DropItem(new CheeseWheel { Amount = 5, QuestItem = true });
            }
            else
            {
                pm.Backpack.DropItem(new Arrow(10) { QuestItem = true });
            }

            instance.ContinueReportBack(true);
            instance.ClaimRewards();
            return instance;
        }

        Assert.True(Finish().Removed);
        Assert.False(quest.CanOffer(giver, pm, false));

        var done = Core._now;
        Core._now = done + TimeSpan.FromMinutes(59);
        Assert.False(quest.CanOffer(giver, pm, false));
        Core._now = done + TimeSpan.FromMinutes(61);
        Assert.True(quest.CanOffer(giver, pm, false));
    }

    // ---- A quest whose giver was removed ----

    [Theory]
    [InlineData(typeof(Emerillo), typeof(CulinaryCrisis))] // collect
    [InlineData(typeof(Kia), typeof(GoneNative))]          // kill
    [InlineData(typeof(Ben), typeof(AGhostOfCovetous))]    // deliver
    [InlineData(typeof(Aelorn), typeof(CleansingOldHaven))] // skill
    public void AfterRemove_AQuestCanStillBeSeenAndCancelled_AlsoAfterARestart(Type giverType, Type questType)
    {
        foreach (var restart in new[] { false, true })
        {
            var plan = Plan(giverType.Name, Here);
            PlaceOne(plan);
            var giver = World.Mobiles.Values.OfType<BaseCreature>().Single(m => m.GetType() == giverType);
            var pm = NewPlayer(Here);
            Assert.NotNull(Accept(pm, giver, questType));
            var marked = new Dates(20);
            pm.Backpack.DropItem(marked);
            MLQuestSystem.MarkQuestItem(pm, marked);

            Assert.Equal(1, Command.Remove([Plan(giverType.Name, Here)]));
            Assert.True(giver.Deleted);

            if (restart)
            {
                SaveAndLoad(pm);
            }

            Connect(pm); // logs in
            TimerWheelScope.RunFor(20000);

            var instance = InstanceOf(pm, questType);
            Assert.NotNull(instance);
            QuestLogGump.DisplayTo(pm);
            QuestLogDetailedGump.DisplayTo(pm, instance);
            instance.Cancel();

            Assert.Null(InstanceOf(pm, questType));
            Assert.False(marked.QuestItem);
            QuestLogGump.DisplayTo(pm);
        }
    }

    [Fact]
    public void AfterRemoveAndARestart_ANewGiverTakesTheQuestOver()
    {
        var plan = Plan(nameof(Emerillo), Here);
        PlaceOne(plan);
        var pm = NewPlayer(Here);
        Accept(pm, World.Mobiles.Values.OfType<Emerillo>().Single(), typeof(CulinaryCrisis));
        Command.Remove([Plan(nameof(Emerillo), Here)]);
        SaveAndLoad(pm);
        Assert.Null(InstanceOf(pm, typeof(CulinaryCrisis)).Quester);

        PlaceOne(Plan(nameof(Emerillo), Here));
        var giver = World.Mobiles.Values.OfType<Emerillo>().Single();
        MLQuestSystem.OnDoubleClick(giver, pm);
        Assert.Same(giver, InstanceOf(pm, typeof(CulinaryCrisis)).Quester);
    }

    [Fact]
    public void AnEscortWhoseStagIsGone_IsDroppedByARestart()
    {
        var stag = new Bravehorn();
        stag.MoveToWorld(Here, Map.Trammel);
        var pm = NewPlayer(Here);
        Assert.NotNull(Accept(pm, stag, typeof(DefendingTheHerd)));
        stag.Delete();

        SaveAndLoad(pm);
        Assert.Null(InstanceOf(pm, typeof(DefendingTheHerd)));
    }

    // ---- Shouting ----

    [Fact]
    public void AGiver_ShoutsOnlyAtSomeoneWithAConnection()
    {
        var giver = new Beotham();
        giver.MoveToWorld(Here, Map.Trammel);
        var pm = NewPlayer(new Point3D(1505, 1500, 0));
        var from = new Point3D(1515, 1500, 0);
        Assert.True(giver.CanShout);

        giver.OnMovement(pm, from);
        Assert.Equal(DateTime.MinValue, (DateTime)_nextShout.GetValue(giver)!);

        Connect(pm);
        giver.OnMovement(pm, from);
        Assert.True((DateTime)_nextShout.GetValue(giver)! > Core.Now);
    }

    // ---- What NPCs sell ----

    private static List<SBInfo> Shops() =>
        typeof(SBInfo).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(SBInfo)) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => (SBInfo)Activator.CreateInstance(t))
            .ToList();

    [Fact]
    public void FarmersSellDates_AndNobodyBuysThemBackAtAProfit()
    {
        Assert.Equal(3, new SBFarmer().BuyInfo.Single(b => b.Type == typeof(Dates)).Price);

        var dates = new Dates();

        foreach (var shop in Shops())
        {
            if (shop.SellInfo.IsSellable(dates))
            {
                Assert.True(shop.SellInfo.GetSellPriceFor(dates) < 3, $"{shop.GetType().Name} buys dates");
            }
        }

        dates.Delete();
    }

    [Fact]
    public void AQuestAnNpcCanFillFromItsShelves_MakesThePlayerWait()
    {
        var sold = Shops().SelectMany(s => s.BuyInfo).Select(b => b.Type).Where(t => t != null).ToHashSet();
        Assert.Contains(typeof(Dates), sold);

        bool Buyable(BaseObjective o) => o is CollectObjective c && sold.Any(c.AcceptedType.IsAssignableFrom);

        var found = new List<Type>();

        foreach (var quest in MLQuestSystem.Quests.Values.Where(q => q.Activated && q.Objectives.Count > 0))
        {
            var buyable = quest.ObjectiveType == ObjectiveType.All ? quest.Objectives.All(Buyable) : quest.Objectives.Any(Buyable);

            if (!buyable || !quest.Rewards.Any(r => r is ItemReward))
            {
                continue;
            }

            found.Add(quest.GetType());
            Assert.True(quest.OneTimeOnly || quest.HasRestartDelay, $"{quest.GetType().Name} can be done again at once");
        }

        Assert.Contains(typeof(CulinaryCrisis), found);
        Assert.Contains(typeof(BrokenShaft), found);
    }

    [Fact]
    public void EveryRestartDelay_IsAnHour()
    {
        var delayed = MLQuestSystem.Quests.Values.Where(q => q.HasRestartDelay).ToList();

        Assert.NotEmpty(delayed);
        Assert.All(delayed, q => Assert.Equal(TimeSpan.FromHours(1), q.GetRestartDelay()));
    }
}
