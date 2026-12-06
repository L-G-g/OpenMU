// <copyright file="IStorySceneViewPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// A view plugin which shows the scenes of the story mode to a player, for cinematicas.dll of the RebuildMu client.
/// </summary>
public interface IStorySceneViewPlugIn : IViewPlugIn
{
    /// <summary>
    /// Shows a scene: the camera looks at the NPC in first person, and the NPC says the pages of the scene.
    /// </summary>
    /// <param name="npc">The NPC which talks.</param>
    /// <param name="scene">The scene.</param>
    /// <returns>The task.</returns>
    ValueTask ShowSceneAsync(NonPlayerCharacter npc, StoryScene scene);

    /// <summary>
    /// Makes the screen black until the memory is shown (or the map changes back), so that the player doesn't see how the
    /// stage is set up.
    /// </summary>
    /// <returns>The task.</returns>
    ValueTask ShowCurtainAsync();

    /// <summary>
    /// Shows a memory: the fixed camera looks at the stage, and the lines of the actors are shown one after another.
    /// </summary>
    /// <param name="memory">The memory.</param>
    /// <returns>The task.</returns>
    ValueTask ShowMemoryAsync(StoryMemory memory);

    /// <summary>
    /// Tells the client that an actor of the memory runs when it moves from now on (the client lets characters only walk
    /// in a safezone), until the memory ends.
    /// </summary>
    /// <param name="actor">The actor.</param>
    /// <returns>The task.</returns>
    ValueTask ShowActorRunsAsync(IIdentifiable actor);

    /// <summary>
    /// Shows the chains of light of the Illusion Temple (its skill "Spell of Restriction"), which an actor casts at another
    /// one. The client of the original game shows them in any map.
    /// </summary>
    /// <param name="caster">The actor who casts the chains.</param>
    /// <param name="target">The actor who is bound.</param>
    /// <returns>The task.</returns>
    ValueTask ShowChainsAsync(IIdentifiable caster, IIdentifiable target);

    /// <summary>
    /// Shows a chain (drawn by cinematicas.dll) from a point of the floor to an actor. Like the chains of
    /// <see cref="ShowChainsAsync"/>, it's sent again every few seconds while it lasts.
    /// </summary>
    /// <param name="target">The actor who is bound.</param>
    /// <param name="point">The point of the floor: the corner between four tiles (x * 100, y * 100 in the client).</param>
    /// <returns>The task.</returns>
    ValueTask ShowPointChainAsync(IIdentifiable target, Point point);

    /// <summary>
    /// Tells the client that an actor turns into stone (cinematicas.dll): it keeps its pose and gets the texture of
    /// stone, until the memory ends.
    /// </summary>
    /// <param name="actor">The actor.</param>
    /// <param name="seconds">How long the change takes until the actor is all stone.</param>
    /// <returns>The task.</returns>
    ValueTask ShowPetrifiedAsync(IIdentifiable actor, float seconds);
}
