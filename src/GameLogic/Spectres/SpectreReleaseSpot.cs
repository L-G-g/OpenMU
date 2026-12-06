// <copyright file="SpectreReleaseSpot.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

/// <summary>
/// A monster spot of a map, as the client shows it on the map where the player chooses where a spectre farms.
/// </summary>
/// <param name="X">The x coordinate of its center.</param>
/// <param name="Y">The y coordinate of its center.</param>
/// <param name="IsHotspot">If set, it's a hotspot (more monsters).</param>
/// <param name="MonsterName">The name of its monster.</param>
public sealed record SpectreReleaseSpot(byte X, byte Y, bool IsHotspot, string MonsterName);
