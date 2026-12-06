// <copyright file="SpectreRelease.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Spectres;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Story;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The release of spectres (see <see cref="SpectreFeaturePlugIn.ReleaseAsync"/>): a spectre with enough resets
/// (<see cref="SpectreConfiguration.ReleaseRequiredResets"/>) can leave the party of its owner and farm on its own at
/// a monster spot of a hunting map, with its helper (which skills it uses, what it picks up). Its kills are its own:
/// it gets their experience, and their drops go to its bag. The summon button brings it back.
/// </summary>
/// <remarks>
/// The maps are the maps of the warp list (the M menu) with monster spots, without the maps which the story still locks
/// for the owner. Monster spots are the automatic spawn areas of up to 6x6 coordinates with several monsters
/// (see the update "Group Monsters Into Spots"); a spot with 7 or more monsters is a hotspot.
/// </remarks>
public static class SpectreRelease
{
    /// <summary>
    /// The maximum number of spots of a map which are sent to the client.
    /// </summary>
    internal const int MaximumSpots = 120;

    private const int MaximumSpotSize = 6;

    private const int MinimumSpotMonsters = 3;

    private const int HotspotMonsters = 7;

    /// <summary>
    /// Gets the maps to which a player can release its spectres, in the order of the level which their warps require.
    /// </summary>
    /// <param name="owner">The owner of the spectres.</param>
    /// <returns>The maps.</returns>
    public static IReadOnlyList<SpectreReleaseMap> GetMaps(Player owner)
    {
        var configuration = owner.GameContext.Configuration;
        var story = owner.GameContext.FeaturePlugIns.GetPlugIn<StoryModeFeaturePlugIn>();
        return configuration.WarpList
            .Where(warp => warp.Gate?.Map is not null)
            .GroupBy(warp => warp.Gate!.Map!)
            .Where(group => group.Key.Number is >= 0 and <= byte.MaxValue
                            && GetSpotAreas(group.Key).Any()
                            && story?.GetMapLock(owner, group.Key.Number) is null)
            .OrderBy(group => group.Min(warp => warp.LevelRequirement))
            .ThenBy(group => group.Key.Number)
            .Select(group => new SpectreReleaseMap((byte)group.Key.Number, GetName(owner, group.Key)))
            .ToList();
    }

    /// <summary>
    /// Gets the monster spots of a map.
    /// </summary>
    /// <param name="owner">The owner of the spectres.</param>
    /// <param name="map">The map.</param>
    /// <returns>The spots.</returns>
    public static IReadOnlyList<SpectreReleaseSpot> GetSpots(Player owner, GameMapDefinition map)
        => GetSpotAreas(map)
            .Select(area => new SpectreReleaseSpot(
                (byte)((area.X1 + area.X2) / 2),
                (byte)((area.Y1 + area.Y2) / 2),
                area.Quantity >= HotspotMonsters,
                area.MonsterDefinition!.Designation.GetTranslation(owner.Culture) ?? area.MonsterDefinition.Designation.ToString() ?? string.Empty))
            .DistinctBy(spot => (spot.X, spot.Y))
            .Take(MaximumSpots)
            .ToList();

    /// <summary>
    /// Gets the name of a map, as the player sees it.
    /// </summary>
    /// <param name="owner">The player.</param>
    /// <param name="map">The map.</param>
    /// <returns>The name.</returns>
    public static string GetName(Player owner, GameMapDefinition map)
        => map.Name.GetTranslation(owner.Culture) ?? map.Name.ToString() ?? $"Mapa {map.Number}";

    /// <summary>
    /// Finds where the spectre farms, for the coordinate which the owner chose: the coordinate itself if a spectre can
    /// stand there, or the nearest walkable coordinate outside of the safezone around it.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="x">The chosen x coordinate.</param>
    /// <param name="y">The chosen y coordinate.</param>
    /// <returns>The target; <c>null</c>, if there is no such coordinate near it.</returns>
    public static SpectreReleaseTarget? FindTarget(GameMap map, byte x, byte y)
    {
        const int searchRadius = 6;
        var terrain = map.Terrain;
        Point? best = null;
        var bestDistance = double.MaxValue;
        for (var dx = -searchRadius; dx <= searchRadius; dx++)
        {
            for (var dy = -searchRadius; dy <= searchRadius; dy++)
            {
                var px = x + dx;
                var py = y + dy;
                if (px is < 0 or > byte.MaxValue || py is < 0 or > byte.MaxValue
                    || !terrain.WalkMap[px, py] || terrain.SafezoneMap[px, py])
                {
                    continue;
                }

                var distance = Math.Sqrt((dx * dx) + (dy * dy));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = new Point((byte)px, (byte)py);
                }
            }
        }

        return best is { } position ? new SpectreReleaseTarget(map.Definition, position) : null;
    }

    private static IEnumerable<MonsterSpawnArea> GetSpotAreas(GameMapDefinition map)
        => map.MonsterSpawns.Where(area => area.SpawnTrigger == SpawnTrigger.Automatic
                                           && area.MonsterDefinition is { ObjectKind: NpcObjectKind.Monster }
                                           && area.Quantity >= MinimumSpotMonsters
                                           && area.X2 - area.X1 < MaximumSpotSize
                                           && area.Y2 - area.Y1 < MaximumSpotSize);
}
