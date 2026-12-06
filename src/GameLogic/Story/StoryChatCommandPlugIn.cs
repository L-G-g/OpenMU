// <copyright file="StoryChatCommandPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The chat command of the story mode (see <see cref="StoryModeFeaturePlugIn"/>), which cinematicas.dll sends:
/// <c>/historia &lt;button id&gt; &lt;npc id&gt;</c> presses a button of the scene of the NPC, and
/// <c>/historia hablar &lt;npc id&gt;</c> starts the scene of an NPC. Game masters can also use
/// <c>/historia paso &lt;number&gt;</c> (sets the last finished step, 0 starts again), <c>/historia objetivo</c> (completes the objective of the next mission), <c>/historia dungeon</c>
/// (counts the dungeon of Devias as finished), <c>/historia resets &lt;number&gt;</c> (sets the resets of the character,
/// for tests) and <c>/historia info</c>.
/// </summary>
[Guid("2F8C5A17-6D3E-4B91-A7C4-5E9B1D3F8A62")]
[PlugIn]
[Display(Name = "Chat command: /historia", Description = "The chat command of the story mode, which cinematicas.dll sends: /historia <button id> <npc id>, /historia hablar <npc id>, /historia linea <number> and /historia salir (in a memory). Game masters: /historia paso <number>, /historia dungeon, /historia resets <number>, /historia orden (the questline), /historia objetivo (completes the objective of the next mission, to test its turn-in), /historia anim <actor> <hex> (in a memory: an actor plays an animation). Everyone: /historia info.")]
[ChatCommandHelp(Command, CharacterStatus.Normal)]
public sealed class StoryChatCommandPlugIn : IChatCommandPlugIn
{
    private const string Command = "/historia";

    /// <inheritdoc />
    public string Key => Command;

    /// <inheritdoc />
    public CharacterStatus MinCharacterStatusRequirement => CharacterStatus.Normal;

    /// <summary>
    /// Finds an NPC in the map of the player which is an actor of the story.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="id">The id of the NPC.</param>
    /// <returns>The NPC, or <c>null</c>.</returns>
    public static NonPlayerCharacter? FindActor(Player player, ushort id)
    {
        return player.CurrentMap?.GetObject((ushort)(id & 0x7FFF)) is NonPlayerCharacter npc
               && npc is not Monster
               && StoryModeFeaturePlugIn.GetActor(npc.Definition) is not null
            ? npc
            : null;
    }

    /// <inheritdoc />
    public async ValueTask HandleCommandAsync(Player player, string command)
    {
        if (StoryModeFeaturePlugIn.Get(player.GameContext) is not { } story)
        {
            await player.ShowBlueMessageAsync("El modo historia no esta activado.").ConfigureAwait(false);
            return;
        }

        var arguments = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Skip(1).ToList();
        var action = arguments.FirstOrDefault()?.ToLowerInvariant();
        var isGameMaster = player.SelectedCharacter?.CharacterStatus >= CharacterStatus.GameMaster;
        switch (action)
        {
            case "paso" when isGameMaster && arguments.Count == 2 && int.TryParse(arguments[1], out var step):
                await story.SetProgressAsync(player, step).ConfigureAwait(false);
                await ShowInfoAsync(player, story).ConfigureAwait(false);
                return;
            case "dungeon" when isGameMaster:
                StoryProgress.AddFlag(player, StoryFlags.DungeonFinished);
                await story.SetProgressAsync(player, StoryProgress.GetFinishedStep(player.SelectedCharacter!)).ConfigureAwait(false);
                await ShowInfoAsync(player, story).ConfigureAwait(false);
                return;
            case "resets" when isGameMaster && arguments.Count == 2 && int.TryParse(arguments[1], out var resets) && player.Attributes is { } attributes:
                attributes[Attributes.Stats.Resets] = Math.Max(resets, 0);
                await story.SetProgressAsync(player, StoryProgress.GetFinishedStep(player.SelectedCharacter!)).ConfigureAwait(false);
                await player.ShowBlueMessageAsync($"Resets: {Math.Max(resets, 0)}.").ConfigureAwait(false);
                await ShowInfoAsync(player, story).ConfigureAwait(false);
                return;
            case "objetivo" when isGameMaster:
                if (!await story.CompleteObjectiveAsync(player).ConfigureAwait(false))
                {
                    await player.ShowBlueMessageAsync("Historia: tu proximo paso no es una mision con objetivo.").ConfigureAwait(false);
                }

                return;
            case "info":
                await ShowInfoAsync(player, story).ConfigureAwait(false);
                return;
            case "orden" when isGameMaster:
                await ShowQuestlineAsync(player, story).ConfigureAwait(false);
                return;
            case "linea" when arguments.Count == 2 && int.TryParse(arguments[1], out var line) && player.CurrentMiniGame is StorySceneContext stage:
                await stage.OnLineShownAsync(player, line).ConfigureAwait(false);
                return;
            case "anim" when isGameMaster && arguments.Count == 3 && player.CurrentMiniGame is StorySceneContext animStage
                             && int.TryParse(arguments[1], out var animActor)
                             && byte.TryParse(arguments[2], System.Globalization.NumberStyles.HexNumber, null, out var animation):
                // To try the animations of the actors: /historia anim <actor> <animation in hex>.
                await animStage.PlayCueAsync(new StoryMemoryCue(0, animActor, StoryMemoryCueKind.Animate, Animation: animation, Holds: true)).ConfigureAwait(false);
                return;
            case "salir" when player.CurrentMiniGame is StorySceneContext leftStage:
                await leftStage.LeaveAsync(player).ConfigureAwait(false);
                return;
            case "hablar" when arguments.Count == 2 && ushort.TryParse(arguments[1], out var talkId) && FindActor(player, talkId) is { } talkNpc:
                await story.TryShowSceneAsync(player, talkNpc, false).ConfigureAwait(false);
                return;
            case not null when arguments.Count == 2
                               && byte.TryParse(action, out var buttonId)
                               && ushort.TryParse(arguments[1], out var npcId)
                               && FindActor(player, npcId) is { } npc:
                await story.HandleButtonAsync(player, npc, buttonId).ConfigureAwait(false);
                return;
            default:
                // cinematicas.dll sends the commands; a player who types something else gets no answer.
                return;
        }
    }

    private static async ValueTask ShowInfoAsync(Player player, StoryModeFeaturePlugIn story)
    {
        if (player.SelectedCharacter is not { } character)
        {
            return;
        }

        var finished = StoryProgress.GetFinishedStep(character);
        var (mission, entries) = story.GetCurrentMission(player);
        if (mission >= 0)
        {
            await player.ShowBlueMessageAsync($"Questline: mision {mission + 1} de {entries.Count} ({entries[mission].Code}).").ConfigureAwait(false);
        }

        if (story.GetNextStep(player) is not { } next)
        {
            await player.ShowBlueMessageAsync($"Historia: terminaste todo lo que hay por ahora ({finished} de {StoryScript.Steps.Count} pasos).").ConfigureAwait(false);
            return;
        }

        var missing = story.GetMissingRequirement(player, next);
        await player.ShowBlueMessageAsync($"Historia: paso {next.Number} de {StoryScript.Steps.Count}, {RemoveAccents(next.Chapter)}{(missing is null ? string.Empty : $" ({RemoveAccents(missing)})")}.").ConfigureAwait(false);
    }

    private static async ValueTask ShowQuestlineAsync(Player player, StoryModeFeaturePlugIn story)
    {
        var (mission, entries) = story.GetCurrentMission(player);
        var parts = entries.Select((e, i) => $"{(i == mission ? ">" : string.Empty)}{e.Code}({e.MinimumResets}r{(e.MinimumLevel > 1 ? $" n{e.MinimumLevel}" : string.Empty)})").ToList();
        const int perLine = 6;
        for (var i = 0; i < parts.Count; i += perLine)
        {
            await player.ShowBlueMessageAsync("Orden: " + string.Join(' ', parts.Skip(i).Take(perLine))).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The client shows the messages of the chat without accents.
    /// </summary>
    private static string RemoveAccents(string text)
    {
        return text.Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o').Replace('ú', 'u').Replace('ñ', 'n');
    }
}
