// <copyright file="StoryBattleContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

using System.Threading;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The battle of a mission of the kind <see cref="StoryObjectiveKind.SummonedFoes"/>: an instance of the map of the mission
/// for the player and its party, without the monsters of the map, in which only the foes of the mission appear
/// (see <see cref="StoryFoes"/>). Other players never see them, and they don't mix with the events of the map.
/// The mini game definitions have the type <see cref="MiniGameType.StoryScene"/> and a game level of at least
/// <see cref="FirstGameLevel"/>.
/// </summary>
public sealed class StoryBattleContext : MiniGameContext
{
    /// <summary>
    /// The first game level of the definitions of the type <see cref="MiniGameType.StoryScene"/> which are battles;
    /// the ones below are the stages of the memories.
    /// </summary>
    public const byte FirstGameLevel = 10;

    private int _closing;

    /// <summary>
    /// Initializes a new instance of the <see cref="StoryBattleContext"/> class.
    /// </summary>
    /// <param name="key">The key of this context.</param>
    /// <param name="definition">The definition of the mini game.</param>
    /// <param name="gameContext">The game context to which this game belongs.</param>
    /// <param name="mapInitializer">The map initializer, which is used when the event starts.</param>
    public StoryBattleContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        : base(key, definition, gameContext, mapInitializer)
    {
    }

    /// <inheritdoc />
    internal override bool IsInstanceOfNormalMap => true;

    /// <inheritdoc />
    internal override bool SpawnsMonstersOfMap => false;

    /// <inheritdoc />
    internal override bool SpawnsMonstersOfEvent => false;

    /// <inheritdoc />
    internal override bool SkipMapEntryRequirements => true;

    /// <inheritdoc />
    protected override bool AllowEnterWhilePlaying => true;

    /// <inheritdoc />
    protected override TimeSpan MinimumEnterDuration => TimeSpan.FromSeconds(1);

    /// <inheritdoc />
    protected override TimeSpan CountdownDuration => TimeSpan.FromSeconds(1);

    /// <inheritdoc />
    protected override int MinimumPlayerCount => 0;

    /// <inheritdoc />
    /// <remarks>
    /// The players appear at the walkable spot outside of the safezone which is nearest to the entrance, because a
    /// blocked spot would send them to the safezone of the map, which leaves the battle.
    /// </remarks>
    internal override Point? GetEntrySpawnPosition(Player player)
    {
        if (!ReferenceEquals(player.CurrentMap, this.Map) || this.Definition.Entrance is not { } entrance)
        {
            return null;
        }

        var terrain = this.Map.Terrain;
        var center = new Point(entrance.X1, entrance.Y1);
        for (var distance = 0; distance <= 12; distance++)
        {
            for (var dx = -distance; dx <= distance; dx++)
            {
                for (var dy = -distance; dy <= distance; dy++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != distance)
                    {
                        continue;
                    }

                    var x = center.X + dx;
                    var y = center.Y + dy;
                    if (x is >= 0 and <= byte.MaxValue && y is >= 0 and <= byte.MaxValue
                        && terrain.WalkMap[x, y] && !terrain.SafezoneMap[x, y])
                    {
                        return new Point((byte)x, (byte)y);
                    }
                }
            }
        }

        return null;
    }

    /// <inheritdoc />
    /// <remarks>
    /// When the last player left (it died, warped away or the foes fell), the battle closes at once, instead of waiting
    /// for the exit phase of a mini game: the player may come back right away, and then needs a new instance.
    /// </remarks>
    protected override async ValueTask OnObjectRemovedFromMapAsync((GameMap Map, ILocateable Object) args)
    {
        await base.OnObjectRemovedFromMapAsync(args).ConfigureAwait(false);
        if (args.Object is Player player
            && !this.Map.GetPlayers().Any(p => p != player)
            && Interlocked.Exchange(ref this._closing, 1) == 0)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await this.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    this.Logger.LogError(ex, "{context}: Error while closing the battle.", this);
                }
            });
        }
    }
}
