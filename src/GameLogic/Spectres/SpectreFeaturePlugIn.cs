// <copyright file="SpectreFeaturePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Bots;
using MUnique.OpenMU.GameLogic.PlayerActions.Character;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Resets;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The spectre system: every character can summon spectres of the seven character classes, after unlocking them in the
/// spectre hub (see <see cref="SpectreProgress"/>). A spectre is a character of its own, which is stored in a hidden account
/// of the owner's account (see <see cref="GetLoginName"/>); each character of the owner has its own spectres. A summoned spectre
/// is in a party with its owner (see <see cref="SpectreParty"/>), follows its owner, buffs the party and hunts the monsters
/// around the owner (see <see cref="SpectreIntelligence"/>); only monsters can hurt it, and it doesn't duel. Its skills come from the
/// evolutions which the owner unlocked (see <see cref="SpectreEvolution"/>).
/// Inside mini games and duels, the spectres of a player disappear until the player leaves them. Inside safezones, they wait
/// outside of the map (see <see cref="SpectrePlayer.IsParked"/>), so that the player can still change their equipment, bag and helper.
/// A spectre hunts and loots by its MU Helper configuration (see <see cref="SpectreHelperConfiguration"/>) into its bag (see <see cref="SpectreBag"/>).
/// The kills of a spectre count as kills of the owner; the spectres of a player share the experience which the
/// player gets for a kill, and spend their level up points by the percentages which the player chose.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SpectreFeaturePlugIn_Name), Description = nameof(PlugInResources.SpectreFeaturePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("5B0E3C1A-8D24-4F6B-9E7A-1C2D3E4F5A6B")]
public class SpectreFeaturePlugIn : IFeaturePlugIn, IPeriodicTaskPlugIn, IPlayerStateChangedPlugIn,
    ISupportCustomConfiguration<SpectreConfiguration>,
    ISupportDefaultCustomConfiguration,
    IDisabledByDefault
{
    /// <summary>
    /// The prefix of the login names of the hidden accounts of the spectres.
    /// </summary>
    internal const string LoginPrefix = "sp";

    private const byte StatPercentagesMarker = (byte)'S';

    /// <summary>
    /// The maximum number of skills which are sent for the MU Helper window of the client.
    /// </summary>
    private const int MaximumHelperSkills = 60;

    private static readonly ConcurrentDictionary<Player, OwnerState> Owners = new();

    private static readonly IncreaseStatsAction IncreaseStatsAction = new();

    /// <summary>
    /// When a spectre which died can be summoned again, by the name of the owner's character and the kind.
    /// </summary>
    private static readonly ConcurrentDictionary<(string Owner, SpectreKind Kind), DateTime> DeathCooldowns = new();

    /// <summary>
    /// The time after its death until a spectre can be summoned again, by the resets of the spectre: from the
    /// resets of an entry on, up to the next entry.
    /// </summary>
    private static readonly (int Resets, TimeSpan Cooldown)[] DeathCooldownSteps =
    [
        (300, TimeSpan.FromMinutes(5)),
        (200, TimeSpan.FromMinutes(3)),
        (100, TimeSpan.FromMinutes(2)),
        (0, TimeSpan.FromMinutes(1)),
    ];

    /// <inheritdoc />
    public SpectreConfiguration? Configuration { get; set; }

    private static AttributeDefinition[] StatAttributes => SpectreClasses.StatAttributes;

    /// <summary>
    /// Gets the summoned spectres of a player.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The summoned spectres of the player.</returns>
    public static IReadOnlyCollection<SpectrePlayer> GetSpectres(Player owner)
        => Owners.TryGetValue(owner, out var state) ? state.Spectres.Values.ToList() : [];

    /// <summary>
    /// Gives the spectres of the players which got experience for a kill their share of it: the spectres of a
    /// player share the configured percentage of the experience which the player got.
    /// A player who gets master experience (a master class at the maximum level) gets much less of it than of the
    /// normal experience, so then the spectres share the normal experience which they would get for the kill.
    /// </summary>
    /// <param name="shares">The experience which the players got for the kill.</param>
    /// <param name="killed">The killed object.</param>
    /// <returns>The task.</returns>
    public static ValueTask ShareExperienceAsync(IEnumerable<ExperienceShare> shares, IAttackable killed)
    {
        if (Owners.IsEmpty)
        {
            return ValueTask.CompletedTask;
        }

        foreach (var share in shares)
        {
            if (!Owners.TryGetValue(share.Player, out var state)
                || state.Spectres.Values.Where(s => !s.IsParked && !s.IsReleased).ToList() is not { Count: > 0 } spectres)
            {
                continue;
            }

            var ownerGetsMasterExperience = GetsMasterExperience(share.Player);
            if (share.Experience <= 0 && !ownerGetsMasterExperience)
            {
                continue;
            }

            var percent = spectres[0].Configuration.ExperiencePercent;
            var count = spectres.Count;
            foreach (var spectre in spectres)
            {
                // Added within the tick of the spectre, so that the level-up doesn't run concurrently to its combat.
                spectre.PendingBotActions.Enqueue(async () =>
                {
                    long experience = ownerGetsMasterExperience
                        ? await spectre.CalculateExpAfterKillAsync(killed).ConfigureAwait(false)
                        : share.Experience;
                    experience = Math.Min(int.MaxValue, experience * percent / 100 / count);
                    if (experience > 0)
                    {
                        await spectre.AddExperienceAsync((int)experience, killed).ConfigureAwait(false);
                    }
                });
            }
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new SpectreConfiguration();

    /// <inheritdoc />
    public async ValueTask ExecuteTaskAsync(GameContext gameContext)
    {
        foreach (var (owner, state) in Owners)
        {
            if (owner.GameContext != gameContext || !state.TryEnter())
            {
                continue;
            }

            try
            {
                if (!IsInGame(owner) || this.Configuration is null)
                {
                    await DismissAllAsync(owner).ConfigureAwait(false);
                }
                else if (IsInMiniGameOrDuel(owner))
                {
                    await HideAsync(owner, state).ConfigureAwait(false);
                }
                else if (owner.IsAtSafezone())
                {
                    Park(state);
                }
                else if (state.Spectres.Values.Where(spectre => !spectre.IsReleased).ToList() is { Count: > 0 } followers
                         && (followers.Any(spectre => spectre.Party is null || spectre.Party != owner.Party)
                             || owner.Party?.PartyList.Any(member => member != owner && member is not SpectrePlayer) is true))
                {
                    // The owner left the party, kicked a spectre or is in a party with other players.
                    // Released spectres aren't in the party: they keep farming.
                    await DismissFollowersAsync(owner).ConfigureAwait(false);
                    await SendPanelAsync(owner).ConfigureAwait(false);
                    await owner.ShowBlueMessageAsync("Tus espectros se fueron porque dejaron de estar en tu party.").ConfigureAwait(false);
                }
                else if ((!state.HiddenKinds.IsEmpty || state.Spectres.Values.Any(s => s.IsParked))
                         && owner.CurrentMap is not null && owner.PlayerState.CurrentState == PlayerState.EnteredWorld)
                {
                    Unpark(state);
                    await ShowAgainAsync(owner, state, this.Configuration).ConfigureAwait(false);
                }
                else
                {
                    // Nothing to do.
                }
            }
            catch (Exception ex)
            {
                owner.Logger.LogError(ex, "Error while maintaining the spectres of {Owner}.", owner.Name);
            }
            finally
            {
                state.Exit();
            }
        }
    }

    /// <inheritdoc />
    public void ForceStart()
    {
        // The task runs every second anyway.
    }

    /// <inheritdoc />
    public async ValueTask PlayerStateChangedAsync(Player player, State previousState, State currentState)
    {
        if (player is not SpectrePlayer && !IsInGame(player) && Owners.ContainsKey(player))
        {
            await DismissAllAsync(player).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Spends the level up points of a spectre by the percentages which its owner chose: the points which are
    /// invested in each stat approach the chosen percentage of all invested points.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <returns>The task.</returns>
    internal static async ValueTask SpendStatPointsAsync(SpectrePlayer spectre)
    {
        if (spectre.SelectedCharacter is not { LevelUpPoints: > 0 } character)
        {
            return;
        }

        var points = character.LevelUpPoints;
        var percentages = GetStatPercentages(character, spectre.Kind);

        // The points go to the stats which are furthest below their percentage of all invested points,
        // so that the build follows the percentages exactly, even when they change later.
        var invested = StatAttributes
            .Select(stat => (spectre.Attributes?[stat] ?? 0) - (character.CharacterClass?.StatAttributes.FirstOrDefault(a => a.Attribute == stat)?.BaseValue ?? 0))
            .Select(value => Math.Max(0L, (long)value))
            .ToArray();
        var total = invested.Sum() + points;
        var amounts = new int[StatAttributes.Length];
        for (var point = 0; point < points; point++)
        {
            var best = -1;
            var bestDeficit = 0.0;
            for (var i = 0; i < StatAttributes.Length; i++)
            {
                var deficit = (total * percentages[i] / 100.0) - invested[i] - amounts[i];
                if (percentages[i] > 0 && (best < 0 || deficit > bestDeficit))
                {
                    best = i;
                    bestDeficit = deficit;
                }
            }

            if (best < 0)
            {
                break;
            }

            amounts[best]++;
        }

        for (var i = 0; i < StatAttributes.Length; i++)
        {
            if (amounts[i] > 0)
            {
                await IncreaseStatsAction.IncreaseStatsAsync(spectre, StatAttributes[i], (ushort)Math.Min(amounts[i], ushort.MaxValue)).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Dismisses all summoned spectres of a player.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The task.</returns>
    internal static async ValueTask DismissAllAsync(Player owner)
    {
        if (!Owners.TryRemove(owner, out var state))
        {
            return;
        }

        foreach (var kind in state.Spectres.Keys.ToList())
        {
            if (state.Spectres.TryRemove(kind, out var spectre))
            {
                await StopAsync(spectre).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Dismisses the summoned spectres of a player which follow the player, but not the released ones.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The task.</returns>
    internal static async ValueTask DismissFollowersAsync(Player owner)
    {
        if (!Owners.TryGetValue(owner, out var state))
        {
            return;
        }

        foreach (var (kind, spectre) in state.Spectres.ToList())
        {
            if (!spectre.IsReleased && state.Spectres.TryRemove(kind, out _))
            {
                await StopAsync(spectre).ConfigureAwait(false);
            }
        }

        foreach (var kind in state.HiddenKinds.Keys.ToList())
        {
            state.HiddenKinds.TryRemove(kind, out _);
        }
    }

    /// <summary>
    /// Gets the name of a kind of spectres, as shown to the players.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The name.</returns>
    internal static string GetKindName(SpectreKind kind) => SpectreClasses.GetName(kind);

    /// <summary>
    /// Gets the login name of the hidden account which holds the spectres of the characters of an account.
    /// </summary>
    /// <param name="ownerAccount">The account of the owner.</param>
    /// <returns>The login name.</returns>
    internal static string GetLoginName(Account ownerAccount)
    {
        // A hash of the whole id, because ids may differ in a few bytes only. The login name has up to 10 characters.
        var hash = BinaryPrimitives.ReadUInt64LittleEndian(SHA256.HashData(ownerAccount.GetId().ToByteArray()));
        var name = new char[8];
        for (var i = 0; i < name.Length; i++)
        {
            name[i] = "0123456789abcdefghijklmnopqrstuvwxyz"[(int)(hash % 36)];
            hash /= 36;
        }

        return LoginPrefix + new string(name);
    }

    /// <summary>
    /// Sends the state of the spectres of a player to the spectre window of the player's client.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The task.</returns>
    internal static async ValueTask SendPanelAsync(Player owner)
    {
        if (owner is SpectrePlayer)
        {
            return;
        }

        var spectres = Owners.TryGetValue(owner, out var state) ? state.Spectres : null;
        var character = owner.SelectedCharacter;
        var entries = SpectreClasses.AllKinds
            .Select(kind =>
            {
                var victories = character is null ? 0 : SpectreProgress.GetVictories(character, kind);
                return (spectres?.TryGetValue(kind, out var spectre) == true ? CreatePanelEntry(spectre, victories) : null)
                       ?? SpectrePanelEntry.NotSummoned(kind, victories);
            })
            .ToList();
        await owner.InvokeViewPlugInAsync<IShowSpectresPlugIn>(p => p.ShowSpectrePanelAsync(entries)).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends the state of the spectres of a player to the spectre window, with the bags and helpers of the summoned spectres.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The task.</returns>
    internal static async ValueTask SendWindowAsync(Player owner)
    {
        await SendPanelAsync(owner).ConfigureAwait(false);
        foreach (var spectre in GetSpectres(owner))
        {
            spectre.PendingBotActions.Enqueue(async () =>
            {
                await SendBagAsync(spectre).ConfigureAwait(false);
                await SendHelperAsync(spectre).ConfigureAwait(false);
                if (spectre.IsReleased)
                {
                    await SendReleaseAsync(owner, spectre.Kind, false).ConfigureAwait(false);
                }
            });
        }
    }

    /// <summary>
    /// Sends where a spectre of a player farms, if it's released, and optionally the maps to which the player can release it.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="withMaps">If set, the maps are sent, too.</param>
    /// <returns>The task.</returns>
    internal static async ValueTask SendReleaseAsync(Player owner, SpectreKind kind, bool withMaps)
    {
        var target = Owners.TryGetValue(owner, out var state) && state.Spectres.TryGetValue(kind, out var spectre) ? spectre.ReleaseTarget : null;
        var targetName = target is null ? string.Empty : SpectreRelease.GetName(owner, target.Map);
        var maps = withMaps ? SpectreRelease.GetMaps(owner) : [];
        await owner.InvokeViewPlugInAsync<IShowSpectresPlugIn>(p => p.ShowSpectreReleaseAsync(kind, target, targetName, withMaps, maps)).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends the bag of a spectre to the spectre window of its owner.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <returns>The task.</returns>
    internal static async ValueTask SendBagAsync(SpectrePlayer spectre)
    {
        if (spectre.Inventory is not { } inventory)
        {
            return;
        }

        var items = inventory.Items.Where(i => i.ItemSlot >= InventoryConstants.EquippableSlotsCount).OrderBy(i => i.ItemSlot).ToList();
        await spectre.Owner.InvokeViewPlugInAsync<IShowSpectresPlugIn>(p => p.ShowSpectreBagAsync(spectre.Kind, spectre.Money, items)).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends the helper of a spectre to the spectre window of its owner.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <returns>The task.</returns>
    internal static async ValueTask SendHelperAsync(SpectrePlayer spectre)
    {
        var skills = GetSkills(spectre);
        var clientClass = GetClientClass(spectre.SelectedCharacter?.CharacterClass?.Number ?? SpectreClasses.GetClassNumber(spectre.Kind));
        await spectre.Owner.InvokeViewPlugInAsync<IShowSpectresPlugIn>(p => p.ShowSpectreHelperAsync(spectre.Kind, clientClass, spectre.HelperConfiguration, skills)).ConfigureAwait(false);
    }

    /// <summary>
    /// Summons a spectre of the player, or dismisses it, if it's already summoned.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <returns>The task.</returns>
    internal async ValueTask ToggleAsync(Player owner, SpectreKind kind)
    {
        if (Owners.TryGetValue(owner, out var released) && released.Spectres.TryGetValue(kind, out var releasedSpectre) && releasedSpectre.IsReleased)
        {
            // The summon button brings a released spectre back.
            await RecallAsync(owner, releasedSpectre).ConfigureAwait(false);
            return;
        }

        if (Owners.TryGetValue(owner, out var existing) && (existing.Spectres.ContainsKey(kind) || existing.HiddenKinds.TryRemove(kind, out _)))
        {
            await DismissAsync(owner, kind).ConfigureAwait(false);
            await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(kind)} se fue.").ConfigureAwait(false);
            await SendPanelAsync(owner).ConfigureAwait(false);
            return;
        }

        await this.SummonAsync(owner, kind).ConfigureAwait(false);

        // With the bag and the helper: the window may be open, and its helper button waits for them.
        await SendWindowAsync(owner).ConfigureAwait(false);
    }

    /// <summary>
    /// Summons a spectre of the player.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <returns>The task.</returns>
    internal async ValueTask SummonAsync(Player owner, SpectreKind kind)
    {
        if (this.Configuration is not { } configuration || owner is SpectrePlayer || owner.Account is null || owner.SelectedCharacter is null)
        {
            return;
        }

        if (IsInMiniGameOrDuel(owner) || owner.CurrentMap is null)
        {
            await owner.ShowBlueMessageAsync("No podes invocar espectros aca.").ConfigureAwait(false);
            return;
        }

        if (!SpectreProgress.IsUnlocked(owner.SelectedCharacter, kind))
        {
            await owner.ShowBlueMessageAsync($"Primero tenes que vencer al espectro {GetKindName(kind)} en el refugio de los espectros (Guardian en Lorencia).").ConfigureAwait(false);
            return;
        }

        if (owner.GetPlayerParty() is not null)
        {
            await owner.ShowBlueMessageAsync("No podes invocar espectros estando en party con otros jugadores.").ConfigureAwait(false);
            return;
        }

        if (DeathCooldowns.TryGetValue((owner.SelectedCharacter.Name, kind), out var summonableAt))
        {
            var left = summonableAt - DateTime.UtcNow;
            if (left > TimeSpan.Zero)
            {
                await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(kind)} murio. Podes volver a invocarlo en {FormatTime(left)}.").ConfigureAwait(false);
                return;
            }

            DeathCooldowns.TryRemove((owner.SelectedCharacter.Name, kind), out _);
        }

        var state = Owners.GetOrAdd(owner, _ => new OwnerState());
        if (!state.TryEnter())
        {
            return;
        }

        try
        {
            if (state.Spectres.ContainsKey(kind))
            {
                return;
            }

            if (state.Spectres.Count >= configuration.MaximumActiveSpectres)
            {
                await owner.ShowBlueMessageAsync($"Ya tenes {configuration.MaximumActiveSpectres} espectros invocados.").ConfigureAwait(false);
                return;
            }

            if (await SpawnAsync(owner, kind, configuration).ConfigureAwait(false) is not { } spectre)
            {
                await owner.ShowBlueMessageAsync("No se pudo invocar el espectro.").ConfigureAwait(false);
                return;
            }

            if (MustHide(owner))
            {
                // It waits outside of the map until the owner leaves the safezone (see ExecuteTaskAsync).
                spectre.PendingBotActions.Enqueue(spectre.ParkAsync);
                await owner.ShowBlueMessageAsync($"Invocaste a tu espectro {GetKindName(kind)} {spectre.Name}. Va a aparecer cuando salgas de la zona segura.").ConfigureAwait(false);
            }
            else
            {
                await owner.ShowBlueMessageAsync($"Invocaste a tu espectro {GetKindName(kind)} {spectre.Name}.").ConfigureAwait(false);
            }
        }
        finally
        {
            state.Exit();
        }
    }

    /// <summary>
    /// Releases a summoned spectre with enough resets (see <see cref="SpectreRelease"/>): it leaves the party and
    /// farms on its own around the coordinate of the map, until the owner calls it back with the summon button.
    /// A released spectre can be sent to another place the same way.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="mapNumber">The number of the map.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <returns>The task.</returns>
    internal async ValueTask ReleaseAsync(Player owner, SpectreKind kind, byte mapNumber, byte x, byte y)
    {
        if (this.Configuration is not { } configuration)
        {
            return;
        }

        var name = GetKindName(kind);
        if (!Owners.TryGetValue(owner, out var state) || !state.Spectres.TryGetValue(kind, out var spectre) || spectre.Attributes is not { } attributes)
        {
            await owner.ShowBlueMessageAsync($"Primero invoca a tu espectro {name}.").ConfigureAwait(false);
            return;
        }

        if (configuration.ReleaseRequiredResets <= 0 || attributes[Stats.Resets] < configuration.ReleaseRequiredResets)
        {
            await owner.ShowBlueMessageAsync(configuration.ReleaseRequiredResets <= 0
                ? "La liberacion de espectros no esta activada."
                : $"Tu espectro {name} necesita {configuration.ReleaseRequiredResets} resets para ser liberado.").ConfigureAwait(false);
            return;
        }

        if (SpectreRelease.GetMaps(owner).All(map => map.Number != mapNumber)
            || await owner.GameContext.GetMapAsync(mapNumber).ConfigureAwait(false) is not { } map)
        {
            await owner.ShowBlueMessageAsync($"Tu espectro {name} no puede ir a ese mapa.").ConfigureAwait(false);
            return;
        }

        if (SpectreRelease.FindTarget(map, x, y) is not { } target)
        {
            await owner.ShowBlueMessageAsync($"Tu espectro {name} no puede pararse ahi. Elegi un spot del mapa.").ConfigureAwait(false);
            return;
        }

        var mapName = SpectreRelease.GetName(owner, map.Definition);
        spectre.PendingBotActions.Enqueue(async () =>
        {
            var wasReleased = spectre.IsReleased;
            await spectre.ReleaseToAsync(target).ConfigureAwait(false);
            await owner.ShowBlueMessageAsync(wasReleased
                ? $"Tu espectro {name} se fue a {mapName} ({target.Position.X}, {target.Position.Y})."
                : $"Liberaste a tu espectro {name}: se fue a {mapName} ({target.Position.X}, {target.Position.Y}). Traelo con Invocar.").ConfigureAwait(false);
            await SendPanelAsync(owner).ConfigureAwait(false);
            await SendReleaseAsync(owner, kind, false).ConfigureAwait(false);
        });
    }

    /// <summary>
    /// Sends the monster spots of a map to the client, for the map where the player chooses where a spectre farms.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="mapNumber">The number of the map.</param>
    /// <returns>The task.</returns>
    internal async ValueTask SendSpotsAsync(Player owner, byte mapNumber)
    {
        if (SpectreRelease.GetMaps(owner).All(map => map.Number != mapNumber)
            || owner.GameContext.Configuration.Maps.FirstOrDefault(map => map.Number == mapNumber) is not { } definition)
        {
            return;
        }

        var spots = SpectreRelease.GetSpots(owner, definition);
        await owner.InvokeViewPlugInAsync<IShowSpectresPlugIn>(p => p.ShowSpectreSpotsAsync(mapNumber, spots)).ConfigureAwait(false);
    }

    /// <summary>
    /// For tests of game masters: gives a summoned spectre a number of resets, as if it just did its last reset
    /// (level after reset, base stats and the points of all its resets, spent by its percentages).
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="resets">The resets.</param>
    /// <returns>The task.</returns>
    internal async ValueTask SetResetsAsync(Player owner, SpectreKind kind, int resets)
    {
        if (BotResetHandler.GetResetConfiguration(owner.GameContext) is not { } resetConfiguration)
        {
            await owner.ShowBlueMessageAsync("Los resets no estan activados.").ConfigureAwait(false);
            return;
        }

        if (!Owners.TryGetValue(owner, out var state) || !state.Spectres.TryGetValue(kind, out var spectre))
        {
            await owner.ShowBlueMessageAsync($"Primero invoca a tu espectro {GetKindName(kind)}.").ConfigureAwait(false);
            return;
        }

        spectre.PendingBotActions.Enqueue(async () =>
        {
            if (spectre.Attributes is not { } attributes || spectre.SelectedCharacter is not { CharacterClass: { } characterClass } character)
            {
                return;
            }

            var pointsPerReset = (int)attributes[Stats.PointsPerReset];
            long points = 0;
            if (resets > 0 && resetConfiguration.ReplacePointsPerReset)
            {
                points = ResetProgressionCalculator.Calculate(resets - 1, pointsPerReset, resetConfiguration).TotalPointsAfterReset;
            }
            else
            {
                for (var reset = 0; reset < resets; reset++)
                {
                    points += ResetProgressionCalculator.Calculate(reset, pointsPerReset, resetConfiguration).PointsForReset;
                }
            }

            attributes[Stats.Resets] = resets;
            attributes[Stats.Level] = resetConfiguration.LevelAfterReset;
            character.Experience = 0;
            foreach (var stat in characterClass.StatAttributes.Where(s => s.IncreasableByPlayer))
            {
                attributes[stat.Attribute] = stat.BaseValue;
            }

            character.LevelUpPoints = (int)Math.Min(points, int.MaxValue);
            await SpendStatPointsAsync(spectre).ConfigureAwait(false);
            await spectre.SaveProgressAsync().ConfigureAwait(false);
            await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(kind)} ahora tiene {resets} resets (nivel {resetConfiguration.LevelAfterReset}).").ConfigureAwait(false);
            await SendPanelAsync(owner).ConfigureAwait(false);
        });
    }

    /// <summary>
    /// For tests of game masters: puts all rivals of the owner at the last duel (8 victories each, the rivals at the
    /// highest tier), so the owner can see how they cast their buff in the scene and fight them.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The task.</returns>
    internal async ValueTask MaxOutAsync(Player owner)
    {
        foreach (var kind in SpectreClasses.AllKinds)
        {
            SpectreProgress.SetVictories(owner, kind, SpectreProgress.MaximumVictories - 1);
        }

        await SendPanelAsync(owner).ConfigureAwait(false);
        await owner.ShowBlueMessageAsync("Todos los rivales estan en la ultima pelea. Entra (o volve a entrar) al refugio para verlos.").ConfigureAwait(false);
    }

    /// <summary>
    /// Shows the summoned spectres of a player, with their level, resets and stat percentages.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The task.</returns>
    internal async ValueTask ShowInfoAsync(Player owner)
    {
        var spectres = GetSpectres(owner);
        if (spectres.Count == 0)
        {
            await owner.ShowBlueMessageAsync("No tenes espectros invocados.").ConfigureAwait(false);
            return;
        }

        foreach (var spectre in spectres.OrderBy(s => s.Kind))
        {
            var character = spectre.SelectedCharacter!;
            var percentages = GetStatPercentages(character, spectre.Kind);
            var hasLeadership = SpectreClasses.HasLeadership(spectre.Kind);
            await owner.ShowBlueMessageAsync(
                $"{GetKindName(spectre.Kind)} {spectre.Name}: nivel {spectre.Level} ({character.Experience} exp), resets {(int)(spectre.Attributes?[Stats.Resets] ?? 0)}, "
                + $"FUE {Stat(Stats.BaseStrength)} AGI {Stat(Stats.BaseAgility)} VIT {Stat(Stats.BaseVitality)} ENE {Stat(Stats.BaseEnergy)}"
                + (hasLeadership ? $" CMD {Stat(Stats.BaseLeadership)}" : string.Empty)
                + $", reparte {FormatPercentages(spectre.Kind, percentages)}").ConfigureAwait(false);

            int Stat(AttributeDefinition attribute) => (int)(spectre.Attributes?[attribute] ?? 0);
        }
    }

    /// <summary>
    /// Sets the stat percentages by which a summoned spectre spends its level up points.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="percentages">The percentages of strength, agility, vitality, energy and (only for the lord) leadership.</param>
    /// <returns>The task.</returns>
    internal async ValueTask SetStatPercentagesAsync(Player owner, SpectreKind kind, IReadOnlyList<int> percentages)
    {
        var hasLeadership = SpectreClasses.HasLeadership(kind);
        var values = percentages.Count == StatAttributes.Length - 1 ? [.. percentages, 0] : percentages.ToList();
        if (values.Count != StatAttributes.Length || values.Any(p => p < 0) || values.Sum() != 100 || (!hasLeadership && values[^1] != 0))
        {
            await owner.ShowBlueMessageAsync(hasLeadership
                ? "Los porcentajes de FUE, AGI, VIT, ENE y CMD tienen que sumar 100."
                : "Los porcentajes de FUE, AGI, VIT y ENE tienen que sumar 100.").ConfigureAwait(false);
            return;
        }

        if (!Owners.TryGetValue(owner, out var state) || !state.Spectres.TryGetValue(kind, out var spectre))
        {
            await owner.ShowBlueMessageAsync($"Primero invoca a tu espectro {GetKindName(kind)}.").ConfigureAwait(false);
            return;
        }

        spectre.PendingBotActions.Enqueue(async () =>
        {
            if (spectre.SelectedCharacter is { } character)
            {
                character.KeyConfiguration = [StatPercentagesMarker, .. values.Select(p => (byte)p)];
                await SpendStatPointsAsync(spectre).ConfigureAwait(false);
                await SendPanelAsync(owner).ConfigureAwait(false);
            }
        });

        await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(kind)} reparte sus puntos: {FormatPercentages(kind, values.Select(p => (byte)p).ToArray())}.").ConfigureAwait(false);
    }

    /// <summary>
    /// Resets a summoned spectre, by the rules of the reset feature. The owner pays the costs.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <returns>The task.</returns>
    internal async ValueTask ResetAsync(Player owner, SpectreKind kind)
    {
        if (BotResetHandler.GetResetConfiguration(owner.GameContext) is not { } resetConfiguration)
        {
            await owner.ShowBlueMessageAsync("Los resets no estan activados.").ConfigureAwait(false);
            return;
        }

        if (!Owners.TryGetValue(owner, out var state) || !state.Spectres.TryGetValue(kind, out var spectre) || spectre.Attributes is not { } attributes)
        {
            await owner.ShowBlueMessageAsync($"Primero invoca a tu espectro {GetKindName(kind)}.").ConfigureAwait(false);
            return;
        }

        if (!BotResetHandler.IsResetDue(spectre, resetConfiguration))
        {
            var required = ResetProgressionCalculator.GetRequiredLevel(resetConfiguration, (int)attributes[Stats.Resets] + 1);
            await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(kind)} necesita nivel {required} para resetear.").ConfigureAwait(false);
            return;
        }

        var progression = ResetProgressionCalculator.Calculate((int)attributes[Stats.Resets], (int)attributes[Stats.PointsPerReset], resetConfiguration);
        if (!await TryConsumeResetCostsAsync(owner, resetConfiguration, progression).ConfigureAwait(false))
        {
            return;
        }

        spectre.PendingBotActions.Enqueue(async () =>
        {
            if (await BotResetHandler.TryResetAsync(spectre, resetConfiguration, false).ConfigureAwait(false))
            {
                await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(kind)} ahora tiene {(int)(spectre.Attributes?[Stats.Resets] ?? 0)} resets.").ConfigureAwait(false);
                await SendPanelAsync(owner).ConfigureAwait(false);
            }
        });
    }

    /// <summary>
    /// Equips an item of the inventory of a player on a summoned spectre of the player.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="inventorySlot">The slot of the item in the inventory of the owner.</param>
    /// <returns>The task.</returns>
    internal ValueTask EquipAsync(Player owner, SpectreKind kind, byte inventorySlot)
        => ChangeEquipmentAsync(owner, kind, spectre => SpectreEquipment.EquipAsync(spectre, inventorySlot));

    /// <summary>
    /// Takes an item off a summoned spectre of a player and puts it into the inventory of the player.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="equipmentSlot">The equipment slot of the spectre.</param>
    /// <param name="targetSlot">The slot of the inventory of the player where the item was dropped, or <c>null</c>.</param>
    /// <returns>The task.</returns>
    internal ValueTask UnequipAsync(Player owner, SpectreKind kind, byte equipmentSlot, byte? targetSlot = null)
        => ChangeEquipmentAsync(owner, kind, spectre => SpectreEquipment.UnequipAsync(spectre, equipmentSlot, targetSlot));

    /// <summary>
    /// Gives an item of the inventory of a player to a summoned spectre of the player: the spectre equips it if it can,
    /// otherwise it goes into its bag.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="inventorySlot">The slot of the item in the inventory of the owner.</param>
    /// <returns>The task.</returns>
    internal ValueTask GiveAsync(Player owner, SpectreKind kind, byte inventorySlot)
        => ChangeAsync(owner, kind, async spectre =>
        {
            var item = owner.Inventory?.GetItem(inventorySlot);
            var canEquip = item?.Definition is { ItemSlot.ItemSlots.Count: > 0 } definition
                           && definition.QualifiedCharacters.Contains(spectre.SelectedCharacter!.CharacterClass!)
                           && spectre.CompliesRequirements(item);
            return canEquip
                ? await SpectreEquipment.EquipAsync(spectre, inventorySlot).ConfigureAwait(false)
                : await SpectreBag.StoreAsync(spectre, inventorySlot).ConfigureAwait(false);
        });

    /// <summary>
    /// Puts an item of the inventory of a player into the bag of a summoned spectre of the player.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="inventorySlot">The slot of the item in the inventory of the owner.</param>
    /// <param name="targetSlot">The slot of the bag where the item was dropped, or <c>null</c>.</param>
    /// <returns>The task.</returns>
    internal ValueTask StoreAsync(Player owner, SpectreKind kind, byte inventorySlot, byte? targetSlot = null)
        => ChangeAsync(owner, kind, spectre => SpectreBag.StoreAsync(spectre, inventorySlot, targetSlot));

    /// <summary>
    /// Takes an item out of the bag of a summoned spectre of a player, into the inventory of the player.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="bagSlot">The slot of the item in the inventory of the spectre, or <c>null</c> for all items.</param>
    /// <param name="targetSlot">The slot of the inventory of the player where the item was dropped, or <c>null</c>.</param>
    /// <returns>The task.</returns>
    internal ValueTask TakeAsync(Player owner, SpectreKind kind, byte? bagSlot, byte? targetSlot = null)
        => ChangeAsync(owner, kind, spectre => bagSlot is { } slot ? SpectreBag.TakeAsync(spectre, slot, targetSlot) : SpectreBag.TakeAllAsync(spectre));

    /// <summary>
    /// Moves an item inside the inventory of a summoned spectre of a player (see <see cref="SpectreBag.MoveAsync"/>).
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="fromSlot">The slot of the item in the inventory of the spectre.</param>
    /// <param name="toSlot">The slot where the item was dropped.</param>
    /// <returns>The task.</returns>
    internal ValueTask MoveAsync(Player owner, SpectreKind kind, byte fromSlot, byte toSlot)
        => ChangeAsync(owner, kind, spectre => SpectreBag.MoveAsync(spectre, fromSlot, toSlot));

    /// <summary>
    /// Lets a summoned spectre of a player equip an item of its bag.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="bagSlot">The slot of the item in the inventory of the spectre.</param>
    /// <returns>The task.</returns>
    internal ValueTask EquipFromBagAsync(Player owner, SpectreKind kind, byte bagSlot)
        => ChangeAsync(owner, kind, spectre => SpectreBag.EquipAsync(spectre, bagSlot));

    /// <summary>
    /// Gives the zen of a summoned spectre of a player to the player.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <returns>The task.</returns>
    internal ValueTask TakeMoneyAsync(Player owner, SpectreKind kind)
        => ChangeAsync(owner, kind, SpectreBag.TakeMoneyAsync);

    /// <summary>
    /// Saves the MU Helper configuration of a summoned spectre of a player, which the MU Helper window of the client sent
    /// with the usual save request (see <see cref="SpectreHelperConfiguration"/>).
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="data">The configuration.</param>
    /// <returns>The task.</returns>
    internal ValueTask SetHelperAsync(Player owner, SpectreKind kind, byte[] data)
        => ChangeAsync(owner, kind, spectre => SaveHelperAsync(spectre, data), allowReleased: true);

    private static async ValueTask<string?> SaveHelperAsync(SpectrePlayer spectre, byte[] data)
    {
        if (spectre.SelectedCharacter is not { } character)
        {
            return null;
        }

        spectre.HelperConfiguration.Set(data);
        spectre.HelperConfiguration.Save(character);
        await spectre.PersistenceContext.SaveChangesAsync().ConfigureAwait(false);
        await SendHelperAsync(spectre).ConfigureAwait(false);
        return $"Guardaste el helper de tu espectro {GetKindName(spectre.Kind)}.";
    }

    private static bool IsInGame(Player player)
    {
        var state = player.PlayerState.CurrentState;
        return player.SelectedCharacter is not null
               && state != PlayerState.Finished
               && state != PlayerState.Disconnected
               && state != PlayerState.CharacterSelection
               && state != PlayerState.Authenticated
               && state != PlayerState.LoginScreen
               && state != PlayerState.Initial;
    }

    private static string FormatPercentages(SpectreKind kind, IReadOnlyList<byte> percentages)
        => $"FUE {percentages[0]}% AGI {percentages[1]}% VIT {percentages[2]}% ENE {percentages[3]}%"
           + (SpectreClasses.HasLeadership(kind) ? $" CMD {percentages[4]}%" : string.Empty);

    private static SpectrePanelEntry? CreatePanelEntry(SpectrePlayer spectre, int victories)
    {
        if (spectre.SelectedCharacter is not { } character || spectre.Attributes is not { } attributes || spectre.Inventory is not { } inventory)
        {
            return null;
        }

        var equipment = Enumerable.Range(0, SpectrePanelEntry.EquipmentSlots).Select(slot => inventory.GetItem((byte)slot)).ToArray();
        return new SpectrePanelEntry(
            spectre.Kind,
            victories,
            true,
            spectre.Name,
            (int)attributes[Stats.Level],
            (int)attributes[Stats.Resets],
            character.LevelUpPoints,
            StatAttributes.Select(stat => (int)attributes[stat]).ToArray(),
            GetStatPercentages(character, spectre.Kind),
            equipment,
            equipment.Select(item => item is null ? string.Empty : SpectreEquipment.Describe(item)).ToArray(),
            GetReleaseFlags(spectre));
    }

    private static byte GetReleaseFlags(SpectrePlayer spectre)
    {
        var flags = SpectrePanelEntry.ReleaseNone;
        var required = spectre.Configuration.ReleaseRequiredResets;
        if (required > 0 && (spectre.Attributes?[Stats.Resets] ?? 0) >= required)
        {
            flags |= SpectrePanelEntry.ReleaseAllowed;
        }

        if (spectre.IsReleased)
        {
            flags |= SpectrePanelEntry.ReleaseActive;
        }

        return flags;
    }

    private static async ValueTask ShowReleasedAsync(Player owner, SpectrePlayer spectre)
    {
        var place = spectre.ReleaseTarget is { } target ? $" en {SpectreRelease.GetName(owner, target.Map)}" : string.Empty;
        await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(spectre.Kind)} esta liberado{place}. Traelo con Invocar para cambiar su equipo o su bolsa.").ConfigureAwait(false);
    }

    /// <summary>
    /// Brings a released spectre back to its owner: it joins the party again and follows the owner.
    /// </summary>
    private static async ValueTask RecallAsync(Player owner, SpectrePlayer spectre)
    {
        if (owner.GetPlayerParty() is not null)
        {
            await owner.ShowBlueMessageAsync("No podes traer a tu espectro estando en party con otros jugadores.").ConfigureAwait(false);
            return;
        }

        if (IsInMiniGameOrDuel(owner))
        {
            await owner.ShowBlueMessageAsync("No podes traer a tu espectro desde un evento o un duelo.").ConfigureAwait(false);
            return;
        }

        spectre.PendingBotActions.Enqueue(async () =>
        {
            if (!spectre.IsReleased)
            {
                return;
            }

            // It joins the party while it's still released, so that the maintenance (ExecuteTaskAsync) never sees a
            // following spectre outside of the party.
            if (!await SpectreParty.JoinOwnerAsync(spectre).ConfigureAwait(false))
            {
                await owner.ShowBlueMessageAsync("Tu espectro no pudo entrar a tu party.").ConfigureAwait(false);
                return;
            }

            await spectre.ReturnToOwnerAsync().ConfigureAwait(false);
            await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(spectre.Kind)} volvio con vos.").ConfigureAwait(false);
            await SendPanelAsync(owner).ConfigureAwait(false);
            await SendReleaseAsync(owner, spectre.Kind, false).ConfigureAwait(false);
        });
    }

    private static async ValueTask ChangeEquipmentAsync(Player owner, SpectreKind kind, Func<SpectrePlayer, ValueTask<string>> change)
    {
        if (!Owners.TryGetValue(owner, out var state) || !state.Spectres.TryGetValue(kind, out var spectre))
        {
            await owner.ShowBlueMessageAsync($"Primero invoca a tu espectro {GetKindName(kind)}.").ConfigureAwait(false);
            return;
        }

        if (spectre.IsReleased)
        {
            await ShowReleasedAsync(owner, spectre).ConfigureAwait(false);
            return;
        }

        // Within the tick of the spectre, so that its equipment doesn't change during its combat.
        spectre.PendingBotActions.Enqueue(async () =>
        {
            string message;
            try
            {
                message = await owner.RunPersistenceExclusiveAsync(() => change(spectre)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                owner.Logger.LogError(ex, "Error while changing the equipment of the spectre {Name}.", spectre.Name);
                message = "No se pudo cambiar el equipo del espectro.";
            }

            await owner.ShowBlueMessageAsync(message).ConfigureAwait(false);
            await SendPanelAsync(owner).ConfigureAwait(false);
        });
    }

    private static async ValueTask ChangeAsync(Player owner, SpectreKind kind, Func<SpectrePlayer, ValueTask<string?>> change, bool allowReleased = false)
    {
        if (!Owners.TryGetValue(owner, out var state) || !state.Spectres.TryGetValue(kind, out var spectre))
        {
            await owner.ShowBlueMessageAsync($"Primero invoca a tu espectro {GetKindName(kind)}.").ConfigureAwait(false);
            return;
        }

        if (spectre.IsReleased && !allowReleased)
        {
            // Its bag holds what it farmed: it comes back first, so that nothing is moved over the distance.
            await ShowReleasedAsync(owner, spectre).ConfigureAwait(false);
            await SendBagAsync(spectre).ConfigureAwait(false);
            return;
        }

        // Within the tick of the spectre, so that its inventory doesn't change during its combat or loot.
        spectre.PendingBotActions.Enqueue(async () =>
        {
            string? message;
            try
            {
                message = await owner.RunPersistenceExclusiveAsync(() => change(spectre)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                owner.Logger.LogError(ex, "Error while changing the inventory of the spectre {Name}.", spectre.Name);
                message = "No se pudo cambiar el inventario del espectro.";
            }

            if (message is not null)
            {
                await owner.ShowBlueMessageAsync(message).ConfigureAwait(false);
            }

            await SendPanelAsync(owner).ConfigureAwait(false);
            await SendBagAsync(spectre).ConfigureAwait(false);
        });
    }

    private static IReadOnlyList<ushort> GetSkills(SpectrePlayer spectre)
        => spectre.SkillList?.Skills
               .Where(entry => entry.Skill is not null)
               .Select(entry => (ushort)entry.Skill!.Number)
               .Distinct()
               .Take(MaximumHelperSkills)
               .ToList()
           ?? [];

    /// <summary>
    /// Gets the class as the client encodes it (like <c>ChangeServerClassTypeToClientClassType</c> of the client):
    /// the base class in the bits 0-2, the second class in bit 3 and the third class in bit 4.
    /// </summary>
    private static byte GetClientClass(byte classNumber)
        => (byte)((classNumber >> 2) | (((classNumber >> 1) & 1) << 3) | ((classNumber & 1) << 4));

    private static void Park(OwnerState state)
    {
        foreach (var spectre in state.Spectres.Values.Where(s => !s.IsParked && !s.IsReleased))
        {
            spectre.PendingBotActions.Enqueue(spectre.ParkAsync);
        }
    }

    private static void Unpark(OwnerState state)
    {
        foreach (var spectre in state.Spectres.Values.Where(s => s.IsParked))
        {
            spectre.PendingBotActions.Enqueue(spectre.UnparkAsync);
        }
    }

    private static bool GetsMasterExperience(Player player)
        => player.SelectedCharacter?.CharacterClass?.IsMasterClass == true
           && player.Level >= player.GameContext.Configuration.MaximumLevel;

    private static bool IsInMiniGameOrDuel(Player owner) => owner.CurrentMiniGame is not null || owner.DuelRoom is not null;

    private static bool MustHide(Player owner) => IsInMiniGameOrDuel(owner) || owner.IsAtSafezone();

    private static byte[] GetStatPercentages(Character character, SpectreKind kind)
    {
        // The first version of the spectres stored four percentages, without leadership.
        if (character.KeyConfiguration is { Length: 5 or 6 } data && data[0] == StatPercentagesMarker)
        {
            return data.Length == 6 ? data[1..] : [.. data[1..], 0];
        }

        return SpectreClasses.GetDefaultStatPercentages(kind);
    }

    private static async ValueTask HideAsync(Player owner, OwnerState state)
    {
        foreach (var kind in state.Spectres.Where(entry => !entry.Value.IsReleased).Select(entry => entry.Key).ToList())
        {
            if (state.Spectres.TryRemove(kind, out var spectre))
            {
                state.HiddenKinds[kind] = true;
                await StopAsync(spectre).ConfigureAwait(false);
            }
        }
    }

    private static async ValueTask ShowAgainAsync(Player owner, OwnerState state, SpectreConfiguration configuration)
    {
        foreach (var kind in state.HiddenKinds.Keys.ToList())
        {
            state.HiddenKinds.TryRemove(kind, out _);
            if (state.Spectres.Count < configuration.MaximumActiveSpectres)
            {
                await SpawnAsync(owner, kind, configuration).ConfigureAwait(false);
            }
        }
    }

    private static async ValueTask DismissAsync(Player owner, SpectreKind kind)
    {
        if (Owners.TryGetValue(owner, out var state) && state.Spectres.TryRemove(kind, out var spectre))
        {
            await StopAsync(spectre).ConfigureAwait(false);
        }
    }

    private static async ValueTask StopAsync(SpectrePlayer spectre)
    {
        try
        {
            await SpectreParty.LeaveAsync(spectre).ConfigureAwait(false);
            await spectre.StopAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            spectre.Logger.LogError(ex, "Error while stopping the spectre {Name}.", spectre.Name);
        }
        finally
        {
            await spectre.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async ValueTask<SpectrePlayer?> SpawnAsync(Player owner, SpectreKind kind, SpectreConfiguration configuration)
    {
        if (!Owners.TryGetValue(owner, out var state))
        {
            return null;
        }

        var characterName = await GetOrCreateCharacterAsync(owner, kind).ConfigureAwait(false);
        if (characterName is null)
        {
            return null;
        }

        var spectre = new SpectrePlayer(owner.GameContext, owner, kind, configuration);
        if (!state.Spectres.TryAdd(kind, spectre))
        {
            await spectre.DisposeAsync().ConfigureAwait(false);
            return null;
        }

        if (!await spectre.InitializeAsync(GetLoginName(owner.Account!), characterName).ConfigureAwait(false))
        {
            state.Spectres.TryRemove(kind, out _);
            await spectre.DisposeAsync().ConfigureAwait(false);
            return null;
        }

        if (!await SpectreParty.JoinOwnerAsync(spectre).ConfigureAwait(false))
        {
            state.Spectres.TryRemove(kind, out _);
            await StopAsync(spectre).ConfigureAwait(false);
            await owner.ShowBlueMessageAsync("Tu espectro no pudo entrar a tu party.").ConfigureAwait(false);
            return null;
        }

        // Points which were earned while the spectre wasn't summoned, e.g. after a change of the percentages.
        BotSkillProgressionPlugIn.CatchUpPendingProgress(spectre);
        spectre.Died += (_, _) => _ = OnSpectreDiedAsync(spectre);
        return spectre;
    }

    /// <summary>
    /// A spectre which a monster killed goes away, and can't be summoned again until its cooldown is over.
    /// </summary>
    private static async Task OnSpectreDiedAsync(SpectrePlayer spectre)
    {
        try
        {
            var owner = spectre.Owner;
            var resets = (int)(spectre.Attributes?[Stats.Resets] ?? 0);
            var cooldown = GetDeathCooldown(resets);
            if (owner.SelectedCharacter is { } character)
            {
                DeathCooldowns[(character.Name, spectre.Kind)] = DateTime.UtcNow + cooldown;
            }

            // Lets the clients show the death before the spectre goes away.
            await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            if (Owners.TryGetValue(owner, out var state) && state.Spectres.TryGetValue(spectre.Kind, out var current) && current == spectre)
            {
                await DismissAsync(owner, spectre.Kind).ConfigureAwait(false);
            }

            await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(spectre.Kind)} murio. Podes volver a invocarlo en {FormatTime(cooldown)}.").ConfigureAwait(false);
            await SendPanelAsync(owner).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            spectre.Logger.LogError(ex, "Error after the death of the spectre {Name}.", spectre.Name);
        }
    }

    /// <summary>
    /// Gets the time after its death until a spectre can be summoned again.
    /// </summary>
    /// <param name="resets">The resets of the spectre.</param>
    /// <returns>The cooldown.</returns>
    private static TimeSpan GetDeathCooldown(int resets)
        => DeathCooldownSteps.First(step => resets >= step.Resets).Cooldown;

    private static string FormatTime(TimeSpan time)
    {
        var seconds = (int)Math.Ceiling(time.TotalSeconds);
        return seconds >= 60
            ? (seconds % 60 == 0 ? $"{seconds / 60} min" : $"{seconds / 60} min {seconds % 60} s")
            : $"{seconds} s";
    }

    private static async ValueTask<string?> GetOrCreateCharacterAsync(Player owner, SpectreKind kind)
    {
        var gameContext = owner.GameContext;
        var ownerAccount = owner.Account!;
        var ownerCharacter = owner.SelectedCharacter!;
        var loginName = GetLoginName(ownerAccount);
        var slot = SpectreClasses.GetCharacterSlot(ownerCharacter.CharacterSlot, kind);
        var highestTier = SpectreProgress.GetVictories(ownerCharacter, kind) - 1;

        using var context = gameContext.PersistenceContextProvider.CreateNewPlayerContext(gameContext.Configuration);
        var account = await context.GetAccountByLoginNameAsync(loginName).ConfigureAwait(false);
        if (account is null)
        {
            account = context.CreateNew<Account>();
            account.LoginName = loginName;
            account.PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString(), 4);
            account.EMail = ownerAccount.LoginName;
            account.Vault = context.CreateNew<ItemStorage>();
        }
        else if (account.EMail != ownerAccount.LoginName)
        {
            owner.Logger.LogError("The spectre account {LoginName} belongs to {Other}, not to {Owner}.", loginName, account.EMail, ownerAccount.LoginName);
            return null;
        }
        else if (account.Characters.FirstOrDefault(c => c.CharacterSlot == slot) is { } existing)
        {
            await GrowAsync(owner, context, existing, kind, highestTier).ConfigureAwait(false);
            return await context.SaveChangesAsync().ConfigureAwait(false) ? existing.Name : null;
        }
        else
        {
            // The spectre is created below.
        }

        var characterClass = gameContext.Configuration.CharacterClasses.FirstOrDefault(c => c.Number == SpectreClasses.GetClassNumber(kind));
        if (characterClass is null)
        {
            owner.Logger.LogError("The character class of the spectre {Kind} doesn't exist.", kind);
            return null;
        }

        var name = await GenerateNameAsync(context, ownerCharacter.Name, kind).ConfigureAwait(false);
        var generator = new BotGenerator(gameContext, owner.Logger);
        var character = generator.CreateCharacter(context, account, name, characterClass, 1, slot, gameContext.ExperienceTable, 0, 0, false, null);
        character.Inventory!.Money = 0;
        character.KeyConfiguration = [StatPercentagesMarker, .. SpectreClasses.GetDefaultStatPercentages(kind)];
        await GrowAsync(owner, context, character, kind, highestTier).ConfigureAwait(false);
        if (!await context.SaveChangesAsync().ConfigureAwait(false))
        {
            return null;
        }

        owner.Logger.LogInformation("Created the spectre {Name} of {Owner}.", name, ownerCharacter.Name);
        return name;
    }

    private static async ValueTask GrowAsync(Player owner, IPlayerContext context, Character character, SpectreKind kind, int highestTier)
    {
        var blocked = await SpectreGrowth.ApplyAsync(context, owner.GameContext.Configuration, character, kind, highestTier).ConfigureAwait(false);
        foreach (var pet in Enum.GetValues<SpectreGrantedPet>().Where(pet => pet != SpectreGrantedPet.None && blocked.HasFlag(pet)))
        {
            var petName = pet switch
            {
                SpectreGrantedPet.DarkRaven => "el Dark Raven (quitale lo que tiene en la otra mano)",
                SpectreGrantedPet.DarkHorse => "el Dark Horse (quitale la mascota)",
                _ => "el Dinorant (quitale la mascota)",
            };
            await owner.ShowBlueMessageAsync($"Tu espectro {GetKindName(kind)} no pudo recibir {petName}.").ConfigureAwait(false);
        }
    }

    private static async ValueTask<string> GenerateNameAsync(IPlayerContext context, string ownerName, SpectreKind kind)
    {
        var suffix = SpectreClasses.GetLetter(kind);

        var baseName = ownerName.Length > 7 ? ownerName[..7] : ownerName;
        for (var i = 0; ; i++)
        {
            var name = i == 0 ? $"{baseName}_{suffix}" : $"{baseName}_{suffix}{i}";
            if (await context.GetAccountIdByCharacterNameAsync(name).ConfigureAwait(false) is null)
            {
                return name;
            }
        }
    }

    private static async ValueTask<bool> TryConsumeResetCostsAsync(Player owner, ResetConfiguration configuration, ResetProgression progression)
    {
        IList<Item> requiredItems = [];
        if (progression.RequiredItemAmount > 0 && configuration.RequiredResetItem is { } requiredDefinition)
        {
            requiredItems = owner.Inventory?.Items
                .Where(item => item.Definition is { } definition
                               && definition.Group == requiredDefinition.Group
                               && definition.Number == requiredDefinition.Number)
                .Take(progression.RequiredItemAmount)
                .ToList() ?? [];
            if (requiredItems.Count < progression.RequiredItemAmount)
            {
                await owner.ShowBlueMessageAsync($"Necesitas {progression.RequiredItemAmount} {requiredDefinition.Name} para resetear al espectro.").ConfigureAwait(false);
                return false;
            }
        }

        if (owner.Money < progression.RequiredZen
            || (progression.RequiredZen > 0 && !owner.TryRemoveMoney(progression.RequiredZen)))
        {
            await owner.ShowBlueMessageAsync($"Necesitas {progression.RequiredZen} de zen para resetear al espectro.").ConfigureAwait(false);
            return false;
        }

        foreach (var item in requiredItems)
        {
            await owner.DestroyInventoryItemAsync(item).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>
    /// The spectres of an owner.
    /// </summary>
    private sealed class OwnerState
    {
        private int _busy;

        /// <summary>
        /// Gets the summoned spectres, by kind.
        /// </summary>
        public ConcurrentDictionary<SpectreKind, SpectrePlayer> Spectres { get; } = new();

        /// <summary>
        /// Gets the kinds of the spectres which were hidden, because the owner entered a mini game or a duel.
        /// </summary>
        public ConcurrentDictionary<SpectreKind, bool> HiddenKinds { get; } = new();

        /// <summary>
        /// Tries to get exclusive access to the state.
        /// </summary>
        /// <returns><c>true</c>, if the access was granted.</returns>
        public bool TryEnter() => Interlocked.CompareExchange(ref this._busy, 1, 0) == 0;

        /// <summary>
        /// Releases the exclusive access.
        /// </summary>
        public void Exit() => Interlocked.Exchange(ref this._busy, 0);
    }
}
