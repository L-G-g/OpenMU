// <copyright file="StoryFoes.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

using System.Collections.Concurrent;
using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The foes which the story summons for the missions of the kind <see cref="StoryObjectiveKind.SummonedFoes"/>: when a
/// player with such a mission in progress is on its map, the leaders which it didn't kill yet appear with their escort at
/// the spot of the mission. They belong to the player: they disappear when it leaves the map, and only the kills of their
/// leaders by the player or the members of its party count.
/// </summary>
internal sealed class StoryFoes
{
    /// <summary>
    /// How far around the spot of the mission the leaders appear, and how far around its leader an escort appears.
    /// </summary>
    private const int SpreadRange = 4;

    private const int EscortRange = 2;

    /// <summary>
    /// The time between entering the map and the appearance of the foes, so that the client loaded the map.
    /// </summary>
    private static readonly TimeSpan AppearanceDelay = TimeSpan.FromSeconds(3);

    private readonly ConcurrentDictionary<Player, FoeGroup> _groups = new();

    private readonly ConcurrentDictionary<Monster, FoeGroup> _groupOfMonster = new();

    /// <summary>
    /// Gets the owner of a summoned leader, if the monster is one.
    /// </summary>
    /// <param name="monster">The monster.</param>
    /// <returns>The player for whom the leader appeared, or <c>null</c> if it isn't a summoned leader.</returns>
    public Player? GetOwnerOfLeader(Monster monster)
    {
        return this._groupOfMonster.TryGetValue(monster, out var group) && group.Leaders.ContainsKey(monster) ? group.Owner : null;
    }

    /// <summary>
    /// Handles the death of a monster: if it's a summoned one, it's no longer part of its group.
    /// </summary>
    /// <param name="monster">The monster.</param>
    public void OnKilled(Monster monster)
    {
        if (this._groupOfMonster.TryRemove(monster, out var group))
        {
            group.Leaders.TryRemove(monster, out _);
            group.Monsters.TryRemove(monster, out _);
        }
    }

    /// <summary>
    /// Lets the foes appear after a short delay, if the player needs them on its map and none of its foes is alive.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="objective">The objective of its current mission.</param>
    /// <param name="remainingLeaders">How many leaders the player still has to kill.</param>
    /// <param name="configuration">The configuration of the story.</param>
    /// <param name="isStillNeeded">Checks again, after the delay, whether the player still needs the foes.</param>
    public void SummonLater(Player player, StoryObjective objective, int remainingLeaders, StoryConfiguration configuration, Func<bool> isStillNeeded)
    {
        if (objective.Foes is not { Count: > 0 } foes
            || remainingLeaders <= 0
            || (this._groups.TryGetValue(player, out var existing) && existing.Leaders.Any(l => l.Key.IsAlive)))
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(AppearanceDelay).ConfigureAwait(false);
                if (!isStillNeeded()
                    || player.CurrentMap is not { } map
                    || map.MapId != objective.MapNumber
                    || player.CurrentMiniGame is not null)
                {
                    return;
                }

                await this.SummonAsync(player, map, objective, foes.Skip(Math.Max(foes.Count - remainingLeaders, 0)).ToList(), configuration).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                player.Logger.LogError(ex, "Story: Couldn't summon the foes of {Character}.", player.SelectedCharacter?.Name);
            }
        });
    }

    /// <summary>
    /// Removes the foes of a player, for example because it left their map or finished the mission.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="onlyOnMap">If not <c>null</c>, the foes are only removed when they are on this map.</param>
    /// <returns>The task.</returns>
    public async ValueTask RemoveAsync(Player player, GameMap? onlyOnMap = null)
    {
        if (!this._groups.TryGetValue(player, out var group)
            || (onlyOnMap is not null && group.Map != onlyOnMap)
            || !this._groups.TryRemove(new KeyValuePair<Player, FoeGroup>(player, group)))
        {
            return;
        }

        foreach (var monster in group.Monsters.Keys)
        {
            this._groupOfMonster.TryRemove(monster, out _);
            if (monster.IsAlive && monster.CurrentMap is { } map)
            {
                await map.RemoveAsync(monster).ConfigureAwait(false);
            }

            monster.Dispose();
        }
    }

    private static Point? FindSpot(GameMap map, Point center, int range)
    {
        var terrain = map.Terrain;
        for (var distance = 0; distance <= range + 4; distance++)
        {
            for (var i = 0; i < 12; i++)
            {
                var x = Math.Clamp(center.X + Rand.NextInt(-distance, distance + 1), 0, byte.MaxValue);
                var y = Math.Clamp(center.Y + Rand.NextInt(-distance, distance + 1), 0, byte.MaxValue);
                if (terrain.WalkMap[x, y] && !terrain.SafezoneMap[x, y])
                {
                    return new Point((byte)x, (byte)y);
                }
            }
        }

        return null;
    }

    private static MonsterDefinition? FindDefinition(IGameContext gameContext, short number)
    {
        // The elite monsters have the number of their original; they aren't meant here.
        return gameContext.Configuration.Monsters
            .Where(m => m.Number == number)
            .OrderBy(m => m.Designation.ValueInNeutralLanguage.EndsWith("Elite", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
    }

    private static void Multiply(Monster monster, AttributeDefinition attribute, float multiplier)
    {
        if (Math.Abs(multiplier - 1) > 0.001f)
        {
            monster.Attributes.AddElement(new SimpleElement(multiplier, AggregateType.Multiplicate), attribute);
        }
    }

    private async ValueTask SummonAsync(Player player, GameMap map, StoryObjective objective, IReadOnlyList<StoryFoe> foes, StoryConfiguration configuration)
    {
        await this.RemoveAsync(player).ConfigureAwait(false);
        var group = new FoeGroup(player, map);
        if (!this._groups.TryAdd(player, group))
        {
            return;
        }

        var gameContext = player.GameContext;
        var center = new Point(objective.SpotX, objective.SpotY);
        foreach (var foe in foes)
        {
            if (FindDefinition(gameContext, foe.Leader) is not { } leaderDefinition
                || FindSpot(map, center, SpreadRange) is not { } leaderSpot)
            {
                continue;
            }

            var leader = await this.SpawnAsync(gameContext, map, group, leaderDefinition, leaderSpot).ConfigureAwait(false);
            if (leader is null)
            {
                continue;
            }

            group.Leaders[leader] = true;
            var health = foe.HealthMultiplier * configuration.SummonedFoesHealthMultiplier;
            var combat = foe.CombatMultiplier * configuration.SummonedFoesCombatMultiplier;
            Multiply(leader, Stats.MaximumHealth, health);
            Multiply(leader, Stats.MinimumPhysBaseDmg, combat);
            Multiply(leader, Stats.MaximumPhysBaseDmg, combat);
            Multiply(leader, Stats.DefenseBase, combat);
            leader.Health = (int)leader.Attributes[Stats.MaximumHealth];
            if (configuration.SummonedFoesBossEffectNumber > 0)
            {
                var effect = new MagicEffectDefinition
                {
                    Number = configuration.SummonedFoesBossEffectNumber,
                    Name = "Story Foe",
                    InformObservers = true,
                    StopByDeath = false,
                };
                await leader.MagicEffectList.AddEffectAsync(new MagicEffect(Timeout.InfiniteTimeSpan, effect)).ConfigureAwait(false);
            }

            if (foe.EscortCount > 0 && FindDefinition(gameContext, foe.Escort) is { } escortDefinition)
            {
                for (var i = 0; i < foe.EscortCount; i++)
                {
                    if (FindSpot(map, leaderSpot, EscortRange) is { } escortSpot)
                    {
                        await this.SpawnAsync(gameContext, map, group, escortDefinition, escortSpot).ConfigureAwait(false);
                    }
                }
            }
        }

        if (group.Leaders.IsEmpty)
        {
            await this.RemoveAsync(player).ConfigureAwait(false);
            return;
        }

        var names = string.Join(", ", group.Leaders.Keys.Select(l => l.Definition.Designation.GetTranslation(player.Culture)));
        await player.ShowGoldenMessageAsync($"Aparecieron cerca de ({objective.SpotX}, {objective.SpotY}): {names}").ConfigureAwait(false);
        player.Logger.LogInformation("Story: summoned {Foes} for {Character} on map {Map}.", names, player.SelectedCharacter?.Name, map.MapId);
    }

    private async ValueTask<Monster?> SpawnAsync(IGameContext gameContext, GameMap map, FoeGroup group, MonsterDefinition definition, Point spot)
    {
        var area = new MonsterSpawnArea
        {
            GameMap = map.Definition,
            MonsterDefinition = definition,
            SpawnTrigger = SpawnTrigger.OnceAtEventStart,
            Quantity = 1,
            X1 = spot.X,
            X2 = spot.X,
            Y1 = spot.Y,
            Y2 = spot.Y,
        };

        var monster = new Monster(area, definition, map, gameContext.DropGenerator, new BasicMonsterIntelligence(), gameContext.PlugInManager, gameContext.PathFinderPool);
        try
        {
            monster.Initialize();
        }
        catch (InvalidOperationException)
        {
            monster.Dispose();
            return null;
        }

        group.Monsters[monster] = true;
        this._groupOfMonster[monster] = group;
        await map.AddAsync(monster).ConfigureAwait(false);
        monster.OnSpawn();
        return monster;
    }

    /// <summary>
    /// The foes which appeared for a player.
    /// </summary>
    private sealed class FoeGroup
    {
        public FoeGroup(Player owner, GameMap map)
        {
            this.Owner = owner;
            this.Map = map;
        }

        public Player Owner { get; }

        public GameMap Map { get; }

        public ConcurrentDictionary<Monster, bool> Monsters { get; } = new();

        public ConcurrentDictionary<Monster, bool> Leaders { get; } = new();
    }
}
