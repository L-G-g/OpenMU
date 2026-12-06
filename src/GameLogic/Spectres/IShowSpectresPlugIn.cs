// <copyright file="IShowSpectresPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using MUnique.OpenMU.GameLogic.Views;

/// <summary>
/// A view plugin which shows the spectres to a player, for the spectre window of the client.
/// </summary>
public interface IShowSpectresPlugIn : IViewPlugIn
{
    /// <summary>
    /// Shows that an object in the view of the player is a spectre, e.g. so that the client draws it transparent.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <returns>The task.</returns>
    ValueTask ShowSpectreAsync(SpectrePlayer spectre);

    /// <summary>
    /// Shows the spectres of the player.
    /// </summary>
    /// <param name="entries">The spectres, one for each kind.</param>
    /// <returns>The task.</returns>
    ValueTask ShowSpectrePanelAsync(IReadOnlyList<SpectrePanelEntry> entries);

    /// <summary>
    /// Shows the story which the guardian of the spectres tells, with the option to enter the spectre hub.
    /// </summary>
    /// <param name="lines">The lines of the story.</param>
    /// <returns>The task.</returns>
    ValueTask ShowGuardianStoryAsync(IReadOnlyList<string> lines);

    /// <summary>
    /// Shows an object with a name which may be longer than the names of the characters, e.g. "Invocadora Recuperada".
    /// </summary>
    /// <param name="obj">The object, a spectre or a rival.</param>
    /// <param name="title">The name.</param>
    /// <returns>The task.</returns>
    ValueTask ShowTitleAsync(IIdentifiable obj, string title);

    /// <summary>
    /// Shows that an object in the view of the player is a rival of its spectre hub, which the player can talk to by clicking on it.
    /// </summary>
    /// <param name="rival">The rival.</param>
    /// <returns>The task.</returns>
    ValueTask ShowRivalAsync(RivalPlayer rival);

    /// <summary>
    /// Shows what a rival of the spectre hub says to the player, in a scene in which the camera looks at the rival,
    /// with the options to duel it (if <paramref name="canDuel"/>) or to come back later.
    /// </summary>
    /// <param name="rival">The rival.</param>
    /// <param name="title">The name of the rival, e.g. "Guerrero Olvidado".</param>
    /// <param name="text">What the rival says.</param>
    /// <param name="canDuel">If set to <c>true</c>, the player may duel the rival now.</param>
    /// <param name="reason">Why the player may not duel the rival now, or <c>null</c>.</param>
    /// <returns>The task.</returns>
    ValueTask ShowRivalDialogueAsync(RivalPlayer rival, string title, string text, bool canDuel, string? reason);

    /// <summary>
    /// Shows the bag of a spectre of the player: the items behind its equipment and its zen.
    /// </summary>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="money">The zen of the spectre.</param>
    /// <param name="items">The items of the bag, with their slots in the inventory of the spectre.</param>
    /// <returns>The task.</returns>
    ValueTask ShowSpectreBagAsync(SpectreKind kind, int money, IReadOnlyList<Item> items);

    /// <summary>
    /// Sends the MU Helper configuration of a spectre of the player, its client class and the skills it knows, so that
    /// the client can open its MU Helper window for the spectre.
    /// </summary>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="clientClass">The class of the spectre, as the client encodes it.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="skills">The numbers of the skills which the spectre knows.</param>
    /// <returns>The task.</returns>
    ValueTask ShowSpectreHelperAsync(SpectreKind kind, byte clientClass, SpectreHelperConfiguration configuration, IReadOnlyList<ushort> skills);

    /// <summary>
    /// Shows where a spectre of the player farms after its release, and optionally the maps to which the player can release it.
    /// </summary>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="target">Where it farms; <c>null</c>, if it isn't released.</param>
    /// <param name="targetMapName">The name of the map where it farms.</param>
    /// <param name="withMaps">If set, the maps are part of it.</param>
    /// <param name="maps">The maps to which the player can release it.</param>
    /// <returns>The task.</returns>
    ValueTask ShowSpectreReleaseAsync(SpectreKind kind, SpectreReleaseTarget? target, string targetMapName, bool withMaps, IReadOnlyList<SpectreReleaseMap> maps);

    /// <summary>
    /// Shows the monster spots of a map, on the map where the player chooses where a spectre farms.
    /// </summary>
    /// <param name="mapNumber">The number of the map.</param>
    /// <param name="spots">The spots.</param>
    /// <returns>The task.</returns>
    ValueTask ShowSpectreSpotsAsync(byte mapNumber, IReadOnlyList<SpectreReleaseSpot> spots);
}
