// <copyright file="ShowSpectresViewPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.World;

using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Spectres;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The implementation of the <see cref="IShowSpectresPlugIn"/> for espectros.dll in the RebuildMu season 6 client.
/// </summary>
/// <remarks>
/// The packets aren't part of the original protocol, and the original client ignores them:
/// <list type="bullet">
///   <item><c>C1 05 FD 01 [object id, 2 bytes big endian]</c>: the object is a spectre; the client draws it transparent.
///         It's repeated every few seconds while the spectre is in view.</item>
///   <item><c>C2 [length, 2 bytes big endian] FD 00</c> and an entry for each kind of spectre (warrior, mage, elf, gladiator,
///         lord, summoner, fighter): the state of the spectres of the player, for the spectre window. An entry has <see cref="EntryLength"/> bytes:
///         kind, summoned (0 or 1), name (11 bytes text), level (2 bytes), resets (2 bytes), level up points (4 bytes),
///         strength, agility, vitality, energy and leadership (4 bytes each), the five percentages (1 byte each),
///         the victories against the rival of the kind (0 = locked, 1 = unlocked, 2 to 9 = evolutions 1 to 8), the release flags (bit 0 = enough resets to be
///         released, bit 1 = released), and then
///         the 12 equipment slots of <see cref="SlotLength"/> bytes: present (0 or 1), item type (2 bytes, group * 512 + number),
///         item level, excellent options, ancient options, the item as the client knows it (12 bytes), and its
///         description (40 bytes text). The numbers of the entries are little endian.</item>
///   <item><c>C2 [length, 2 bytes big endian] FD 02</c> and the story of the guardian of the spectres, as text with lines separated by
///         <c>\n</c> (Latin-1, ends with 0): the client shows it in a window with a button which sends <c>/espectro refugio</c>.</item>
///   <item><c>C1 [length] FD 03 [object id, 2 bytes big endian]</c> and a name (Latin-1, ends with 0, up to <see cref="MaximumTitleLength"/>
///         characters): the client shows the object with this name instead of the name of at most 10 characters of the original protocol.
///         It's repeated every few seconds while the object is in view.</item>
///   <item><c>C2 [length, 2 bytes big endian] FD 04 [object id, 2 bytes big endian] [can duel, 0 or 1] [kind] [flags, bit 0 = mounted]</c> and three texts
///         (Latin-1, each ends with 0): the name of a rival of the spectre hub, what it says, and why the player may not duel it now
///         (empty if it may). cinematicas.dll shows it in a scene in which the camera looks at the rival, with the buttons
///         Duelo (sends <c>/espectro duelo [object id]</c>) and Volver mas tarde.</item>
///   <item><c>C1 06 FD 05 [object id, 2 bytes big endian]</c>: the object is a rival of the spectre hub of the player; a click on it
///         sends <c>/espectro hablar [object id]</c>. It's repeated every few seconds while the rival is in view.</item>
///   <item><c>C2 [length, 2 bytes big endian] FD 06 [kind] [zen, int32 LE] [count]</c> and per item <c>[slot] [12 bytes item data]</c>:
///         the bag of a spectre.</item>
///   <item><c>C2 [length, 2 bytes big endian] FD 07 [kind] [client class] [257 bytes MU Helper configuration] [count]</c> and per skill
///         <c>[skill number, uint16 LE]</c>: espectros.dll opens the MU Helper window of the client with it, showing the class and the
///         skills of the spectre; the window saves it with the usual request <c>C2 AE</c> with the data start marker 0x10 + kind.</item>
///   <item><c>C2 [length, 2 bytes big endian] FD 08 [kind] [released, 0 or 1] [map] [x] [y] [map name, 20 bytes text] [with maps, 0 or 1] [count]</c>
///         and per map <c>[map number] [name, 20 bytes text]</c>: where a released spectre farms, and the maps to which the player can release it
///         (answer to <c>/espectro mapas &lt;kind&gt;</c>).</item>
///   <item><c>C2 [length, 2 bytes big endian] FD 09 [map] [count]</c> and per spot <c>[x] [y] [hotspot, 0 or 1] [monster name, 20 bytes text]</c>:
///         the monster spots of a map (answer to <c>/espectro spots &lt;map&gt;</c>), drawn on the map where the player picks the place to which
///         <c>/espectro liberar &lt;kind&gt; &lt;map&gt; &lt;x&gt; &lt;y&gt;</c> sends the spectre.</item>
/// </list>
/// The window answers with the chat command /espectro.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.ShowSpectresViewPlugIn_Name), Description = nameof(PlugInResources.ShowSpectresViewPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("C4A1E7B2-3F5D-4E8A-9B6C-2D7F1A3E5B90")]
public class ShowSpectresViewPlugIn : IShowSpectresPlugIn
{
    private const byte Code = 0xFD;
    private const byte PanelSubCode = 0x00;
    private const byte SpectreSubCode = 0x01;
    private const byte StorySubCode = 0x02;
    private const byte TitleSubCode = 0x03;
    private const byte DialogueSubCode = 0x04;
    private const byte RivalSubCode = 0x05;
    private const byte BagSubCode = 0x06;
    private const byte HelperSubCode = 0x07;
    private const byte ReleaseSubCode = 0x08;
    private const byte SpotsSubCode = 0x09;
    private const int ReleaseHeaderLength = PanelHeaderLength + 5 + MapNameLength + 2;
    private const int ReleaseMapLength = 1 + MapNameLength;
    private const int SpotsHeaderLength = PanelHeaderLength + 2;
    private const int SpotLength = 3 + MapNameLength;
    private const int MapNameLength = 20;
    private const int ReleaseOffset = VictoriesOffset + 1;
    private const int BagHeaderLength = PanelHeaderLength + 6;
    private const int BagItemLength = 1 + ItemDataLength;
    private const int HelperHeaderLength = PanelHeaderLength + 3 + SpectreHelperConfiguration.DataLength;
    private const int HelperSkillLength = 2;
    private const int MaximumHelperSkills = 60;
    private const int MaximumDialogueLength = 1000;
    private const int MaximumTitleLength = 30;
    private const int MaximumStoryLength = 2000;
    private const int SpectreLength = 6;
    private const int PanelHeaderLength = 5;
    private const int NameLength = 11;
    private const int ItemDataLength = 12;
    private const int DescriptionLength = 40;
    private const int SlotLength = 6 + ItemDataLength + DescriptionLength;
    private const int StatCount = 5;
    private const int StatsOffset = 21;
    private const int PercentagesOffset = StatsOffset + (StatCount * 4);
    private const int VictoriesOffset = PercentagesOffset + StatCount;
    private const int EntryHeaderLength = VictoriesOffset + 2;
    private const int EntryLength = EntryHeaderLength + (SpectrePanelEntry.EquipmentSlots * SlotLength);

    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShowSpectresViewPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public ShowSpectresViewPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc />
    public async ValueTask ShowSpectreAsync(SpectrePlayer spectre)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var id = spectre.GetId(this._player);

        int Write()
        {
            var span = connection.Output.GetSpan(SpectreLength)[..SpectreLength];
            span[0] = 0xC1;
            span[1] = SpectreLength;
            span[2] = Code;
            span[3] = SpectreSubCode;
            BinaryPrimitives.WriteUInt16BigEndian(span[4..], id);
            return SpectreLength;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowSpectrePanelAsync(IReadOnlyList<SpectrePanelEntry> entries)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var serializer = this._player.ItemSerializer;
        var length = PanelHeaderLength + (entries.Count * EntryLength);

        int Write()
        {
            var span = connection.Output.GetSpan(length)[..length];
            span.Clear();
            span[0] = 0xC2;
            BinaryPrimitives.WriteUInt16BigEndian(span[1..], (ushort)length);
            span[3] = Code;
            span[4] = PanelSubCode;
            var itemData = new byte[Math.Max(serializer.NeededSpace, ItemDataLength)];
            for (var i = 0; i < entries.Count; i++)
            {
                WriteEntry(span.Slice(PanelHeaderLength + (i * EntryLength), EntryLength), entries[i], serializer, itemData);
            }

            return length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowGuardianStoryAsync(IReadOnlyList<string> lines)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var text = string.Join('\n', lines);
        var textBytes = Encoding.Latin1.GetBytes(text.Length > MaximumStoryLength ? text[..MaximumStoryLength] : text);
        var length = PanelHeaderLength + textBytes.Length + 1;

        int Write()
        {
            var span = connection.Output.GetSpan(length)[..length];
            span[0] = 0xC2;
            BinaryPrimitives.WriteUInt16BigEndian(span[1..], (ushort)length);
            span[3] = Code;
            span[4] = StorySubCode;
            textBytes.CopyTo(span[PanelHeaderLength..]);
            span[^1] = 0;
            return length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowTitleAsync(IIdentifiable obj, string title)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var id = obj.GetId(this._player);
        var titleBytes = Encoding.Latin1.GetBytes(title.Length > MaximumTitleLength ? title[..MaximumTitleLength] : title);
        var length = SpectreLength + titleBytes.Length + 1;

        int Write()
        {
            var span = connection.Output.GetSpan(length)[..length];
            span[0] = 0xC1;
            span[1] = (byte)length;
            span[2] = Code;
            span[3] = TitleSubCode;
            BinaryPrimitives.WriteUInt16BigEndian(span[4..], id);
            titleBytes.CopyTo(span[SpectreLength..]);
            span[^1] = 0;
            return length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowRivalAsync(RivalPlayer rival)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var id = rival.GetId(this._player);

        int Write()
        {
            var span = connection.Output.GetSpan(SpectreLength)[..SpectreLength];
            span[0] = 0xC1;
            span[1] = SpectreLength;
            span[2] = Code;
            span[3] = RivalSubCode;
            BinaryPrimitives.WriteUInt16BigEndian(span[4..], id);
            return SpectreLength;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowRivalDialogueAsync(RivalPlayer rival, string title, string text, bool canDuel, string? reason)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        const int headerLength = PanelHeaderLength + 5;
        var id = rival.GetId(this._player);
        var isMounted = rival.Inventory?.GetItem(InventoryConstants.PetSlot)?.Definition is { Group: 13, Number: 2 or 3 or 4 or 37 };
        var titleBytes = Encoding.Latin1.GetBytes(title.Length > MaximumTitleLength ? title[..MaximumTitleLength] : title);
        var textBytes = Encoding.Latin1.GetBytes(text.Length > MaximumDialogueLength ? text[..MaximumDialogueLength] : text);
        var reasonBytes = Encoding.Latin1.GetBytes(reason ?? string.Empty);
        var length = headerLength + titleBytes.Length + 1 + textBytes.Length + 1 + reasonBytes.Length + 1;

        int Write()
        {
            var span = connection.Output.GetSpan(length)[..length];
            span.Clear();
            span[0] = 0xC2;
            BinaryPrimitives.WriteUInt16BigEndian(span[1..], (ushort)length);
            span[3] = Code;
            span[4] = DialogueSubCode;
            BinaryPrimitives.WriteUInt16BigEndian(span[5..], id);
            span[7] = canDuel ? (byte)1 : (byte)0;
            span[8] = (byte)rival.Kind;
            span[9] = isMounted ? (byte)1 : (byte)0;
            var offset = headerLength;
            foreach (var bytes in new[] { titleBytes, textBytes, reasonBytes })
            {
                bytes.CopyTo(span[offset..]);
                offset += bytes.Length + 1;
            }

            return length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowSpectreBagAsync(SpectreKind kind, int money, IReadOnlyList<Item> items)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var serializer = this._player.ItemSerializer;
        var count = Math.Min(items.Count, byte.MaxValue);
        var length = BagHeaderLength + (count * BagItemLength);

        int Write()
        {
            var span = connection.Output.GetSpan(length)[..length];
            span.Clear();
            span[0] = 0xC2;
            BinaryPrimitives.WriteUInt16BigEndian(span[1..], (ushort)length);
            span[3] = Code;
            span[4] = BagSubCode;
            span[5] = (byte)kind;
            BinaryPrimitives.WriteInt32LittleEndian(span[6..], money);
            span[10] = (byte)count;
            var itemData = new byte[Math.Max(serializer.NeededSpace, ItemDataLength)];
            for (var i = 0; i < count; i++)
            {
                var itemSpan = span.Slice(BagHeaderLength + (i * BagItemLength), BagItemLength);
                Array.Clear(itemData);
                serializer.SerializeItem(itemData, items[i]);
                itemSpan[0] = items[i].ItemSlot;
                itemData.AsSpan(0, ItemDataLength).CopyTo(itemSpan[1..]);
            }

            return length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowSpectreHelperAsync(SpectreKind kind, byte clientClass, SpectreHelperConfiguration configuration, IReadOnlyList<ushort> skills)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var count = Math.Min(skills.Count, MaximumHelperSkills);
        var length = HelperHeaderLength + (count * HelperSkillLength);

        int Write()
        {
            var span = connection.Output.GetSpan(length)[..length];
            span.Clear();
            span[0] = 0xC2;
            BinaryPrimitives.WriteUInt16BigEndian(span[1..], (ushort)length);
            span[3] = Code;
            span[4] = HelperSubCode;
            span[5] = (byte)kind;
            span[6] = clientClass;
            configuration.Write(span.Slice(7, SpectreHelperConfiguration.DataLength));
            span[HelperHeaderLength - 1] = (byte)count;
            for (var i = 0; i < count; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(span[(HelperHeaderLength + (i * HelperSkillLength))..], skills[i]);
            }

            return length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowSpectreReleaseAsync(SpectreKind kind, SpectreReleaseTarget? target, string targetMapName, bool withMaps, IReadOnlyList<SpectreReleaseMap> maps)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var count = Math.Min(maps.Count, byte.MaxValue);
        var length = ReleaseHeaderLength + (count * ReleaseMapLength);

        int Write()
        {
            var span = connection.Output.GetSpan(length)[..length];
            span.Clear();
            span[0] = 0xC2;
            BinaryPrimitives.WriteUInt16BigEndian(span[1..], (ushort)length);
            span[3] = Code;
            span[4] = ReleaseSubCode;
            span[5] = (byte)kind;
            if (target is not null)
            {
                span[6] = 1;
                span[7] = (byte)target.Map.Number;
                span[8] = target.Position.X;
                span[9] = target.Position.Y;
                WriteText(span.Slice(10, MapNameLength), targetMapName);
            }

            span[10 + MapNameLength] = withMaps ? (byte)1 : (byte)0;
            span[11 + MapNameLength] = (byte)count;
            for (var i = 0; i < count; i++)
            {
                var mapSpan = span.Slice(ReleaseHeaderLength + (i * ReleaseMapLength), ReleaseMapLength);
                mapSpan[0] = maps[i].Number;
                WriteText(mapSpan[1..], maps[i].Name);
            }

            return length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowSpectreSpotsAsync(byte mapNumber, IReadOnlyList<SpectreReleaseSpot> spots)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var count = Math.Min(spots.Count, byte.MaxValue);
        var length = SpotsHeaderLength + (count * SpotLength);

        int Write()
        {
            var span = connection.Output.GetSpan(length)[..length];
            span.Clear();
            span[0] = 0xC2;
            BinaryPrimitives.WriteUInt16BigEndian(span[1..], (ushort)length);
            span[3] = Code;
            span[4] = SpotsSubCode;
            span[5] = mapNumber;
            span[6] = (byte)count;
            for (var i = 0; i < count; i++)
            {
                var spotSpan = span.Slice(SpotsHeaderLength + (i * SpotLength), SpotLength);
                spotSpan[0] = spots[i].X;
                spotSpan[1] = spots[i].Y;
                spotSpan[2] = spots[i].IsHotspot ? (byte)1 : (byte)0;
                WriteText(spotSpan[3..], spots[i].MonsterName);
            }

            return length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    private static void WriteEntry(Span<byte> span, SpectrePanelEntry entry, IItemSerializer serializer, byte[] itemData)
    {
        span[0] = (byte)entry.Kind;
        span[1] = entry.Summoned ? (byte)1 : (byte)0;
        WriteText(span.Slice(2, NameLength), entry.Name);
        BinaryPrimitives.WriteUInt16LittleEndian(span[13..], (ushort)Math.Clamp(entry.Level, 0, ushort.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(span[15..], (ushort)Math.Clamp(entry.Resets, 0, ushort.MaxValue));
        BinaryPrimitives.WriteInt32LittleEndian(span[17..], entry.LevelUpPoints);
        for (var i = 0; i < StatCount; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(span[(StatsOffset + (i * 4))..], i < entry.Stats.Count ? entry.Stats[i] : 0);
            span[PercentagesOffset + i] = i < entry.Percentages.Count ? entry.Percentages[i] : (byte)0;
        }

        span[VictoriesOffset] = (byte)Math.Clamp(entry.Victories, 0, byte.MaxValue);
        span[ReleaseOffset] = entry.Release;

        for (var slot = 0; slot < SpectrePanelEntry.EquipmentSlots; slot++)
        {
            if (entry.Equipment[slot] is not { Definition: { } definition } item)
            {
                continue;
            }

            var slotSpan = span.Slice(EntryHeaderLength + (slot * SlotLength), SlotLength);
            Array.Clear(itemData);
            serializer.SerializeItem(itemData, item);
            slotSpan[0] = 1;
            BinaryPrimitives.WriteUInt16LittleEndian(slotSpan[1..], (ushort)((definition.Group * 512) + definition.Number));
            slotSpan[3] = item.Level;
            slotSpan[4] = (byte)(itemData[3] & 0x3F);
            slotSpan[5] = itemData[4];
            itemData.AsSpan(0, ItemDataLength).CopyTo(slotSpan[6..]);
            WriteText(slotSpan.Slice(6 + ItemDataLength, DescriptionLength), entry.Descriptions[slot]);
        }
    }

    private static void WriteText(Span<byte> target, string text)
    {
        // The last byte stays 0, so that the text always ends.
        Encoding.Latin1.GetBytes(text.AsSpan(0, Math.Min(text.Length, target.Length - 1)), target);
    }
}
