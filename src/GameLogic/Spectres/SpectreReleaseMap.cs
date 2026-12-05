// <copyright file="SpectreReleaseMap.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

/// <summary>
/// A map to which a spectre can be released, as the client shows it.
/// </summary>
/// <param name="Number">The number of the map.</param>
/// <param name="Name">The name of the map.</param>
public sealed record SpectreReleaseMap(byte Number, string Name);
