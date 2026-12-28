# Quest givers for ModernUO

ModernUO has the quests of Mondain's Legacy, but no spawners for most of the people who give them, nor for some of the
things and creatures they ask for. This module puts them in the world with one command, `[QuestGivers`, and takes them out
again with the same command.

It places 138 spawners (117 on Trammel, 6 in Ilshenar, 15 in Malas) and, in Heartwood, up to 15 residents who are missing.
It adds no quests, and it does not add ways into dungeons: see [Limits](#limits) for what players still can't finish on a
plain ModernUO.

## What it needs

- ModernUO. Version 1.0.0 was built and tested on commit `ad44b97a5`.
- Mondain's Legacy or a later expansion, with `questSystem.enableMLQuests` on. It is on by default from Mondain's Legacy.
- The client's usual maps of Trammel, Ilshenar and Malas. On a map you have changed, look at the "blocked" lines of the
  report, and at the places themselves.
- ModernUO's own spawners, for the creatures most quests ask for (admin gump, or `[GenerateSpawners`).

## Install

Stop the server first. Run every command from the ModernUO folder, the one that holds `ModernUO.slnx`.

1. Get the module:
   ```sh
   git clone https://github.com/Kol-ri/modernuo-quest-givers Projects/UOContent/Custom/QuestGivers
   ```
2. Copy its spawner files and its serialization file to where ModernUO looks for them:
   ```sh
   cp -r Projects/UOContent/Custom/QuestGivers/data/. Distribution/Data/Spawns/shared/
   cp Projects/UOContent/Custom/QuestGivers/Migrations/*.json Projects/UOContent/Migrations/
   ```
3. Keep the module's tests out of the server. In `Projects/UOContent/UOContent.csproj`, add this above the last line,
   `</Project>`. Without it the build fails.
   ```xml
       <ItemGroup>
           <Compile Remove="Custom/QuestGivers/tests/**" />
       </ItemGroup>
   ```
4. Recommended, but optional: the changes to ModernUO's own files ([what they do](#the-patch)).
   ```sh
   git apply Projects/UOContent/Custom/QuestGivers/patches/modernuo-quest-givers.patch
   ```
5. Build as you always do, for example:
   ```sh
   dotnet build Projects/Application/Application.csproj -c Release
   ```
6. Start the server. As an administrator, type `[QuestGivers` to see what is missing, `[QuestGivers confirm` to place it,
   and `[save`.

### The tests (optional)

In `Projects/UOContent.Tests/UOContent.Tests.csproj`, add this above the last line, `</Project>`:

```xml
    <ItemGroup>
        <Compile Include="../UOContent/Custom/QuestGivers/tests/**/*.cs" LinkBase="Tests/QuestGivers" />
    </ItemGroup>
```

**Without the patch**, the tests in `tests/patch/` fail, because they test the patch. Leave them out with this line instead:

```xml
        <Compile Include="../UOContent/Custom/QuestGivers/tests/*.cs" LinkBase="Tests/QuestGivers" />
```

Then:

```sh
dotnet test Projects/UOContent.Tests/UOContent.Tests.csproj "-p:SolutionDir=$PWD/" --filter "FullyQualifiedName~QuestGivers"
```

## Commands

For administrators:

| Command | What it does |
|---|---|
| `[QuestGivers` | Only reports: per facet, how many spawners are planned, present, missing and blocked, and why a spot is blocked |
| `[QuestGivers confirm` | Places what is missing. Running it again adds nothing |
| `[QuestGivers remove` | Removes the module's own spawners, on every facet, with the people and things they made. An escort on the way with a player stays |

- Type `[save` afterwards.
- The command knows its own spawners by a fixed id, so one you moved or renamed is still found. One you deleted comes back
  with the next `confirm`.
- A spot is blocked if another spawner stands on the tile, a house covers it, or a person can't stand there. A blocked spot
  is skipped.
- The spawner files are ordinary ones, so the admin gump's "generate spawners" loads them too, whatever the setting below
  says. It doesn't place Heartwood's residents.
- **Residents:** 15 people of Heartwood live in many worlds already, some of them without a spawner. `confirm` gives a
  spawner only to those who neither stand on one of the facets in the setting nor have a spawner there.

## Settings

In `Distribution/Configuration/modernuo.json`, read at start-up. The server doesn't write it there itself.

| Setting | Default | Meaning |
|---|---|---|
| `questGivers.facets` | `Trammel, Ilshenar, Malas` | The facets to place quest givers on, separated by commas |

- Only these three have data. Any other name gives one warning in the log and is skipped.
- **Felucca has no data in version 1.0.0.** Its spots could not be checked on an ordinary Felucca map.
- Heartwood's residents live on Trammel, so they are placed only if Trammel is in the list.
- Taking a facet out of the list doesn't remove what is already there. `[QuestGivers remove` does, on all three; then
  `confirm` places the rest again.

## What each repaired quest got

ModernUO has these quests, but something they ask for was nowhere in the world, or hard to find:

| Quest | What was missing | Now |
|---|---|---|
| Sub Contracting | samples of corrupted water | 5 on the ground in the Blighted Grove |
| Lost Civilization, Emissary to the Minotaur | minotaur artifacts | 3 spots of 5 on the ground in the Labyrinth |
| Pointy Ears | elf brigands | 4 spots of 5 in Malas |
| Gone Native | Master Theophilus | in Bedlam |
| Unfading Memories (part 1) | the prismatic crystal | in the Prism of Light |
| Lost and Found | battered buckets | 3 spots of 4 in Sanctuary |
| Paroxysmus' Arcane Daemons | arcane daemons in the Palace of Paroxysmus | 6 |
| Culinary Crisis | dates in a shop | farmers sell them for 3 gold (needs the patch) |

Some of these are in dungeons a plain ModernUO has no way into: see [Limits](#limits).

- Things to pick up have a spawner of the module's own, `GroundItemSpawner`, that never puts two of its items on one tile.
  A server without this class can't read the spawner files.
- An item a player picks up no longer counts for its spawner, which makes another after its delay. `[QuestGivers remove`
  leaves such an item with the player. The same goes for a tamed wolf.
- A battered bucket disappears by itself ten minutes after it was made (ModernUO's own rule). A spot holds four only just
  after `confirm`, and usually one or two later.


## The patch

`patches/modernuo-quest-givers.patch` changes six of ModernUO's own files. Every change is marked `// QUEST-GIVERS`. The
module builds and runs without it.

| File | Change | Why |
|---|---|---|
| `Engines/ML Quests/MLQuest.cs` | A quest with a restart delay waits an hour, not 30 to 150 seconds. Adds `OutlivesGiver` | Several of these quests ask only for cheap things NPCs sell, and give a bag of loot. `OutlivesGiver` is for the next row |
| `Engines/ML Quests/MLQuestEntry.cs`, `MLQuestSystem.cs` | A quest whose giver is gone when the world loads stays in the player's log. It can be cancelled there, and anyone who gives that quest takes it over. An escort still ends | Without it, the quest is dropped at the next start after `[QuestGivers remove`, or after a spawner was replaced. The save format is the same |
| `Engines/ML Quests/Definitions/Bedlam.cs` | Culinary Crisis has the restart delay | NPCs sell all it asks for |
| `Mobiles/BaseCreature.cs` | A quest giver shouts only at a player with a connection | Anyone else would use up the shout |
| `Mobiles/Vendors/SBInfo/SBFarmer.cs` | Farmers sell dates, 3 gold | Culinary Crisis asks for 20, and no shop has them |

**Without the patch** everything is placed all the same, but these quests can be repeated after a minute or two, a quest
without its giver is lost at the next start, and dates must be found in containers in the world.


## Limits

A plain ModernUO has no way into, or out of, some of the dungeons of Mondain's Legacy. The module places the people and the
things all the same, so these quests start working once you add teleporters. It adds none itself.

This was checked on ModernUO `ad44b97a5` with the Endless Journey expansion, after `[TelGen`, `[Decorate`, `[MoonGen`,
`[DoorGen`, `[SHTelGen` and all of ModernUO's own spawners, by walking the maps in code from the public moongates.

### Quests a player can't finish

| Quest | Why |
|---|---|
| Daemonic Prism, Glassy Foe, Hailstorm | No way into the **Prism of Light** (Trammel) |
| Unfading Memories, parts 1 to 3 | The prismatic crystal of part 1 is in the Prism of Light; parts 2 and 3 follow part 1 |
| Plague Lord, Caustic Combo, Paroxysmus' Succubi, Paroxysmus' Moloch, Paroxysmus' Daemons, Paroxysmus' Arcane Daemons | No way into the **Palace of Paroxysmus** (Trammel) |
| Guile, Irk and Spite | No way into **Twisted Weald** (Ilshenar) |
| Lost Civilization, Emissary to the Minotaur | No way into the **Labyrinth** (Malas), where the minotaur artifacts lie. There is a way out |
| Death to the Ninja! | No way into **the Citadel** (Malas), and ModernUO's spawner file for it names creatures ModernUO doesn't have, so no ninjas are there |

That is 16 quests, counting the three parts of Unfading Memories.

### Bedlam: a way in, but none out

The iron maiden in Umbra leads into Bedlam for players on the quest Not Quite That Easy, but no teleporter leads out, and
recall and gate travel don't work there. Players leave only with the help menu ("My character is physically stuck"), twice a day at most.

- **Tuition Reimbursement**, the end of that chain, can only be handed in after leaving that way.
- **Culinary Crisis** is given in Bedlam and asks for dates and cheese, so bring them, or leave and come back.
- Convince Me, Gone Native and Momento! can be finished inside.

### Other things to know

- **Only by boat:** Belulah (All Season Adventurer) on her island, Thalia (Unfading Memories, parts 2 and 3) in Nujel'm, and
  the wailing banshees of Something to Wail About, in the Stygian Abyss, whose entrance is on the Isle of the Avatar.
- **Before Stygian Abyss:** ModernUO's spawners for older expansions have no wailing banshees and no greater mongbats, so
  Something to Wail About and Mongbat Menace! can't be finished there.
- **Not offered at all:** ModernUO names no giver for Forked Tongues, and seven quests are commented out in its
  `Heartwood.cs`. The module leaves both as they are.
- The solen quests ask for red or black solens. Trammel has the red ones, and either kind is enough.
- Felucca has no quest givers in version 1.0.0 (see [Settings](#settings)).


## Removing it

1. In game: `[QuestGivers remove`, then `[save`. Stop the server.
2. If you applied the patch:
   ```sh
   git apply -R Projects/UOContent/Custom/QuestGivers/patches/modernuo-quest-givers.patch
   ```
3. Delete `Projects/UOContent/Custom/QuestGivers`, the three `Distribution/Data/Spawns/shared/*/QuestGivers.json` files and
   `Projects/UOContent/Migrations/Server.QuestGivers.GroundItemSpawner.v0.json`.
4. Take the lines you added out of the two project files, and build.

Without the patch, players who still have a quest without its giver lose it at the next start.

Do step 1 first. If the world still holds spawners of the module's own type, `GroundItemSpawner`, the server asks at
start-up whether to delete them.

## Licence

GPL 3, as ModernUO: see `LICENSE` and `NOTICE.md`.
