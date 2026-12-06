// <copyright file="SpectreIntelligence.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The intelligence of a <see cref="SpectrePlayer"/>. Every tick, it keeps the spectre close to its owner,
/// buffs and heals the owner and the owner's other spectres, and then attacks the monsters around the owner.
/// </summary>
internal sealed class SpectreIntelligence : AsyncDisposable
{
    /// <summary>
    /// The range around the owner in which a spectre hunts.
    /// </summary>
    internal const int HuntingRange = 6;

    /// <summary>
    /// The distance to the owner up to which an idle spectre stays where it is.
    /// </summary>
    private const int IdleDistance = 2;

    /// <summary>
    /// The number of ticks after which a spectre, which is out of the hunting range of its owner, is warped to the
    /// owner instead of walking, e.g. when no path leads to the owner.
    /// </summary>
    private const int MaximumTicksOutOfRange = 6;

    /// <summary>
    /// The number of ticks after which the spectre is shown as spectre to the players around it again, so that
    /// players which just came close see it as spectre, too.
    /// </summary>
    private const int ShowSpectreInterval = 4;

    private readonly SpectrePlayer _spectre;
    private readonly MovementHandler _movementHandler;
    private readonly PetHandler _petHandler;
    private readonly CancellationTokenSource _cts = new();
    private readonly PeriodicTimer _timer = new(TimeSpan.FromMilliseconds(500));

    private Task? _loopTask;

    private int _ticksOutOfRange;

    private int _ticks;

    private (int Level, int Resets) _shownProgress;

    private BuffHandler _buffHandler;
    private HealingHandler _healingHandler;
    private CombatHandler _combatHandler;
    private ItemPickupHandler _pickupHandler;

    /// <summary>
    /// The <see cref="SpectreHelperConfiguration.ChangeCount"/> for which the handlers were created.
    /// </summary>
    private int _optionsChangeCount;

    /// <summary>
    /// The state of the bag which the owner saw last: items, their slots and durabilities, and the zen.
    /// </summary>
    private long _shownBag = -1;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpectreIntelligence"/> class.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    public SpectreIntelligence(SpectrePlayer spectre)
    {
        this._spectre = spectre;
        var settings = spectre.MuHelperSettings;
        this._movementHandler = new MovementHandler(spectre, settings);
        this._petHandler = new PetHandler(spectre, settings);
        (this._buffHandler, this._healingHandler, this._combatHandler, this._pickupHandler) = this.CreateHandlers();
    }

    /// <summary>
    /// Gets a number which describes the content of the bag of a spectre, so that a change can be detected.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <returns>The number.</returns>
    internal static long GetBagState(SpectrePlayer spectre)
    {
        if (spectre.Inventory is not { } inventory)
        {
            return 0;
        }

        var hash = new HashCode();
        hash.Add(inventory.ItemStorage.Money);
        foreach (var item in inventory.Items.Where(i => i.ItemSlot >= InventoryConstants.EquippableSlotsCount).OrderBy(i => i.ItemSlot))
        {
            hash.Add(item.ItemSlot);
            hash.Add(item.Definition?.GetHashCode() ?? 0);
            hash.Add(item.Level);
            hash.Add(item.Durability);
        }

        return ((long)hash.ToHashCode() << 1) | 1;
    }

    /// <summary>
    /// Starts the intelligence.
    /// </summary>
    public void Start()
    {
        this._loopTask = this.RunLoopAsync(this._cts.Token);
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        this._timer.Dispose();
        await this._cts.CancelAsync().ConfigureAwait(false);
        if (this._loopTask is { } loopTask)
        {
            try
            {
                await loopTask.ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                // Expected during shutdown.
            }
            catch (Exception ex)
            {
                this._spectre.Logger.LogError(ex, "Error in the loop of spectre {Name}.", this._spectre.Name);
            }
        }

        await base.DisposeAsyncCore().ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this._cts.Dispose();
        }

        base.Dispose(disposing);
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        // The raven of a lord hunts on its own, beside the spectre.
        await this._petHandler.InitializeAsync().ConfigureAwait(false);
        while (await this._timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                await this._spectre.RunPersistenceExclusiveAsync(this.TickAsync).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // expected during shutdown
            }
            catch (Exception ex)
            {
                this._spectre.Logger.LogError(ex, "Error in the tick of spectre {Name}.", this._spectre.Name);
            }
        }
    }

    private (BuffHandler Buff, HealingHandler Healing, CombatHandler Combat, ItemPickupHandler Pickup) CreateHandlers()
    {
        var spectre = this._spectre;
        var settings = spectre.MuHelperSettings;
        this._optionsChangeCount = spectre.HelperConfiguration.ChangeCount;
        return (
            new BuffHandler(spectre, settings),
            new HealingHandler(spectre, settings),
            new CombatHandler(spectre, settings, this._movementHandler),
            new ItemPickupHandler(spectre, settings, this._movementHandler));
    }

    private async ValueTask TickAsync()
    {
        await this._spectre.DrainPendingBotActionsAsync().ConfigureAwait(false);

        var spectre = this._spectre;
        var owner = spectre.Owner;

        // The owner sees the bag in the spectre window, also while the spectre is parked.
        var bag = GetBagState(spectre);
        if (bag != this._shownBag)
        {
            this._shownBag = bag;
            await SpectreFeaturePlugIn.SendBagAsync(spectre).ConfigureAwait(false);
        }

        if (spectre.IsParked)
        {
            return;
        }

        if (spectre.HelperConfiguration.ChangeCount != this._optionsChangeCount)
        {
            // The skill slots of the combat handler are fixed when it's created.
            (this._buffHandler, this._healingHandler, this._combatHandler, this._pickupHandler) = this.CreateHandlers();
        }

        if (this._ticks++ % ShowSpectreInterval == 0)
        {
            await this.ShowSpectreAsync().ConfigureAwait(false);
        }

        if (spectre.ReleaseTarget is { } release)
        {
            if (spectre.PlayerState.CurrentState == PlayerState.EnteredWorld && spectre.IsAlive && !spectre.IsTeleporting)
            {
                await this.FarmAsync(release).ConfigureAwait(false);
            }

            return;
        }

        if (spectre.PlayerState.CurrentState != PlayerState.EnteredWorld
            || owner.PlayerState.CurrentState != PlayerState.EnteredWorld
            || owner.CurrentMap is not { } ownerMap
            || owner.IsTeleporting
            || !spectre.IsAlive)
        {
            return;
        }

        if (spectre.Configuration.UnlimitedMana && spectre.Attributes is { } attributes)
        {
            attributes[Stats.CurrentMana] = attributes[Stats.MaximumMana];
            attributes[Stats.CurrentAbility] = attributes[Stats.MaximumAbility];
        }

        var isOutOfRange = spectre.CurrentMap == ownerMap && spectre.GetDistanceTo(owner) > HuntingRange;
        this._ticksOutOfRange = isOutOfRange ? this._ticksOutOfRange + 1 : 0;
        if (spectre.CurrentMap != ownerMap
            || spectre.GetDistanceTo(owner) > spectre.Configuration.WarpDistance
            || this._ticksOutOfRange > MaximumTicksOutOfRange)
        {
            this._ticksOutOfRange = 0;
            await this.WarpToOwnerAsync(ownerMap).ConfigureAwait(false);
            return;
        }

        spectre.HuntingOrigin = owner.Position;

        if (this._combatHandler.SkillCooldownTicks > 0)
        {
            this._combatHandler.DecrementCooldown();
            return;
        }

        if (!await this._buffHandler.PerformBuffsAsync().ConfigureAwait(false))
        {
            return;
        }

        await this._healingHandler.PerformHealthRecoveryAsync().ConfigureAwait(false);

        if (spectre.IsWalking)
        {
            return;
        }

        if (spectre.GetDistanceTo(owner) > HuntingRange)
        {
            await this.WalkToOwnerAsync(ownerMap).ConfigureAwait(false);
            return;
        }

        if (!owner.IsAtSafezone())
        {
            await this._pickupHandler.PickupItemsAsync().ConfigureAwait(false);
            if (spectre.IsWalking)
            {
                // It walks to a drop.
                return;
            }

            await this._combatHandler.PerformAttackAsync().ConfigureAwait(false);
        }

        if (!this._combatHandler.HasTarget && spectre.GetDistanceTo(owner) > IdleDistance)
        {
            await this.WalkToOwnerAsync(ownerMap).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The tick of a released spectre: it hunts around the coordinate where its owner sent it, with its helper, and
    /// walks back there when it went too far away.
    /// </summary>
    private async ValueTask FarmAsync(SpectreReleaseTarget release)
    {
        var spectre = this._spectre;
        if (spectre.Configuration.UnlimitedMana && spectre.Attributes is { } attributes)
        {
            attributes[Stats.CurrentMana] = attributes[Stats.MaximumMana];
            attributes[Stats.CurrentAbility] = attributes[Stats.MaximumAbility];
        }

        if (spectre.CurrentMap?.Definition != release.Map)
        {
            await spectre.WarpToAsync(release.CreateGate()).ConfigureAwait(false);
            return;
        }

        spectre.HuntingOrigin = release.Position;
        var range = (int)CombatHandler.CalculateHuntingRange(spectre.MuHelperSettings);
        var distance = spectre.GetDistanceTo(release.Position);
        var isOutOfRange = distance > range + IdleDistance;
        this._ticksOutOfRange = isOutOfRange ? this._ticksOutOfRange + 1 : 0;
        if (this._ticksOutOfRange > MaximumTicksOutOfRange * 2 || distance > range + spectre.Configuration.WarpDistance)
        {
            // E.g. no path leads back.
            this._ticksOutOfRange = 0;
            await spectre.WarpToAsync(release.CreateGate()).ConfigureAwait(false);
            return;
        }

        if (this._combatHandler.SkillCooldownTicks > 0)
        {
            this._combatHandler.DecrementCooldown();
            return;
        }

        if (!await this._buffHandler.PerformBuffsAsync().ConfigureAwait(false))
        {
            return;
        }

        await this._healingHandler.PerformHealthRecoveryAsync().ConfigureAwait(false);
        if (spectre.IsWalking)
        {
            return;
        }

        if (isOutOfRange)
        {
            await this.WalkToAsync(release.Position).ConfigureAwait(false);
            return;
        }

        await this._pickupHandler.PickupItemsAsync().ConfigureAwait(false);
        if (spectre.IsWalking)
        {
            // It walks to a drop.
            return;
        }

        await this._combatHandler.PerformAttackAsync().ConfigureAwait(false);
        if (!this._combatHandler.HasTarget && distance > IdleDistance)
        {
            await this.WalkToAsync(release.Position).ConfigureAwait(false);
        }
    }

    private async ValueTask WalkToAsync(Point position)
    {
        if (this._spectre.CurrentMap is not { } map)
        {
            return;
        }

        var target = map.Terrain.GetRandomCoordinate(position, 1);
        await this._movementHandler.WalkToAsync(target).ConfigureAwait(false);
    }

    private async ValueTask ShowSpectreAsync()
    {
        var spectre = this._spectre;
        if (spectre.CurrentMap is null)
        {
            return;
        }

        await spectre.ForEachWorldObserverAsync<IShowSpectresPlugIn>(p => p.ShowSpectreAsync(spectre), false).ConfigureAwait(false);
        if (spectre.Owner.SelectedCharacter is { } ownerCharacter && SpectreProgress.GetVictories(ownerCharacter, spectre.Kind) is > 0 and var victories)
        {
            var title = SpectreHub.GetTitle(spectre.Owner, spectre.Kind, victories - 1);
            await spectre.ForEachWorldObserverAsync<IShowSpectresPlugIn>(p => p.ShowTitleAsync(spectre, title), false).ConfigureAwait(false);
        }

        // The window of the owner shows the level and resets of the spectre.
        var progress = (spectre.Level, (int)(spectre.Attributes?[Stats.Resets] ?? 0));
        if (progress != this._shownProgress)
        {
            this._shownProgress = progress;
            await SpectreFeaturePlugIn.SendPanelAsync(spectre.Owner).ConfigureAwait(false);
        }
    }

    private async ValueTask WalkToOwnerAsync(GameMap ownerMap)
    {
        var target = ownerMap.Terrain.GetRandomCoordinate(this._spectre.Owner.Position, 1);
        await this._movementHandler.WalkToAsync(target).ConfigureAwait(false);
    }

    private async ValueTask WarpToOwnerAsync(GameMap ownerMap)
    {
        var position = this._spectre.Owner.Position;
        var gate = new ExitGate
        {
            Map = ownerMap.Definition,
            X1 = (byte)Math.Max(position.X - 1, 0),
            X2 = (byte)Math.Min(position.X + 1, byte.MaxValue),
            Y1 = (byte)Math.Max(position.Y - 1, 0),
            Y2 = (byte)Math.Min(position.Y + 1, byte.MaxValue),
        };

        await this._spectre.WarpToAsync(gate).ConfigureAwait(false);
    }
}
