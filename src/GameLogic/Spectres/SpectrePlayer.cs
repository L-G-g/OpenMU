// <copyright file="SpectrePlayer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Offline;

/// <summary>
/// A spectre: a connection-less character which a player summoned. It follows its owner, buffs and heals
/// the owner and the owner's other spectres, and hunts the monsters around the owner. Only monsters can hurt it
/// and it doesn't duel. Its kills count as kills of the owner (see <see cref="IPlayerSurrogate"/>), and it gets
/// a share of the owner's experience instead (see <see cref="SpectreFeaturePlugIn.ShareExperienceAsync"/>).
/// </summary>
public sealed class SpectrePlayer : OfflinePlayer, IPlayerSurrogate, ISpectreCharacter
{
    private SpectreIntelligence? _intelligence;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpectrePlayer"/> class.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <param name="owner">The owner.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <param name="configuration">The configuration of the spectres.</param>
    public SpectrePlayer(IGameContext gameContext, Player owner, SpectreKind kind, SpectreConfiguration configuration)
        : base(gameContext)
    {
        this.Owner = owner;
        this.Kind = kind;
        this.Configuration = configuration;
        this.MuHelperSettings = new SpectreMuHelperSettings(this, configuration: this.HelperConfiguration);
    }

    /// <summary>
    /// Gets the player which summoned this spectre.
    /// </summary>
    public Player Owner { get; }

    /// <summary>
    /// Gets the kind of this spectre.
    /// </summary>
    public SpectreKind Kind { get; }

    /// <inheritdoc />
    public override bool RespawnAndContinue => true;

    /// <summary>
    /// Gets the MU Helper configuration of this spectre, which its owner edits with the MU Helper window of the client.
    /// </summary>
    public SpectreHelperConfiguration HelperConfiguration { get; } = new();

    /// <summary>
    /// Gets a value indicating whether this spectre waits outside of any map, e.g. while its owner is in a safezone.
    /// It's still summoned, so that its owner can change its equipment, its bag and its helper.
    /// </summary>
    public bool IsParked { get; private set; }

    /// <summary>
    /// Gets where the spectre farms on its own, after its owner released it (see <see cref="SpectreRelease"/>);
    /// <c>null</c>, while it follows its owner.
    /// </summary>
    public SpectreReleaseTarget? ReleaseTarget { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the spectre was released: it left the party of its owner and farms on its own
    /// at <see cref="ReleaseTarget"/>, until its owner calls it back.
    /// </summary>
    public bool IsReleased => this.ReleaseTarget is not null;

    /// <summary>
    /// Gets or sets the configuration of the spectres.
    /// </summary>
    internal SpectreConfiguration Configuration { get; set; }

    /// <inheritdoc />
    public override async ValueTask StopAsync()
    {
        await this.StopIntelligenceAsync().ConfigureAwait(false);
        await base.StopAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    internal override IEnumerable<IAttackable> GetSupportTargets()
    {
        if (this.IsReleased)
        {
            // Away from its owner, it only buffs and heals itself.
            yield return this;
            yield break;
        }

        yield return this.Owner;
        foreach (var spectre in SpectreFeaturePlugIn.GetSpectres(this.Owner))
        {
            if (spectre != this)
            {
                yield return spectre;
            }
        }

        if (this.Owner.Party is { } party)
        {
            foreach (var member in party.PartyList.OfType<IAttackable>())
            {
                if (member != this.Owner)
                {
                    yield return member;
                }
            }
        }
    }

    /// <summary>
    /// Takes the spectre out of its map, until <see cref="UnparkAsync"/>. Has to run within the tick of the spectre.
    /// </summary>
    /// <returns>The task.</returns>
    internal async ValueTask ParkAsync()
    {
        if (this.IsParked)
        {
            return;
        }

        this.IsParked = true;
        await this.LeaveMapUntilWarpAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Brings a parked spectre back to its owner. Has to run within the tick of the spectre.
    /// </summary>
    /// <returns>The task.</returns>
    internal async ValueTask UnparkAsync()
    {
        if (!this.IsParked || this.Owner.CurrentMap is not { } ownerMap)
        {
            return;
        }

        this.IsParked = false;
        var position = this.Owner.Position;
        await this.WarpToAsync(new ExitGate
        {
            Map = ownerMap.Definition,
            X1 = (byte)Math.Max(position.X - 1, 0),
            X2 = (byte)Math.Min(position.X + 1, byte.MaxValue),
            Y1 = (byte)Math.Max(position.Y - 1, 0),
            Y2 = (byte)Math.Min(position.Y + 1, byte.MaxValue),
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends the spectre to farm on its own at the target: it leaves the party of its owner. Has to run within the tick of the spectre.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <returns>The task.</returns>
    internal async ValueTask ReleaseToAsync(SpectreReleaseTarget target)
    {
        // Released first, so that the maintenance (SpectreFeaturePlugIn.ExecuteTaskAsync) doesn't take it for a
        // following spectre which left the party.
        this.ReleaseTarget = target;
        await SpectreParty.LeaveAsync(this).ConfigureAwait(false);
        this.IsParked = false;
        this.HuntingOrigin = target.Position;
        await this.WarpToAsync(target.CreateGate()).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends the release: the spectre follows its owner again. Has to run within the tick of the spectre.
    /// When the owner is in a safezone, the spectre waits outside of any map, like the other spectres.
    /// </summary>
    /// <returns>The task.</returns>
    internal async ValueTask ReturnToOwnerAsync()
    {
        this.ReleaseTarget = null;
        if (this.Owner.IsAtSafezone() || this.Owner.CurrentMap is null)
        {
            this.IsParked = false;
            await this.ParkAsync().ConfigureAwait(false);
            return;
        }

        this.IsParked = true;
        await this.UnparkAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override void StartIntelligence()
    {
        // The base intelligence (OfflinePlayerMuHelper) is not started: it would hunt around a fixed origin,
        // pick up items and pay the offline leveling fee.
        if (this.SelectedCharacter is { } character)
        {
            this.HelperConfiguration.Load(character);
        }

        this._intelligence = new SpectreIntelligence(this);
        this._intelligence.Start();
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await this.StopIntelligenceAsync().ConfigureAwait(false);
        await base.DisposeAsyncCore().ConfigureAwait(false);
    }

    private async ValueTask StopIntelligenceAsync()
    {
        if (this._intelligence is { } intelligence)
        {
            this._intelligence = null;
            await intelligence.DisposeAsync().ConfigureAwait(false);
        }
    }
}
