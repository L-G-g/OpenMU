// <copyright file="SpectreReleaseTarget.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Where a released spectre farms: a coordinate of a map, usually a monster spot.
/// </summary>
/// <param name="Map">The map.</param>
/// <param name="Position">The coordinate.</param>
public sealed record SpectreReleaseTarget(GameMapDefinition Map, Point Position)
{
    /// <summary>
    /// Creates the gate around the coordinate, to which the spectre warps.
    /// </summary>
    /// <returns>The gate.</returns>
    internal ExitGate CreateGate() => new()
    {
        Map = this.Map,
        X1 = (byte)Math.Max(this.Position.X - 1, 0),
        X2 = (byte)Math.Min(this.Position.X + 1, byte.MaxValue),
        Y1 = (byte)Math.Max(this.Position.Y - 1, 0),
        Y2 = (byte)Math.Min(this.Position.Y + 1, byte.MaxValue),
    };
}
