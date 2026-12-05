// <copyright file="SpectrePanelEntry.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

/// <summary>
/// The state of a spectre of a player, as the spectre window of the client shows it.
/// </summary>
/// <param name="Kind">The kind of the spectre.</param>
/// <param name="Victories">How often the owner beat the rival of this kind: 0 if the spectre is locked, then 1 plus the evolutions.</param>
/// <param name="Summoned">If set to <c>true</c>, the spectre is summoned; otherwise, the other values are empty.</param>
/// <param name="Name">The name.</param>
/// <param name="Level">The level.</param>
/// <param name="Resets">The resets.</param>
/// <param name="LevelUpPoints">The level up points which aren't spent yet.</param>
/// <param name="Stats">The base strength, agility, vitality, energy and leadership.</param>
/// <param name="Percentages">The percentages by which the spectre spends its points on strength, agility, vitality, energy and leadership.</param>
/// <param name="Equipment">The equipped items, by equipment slot (0 to 11).</param>
/// <param name="Descriptions">The descriptions of the equipped items, by equipment slot.</param>
/// <param name="Release">The release flags (<see cref="ReleaseAllowed"/>, <see cref="ReleaseActive"/>).</param>
public sealed record SpectrePanelEntry(
    SpectreKind Kind,
    int Victories,
    bool Summoned,
    string Name,
    int Level,
    int Resets,
    int LevelUpPoints,
    IReadOnlyList<int> Stats,
    IReadOnlyList<byte> Percentages,
    IReadOnlyList<Item?> Equipment,
    IReadOnlyList<string> Descriptions,
    byte Release = 0)
{
    /// <summary>
    /// <see cref="Release"/>: the spectre can't be released and isn't.
    /// </summary>
    public const byte ReleaseNone = 0;

    /// <summary>
    /// <see cref="Release"/> flag: the spectre has enough resets to be released.
    /// </summary>
    public const byte ReleaseAllowed = 1;

    /// <summary>
    /// <see cref="Release"/> flag: the spectre is released.
    /// </summary>
    public const byte ReleaseActive = 2;

    /// <summary>
    /// The number of equipment slots.
    /// </summary>
    public const int EquipmentSlots = 12;

    /// <summary>
    /// Creates the entry of a spectre which isn't summoned.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="victories">How often the owner beat the rival of this kind.</param>
    /// <returns>The entry.</returns>
    public static SpectrePanelEntry NotSummoned(SpectreKind kind, int victories)
        => new(kind, victories, false, string.Empty, 0, 0, 0, [0, 0, 0, 0, 0], [0, 0, 0, 0, 0], new Item?[EquipmentSlots], new string[EquipmentSlots]);
}
