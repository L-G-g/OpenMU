// <copyright file="SpectreMuHelperSettings.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MuHelper;

/// <summary>
/// The MU Helper settings which drive the combat AI of a spectre.
/// A spectre has no potions and doesn't defend itself against players (only monsters can hurt it). It follows its owner instead of
/// returning to an origin, and doesn't accept any party request. The raven of a lord attacks the monsters around it.
/// The skills, buffs, heals and the loot come from the MU Helper configuration of the spectre, which its owner edits
/// with the MU Helper window of the client (see <see cref="SpectreHelperConfiguration"/>). Without one, and for rivals,
/// it uses the strongest skill, all its buffs, heals at 70% and picks nothing up.
/// </summary>
internal sealed class SpectreMuHelperSettings : IMuHelperSettings
{
    private const int DefaultObtainRange = 6;
    private const int DefaultBuffInterval = 60;
    private const int DefaultHealThreshold = 70;

    private readonly Player _player;
    private readonly int _huntingRange;
    private readonly int _darkRavenMode;
    private readonly SpectreHelperConfiguration? _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpectreMuHelperSettings"/> class.
    /// </summary>
    /// <param name="player">The spectre or rival which is driven by the settings.</param>
    /// <param name="huntingRange">The hunting range.</param>
    /// <param name="darkRavenMode">The mode of the dark raven, see <see cref="IMuHelperSettings.DarkRavenMode"/>.</param>
    /// <param name="configuration">The MU Helper configuration of the spectre, or <c>null</c> for the defaults.</param>
    public SpectreMuHelperSettings(Player player, int huntingRange = SpectreIntelligence.HuntingRange, int darkRavenMode = 1, SpectreHelperConfiguration? configuration = null)
    {
        this._player = player;
        this._huntingRange = huntingRange;
        this._darkRavenMode = darkRavenMode;
        this._configuration = configuration;
    }

    /// <inheritdoc />
    public int BasicSkillId => this.Config?.BasicSkillId ?? 0;

    /// <inheritdoc />
    public int ActivationSkill1Id => this.Config?.ActivationSkill1Id ?? 0;

    /// <inheritdoc />
    public int ActivationSkill2Id => this.Config?.ActivationSkill2Id ?? 0;

    /// <inheritdoc />
    public int DelayMinSkill1 => this.Config?.DelayMinSkill1 ?? 0;

    /// <inheritdoc />
    public int DelayMinSkill2 => this.Config?.DelayMinSkill2 ?? 0;

    /// <inheritdoc />
    public bool Skill1UseTimer => this.Config?.Skill1UseTimer ?? false;

    /// <inheritdoc />
    public bool Skill1UseCondition => this.Config?.Skill1UseCondition ?? false;

    /// <inheritdoc />
    public bool Skill1ConditionAttacking => this.Config?.Skill1ConditionAttacking ?? false;

    /// <inheritdoc />
    public int Skill1SubCondition => this.Config?.Skill1SubCondition ?? 0;

    /// <inheritdoc />
    public bool Skill2UseTimer => this.Config?.Skill2UseTimer ?? false;

    /// <inheritdoc />
    public bool Skill2UseCondition => this.Config?.Skill2UseCondition ?? false;

    /// <inheritdoc />
    public bool Skill2ConditionAttacking => this.Config?.Skill2ConditionAttacking ?? false;

    /// <inheritdoc />
    public int Skill2SubCondition => this.Config?.Skill2SubCondition ?? 0;

    /// <inheritdoc />
    public bool UseCombo => (this.Config?.UseCombo ?? true) && this._player.Attributes?[Stats.IsSkillComboAvailable] > 0;

    /// <inheritdoc />
    public int HuntingRange => this.Config is { HuntingRange: > 0 } config ? config.HuntingRange : this._huntingRange;

    /// <inheritdoc />
    public int MaxSecondsAway => 2;

    /// <inheritdoc />
    public bool LongRangeCounterAttack => false;

    /// <inheritdoc />
    public bool ReturnToOriginalPosition => false;

    /// <inheritdoc />
    public int BuffSkill0Id => this.Config?.BuffSkill0Id ?? 0;

    /// <inheritdoc />
    public int BuffSkill1Id => this.Config?.BuffSkill1Id ?? 0;

    /// <inheritdoc />
    public int BuffSkill2Id => this.Config?.BuffSkill2Id ?? 0;

    /// <inheritdoc />
    public bool BuffOnDuration => this.Config?.BuffOnDuration ?? true;

    /// <inheritdoc />
    public bool BuffDurationForParty => this.Config?.BuffDurationForParty ?? true;

    /// <inheritdoc />
    public int BuffCastIntervalSeconds => this.Config is { BuffCastIntervalSeconds: > 0 } config ? config.BuffCastIntervalSeconds : DefaultBuffInterval;

    /// <inheritdoc />
    public bool AutoHeal => this.Config?.AutoHeal ?? true;

    /// <inheritdoc />
    public int HealThresholdPercent => this.Config is { HealThresholdPercent: > 0 } config ? config.HealThresholdPercent : DefaultHealThreshold;

    /// <inheritdoc />
    public bool UseDrainLife => this.Config?.UseDrainLife ?? false;

    /// <inheritdoc />
    public bool UseHealPotion => false;

    /// <inheritdoc />
    public int PotionThresholdPercent => 60;

    /// <inheritdoc />
    public bool SupportParty => this.Config?.SupportParty ?? true;

    /// <inheritdoc />
    public bool AutoHealParty => this.Config?.AutoHealParty ?? true;

    /// <inheritdoc />
    public int HealPartyThresholdPercent => this.Config is { HealPartyThresholdPercent: > 0 } config ? config.HealPartyThresholdPercent : DefaultHealThreshold;

    /// <inheritdoc />
    public bool UseDarkRaven => (this.Config?.UseDarkRaven ?? true)
        && this._player.Inventory?.GetItem(InventoryConstants.RightHandSlot)?.Definition is { Group: SpectreEvolution.PetGroup, Number: 5 };

    /// <inheritdoc />
    public int DarkRavenMode => this.Config?.DarkRavenMode ?? this._darkRavenMode;

    /// <inheritdoc />
    public int ObtainRange => this.Config is { ObtainRange: > 0 } config ? config.ObtainRange : DefaultObtainRange;

    /// <inheritdoc />
    public bool PickAllItems => this.Config?.PickAllItems ?? false;

    /// <inheritdoc />
    public bool PickSelectItems => this.Config?.PickSelectItems ?? false;

    /// <inheritdoc />
    public bool PickJewel => this.Config?.PickJewel ?? false;

    /// <inheritdoc />
    public bool PickZen => this.Config?.PickZen ?? false;

    /// <inheritdoc />
    public bool PickAncient => this.Config?.PickAncient ?? false;

    /// <inheritdoc />
    public bool PickExcellent => this.Config?.PickExcellent ?? false;

    /// <inheritdoc />
    public bool PickExtraItems => this.Config?.PickExtraItems ?? false;

    /// <inheritdoc />
    public IReadOnlyList<string> ExtraItemNames => this.Config?.ExtraItemNames ?? Array.Empty<string>();

    /// <inheritdoc />
    public bool RepairItem => false;

    /// <inheritdoc />
    public bool UseSelfDefense => false;

    /// <inheritdoc />
    public bool AutoAcceptFriend => false;

    /// <inheritdoc />
    public bool AutoAcceptGuild => false;

    /// <inheritdoc />
    public bool FallbackBasicAttack => true;

    /// <inheritdoc />
    public bool AutoSelectBestSkill => this.Config is not { BasicSkillId: > 0 };

    /// <inheritdoc />
    public bool AutoSelectBuffs => this.Config is not { } config || (config.BuffSkill0Id == 0 && config.BuffSkill1Id == 0 && config.BuffSkill2Id == 0);

    /// <inheritdoc />
    public bool UseManaPotion => false;

    /// <inheritdoc />
    public bool OnlyHuntSafeMonsters => false;

    /// <inheritdoc />
    public bool PickUpgradeItems => false;

    private IMuHelperSettings? Config => this._configuration?.Settings;
}
