// <copyright file="SpectreMuHelperSettings.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MuHelper;

/// <summary>
/// The MU Helper settings which drive the combat AI of a spectre.
/// A spectre can't be hurt, so it never uses potions and never defends itself. It buffs and heals itself, its owner
/// and the other spectres of its owner (see <see cref="SpectrePlayer.GetSupportTargets"/>), and doesn't
/// accept any party request. The raven of a lord attacks the monsters around it.
/// The skills and the loot come from the helper of the spectre which its owner configures (<see cref="SpectreHelperOptions"/>);
/// rivals use the defaults: the strongest skill and no loot.
/// </summary>
internal sealed class SpectreMuHelperSettings : IMuHelperSettings
{
    private readonly Player _player;
    private readonly int _huntingRange;
    private readonly int _darkRavenMode;
    private readonly SpectreHelperOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpectreMuHelperSettings"/> class.
    /// </summary>
    /// <param name="player">The spectre or rival which is driven by the settings.</param>
    /// <param name="huntingRange">The hunting range.</param>
    /// <param name="darkRavenMode">The mode of the dark raven, see <see cref="IMuHelperSettings.DarkRavenMode"/>.</param>
    /// <param name="options">The options of the helper of the spectre, or <c>null</c> for the defaults.</param>
    public SpectreMuHelperSettings(Player player, int huntingRange = SpectreIntelligence.HuntingRange, int darkRavenMode = 1, SpectreHelperOptions? options = null)
    {
        this._options = options ?? new SpectreHelperOptions();
        this._player = player;
        this._huntingRange = huntingRange;
        this._darkRavenMode = darkRavenMode;
    }

    /// <inheritdoc />
    public int BasicSkillId => this._options.BasicSkillId;

    /// <inheritdoc />
    public int ActivationSkill1Id => this._options.Skill1.IsActive ? this._options.Skill1.SkillId : 0;

    /// <inheritdoc />
    public int ActivationSkill2Id => this._options.Skill2.IsActive ? this._options.Skill2.SkillId : 0;

    /// <inheritdoc />
    public int DelayMinSkill1 => this._options.Skill1.Delay;

    /// <inheritdoc />
    public int DelayMinSkill2 => this._options.Skill2.Delay;

    /// <inheritdoc />
    public bool Skill1UseTimer => this._options.Skill1.Mode == SpectreHelperOptions.SkillMode.Timer;

    /// <inheritdoc />
    public bool Skill1UseCondition => this._options.Skill1.Mode == SpectreHelperOptions.SkillMode.Condition;

    /// <inheritdoc />
    public bool Skill1ConditionAttacking => this._options.Skill1.OnlyAttackers;

    /// <inheritdoc />
    public int Skill1SubCondition => this._options.Skill1.MinimumMonsters - 2;

    /// <inheritdoc />
    public bool Skill2UseTimer => this._options.Skill2.Mode == SpectreHelperOptions.SkillMode.Timer;

    /// <inheritdoc />
    public bool Skill2UseCondition => this._options.Skill2.Mode == SpectreHelperOptions.SkillMode.Condition;

    /// <inheritdoc />
    public bool Skill2ConditionAttacking => this._options.Skill2.OnlyAttackers;

    /// <inheritdoc />
    public int Skill2SubCondition => this._options.Skill2.MinimumMonsters - 2;

    /// <inheritdoc />
    public bool UseCombo => this._player.Attributes?[Stats.IsSkillComboAvailable] > 0;

    /// <inheritdoc />
    public int HuntingRange => this._huntingRange;

    /// <inheritdoc />
    public int MaxSecondsAway => 2;

    /// <inheritdoc />
    public bool LongRangeCounterAttack => false;

    /// <inheritdoc />
    public bool ReturnToOriginalPosition => false;

    /// <inheritdoc />
    public int BuffSkill0Id => 0;

    /// <inheritdoc />
    public int BuffSkill1Id => 0;

    /// <inheritdoc />
    public int BuffSkill2Id => 0;

    /// <inheritdoc />
    public bool BuffOnDuration => true;

    /// <inheritdoc />
    public bool BuffDurationForParty => this._options.SupportParty;

    /// <inheritdoc />
    public int BuffCastIntervalSeconds => 60;

    /// <inheritdoc />
    public bool AutoHeal => true;

    /// <inheritdoc />
    public int HealThresholdPercent => 70;

    /// <inheritdoc />
    public bool UseDrainLife => false;

    /// <inheritdoc />
    public bool UseHealPotion => false;

    /// <inheritdoc />
    public int PotionThresholdPercent => 60;

    /// <inheritdoc />
    public bool SupportParty => this._options.SupportParty;

    /// <inheritdoc />
    public bool AutoHealParty => this._options.SupportParty;

    /// <inheritdoc />
    public int HealPartyThresholdPercent => 70;

    /// <inheritdoc />
    public bool UseDarkRaven => this._player.Inventory?.GetItem(InventoryConstants.RightHandSlot)?.Definition is { Group: SpectreEvolution.PetGroup, Number: 5 };

    /// <inheritdoc />
    public int DarkRavenMode => this._darkRavenMode;

    /// <inheritdoc />
    public int ObtainRange => 6;

    /// <inheritdoc />
    public bool PickAllItems => this.Loots(SpectreHelperOptions.LootFlags.All);

    /// <inheritdoc />
    public bool PickSelectItems => this._options.Loot != SpectreHelperOptions.LootFlags.None;

    /// <inheritdoc />
    public bool PickJewel => this.Loots(SpectreHelperOptions.LootFlags.Jewels);

    /// <inheritdoc />
    public bool PickZen => this.Loots(SpectreHelperOptions.LootFlags.Zen);

    /// <inheritdoc />
    public bool PickAncient => this.Loots(SpectreHelperOptions.LootFlags.Ancient);

    /// <inheritdoc />
    public bool PickExcellent => this.Loots(SpectreHelperOptions.LootFlags.Excellent);

    /// <inheritdoc />
    public bool PickExtraItems => false;

    /// <inheritdoc />
    public IReadOnlyList<string> ExtraItemNames => Array.Empty<string>();

    /// <inheritdoc />
    public bool RepairItem => false;

    /// <inheritdoc />
    public bool UseSelfDefense => false;

    /// <inheritdoc />
    public bool AutoAcceptFriend => false;

    /// <inheritdoc />
    public bool AutoAcceptGuild => false;

    /// <inheritdoc />
    public bool AutoAcceptAnyone => false;

    /// <inheritdoc />
    public bool FallbackBasicAttack => true;

    /// <inheritdoc />
    public bool AutoSelectBestSkill => true;

    /// <inheritdoc />
    public bool AutoSelectBuffs => true;

    /// <inheritdoc />
    public bool UseManaPotion => false;

    /// <inheritdoc />
    public bool OnlyHuntSafeMonsters => false;

    /// <inheritdoc />
    public bool PickUpgradeItems => this.Loots(SpectreHelperOptions.LootFlags.Upgrades);

    private bool Loots(SpectreHelperOptions.LootFlags flag) => (this._options.Loot & flag) != 0;
}
