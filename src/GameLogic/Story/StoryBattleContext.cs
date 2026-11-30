// <copyright file="StoryBattleContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

using MUnique.OpenMU.GameLogic.MiniGames;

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
}
