// <copyright file="StorySceneViewPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.World;

using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Story;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The implementation of the <see cref="IStorySceneViewPlugIn"/> for cinematicas.dll in the RebuildMu season 6 client.
/// </summary>
/// <remarks>
/// The packet isn't part of the original protocol, and the original client ignores it. It uses the code 0xFF of the
/// RebuildMu interface:
/// <c>C2 [length, 2 bytes big endian] FF 30 [object id, 2 bytes big endian] [page count] [button count]
/// [title] [note] [pages] [buttons]</c>. The texts are Latin-1 and end with a zero; the note may be empty. A button is
/// <c>[id] [label]</c>. The client shows the pages one after another and the buttons on the last page. A button with
/// an id above 0 is answered with the chat command <c>/historia [id] [object id]</c>; the id 0 just closes the scene.
/// </remarks>
[PlugIn]
[Display(Name = "Story scene view (cinematicas.dll)", Description = "Sends the scenes of the story mode to cinematicas.dll of the RebuildMu client (packet C2 FF 30).")]
[Guid("5C1E8A34-7B2F-4D69-9E3A-8F4B2C6D1A75")]
public class StorySceneViewPlugIn : IStorySceneViewPlugIn
{
    /// <summary>
    /// The code of the packets of the RebuildMu interface.
    /// </summary>
    internal const byte Code = 0xFF;

    /// <summary>
    /// The sub code of the scene packet.
    /// </summary>
    internal const byte SceneSubCode = 0x30;

    /// <summary>
    /// The sub code of the packet of a memory.
    /// </summary>
    internal const byte MemorySubCode = 0x31;

    /// <summary>
    /// The sub code of the packet which makes the screen black before a memory.
    /// </summary>
    internal const byte CurtainSubCode = 0x32;

    /// <summary>
    /// The sub code of the packet which tells that an actor of a memory runs from now on.
    /// </summary>
    internal const byte RunSubCode = 0x33;

    /// <summary>
    /// The sub code of the packet which turns an actor into stone.
    /// </summary>
    internal const byte PetrifySubCode = 0x34;

    /// <summary>
    /// The sub code of the chain from a point to an actor.
    /// </summary>
    internal const byte PointChainSubCode = 0x35;

    /// <summary>
    /// The number of the skill "Spell of Restriction" of the Illusion Temple, whose chains of light the client shows.
    /// </summary>
    internal const short RestrictionSkillNumber = 211;

    private const int HeaderLength = 9;
    private const int MaximumTitleLength = 30;
    private const int MaximumNoteLength = 90;
    private const int MaximumPageLength = 600;
    private const int MaximumLabelLength = 24;
    private const int MaximumPages = 40;
    private const int MaximumButtons = 3;

    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="StorySceneViewPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public StorySceneViewPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc />
    public async ValueTask ShowSceneAsync(NonPlayerCharacter npc, StoryScene scene)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var data = Serialize(npc.GetId(this._player), scene);

        int Write()
        {
            var span = connection.Output.GetSpan(data.Length)[..data.Length];
            data.CopyTo(span);
            return data.Length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowCurtainAsync()
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        int Write()
        {
            var span = connection.Output.GetSpan(4)[..4];
            span[0] = 0xC1;
            span[1] = 4;
            span[2] = Code;
            span[3] = CurtainSubCode;
            return 4;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowActorRunsAsync(MUnique.OpenMU.GameLogic.IIdentifiable actor)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var id = actor.GetId(this._player);

        int Write()
        {
            var span = connection.Output.GetSpan(6)[..6];
            span[0] = 0xC1;
            span[1] = 6;
            span[2] = Code;
            span[3] = RunSubCode;
            BinaryPrimitives.WriteUInt16BigEndian(span[4..], id);
            return 6;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowChainsAsync(MUnique.OpenMU.GameLogic.IIdentifiable caster, MUnique.OpenMU.GameLogic.IIdentifiable target)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var casterId = caster.GetId(this._player);
        var targetId = target.GetId(this._player);

        int Write()
        {
            // C1 BF 02 (IllusionTempleSkillUsageResult): result, skill (big endian), caster and target (little endian).
            var span = connection.Output.GetSpan(11)[..11];
            span[0] = 0xC1;
            span[1] = 11;
            span[2] = 0xBF;
            span[3] = 0x02;
            span[4] = 1;
            BinaryPrimitives.WriteInt16BigEndian(span[5..], RestrictionSkillNumber);
            BinaryPrimitives.WriteUInt16LittleEndian(span[7..], casterId);
            BinaryPrimitives.WriteUInt16LittleEndian(span[9..], targetId);
            return 11;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowPointChainAsync(MUnique.OpenMU.GameLogic.IIdentifiable target, Point point)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var id = target.GetId(this._player);

        int Write()
        {
            // C1 08 FF 35 [object, big endian] [x] [y]: a chain from the corner x * 100, y * 100 to the object.
            var span = connection.Output.GetSpan(8)[..8];
            span[0] = 0xC1;
            span[1] = 8;
            span[2] = Code;
            span[3] = PointChainSubCode;
            BinaryPrimitives.WriteUInt16BigEndian(span[4..], id);
            span[6] = point.X;
            span[7] = point.Y;
            return 8;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowPetrifiedAsync(MUnique.OpenMU.GameLogic.IIdentifiable actor, float seconds)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var id = actor.GetId(this._player);
        var tenths = (ushort)Math.Clamp(Math.Round(seconds * 10), 0, ushort.MaxValue);

        int Write()
        {
            // C1 08 FF 34 [object, big endian] [tenths of a second until it's all stone, big endian]
            var span = connection.Output.GetSpan(8)[..8];
            span[0] = 0xC1;
            span[1] = 8;
            span[2] = Code;
            span[3] = PetrifySubCode;
            BinaryPrimitives.WriteUInt16BigEndian(span[4..], id);
            BinaryPrimitives.WriteUInt16BigEndian(span[6..], tenths);
            return 8;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ShowMemoryAsync(StoryMemory memory)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var data = SerializeMemory(memory);

        int Write()
        {
            var span = connection.Output.GetSpan(data.Length)[..data.Length];
            data.CopyTo(span);
            return data.Length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }

    /// <summary>
    /// Serializes a memory to the packet C2 FF 31.
    /// </summary>
    /// <param name="memory">The memory.</param>
    /// <returns>The packet.</returns>
    /// <remarks>
    /// After the header: the tile at which the camera looks (x, y), the height of its ground, the yaw, the tilt in tenths
    /// of a degree and the distance (four little endian shorts), the number of lines, and the texts (Latin-1, each ends
    /// with 0): the sound which replaces the music of the map (may be empty), the label of the last button and, for each line, a flag (1: the client tells the server when it shows
    /// the line, with <c>/historia linea</c>), the name of the actor and what it says. If lines change the sound, the
    /// number of them follows, and for each: the index of the line, 1 if the sound loops (0: it plays once), and the sound.
    /// </remarks>
    internal static byte[] SerializeMemory(StoryMemory memory)
    {
        const int memoryHeaderLength = 16;
        var sound = Encode(memory.Sound ?? string.Empty, MaximumNoteLength);
        var endLabel = Encode(memory.EndLabel, MaximumLabelLength);
        var lines = memory.Lines.Take(MaximumPages).Select((line, index) => (
            // The client also tells the last line, which finishes the step of the memory.
            Notify: index > 0 && (index == Math.Min(memory.Lines.Count, MaximumPages) - 1 || memory.Actors.Any(a => a.EntersAtLine == index) || (memory.Cues?.Any(c => c.Line == index) ?? false)),
            Title: Encode(memory.Actors[line.Actor].Title, MaximumTitleLength),
            Text: Encode(line.Text, MaximumPageLength))).ToList();
        var lineSounds = memory.Lines.Take(MaximumPages)
            .Select((line, index) => (Index: index, line.Sound, line.LoopsSound))
            .Where(l => l.Index > 0 && l.Sound is not null)
            .Select(l => (Index: (byte)l.Index, Loops: l.LoopsSound, Path: Encode(l.Sound!, MaximumNoteLength)))
            .ToList();
        var length = memoryHeaderLength + sound.Length + 1 + endLabel.Length + 1 + lines.Sum(l => 1 + l.Title.Length + 1 + l.Text.Length + 1)
            + (lineSounds.Count > 0 ? 1 + lineSounds.Sum(l => 2 + l.Path.Length + 1) : 0);
        var data = new byte[length];
        data[0] = 0xC2;
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(1), (ushort)length);
        data[3] = Code;
        data[4] = MemorySubCode;
        data[5] = memory.Camera.Target.X;
        data[6] = memory.Camera.Target.Y;
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(7), memory.Camera.Height);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(9), memory.Camera.Yaw);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(11), (short)Math.Round(memory.Camera.Tilt * 10));
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(13), memory.Camera.Distance);
        data[15] = (byte)lines.Count;
        var offset = memoryHeaderLength;
        sound.CopyTo(data, offset);
        offset += sound.Length + 1;
        endLabel.CopyTo(data, offset);
        offset += endLabel.Length + 1;
        foreach (var (notify, title, text) in lines)
        {
            data[offset++] = notify ? (byte)1 : (byte)0;
            title.CopyTo(data, offset);
            offset += title.Length + 1;
            text.CopyTo(data, offset);
            offset += text.Length + 1;
        }

        if (lineSounds.Count > 0)
        {
            // Older clients stop reading after the lines.
            data[offset++] = (byte)lineSounds.Count;
            foreach (var (index, loops, path) in lineSounds)
            {
                data[offset++] = index;
                data[offset++] = loops ? (byte)1 : (byte)0;
                path.CopyTo(data, offset);
                offset += path.Length + 1;
            }
        }

        return data;
    }

    /// <summary>
    /// Serializes the packet of a scene.
    /// </summary>
    /// <param name="objectId">The id of the NPC.</param>
    /// <param name="scene">The scene.</param>
    /// <returns>The packet.</returns>
    internal static byte[] Serialize(ushort objectId, StoryScene scene)
    {
        var title = Encode(scene.Title, MaximumTitleLength);
        var note = Encode(scene.Note ?? string.Empty, MaximumNoteLength);
        var pages = scene.Pages.Take(MaximumPages).Select(page => Encode(page, MaximumPageLength)).ToList();
        var buttons = scene.Buttons.Take(MaximumButtons).Select(button => (button.Id, Label: Encode(button.Label, MaximumLabelLength))).ToList();
        var length = HeaderLength + title.Length + 1 + note.Length + 1 + pages.Sum(p => p.Length + 1) + buttons.Sum(b => b.Label.Length + 2);
        var data = new byte[length];
        data[0] = 0xC2;
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(1), (ushort)length);
        data[3] = Code;
        data[4] = SceneSubCode;
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(5), objectId);
        data[7] = (byte)pages.Count;
        data[8] = (byte)buttons.Count;
        var offset = HeaderLength;
        foreach (var text in new[] { title, note }.Concat(pages))
        {
            text.CopyTo(data, offset);
            offset += text.Length + 1;
        }

        foreach (var (id, label) in buttons)
        {
            data[offset++] = id;
            label.CopyTo(data, offset);
            offset += label.Length + 1;
        }

        return data;
    }

    private static byte[] Encode(string text, int maximumLength)
    {
        return Encoding.Latin1.GetBytes(text.Length > maximumLength ? text[..maximumLength] : text);
    }
}
