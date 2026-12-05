// <copyright file="SpectreBag.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using MUnique.OpenMU.GameLogic.Views.Inventory;

/// <summary>
/// The bag of a spectre: the 8x8 slots of its inventory, behind its equipment. The spectre puts its loot there
/// (see <see cref="SpectreHelperConfiguration"/>), and its owner moves items between the bag and the owner's inventory,
/// and lets the spectre equip items of its bag.
/// </summary>
/// <remarks>
/// Like in <see cref="SpectreEquipment"/>, an item which goes from the spectre to its owner or back changes its
/// persistence context like in a trade.
/// </remarks>
internal static class SpectreBag
{
    /// <summary>
    /// Puts an item of the inventory of the owner into the bag of the spectre.
    /// Has to run while holding the persistence locks of the spectre and the owner.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <param name="ownerSlot">The slot of the item in the inventory of the owner.</param>
    /// <param name="targetSlot">The slot of the bag where the owner dropped the item, or <c>null</c> for the first free one.</param>
    /// <returns>The message for the owner, or <c>null</c>.</returns>
    public static async ValueTask<string?> StoreAsync(SpectrePlayer spectre, byte ownerSlot, byte? targetSlot = null)
    {
        var owner = spectre.Owner;
        if (owner.Inventory is not { } ownerInventory || spectre.Inventory is not { } bag)
        {
            return "No se pudo guardar el item.";
        }

        if (ownerSlot < InventoryConstants.EquippableSlotsCount || ownerInventory.GetItem(ownerSlot) is not { } item)
        {
            return "No hay un item en ese lugar del inventario.";
        }

        if (item.Definition?.IsBoundToCharacter == true)
        {
            return $"{SpectreEquipment.Describe(item)} no se puede pasar a otro personaje.";
        }

        if ((targetSlot ?? bag.CheckInvSpace(item)) is not { } bagSlot || bagSlot < InventoryConstants.EquippableSlotsCount)
        {
            return $"No hay lugar en la bolsa de tu espectro {SpectreFeaturePlugIn.GetKindName(spectre.Kind)}.";
        }

        if (!await TransferAsync(owner, ownerInventory, spectre, bag, item, bagSlot).ConfigureAwait(false))
        {
            return targetSlot is null ? "No se pudo guardar el item." : "El item no entra en ese lugar.";
        }

        await owner.InvokeViewPlugInAsync<IItemRemovedPlugIn>(p => p.RemoveItemAsync(ownerSlot)).ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Takes an item out of the bag of the spectre and puts it into the inventory of the owner.
    /// Has to run while holding the persistence locks of the spectre and the owner.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <param name="bagSlot">The slot of the item in the inventory of the spectre.</param>
    /// <param name="targetSlot">The slot of the inventory of the owner where the owner dropped the item, or <c>null</c> for the first free one.</param>
    /// <returns>The message for the owner, or <c>null</c>.</returns>
    public static async ValueTask<string?> TakeAsync(SpectrePlayer spectre, byte bagSlot, byte? targetSlot = null)
    {
        var owner = spectre.Owner;
        if (owner.Inventory is not { } ownerInventory || spectre.Inventory is not { } bag)
        {
            return "No se pudo sacar el item.";
        }

        if (bagSlot < InventoryConstants.EquippableSlotsCount || bag.GetItem(bagSlot) is not { } item)
        {
            return "Tu espectro no tiene un item en ese lugar.";
        }

        if ((targetSlot ?? ownerInventory.CheckInvSpace(item)) is not { } ownerSlot || ownerSlot < InventoryConstants.EquippableSlotsCount)
        {
            return "No hay lugar en tu inventario.";
        }

        if (!await TransferAsync(spectre, bag, owner, ownerInventory, item, ownerSlot).ConfigureAwait(false))
        {
            return targetSlot is null ? "No se pudo sacar el item." : "El item no entra en ese lugar.";
        }

        await owner.InvokeViewPlugInAsync<IItemAppearPlugIn>(p => p.ItemAppearAsync(item)).ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Takes all items out of the bag of the spectre which fit into the inventory of the owner.
    /// Has to run while holding the persistence locks of the spectre and the owner.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <returns>The message for the owner, or <c>null</c>.</returns>
    public static async ValueTask<string?> TakeAllAsync(SpectrePlayer spectre)
    {
        if (spectre.Inventory is not { } bag)
        {
            return null;
        }

        var slots = bag.Items.Where(i => i.ItemSlot >= InventoryConstants.EquippableSlotsCount).Select(i => i.ItemSlot).OrderBy(s => s).ToList();
        var left = 0;
        foreach (var slot in slots)
        {
            if (await TakeAsync(spectre, slot).ConfigureAwait(false) is not null)
            {
                left++;
            }
        }

        return left > 0 ? $"No entraron {left} items en tu inventario." : null;
    }

    /// <summary>
    /// Lets the spectre equip an item of its bag. The item which it wore there goes into the bag.
    /// Has to run while holding the persistence lock of the spectre.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <param name="bagSlot">The slot of the item in the inventory of the spectre.</param>
    /// <returns>The message for the owner, or <c>null</c>.</returns>
    public static async ValueTask<string?> EquipAsync(SpectrePlayer spectre, byte bagSlot)
    {
        var name = SpectreFeaturePlugIn.GetKindName(spectre.Kind);
        if (spectre.Inventory is not { } inventory
            || bagSlot < InventoryConstants.EquippableSlotsCount
            || inventory.GetItem(bagSlot) is not { Definition: { } definition } item)
        {
            return "Tu espectro no tiene un item en ese lugar.";
        }

        if (definition.ItemSlot is not { ItemSlots.Count: > 0 }
            || !definition.QualifiedCharacters.Contains(spectre.SelectedCharacter!.CharacterClass!))
        {
            return $"Tu espectro {name} no puede usar {SpectreEquipment.Describe(item)}.";
        }

        if (!spectre.CompliesRequirements(item))
        {
            return $"Tu espectro {name} no cumple los requisitos de {SpectreEquipment.Describe(item)}.";
        }

        var slots = SpectreEquipment.GetTargetSlots(definition).Where(s => !definition.ConflictsWithEquippedHands(inventory, s)).ToList();
        if (slots.Count == 0)
        {
            return "Primero quitale el item de la otra mano.";
        }

        var slot = slots.FirstOrDefault(s => inventory.GetItem(s) is null, slots[0]);
        var replaced = inventory.GetItem(slot);
        if (replaced is not null && SpectreGrowth.IsGrantedPet(spectre, replaced))
        {
            return $"Ese lugar lo ocupa {SpectreEquipment.Describe(replaced)}, que tu espectro gano en su evolucion.";
        }

        await inventory.RemoveItemAsync(item).ConfigureAwait(false);
        if (replaced is not null)
        {
            await inventory.RemoveItemAsync(replaced).ConfigureAwait(false);
            var replacedSlot = inventory.CheckInvSpace(replaced);
            if (replacedSlot is null || replacedSlot < InventoryConstants.EquippableSlotsCount
                || !await inventory.AddItemAsync(replacedSlot.Value, replaced).ConfigureAwait(false))
            {
                await inventory.AddItemAsync(slot, replaced).ConfigureAwait(false);
                await inventory.AddItemAsync(bagSlot, item).ConfigureAwait(false);
                return $"No hay lugar en la bolsa de tu espectro {name} para el item que tenia puesto.";
            }
        }

        if (!await inventory.AddItemAsync(slot, item).ConfigureAwait(false))
        {
            if (replaced is not null)
            {
                await inventory.RemoveItemAsync(replaced).ConfigureAwait(false);
                await inventory.AddItemAsync(slot, replaced).ConfigureAwait(false);
            }

            await inventory.AddItemAsync(bagSlot, item).ConfigureAwait(false);
            return "No se pudo equipar el item.";
        }

        await spectre.PersistenceContext.SaveChangesAsync().ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Moves an item inside the inventory of the spectre, like dragging it in the inventory of a character: to another
    /// place of the bag, from the bag into a free equipment slot, or from an equipment slot into the bag.
    /// Has to run while holding the persistence lock of the spectre.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <param name="fromSlot">The slot of the item in the inventory of the spectre.</param>
    /// <param name="toSlot">The slot of the inventory of the spectre where the owner dropped the item.</param>
    /// <returns>The message for the owner, or <c>null</c>.</returns>
    public static async ValueTask<string?> MoveAsync(SpectrePlayer spectre, byte fromSlot, byte toSlot)
    {
        var name = SpectreFeaturePlugIn.GetKindName(spectre.Kind);
        if (spectre.Inventory is not { } inventory || inventory.GetItem(fromSlot) is not { Definition: { } definition } item)
        {
            return "Tu espectro no tiene un item en ese lugar.";
        }

        if (fromSlot == toSlot)
        {
            return null;
        }

        if (fromSlot < InventoryConstants.EquippableSlotsCount && SpectreGrowth.IsGrantedPet(spectre, item))
        {
            return $"{SpectreEquipment.Describe(item)} es de la evolucion de tu espectro y no se puede quitar.";
        }

        if (toSlot < InventoryConstants.EquippableSlotsCount)
        {
            if (definition.ItemSlot is not { ItemSlots.Count: > 0 }
                || !definition.QualifiedCharacters.Contains(spectre.SelectedCharacter!.CharacterClass!))
            {
                return $"Tu espectro {name} no puede usar {SpectreEquipment.Describe(item)}.";
            }

            if (!definition.ItemSlot.ItemSlots.Contains(toSlot))
            {
                return $"{SpectreEquipment.Describe(item)} no va en ese lugar.";
            }

            if (!spectre.CompliesRequirements(item))
            {
                return $"Tu espectro {name} no cumple los requisitos de {SpectreEquipment.Describe(item)}.";
            }

            if (inventory.GetItem(toSlot) is not null)
            {
                return "Ese lugar ya esta ocupado.";
            }
        }

        await inventory.RemoveItemAsync(item).ConfigureAwait(false);
        if (toSlot < InventoryConstants.EquippableSlotsCount && definition.ConflictsWithEquippedHands(inventory, toSlot))
        {
            await inventory.AddItemAsync(fromSlot, item).ConfigureAwait(false);
            return "Primero quitale el item de la otra mano.";
        }

        if (!await inventory.AddItemAsync(toSlot, item).ConfigureAwait(false))
        {
            await inventory.AddItemAsync(fromSlot, item).ConfigureAwait(false);
            return "El item no entra en ese lugar.";
        }

        await spectre.PersistenceContext.SaveChangesAsync().ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Gives the zen of the spectre to its owner, as much as the owner can carry.
    /// Has to run while holding the persistence locks of the spectre and the owner.
    /// </summary>
    /// <param name="spectre">The spectre.</param>
    /// <returns>The message for the owner, or <c>null</c>.</returns>
    public static async ValueTask<string?> TakeMoneyAsync(SpectrePlayer spectre)
    {
        var owner = spectre.Owner;
        var money = spectre.Money;
        if (money <= 0)
        {
            return null;
        }

        var maximum = owner.GameContext.Configuration.MaximumInventoryMoney;
        var amount = (int)Math.Min(money, Math.Max(0L, (long)maximum - owner.Money));
        if (amount <= 0 || !spectre.TryRemoveMoney(amount))
        {
            return "No podes llevar mas zen.";
        }

        if (!owner.TryAddMoney(amount))
        {
            spectre.TryAddMoney(amount);
            return "No podes llevar mas zen.";
        }

        await spectre.PersistenceContext.SaveChangesAsync().ConfigureAwait(false);
        await owner.PersistenceContext.SaveChangesAsync().ConfigureAwait(false);
        await owner.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);
        return amount < money ? "No podes llevar todo el zen de tu espectro." : null;
    }

    /// <summary>
    /// Moves an item from the inventory of one player into the inventory of another, with a persistence context
    /// change like in a trade. Nothing is sent to the clients.
    /// </summary>
    private static async ValueTask<bool> TransferAsync(Player source, IStorage sourceStorage, Player target, IStorage targetStorage, Item item, byte targetSlot)
    {
        var sourceSlot = item.ItemSlot;

        // The transfer context only updates items which are already in the database, so items which the
        // source just got (e.g. by a drop) have to be saved first.
        await source.PersistenceContext.SaveChangesAsync().ConfigureAwait(false);
        using var transferContext = source.GameContext.PersistenceContextProvider.CreateNewTradeContext();
        transferContext.Attach(item);
        await sourceStorage.RemoveItemAsync(item).ConfigureAwait(false);
        if (!await targetStorage.AddItemAsync(targetSlot, item).ConfigureAwait(false))
        {
            await sourceStorage.AddItemAsync(sourceSlot, item).ConfigureAwait(false);
            transferContext.Detach(item);
            return false;
        }

        source.PersistenceContext.Detach(item);
        try
        {
            await transferContext.SaveChangesAsync().ConfigureAwait(false);
        }
        catch
        {
            await targetStorage.RemoveItemAsync(item).ConfigureAwait(false);
            await sourceStorage.AddItemAsync(sourceSlot, item).ConfigureAwait(false);
            source.PersistenceContext.Attach(item);
            throw;
        }

        target.PersistenceContext.Attach(item);
        return true;
    }
}
