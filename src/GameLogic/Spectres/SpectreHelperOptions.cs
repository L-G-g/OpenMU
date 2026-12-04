// <copyright file="SpectreHelperOptions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

/// <summary>
/// What the owner chose in the helper of a spectre: which skills it uses and what it loots.
/// Stored in <see cref="Character.MuHelperConfiguration"/> of the spectre, which a spectre doesn't use otherwise.
/// </summary>
public sealed class SpectreHelperOptions
{
    /// <summary>
    /// The length of the stored and sent data.
    /// </summary>
    public const int DataLength = 17;

    private const byte Marker0 = (byte)'P';
    private const byte Marker1 = (byte)'H';
    private const byte Version = 1;

    /// <summary>
    /// What a spectre loots.
    /// </summary>
    [Flags]
    public enum LootFlags : byte
    {
        /// <summary>
        /// Nothing.
        /// </summary>
        None = 0,

        /// <summary>
        /// Every item and zen.
        /// </summary>
        All = 1,

        /// <summary>
        /// Jewels and gemstones.
        /// </summary>
        Jewels = 2,

        /// <summary>
        /// Zen.
        /// </summary>
        Zen = 4,

        /// <summary>
        /// Excellent items.
        /// </summary>
        Excellent = 8,

        /// <summary>
        /// Ancient items.
        /// </summary>
        Ancient = 16,

        /// <summary>
        /// Equipment for the class of the spectre which is better than what it wears.
        /// </summary>
        Upgrades = 32,
    }

    /// <summary>
    /// How an additional skill is used.
    /// </summary>
    public enum SkillMode : byte
    {
        /// <summary>
        /// Not used.
        /// </summary>
        Off = 0,

        /// <summary>
        /// Every <see cref="SkillSlot.Delay"/> seconds.
        /// </summary>
        Timer = 1,

        /// <summary>
        /// When at least <see cref="SkillSlot.MinimumMonsters"/> monsters are around (or attack the spectre).
        /// </summary>
        Condition = 2,
    }

    /// <summary>
    /// Gets or sets the skill which the spectre uses all the time, or 0 for the automatic choice of the strongest skill.
    /// </summary>
    public ushort BasicSkillId { get; set; }

    /// <summary>
    /// Gets the first additional skill.
    /// </summary>
    public SkillSlot Skill1 { get; } = new();

    /// <summary>
    /// Gets the second additional skill.
    /// </summary>
    public SkillSlot Skill2 { get; } = new();

    /// <summary>
    /// Gets or sets what the spectre loots.
    /// </summary>
    public LootFlags Loot { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the spectre buffs and heals its owner and the other spectres.
    /// </summary>
    public bool SupportParty { get; set; } = true;

    /// <summary>
    /// Gets a number which changes with every change of the options, so that the AI can apply them.
    /// </summary>
    public int ChangeCount { get; private set; }

    /// <summary>
    /// Reads the options which are stored in the character of a spectre. Without stored options, the defaults stay.
    /// </summary>
    /// <param name="character">The character of the spectre.</param>
    public void Load(Character character)
    {
        if (character.MuHelperConfiguration is { Length: >= 3 + DataLength } data
            && data[0] == Marker0 && data[1] == Marker1 && data[2] == Version)
        {
            this.Read(data.AsSpan(3, DataLength));
        }
    }

    /// <summary>
    /// Stores the options in the character of the spectre.
    /// </summary>
    /// <param name="character">The character of the spectre.</param>
    public void Save(Character character)
    {
        var data = new byte[3 + DataLength];
        data[0] = Marker0;
        data[1] = Marker1;
        data[2] = Version;
        this.Write(data.AsSpan(3));
        character.MuHelperConfiguration = data;
    }

    /// <summary>
    /// Reads the options from the data which the helper window of the client sends, or which <see cref="Write"/> wrote.
    /// </summary>
    /// <param name="data">The data, <see cref="DataLength"/> bytes.</param>
    public void Read(ReadOnlySpan<byte> data)
    {
        this.BasicSkillId = (ushort)(data[0] | (data[1] << 8));
        this.Skill1.Read(data.Slice(2, SkillSlot.Length));
        this.Skill2.Read(data.Slice(2 + SkillSlot.Length, SkillSlot.Length));
        this.Loot = (LootFlags)(data[2 + (2 * SkillSlot.Length)] & 0x3F);
        this.SupportParty = data[3 + (2 * SkillSlot.Length)] == 0;
        this.ChangeCount++;
    }

    /// <summary>
    /// Writes the options.
    /// </summary>
    /// <param name="data">The target, <see cref="DataLength"/> bytes.</param>
    public void Write(Span<byte> data)
    {
        data[0] = (byte)this.BasicSkillId;
        data[1] = (byte)(this.BasicSkillId >> 8);
        this.Skill1.Write(data.Slice(2, SkillSlot.Length));
        this.Skill2.Write(data.Slice(2 + SkillSlot.Length, SkillSlot.Length));
        data[2 + (2 * SkillSlot.Length)] = (byte)this.Loot;

        // 0 = supports (the default of old data), 1 = doesn't.
        data[3 + (2 * SkillSlot.Length)] = this.SupportParty ? (byte)0 : (byte)1;
        data[(4 + (2 * SkillSlot.Length))..].Clear();
    }

    /// <summary>
    /// Removes skills which the spectre doesn't know (anymore).
    /// </summary>
    /// <param name="knows">Tells if the spectre knows a skill.</param>
    public void RemoveUnknownSkills(Func<ushort, bool> knows)
    {
        if (this.BasicSkillId != 0 && !knows(this.BasicSkillId))
        {
            this.BasicSkillId = 0;
        }

        foreach (var slot in new[] { this.Skill1, this.Skill2 })
        {
            if (slot.SkillId != 0 && !knows(slot.SkillId))
            {
                slot.SkillId = 0;
                slot.Mode = SkillMode.Off;
            }
        }
    }

    /// <summary>
    /// An additional skill, used by time or by a condition.
    /// </summary>
    public sealed class SkillSlot
    {
        /// <summary>
        /// The length of the data of a slot.
        /// </summary>
        public const int Length = 6;

        /// <summary>
        /// Gets or sets the skill, or 0.
        /// </summary>
        public ushort SkillId { get; set; }

        /// <summary>
        /// Gets or sets how the skill is used.
        /// </summary>
        public SkillMode Mode { get; set; }

        /// <summary>
        /// Gets or sets the seconds between two uses, for <see cref="SkillMode.Timer"/>.
        /// </summary>
        public byte Delay { get; set; } = 10;

        /// <summary>
        /// Gets or sets the number of monsters, from 2 to 5, for <see cref="SkillMode.Condition"/>.
        /// </summary>
        public byte MinimumMonsters { get; set; } = 3;

        /// <summary>
        /// Gets or sets a value indicating whether only the monsters which attack the spectre count, for <see cref="SkillMode.Condition"/>.
        /// </summary>
        public bool OnlyAttackers { get; set; }

        /// <summary>
        /// Gets a value indicating whether the skill is used.
        /// </summary>
        public bool IsActive => this.SkillId != 0 && this.Mode != SkillMode.Off;

        /// <summary>
        /// Reads the slot.
        /// </summary>
        /// <param name="data">The data.</param>
        public void Read(ReadOnlySpan<byte> data)
        {
            this.SkillId = (ushort)(data[0] | (data[1] << 8));
            this.Mode = data[2] <= (byte)SkillMode.Condition ? (SkillMode)data[2] : SkillMode.Off;
            this.Delay = Math.Clamp(data[3], (byte)1, (byte)60);
            this.MinimumMonsters = Math.Clamp(data[4], (byte)2, (byte)5);
            this.OnlyAttackers = data[5] != 0;
        }

        /// <summary>
        /// Writes the slot.
        /// </summary>
        /// <param name="data">The target.</param>
        public void Write(Span<byte> data)
        {
            data[0] = (byte)this.SkillId;
            data[1] = (byte)(this.SkillId >> 8);
            data[2] = (byte)this.Mode;
            data[3] = this.Delay;
            data[4] = this.MinimumMonsters;
            data[5] = this.OnlyAttackers ? (byte)1 : (byte)0;
        }
    }
}
