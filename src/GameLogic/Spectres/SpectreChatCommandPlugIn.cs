// <copyright file="SpectreChatCommandPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The chat command which handles the spectres of a player (see <see cref="SpectreFeaturePlugIn"/>):
/// <c>/espectro guerrero|mago|elfa|gladiador|lord|invocadora|peleador</c> summons or dismisses a spectre, <c>/espectro fuera</c> dismisses all,
/// <c>/espectro info</c> shows them, <c>/espectro reset &lt;kind&gt;</c> resets one, and
/// <c>/espectro puntos &lt;kind&gt; &lt;str&gt; &lt;agi&gt; &lt;vit&gt; &lt;ene&gt; [&lt;cmd&gt;]</c> sets the percentages by which it spends its points,
/// <c>/espectro equipar &lt;kind&gt; &lt;inventory slot&gt;</c> equips an item of the inventory on it,
/// <c>/espectro quitar &lt;kind&gt; &lt;equipment slot&gt;</c> takes an item off, <c>/espectro dar &lt;kind&gt; &lt;inventory slot&gt;</c>
/// equips an item or puts it into the bag if the spectre can't equip it, <c>/espectro guardar &lt;kind&gt; &lt;inventory slot&gt;</c> puts it into the bag,
/// <c>/espectro sacar &lt;kind&gt; &lt;bag slot&gt;|todo</c> takes items out of the bag, <c>/espectro usar &lt;kind&gt; &lt;bag slot&gt;</c> lets the spectre
/// equip an item of its bag, <c>/espectro zen &lt;kind&gt;</c> takes its zen (its helper is saved with the MU Helper window of
/// the client, see <see cref="SpectreHelperConfiguration"/>), <c>/espectro panel</c>
/// sends the state of the spectres to the spectre window of the client, <c>/espectro refugio</c> enters the spectre hub
/// after talking to its guardian (see <see cref="SpectreHub"/>; game masters don't need to), <c>/espectro hablar &lt;object id&gt;</c>
/// talks to a rival there (cinematicas.dll sends it when the player clicks on the rival), <c>/espectro duelo [&lt;object id&gt;]</c>
/// challenges that rival or the nearest one, and <c>/espectro salir</c> leaves it. A spectre with enough resets can be released (see
/// <see cref="SpectreRelease"/>): <c>/espectro mapas &lt;kind&gt;</c> sends the maps to which it can go, <c>/espectro spots &lt;map&gt;</c> the
/// monster spots of a map, and <c>/espectro liberar &lt;kind&gt; &lt;map&gt; &lt;x&gt; &lt;y&gt;</c> sends it there; summoning it again brings it back.
/// Game masters can use <c>/espectro max</c> for tests: all rivals at the last duel, and <c>/espectro resets &lt;kind&gt; &lt;resets&gt;</c>
/// gives a summoned spectre that number of resets.
/// </summary>
[Guid("8E2F4A6C-1B3D-4C5E-8F7A-9B0C1D2E3F40")]
[PlugIn]
[Display(Name = nameof(PlugInResources.SpectreChatCommandPlugIn_Name), Description = nameof(PlugInResources.SpectreChatCommandPlugIn_Description), ResourceType = typeof(PlugInResources))]
[ChatCommandHelp(Command, CharacterStatus.Normal)]
public sealed class SpectreChatCommandPlugIn : IChatCommandPlugIn
{
    private const string Command = "/espectro";

    private const string Usage = "Uso: /espectro guerrero|mago|elfa|gladiador|lord|invocadora|peleador, /espectro fuera, /espectro info, /espectro reset <clase>, /espectro puntos <clase> <fue> <agi> <vit> <ene> [<cmd>], /espectro equipar <clase> <lugar>, /espectro quitar <clase> <lugar>, /espectro dar|guardar|usar <clase> <lugar>, /espectro sacar <clase> <lugar>|todo, /espectro zen <clase>, /espectro refugio, /espectro duelo, /espectro salir, /espectro liberar <clase> <mapa> <x> <y>";

    /// <inheritdoc />
    public string Key => Command;

    /// <inheritdoc />
    public CharacterStatus MinCharacterStatusRequirement => CharacterStatus.Normal;

    /// <inheritdoc />
    public async ValueTask HandleCommandAsync(Player player, string command)
    {
        if (player.GameContext.FeaturePlugIns.GetPlugIn<SpectreFeaturePlugIn>() is not { } feature)
        {
            await player.ShowBlueMessageAsync("Los espectros no estan activados.").ConfigureAwait(false);
            return;
        }

        var arguments = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Skip(1).ToList();
        var action = arguments.FirstOrDefault()?.ToLowerInvariant();
        switch (action)
        {
            case "fuera":
                await SpectreFeaturePlugIn.DismissAllAsync(player).ConfigureAwait(false);
                await player.ShowBlueMessageAsync("Tus espectros se fueron.").ConfigureAwait(false);
                await SpectreFeaturePlugIn.SendPanelAsync(player).ConfigureAwait(false);
                return;
            case "info":
                await feature.ShowInfoAsync(player).ConfigureAwait(false);
                return;
            case "reset" when arguments.Count == 2 && TryParseKind(arguments[1], out var kind):
                await feature.ResetAsync(player, kind).ConfigureAwait(false);
                return;
            case "max" when player.SelectedCharacter?.CharacterStatus == CharacterStatus.GameMaster:
                await feature.MaxOutAsync(player).ConfigureAwait(false);
                return;
            case "resets" when arguments.Count == 3 && player.SelectedCharacter?.CharacterStatus == CharacterStatus.GameMaster
                                && TryParseKind(arguments[1], out var kind) && int.TryParse(arguments[2], out var resets) && resets is >= 0 and <= 10000:
                await feature.SetResetsAsync(player, kind, resets).ConfigureAwait(false);
                return;
            case "mapas" when arguments.Count == 2 && TryParseKind(arguments[1], out var kind):
                await SpectreFeaturePlugIn.SendReleaseAsync(player, kind, true).ConfigureAwait(false);
                return;
            case "spots" when arguments.Count == 2 && byte.TryParse(arguments[1], out var mapNumber):
                await feature.SendSpotsAsync(player, mapNumber).ConfigureAwait(false);
                return;
            case "liberar" when arguments.Count == 5 && TryParseKind(arguments[1], out var kind)
                                 && byte.TryParse(arguments[2], out var mapNumber) && byte.TryParse(arguments[3], out var x) && byte.TryParse(arguments[4], out var y):
                await feature.ReleaseAsync(player, kind, mapNumber, x, y).ConfigureAwait(false);
                return;
            case "panel":
                await SpectreFeaturePlugIn.SendWindowAsync(player).ConfigureAwait(false);
                return;
            case "dar" when arguments.Count == 3 && TryParseKind(arguments[1], out var kind) && byte.TryParse(arguments[2], out var slot):
                await feature.GiveAsync(player, kind, slot).ConfigureAwait(false);
                return;
            case "guardar" when arguments.Count is 3 or 4 && TryParseKind(arguments[1], out var kind) && byte.TryParse(arguments[2], out var slot):
                await feature.StoreAsync(player, kind, slot, TryParseTarget(arguments)).ConfigureAwait(false);
                return;
            case "sacar" when arguments.Count is 3 or 4 && TryParseKind(arguments[1], out var kind) && (arguments[2] == "todo" || byte.TryParse(arguments[2], out _)):
                await feature.TakeAsync(player, kind, arguments[2] == "todo" ? null : byte.Parse(arguments[2]), TryParseTarget(arguments)).ConfigureAwait(false);
                return;
            case "mover" when arguments.Count == 4 && TryParseKind(arguments[1], out var kind) && byte.TryParse(arguments[2], out var slot) && byte.TryParse(arguments[3], out var target):
                await feature.MoveAsync(player, kind, slot, target).ConfigureAwait(false);
                return;
            case "usar" when arguments.Count == 3 && TryParseKind(arguments[1], out var kind) && byte.TryParse(arguments[2], out var slot):
                await feature.EquipFromBagAsync(player, kind, slot).ConfigureAwait(false);
                return;
            case "zen" when arguments.Count == 2 && TryParseKind(arguments[1], out var kind):
                await feature.TakeMoneyAsync(player, kind).ConfigureAwait(false);
                return;
            case "refugio":
                await EnterHubAsync(player).ConfigureAwait(false);
                return;
            case "duelo" when arguments.Count <= 2:
                if (player.CurrentMiniGame is SpectreHubContext hub)
                {
                    await hub.ChallengeAsync(player, arguments.Count == 2 && ushort.TryParse(arguments[1], out var rivalId) ? rivalId : null).ConfigureAwait(false);
                }

                return;
            case "hablar" when arguments.Count == 2 && ushort.TryParse(arguments[1], out var objectId):
                if (player.CurrentMiniGame is SpectreHubContext talkHub)
                {
                    await talkHub.TalkAsync(player, objectId).ConfigureAwait(false);
                }

                return;
            case "salir":
                if (player.CurrentMiniGame is SpectreHubContext or SpectreDuelContext)
                {
                    await player.WarpToSafezoneAsync().ConfigureAwait(false);
                }

                return;
            case "equipar" when arguments.Count == 3 && TryParseKind(arguments[1], out var kind) && byte.TryParse(arguments[2], out var slot):
                await feature.EquipAsync(player, kind, slot).ConfigureAwait(false);
                return;
            case "quitar" when arguments.Count is 3 or 4 && TryParseKind(arguments[1], out var kind) && byte.TryParse(arguments[2], out var slot):
                await feature.UnequipAsync(player, kind, slot, TryParseTarget(arguments)).ConfigureAwait(false);
                return;
            case "puntos" when arguments.Count is 6 or 7 && TryParseKind(arguments[1], out var kind):
                var percentages = arguments.Skip(2).Select(a => int.TryParse(a, out var value) ? value : -1).ToList();
                await feature.SetStatPercentagesAsync(player, kind, percentages).ConfigureAwait(false);
                return;
            case not null when arguments.Count == 1 && TryParseKind(action, out var kind):
                await feature.ToggleAsync(player, kind).ConfigureAwait(false);
                return;
            default:
                await player.ShowBlueMessageAsync(Usage).ConfigureAwait(false);
                return;
        }
    }

    private static async ValueTask EnterHubAsync(Player player)
    {
        if (player.CurrentMiniGame is not null || player.DuelRoom is not null)
        {
            await player.ShowBlueMessageAsync("No podes entrar al refugio de los espectros desde un evento o un duelo.").ConfigureAwait(false);
            return;
        }

        if (!SpectreHub.HasVisitedGuardian(player) && player.SelectedCharacter?.CharacterStatus != CharacterStatus.GameMaster)
        {
            await player.ShowBlueMessageAsync("Primero habla con el Guardian de los espectros en Lorencia.").ConfigureAwait(false);
            return;
        }

        if (!player.IsAlive || player.PlayerState.CurrentState != PlayerState.EnteredWorld)
        {
            return;
        }

        await SpectreHub.EnterHubAsync(player).ConfigureAwait(false);
    }

    private static bool TryParseKind(string text, out SpectreKind kind) => SpectreClasses.TryParse(text, out kind);

    /// <summary>
    /// Gets the optional fourth argument: the slot where the item was dropped in the window of the client.
    /// </summary>
    private static byte? TryParseTarget(IReadOnlyList<string> arguments)
        => arguments.Count == 4 && byte.TryParse(arguments[3], out var target) ? target : null;
}
