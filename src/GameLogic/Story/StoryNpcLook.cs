// <copyright file="StoryNpcLook.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Spectres;

/// <summary>
/// The look of a character for an NPC of the story: the clients get the NPC as a character with this class and these
/// items (see <see cref="StoryModeFeaturePlugIn.GetPlayerLook"/>), while the server keeps it as an NPC.
/// </summary>
public sealed class StoryNpcLook : IAppearanceData
{
    private StoryNpcLook(CharacterClass? characterClass, IReadOnlyList<ItemAppearance> items)
    {
        this.CharacterClass = characterClass;
        this.EquippedItems = items;
    }

    /// <inheritdoc />
    /// <remarks>The look never changes.</remarks>
    public event EventHandler? AppearanceChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public CharacterClass? CharacterClass { get; }

    /// <inheritdoc />
    public CharacterStatus CharacterStatus => CharacterStatus.Normal;

    /// <inheritdoc />
    public CharacterPose Pose => CharacterPose.Standing;

    /// <inheritdoc />
    public bool FullAncientSetEquipped => false;

    /// <inheritdoc />
    public IEnumerable<ItemAppearance> EquippedItems { get; }

    /// <summary>
    /// Creates the look of a character of a kind with some items. An item which doesn't fit (for example a helm for a
    /// gladiator) is left out.
    /// </summary>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="kind">The kind, which is the class.</param>
    /// <param name="itemLevel">The level of the items.</param>
    /// <param name="equipment">The items, as group and number.</param>
    /// <returns>The look.</returns>
    public static StoryNpcLook Create(GameConfiguration configuration, SpectreKind kind, byte itemLevel, IEnumerable<(byte Group, short Number)> equipment)
    {
        var classNumber = SpectreClasses.GetClassNumber(kind);
        var characterClass = configuration.CharacterClasses.FirstOrDefault(c => c.Number == classNumber);
        var items = new List<ItemAppearance>();
        foreach (var (group, number) in equipment)
        {
            if (configuration.Items.FirstOrDefault(i => i.Group == group && i.Number == number) is not { ItemSlot.ItemSlots: { Count: > 0 } slots } definition)
            {
                continue;
            }

            var slot = slots.Select(s => (byte)s).FirstOrDefault(s => items.All(i => i.ItemSlot != s), byte.MaxValue);
            if (slot == byte.MaxValue
                || (characterClass is not null && !IsQualified(definition, characterClass)))
            {
                continue;
            }

            items.Add(new LookItem { Definition = definition, ItemSlot = slot, Level = itemLevel });
        }

        return new StoryNpcLook(characterClass, items);
    }

    private static bool IsQualified(ItemDefinition definition, CharacterClass characterClass)
    {
        for (CharacterClass? current = characterClass; current is not null; current = current.NextGenerationClass)
        {
            if (definition.QualifiedCharacters.Contains(current))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class LookItem : ItemAppearance
    {
        public override ICollection<ItemOptionType> VisibleOptions => base.VisibleOptions ??= new List<ItemOptionType>();
    }
}
