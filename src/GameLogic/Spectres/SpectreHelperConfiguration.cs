// <copyright file="SpectreHelperConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using MUnique.OpenMU.GameLogic.MuHelper;

/// <summary>
/// The MU Helper configuration of a spectre, in the same format as the one of a character
/// (<see cref="DataModel.Entities.Character.MuHelperConfiguration"/>): its owner edits it with the MU Helper window of the
/// game client (espectros.dll opens it with the skills and the class of the spectre), so the spectre gets all its
/// options, e.g. the skills, the buffs, the conditions and the list of items to pick up.
/// </summary>
/// <remarks>
/// The client saves it with the usual save request (<c>C2 AE</c>), but the first byte (the data start marker, 0 for the
/// own helper) is <see cref="SpectreMarkerBase"/> plus the <see cref="SpectreKind"/>.
/// </remarks>
public sealed class SpectreHelperConfiguration
{
    /// <summary>
    /// The length of the configuration: the data start marker and 256 bytes.
    /// </summary>
    public const int DataLength = 257;

    /// <summary>
    /// The data start marker of a save request for a spectre is this value plus the <see cref="SpectreKind"/>.
    /// </summary>
    public const byte SpectreMarkerBase = 0x10;

    /// <summary>
    /// The data start marker of a configuration without data: the client uses its default options.
    /// </summary>
    public const byte EmptyMarker = 0xFF;

    /// <summary>
    /// The minimum length which the parser accepts.
    /// </summary>
    private const int MinimumLength = 69;

    /// <summary>
    /// Gets or sets the parser of the configuration, which the game server provides.
    /// </summary>
    public static Func<byte[], IMuHelperSettings?>? Parser { get; set; }

    /// <summary>
    /// Gets the raw configuration, or <see langword="null"/> if the owner never saved one.
    /// </summary>
    public byte[]? Data { get; private set; }

    /// <summary>
    /// Gets the parsed configuration, or <see langword="null"/> if there is none.
    /// </summary>
    public IMuHelperSettings? Settings { get; private set; }

    /// <summary>
    /// Gets a number which changes whenever the configuration changes.
    /// </summary>
    public int ChangeCount { get; private set; }

    /// <summary>
    /// Determines the spectre kind of a save request of the MU Helper configuration, by its data start marker.
    /// </summary>
    /// <param name="data">The configuration of the request.</param>
    /// <param name="kind">The kind of the spectre.</param>
    /// <returns><see langword="true"/>, if the request is for a spectre.</returns>
    public static bool IsSpectreRequest(ReadOnlySpan<byte> data, out SpectreKind kind)
    {
        kind = default;
        if (data.Length == 0 || data[0] < SpectreMarkerBase || data[0] >= SpectreMarkerBase + SpectreClasses.KindCount)
        {
            return false;
        }

        kind = (SpectreKind)(data[0] - SpectreMarkerBase);
        return true;
    }

    /// <summary>
    /// Loads the configuration of the spectre character.
    /// </summary>
    /// <param name="character">The character of the spectre.</param>
    public void Load(DataModel.Entities.Character character) => this.Set(character.MuHelperConfiguration);

    /// <summary>
    /// Sets the configuration, as the client sends it (the data start marker is ignored).
    /// </summary>
    /// <param name="data">The configuration.</param>
    public void Set(ReadOnlySpan<byte> data)
    {
        if (data.Length < MinimumLength || (data[0] != 0 && !IsSpectreRequest(data, out _)))
        {
            this.Data = null;
            this.Settings = null;
        }
        else
        {
            var copy = data.ToArray();
            copy[0] = 0;
            this.Data = copy;
            this.Settings = Parser?.Invoke(copy);
        }

        this.ChangeCount++;
    }

    /// <summary>
    /// Saves the configuration into the spectre character.
    /// </summary>
    /// <param name="character">The character of the spectre.</param>
    public void Save(DataModel.Entities.Character character) => character.MuHelperConfiguration = this.Data;

    /// <summary>
    /// Writes the configuration for the client: <see cref="DataLength"/> bytes, starting with the data start marker
    /// (<see cref="EmptyMarker"/> without a configuration).
    /// </summary>
    /// <param name="target">The target.</param>
    public void Write(Span<byte> target)
    {
        target[..DataLength].Clear();
        if (this.Data is { } data)
        {
            data.AsSpan(0, Math.Min(data.Length, DataLength)).CopyTo(target);
        }
        else
        {
            target[0] = EmptyMarker;
        }
    }
}
