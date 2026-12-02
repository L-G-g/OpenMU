// <copyright file="NewNpcsInScopePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.World;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Story;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The default implementation of the <see cref="INewNpcsInScopePlugIn"/> which is forwarding everything to the game client with specific data packets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.NewNpcsInScopePlugIn_Name), Description = nameof(PlugInResources.NewNpcsInScopePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("35449477-0fba-48cb-9371-f337433b0f9d")]
[MinimumClient(5, 0, ClientLanguage.Invariant)]
public class NewNpcsInScopePlugIn : INewNpcsInScopePlugIn
{
    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="NewNpcsInScopePlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public NewNpcsInScopePlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc/>
    public async ValueTask NewNpcsInScopeAsync(IEnumerable<NonPlayerCharacter> newObjects, bool isSpawned = true)
    {
        var connection = this._player.Connection;
        if (connection is null || newObjects is null || !newObjects.Any())
        {
            return;
        }

        var summons = newObjects.OfType<ISummonable>().Where(m => m.SummonedBy is { }).ToList();
        var npcs = newObjects.Except(summons.OfType<NonPlayerCharacter>()).ToList();

        if (StoryModeFeaturePlugIn.Get(this._player.GameContext) is { } story)
        {
            // NPCs of the story which the client sees as characters, e.g. the stranger of Lorencia.
            foreach (var npc in npcs.ToList())
            {
                if (npc is not Monster && story.IsHiddenFor(npc, this._player))
                {
                    // An NPC of the story which left it for this player, e.g. Artorias after the end.
                    npcs.Remove(npc);
                    continue;
                }

                if (npc is not Monster && story.GetPlayerLook(npc, this._player) is var (appearance, name))
                {
                    npcs.Remove(npc);
                    await this.SendNpcAsCharacterAsync(npc, appearance, name, isSpawned).ConfigureAwait(false);
                }
            }
        }

        if (npcs.Any())
        {
            await connection.SendAsync(
                () => WriteNpcsInScope(isSpawned, connection, npcs, this._player)).ConfigureAwait(false);
            await this.ShowDamagedNpcsHealthAsync(npcs).ConfigureAwait(false);
            await this.ShowNpcsEffectsAsync(npcs).ConfigureAwait(false);
        }

        if (summons.Any())
        {
            await SummonedMonstersInScopeAsync(isSpawned, connection, summons).ConfigureAwait(false);
        }
    }

    private async ValueTask SendNpcAsCharacterAsync(NonPlayerCharacter npc, IAppearanceData appearance, string name, bool isSpawned)
    {
        var connection = this._player.Connection;
        if (connection is null)
        {
            return;
        }

        int Write()
        {
            var appearanceSerializer = this._player.AppearanceSerializer;
            var size = AddCharactersToScope.GetRequiredSize(1, AddCharactersToScope.CharacterData.GetRequiredSize(0));
            var span = connection.Output.GetSpan(size)[..size];
            var packet = new AddCharactersToScopeRef(span)
            {
                CharacterCount = 1,
            };

            var block = packet[0];
            block.Id = npc.Id;
            if (isSpawned)
            {
                block.Id |= 0x8000;
            }

            block.CurrentPositionX = npc.Position.X;
            block.CurrentPositionY = npc.Position.Y;
            appearanceSerializer.WriteAppearanceData(block.Appearance, appearance, true);
            block.Name = name;
            block.TargetPositionX = npc.Position.X;
            block.TargetPositionY = npc.Position.Y;
            block.Rotation = npc.Rotation.ToPacketByte();
            block.HeroState = MUnique.OpenMU.GameServer.RemoteView.Character.CharacterStatusExtensions.Convert(HeroState.Normal);
            block.EffectCount = 0;
            return size;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    private static int WriteNpcsInScope(
        bool isSpawned,
        IConnection connection,
        ICollection<NonPlayerCharacter> npcs,
        Player observer)
    {
        var size = AddNpcsToScopeRef.GetRequiredSize(npcs.Count);
        var span = connection.Output.GetSpan(size)[..size];
        var packet = new AddNpcsToScopeRef(span)
        {
            NpcCount = (byte)npcs.Count,
        };

        int i = 0;
        foreach (var npc in npcs)
        {
            var npcBlock = packet[i];
            npcBlock.Id = npc.Id;
            if (isSpawned)
            {
                npcBlock.Id |= 0x8000;
            }

            npcBlock.TypeNumber = GetNpcTypeNumber(npc, observer);
            npcBlock.CurrentPositionX = npc.Position.X;
            npcBlock.CurrentPositionY = npc.Position.Y;

            var supportWalk = npc as ISupportWalk;
            if (supportWalk?.IsWalking ?? false)
            {
                npcBlock.TargetPositionX = supportWalk.WalkTarget.X;
                npcBlock.TargetPositionY = supportWalk.WalkTarget.Y;
            }
            else
            {
                npcBlock.TargetPositionX = npc.Position.X;
                npcBlock.TargetPositionY = npc.Position.Y;
            }

            npcBlock.Rotation = npc.Rotation.ToPacketByte();

            i++;
        }

        return size;
    }

    private static ushort GetNpcTypeNumber(NonPlayerCharacter npc, Player observer)
    {
        var typeNumber = (ushort)(npc.Definition?.Number ?? 0);
        if (npc is IObserverDependentNpcTypeNumber observerDependentTypeNumber)
        {
            typeNumber |= observerDependentTypeNumber.GetTypeNumberFlags(observer);
        }

        return typeNumber;
    }

    private static async ValueTask SummonedMonstersInScopeAsync(bool isSpawned, IConnection connection, ICollection<ISummonable> summons)
    {
        int Write()
        {
            const int estimatedEffectsPerPlayer = 5;
            var estimatedSizePerCharacter = AddSummonedMonstersToScopeRef.SummonedMonsterDataRef.GetRequiredSize(estimatedEffectsPerPlayer);
            var estimatedSize = AddSummonedMonstersToScopeRef.GetRequiredSize(summons.Count, estimatedSizePerCharacter);
            var span = connection.Output.GetSpan(estimatedSize)[..estimatedSize];
            var packet = new AddSummonedMonstersToScopeRef(span)
            {
                MonsterCount = (byte)summons.Count,
            };

            int i = 0;
            foreach (var summon in summons)
            {
                var block = packet[i];
                block.Id = summon.Id;
                if (isSpawned)
                {
                    block.Id |= 0x8000;
                }

                block.TypeNumber = (ushort)(summon.Definition?.Number ?? 0);
                block.CurrentPositionX = summon.Position.X;
                block.CurrentPositionY = summon.Position.Y;

                if (summon is ISupportWalk walker && walker.IsWalking)
                {
                    block.TargetPositionX = walker.WalkTarget.X;
                    block.TargetPositionY = walker.WalkTarget.Y;
                }
                else
                {
                    block.TargetPositionX = summon.Position.X;
                    block.TargetPositionY = summon.Position.Y;
                }

                block.Rotation = summon.Rotation.ToPacketByte();
                block.OwnerCharacterName = summon.SummonedBy?.Name ?? string.Empty;

                if (summon is IAttackable attackable)
                {
                    var activeEffects = attackable.MagicEffectList.VisibleEffects;
                    block.EffectCount = (byte)activeEffects.Count;
                    for (int e = block.EffectCount - 1; e >= 0; e--)
                    {
                        var effectBlock = block[e];
                        effectBlock.Id = (byte)activeEffects[e].Id;
                    }
                }
                else
                {
                    block.EffectCount = 0;
                }

                i++;
            }

            return estimatedSize;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <summary>
    /// Shows the visible magic effects of the NPCs, e.g. the effect of an elite monster, because the
    /// packet which adds the NPCs to the scope doesn't include them.
    /// </summary>
    /// <param name="npcs">The NPCs which came into view.</param>
    private async ValueTask ShowNpcsEffectsAsync(IEnumerable<NonPlayerCharacter> npcs)
    {
        if (this._player.ViewPlugIns.GetPlugIn<IActivateMagicEffectPlugIn>() is not { } effectPlugIn)
        {
            return;
        }

        foreach (var npc in npcs.OfType<AttackableNpcBase>())
        {
            if (!npc.IsAlive)
            {
                continue;
            }

            foreach (var effect in npc.MagicEffectList.VisibleEffects)
            {
                await effectPlugIn.ActivateMagicEffectAsync(effect, npc).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Shows the health of the damaged NPCs, so that a health bar which is already visible for other
    /// players appears for this player, too.
    /// </summary>
    /// <param name="npcs">The NPCs which came into view.</param>
    private async ValueTask ShowDamagedNpcsHealthAsync(IEnumerable<NonPlayerCharacter> npcs)
    {
        if (this._player.ViewPlugIns.GetPlugIn<IShowObjectHealthPlugIn>() is not { } healthPlugIn)
        {
            return;
        }

        foreach (var npc in npcs.OfType<AttackableNpcBase>())
        {
            var healthRatio = npc.HealthRatio;
            if (npc.IsAlive && healthRatio < 1)
            {
                await healthPlugIn.ShowObjectHealthAsync(npc, healthRatio).ConfigureAwait(false);
            }
        }
    }
}
