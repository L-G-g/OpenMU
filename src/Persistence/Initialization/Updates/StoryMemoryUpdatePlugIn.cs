// <copyright file="StoryMemoryUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the seer (at the entrance of each level of Kalima) and the stage of the memories of the story mode, see <see cref="StoryMemoryData"/>.
/// Version 2 moves the seer from Atlans to Kalima; versions 3 to 5 add stages and battles.
/// </summary>
/// <remarks>
/// It's optional, because it changes how the game plays instead of correcting data.
/// </remarks>
[PlugIn]
[Display(Name = PlugInName, Description = PlugInDescription)]
[Guid("E5B8C3F7-9D4A-4F2B-A6E3-8B1D2F4A7C59")]
public class StoryMemoryUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The plugin name.
    /// </summary>
    internal const string PlugInName = "Story Memories";

    /// <summary>
    /// The plugin description.
    /// </summary>
    internal const string PlugInDescription = "The data of the memories of the story mode (plugin 'Story mode', cinematicas.dll in the client): the seer, an NPC at the entrance of each level of Kalima (version 2 moves her there from Atlans), and the stages of the memories: an instance of the throne room of the castle of Devias per player, and (version 3) an instance of the hall of the four pits of the Lost Tower. Version 4 adds the battles of the story missions 19, 21 and 23 (Karutan 1, Crywolf, Raklion): an instance of the map for the player and its party. Version 5 adds the battles of the end (missions 26 and 27, the hall of the four pits of the Lost Tower).";

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override int Version => 5;

    /// <inheritdoc />
    public override DateTime UpdatedAt => new(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        StoryMemoryData.Apply(context, gameConfiguration);
        return ValueTask.CompletedTask;
    }
}
