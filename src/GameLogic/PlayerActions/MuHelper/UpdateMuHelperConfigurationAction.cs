// <copyright file="UpdateMuHelperConfigurationAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.MuHelper;

using MUnique.OpenMU.GameLogic.Spectres;
using MUnique.OpenMU.GameLogic.Views.MuHelper;

/// <summary>
/// Action to update the mu helper configuration.
/// </summary>
public class UpdateMuHelperConfigurationAction
{
    /// <summary>
    /// Toggle mu bot status.
    /// </summary>
    /// <param name="player">the player.</param>
    /// <param name="data">mu bot data to be saved.</param>
    public async ValueTask SaveDataAsync(Player player, Memory<byte> data)
    {
        if (player.SelectedCharacter is not { } character)
        {
            return;
        }

        if (SpectreHelperConfiguration.IsSpectreRequest(data.Span, out var spectreKind))
        {
            // espectros.dll opened the MU Helper window for a spectre: the configuration is the one of the spectre.
            if (player.GameContext.FeaturePlugIns.GetPlugIn<SpectreFeaturePlugIn>() is { } spectres)
            {
                await spectres.SetHelperAsync(player, spectreKind, data.ToArray()).ConfigureAwait(false);
            }

            return;
        }

        try
        {
            character.MuHelperConfiguration = data.ToArray();
            await player.InvokeViewPlugInAsync<IMuHelperConfigurationUpdatePlugIn>(p => p.UpdateMuHelperConfigurationAsync(character.MuHelperConfiguration)).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            player.Logger.LogWarning($"Cannot save MU Helper Configuration => {e}");
        }
    }
}