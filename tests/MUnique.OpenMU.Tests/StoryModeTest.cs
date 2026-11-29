// <copyright file="StoryModeTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic.Spectres;
using MUnique.OpenMU.Pathfinding;
using System.Text;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.SkillQuests;
using MUnique.OpenMU.GameLogic.Story;
using MUnique.OpenMU.GameServer.RemoteView.World;

/// <summary>
/// Tests the story mode: <see cref="StoryScript"/>, <see cref="StoryModeFeaturePlugIn"/> and the packet of the scenes.
/// </summary>
[TestFixture]
public class StoryModeTest
{
    private const short DeviasNumber = 2;
    private const short DungeonNumber = 1;
    private const short LostTowerNumber = 4;
    private const short AtlansNumber = 7;
    private const short NoriaNumber = 3;

    /// <summary>
    /// Tests that every page of every step fits into the dialogue box of the client and into Latin-1.
    /// </summary>
    [Test]
    public void PagesFitIntoTheDialogueBox()
    {
        var latin1 = Encoding.GetEncoding("ISO-8859-1", EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        Assert.That(StoryScript.Steps.Select(s => s.Number), Is.EqualTo(Enumerable.Range(1, StoryScript.Steps.Count)));
        foreach (var step in StoryScript.Steps)
        {
            foreach (var family in Enum.GetValues<StoryClassFamily>())
            {
                foreach (var hasClassChange in new[] { true, false })
                {
                    var context = new StoryTextContext("Abcdefghij", family, hasClassChange, "Wandering Merchant Zyro", "Lorencia");
                    var texts = step.Text(context).Append(step.LockedText);
                    if (step.ProgressText is { } progress)
                    {
                        texts = texts.Append(progress);
                    }

                    if (step.TurnInText is { } turnIn)
                    {
                        texts = texts.Concat(turnIn(context));
                    }

                    var pages = StoryScript.Paginate(texts);
                    Assert.That(pages, Is.Not.Empty);
                    foreach (var page in pages)
                    {
                        Assert.That(page.Length, Is.LessThanOrEqualTo(StoryScript.MaximumPageLength), $"step {step.Number}: {page}");
                        Assert.DoesNotThrow(() => latin1.GetBytes(page), $"step {step.Number}: {page}");
                    }
                }
            }

            if (step.Reward is { } reward)
            {
                Assert.That(reward.All(c => c < 128), Is.True, "the messages of the chat have no accents: " + reward);
            }
        }
    }

    /// <summary>
    /// Tests that a long paragraph continues on the next page, after the end of a sentence.
    /// </summary>
    [Test]
    public void LongParagraphIsSplitAtSentence()
    {
        var sentence = new string('a', 250) + ".";
        var pages = StoryScript.Paginate([$"{sentence} {sentence} {sentence}"]);
        Assert.That(pages, Has.Count.EqualTo(3));
        Assert.That(pages.All(p => p == sentence), Is.True);
    }

    /// <summary>
    /// Tests the packet of a scene.
    /// </summary>
    [Test]
    public void ScenePacket()
    {
        var scene = new StoryScene("Lumen", ["Hola.", "Adiós."], [new(StoryButton.DuelId, "Duelo"), new(StoryButton.CloseId, "Luego")], "Nota");
        var packet = StorySceneViewPlugIn.Serialize(0x1234, scene);
        var expected = new byte[] { 0xC2, 0, 0, 0xFF, 0x30, 0x12, 0x34, 2, 2 }
            .Concat(Encoding.Latin1.GetBytes("Lumen\0Nota\0Hola.\0Adiós.\0"))
            .Concat(new byte[] { 2 }).Concat(Encoding.Latin1.GetBytes("Duelo\0"))
            .Concat(new byte[] { 0 }).Concat(Encoding.Latin1.GetBytes("Luego\0"))
            .ToArray();
        expected[1] = (byte)(expected.Length >> 8);
        expected[2] = (byte)expected.Length;
        Assert.That(packet, Is.EqualTo(expected));
    }

    /// <summary>
    /// Tests the packet of a memory, and that the script of the first memory fits into it.
    /// </summary>
    [Test]
    public void MemoryPacket()
    {
        var memory = new StoryMemory(
            "Titulo",
            new Point(10, 20),
            new StoryMemoryCamera(new Point(11, 21), 165, -60, 48.5f, 1000),
            [
                new StoryMemoryActor("A", "Rey A", SpectreKind.Lord, 0, [], new Point(1, 1), new Point(1, 2)),
                new StoryMemoryActor("B", "Mago B", SpectreKind.Mage, 0, [], new Point(2, 1), new Point(1, 2), EntersAtLine: 1),
            ],
            [new(0, "Hola."), new(1, "Adiós.")],
            "Volver",
            "a.wav");
        var packet = StorySceneViewPlugIn.SerializeMemory(memory);
        var expected = new byte[] { 0xC2, 0, 0, 0xFF, 0x31, 11, 21, 165, 0, 0xC4, 0xFF, 0xE5, 0x01, 0xE8, 0x03, 2 }
            .Concat(Encoding.Latin1.GetBytes("a.wav\0Volver\0"))
            .Concat(new byte[] { 0 }).Concat(Encoding.Latin1.GetBytes("Rey A\0Hola.\0"))
            .Concat(new byte[] { 1 }).Concat(Encoding.Latin1.GetBytes("Mago B\0Adiós.\0"))
            .ToArray();
        expected[1] = (byte)(expected.Length >> 8);
        expected[2] = (byte)expected.Length;
        Assert.That(packet, Is.EqualTo(expected));

        foreach (var script in new[] { StoryMemory.Sacrifice, StoryMemory.Wedding, StoryMemory.Seal, StoryMemory.Bride, StoryMemory.LastStand, StoryMemory.ThousandYears })
        {
            Assert.That(script.Lines, Has.Count.LessThanOrEqualTo(40));
            Assert.That(script.Lines.All(l => l.Actor >= 0 && l.Actor < script.Actors.Count && l.Text.Length <= StoryScript.MaximumPageLength), Is.True);
            Assert.That(script.Lines.All(l => l.Text.All(c => c <= 0xFF)), Is.True, "Latin-1");
            Assert.That(script.Actors.All(a => a.Name.Length <= 10 && a.Title.Length <= 30), Is.True);
            Assert.That(script.Actors.Count(a => a.IsCharacter), Is.LessThanOrEqualTo(7), "characters per owner");
            Assert.That((script.Cues ?? []).All(c => c.Actor >= 0 && c.Actor < script.Actors.Count && c.Line >= Math.Max(script.Actors[c.Actor].EntersAtLine, 0) && c.Line < script.Lines.Count), Is.True);

            // Nobody talks or acts before it entered the stage.
            for (var i = 0; i < script.Lines.Count; i++)
            {
                Assert.That(script.Actors[script.Lines[i].Actor].EntersAtLine, Is.LessThanOrEqualTo(i));
            }

            Assert.That((script.Cues ?? []).All(c => script.Actors[c.Actor].EntersAtLine <= c.Line), Is.True);
        }
    }

    /// <summary>
    /// Tests that the lines which change the sound and the lines with cues are in the packet of a memory.
    /// </summary>
    [Test]
    public void MemoryPacketWithSoundsAndCues()
    {
        var memory = new StoryMemory(
            "T",
            new Point(10, 20),
            new StoryMemoryCamera(new Point(11, 21), 165, -60, 48.5f, 1000),
            [new StoryMemoryActor("A", "A", SpectreKind.Lord, 0, [], new Point(1, 1), new Point(1, 2))],
            [new(0, "1"), new(0, "2", "b.wav", LoopsSound: false), new(0, "3")],
            "V",
            "a.wav",
            [new(2, 0, StoryMemoryCueKind.StandUp)]);
        var packet = StorySceneViewPlugIn.SerializeMemory(memory);
        var expected = new byte[] { 0xC2, 0, 0, 0xFF, 0x31, 11, 21, 165, 0, 0xC4, 0xFF, 0xE5, 0x01, 0xE8, 0x03, 3 }
            .Concat(Encoding.Latin1.GetBytes("a.wav\0V\0"))
            .Concat(new byte[] { 0 }).Concat(Encoding.Latin1.GetBytes("A\01\0"))
            .Concat(new byte[] { 0 }).Concat(Encoding.Latin1.GetBytes("A\02\0"))
            .Concat(new byte[] { 1 }).Concat(Encoding.Latin1.GetBytes("A\03\0"))
            .Concat(new byte[] { 1, 1, 0 }).Concat(Encoding.Latin1.GetBytes("b.wav\0"))
            .ToArray();
        expected[1] = (byte)(expected.Length >> 8);
        expected[2] = (byte)expected.Length;
        Assert.That(packet, Is.EqualTo(expected));
    }

    /// <summary>
    /// Tests that the maps open step by step.
    /// </summary>
    [Test]
    public async ValueTask MapsOpenStepByStepAsync()
    {
        var (story, player) = await CreateAsync().ConfigureAwait(false);

        Assert.That(story.GetMapLock(player, NoriaNumber), Is.Null);
        Assert.That(story.GetMapLock(player, DeviasNumber)?.Number, Is.EqualTo(StoryScript.Devias));
        Assert.That(story.GetMapLock(player, DungeonNumber)?.Number, Is.EqualTo(StoryScript.Dungeon));
        Assert.That(story.GetMapLock(player, LostTowerNumber)?.Number, Is.EqualTo(StoryScript.SchoolOfLight));
        Assert.That(story.GetMapLock(player, AtlansNumber)?.Number, Is.EqualTo(StoryScript.OldWorld));

        Assert.That(StoryProgress.SetFinishedStep(player, StoryScript.Devias), Is.True);
        Assert.That(story.GetMapLock(player, DeviasNumber), Is.Null);
        Assert.That(story.GetMapLock(player, DungeonNumber), Is.Not.Null);

        StoryProgress.SetFinishedStep(player, StoryScript.SchoolOfLight);
        Assert.That(story.GetMapLock(player, LostTowerNumber), Is.Null);
        Assert.That(story.GetMapLock(player, AtlansNumber), Is.Not.Null);

        StoryProgress.SetFinishedStep(player, StoryScript.OldWorld);
        Assert.That(story.GetMapLock(player, AtlansNumber), Is.Null);
        Assert.That(story.GetMapLock(player, StoryMemory.KalimaMapNumbers[0]), Is.Null);
        Assert.That(story.GetNextStep(player)?.Number, Is.EqualTo(StoryScript.FirstMemory));

        StoryProgress.SetFinishedStep(player, StoryScript.Steps.Count);
        Assert.That(story.GetNextStep(player), Is.Null);
    }

    /// <summary>
    /// Tests that game masters and a disabled lock let everyone in.
    /// </summary>
    [Test]
    public async ValueTask GameMastersAndDisabledLockAsync()
    {
        var (story, player) = await CreateAsync().ConfigureAwait(false);
        player.SelectedCharacter!.CharacterStatus = CharacterStatus.GameMaster;
        Assert.That(story.GetMapLock(player, DeviasNumber), Is.Null);

        player.SelectedCharacter!.CharacterStatus = CharacterStatus.Normal;
        Assert.That(story.GetMapLock(player, DeviasNumber), Is.Not.Null);
        story.Configuration!.LockMaps = false;
        Assert.That(story.GetMapLock(player, DeviasNumber), Is.Null);
    }

    /// <summary>
    /// Tests the requirements of the steps: resets and the dungeon of Devias.
    /// </summary>
    [Test]
    public async ValueTask RequirementsAsync()
    {
        var (story, player) = await CreateAsync().ConfigureAwait(false);
        Assert.That(story.GetNextStep(player)?.Number, Is.EqualTo(StoryScript.Awakening));
        Assert.That(story.GetMissingRequirement(player, story.GetNextStep(player)!), Is.Null);

        StoryProgress.SetFinishedStep(player, StoryScript.Awakening);
        var duel = story.GetNextStep(player)!;
        Assert.That(duel.Kind, Is.EqualTo(StoryStepKind.Duel));
        player.Attributes![Stats.Resets] = 1;
        Assert.That(story.GetMissingRequirement(player, duel), Is.Not.Null);
        player.Attributes[Stats.Resets] = 2;
        Assert.That(story.GetMissingRequirement(player, duel), Is.Null);

        StoryProgress.SetFinishedStep(player, StoryScript.Devias);
        var dungeon = story.GetNextStep(player)!;
        player.Attributes[Stats.Resets] = 5;
        Assert.That(story.GetMissingRequirement(player, dungeon), Does.Contain("dungeon"));
        await story.OnDungeonFinishedAsync(player, 2).ConfigureAwait(false);
        Assert.That(StoryProgress.GetFlags(player.SelectedCharacter!).HasFlag(StoryFlags.DungeonFinished), Is.False, "another dungeon");
        await story.OnDungeonFinishedAsync(player, 1).ConfigureAwait(false);
        Assert.That(StoryProgress.GetFlags(player.SelectedCharacter!).HasFlag(StoryFlags.DungeonFinished), Is.True);
        Assert.That(story.GetMissingRequirement(player, dungeon), Is.Null);
        player.Attributes[Stats.Resets] = 4;
        Assert.That(story.GetMissingRequirement(player, dungeon), Does.Contain("5 resets"));
    }

    /// <summary>
    /// Tests the marks above the actors and the lines of the tracker.
    /// </summary>
    [Test]
    public async ValueTask MarksAndTrackerAsync()
    {
        var (story, player) = await CreateAsync().ConfigureAwait(false);
        var lumen = CreateNpc(StoryModeFeaturePlugIn.LumenNumber, "Lumen the Barmaid");
        var stranger = CreateNpc(479, StoryScript.StrangerName);
        var titus = CreateNpc(479, "Doorkeeper Titus");
        var sebina = CreateNpc(StoryModeFeaturePlugIn.SebinaNumber, "Sebina the Priestess");
        Assert.That(StoryModeFeaturePlugIn.GetActor(titus), Is.Null);

        Assert.That(story.GetMark(player, lumen), Is.EqualTo(SkillQuestMark.Available));
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.None));
        var lines = new List<SkillQuestLine>();
        story.AddTrackerLines(player, lines);
        Assert.That(lines.Select(l => l.Text), Is.EqualTo(new[] { "Historia: El despertar", "  Hablá con Lumen (Lorencia)" }));

        StoryProgress.SetFinishedStep(player, StoryScript.Awakening);
        Assert.That(story.GetMark(player, lumen), Is.EqualTo(SkillQuestMark.None));
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.Locked));
        lines.Clear();
        story.AddTrackerLines(player, lines);
        Assert.That(lines[1].Text, Is.EqualTo("  Necesitás 2 resets"));

        player.Attributes![Stats.Resets] = 20;
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.Available));
        StoryProgress.SetFinishedStep(player, StoryScript.StrangerDuel);
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.Ready), "after the duel");

        StoryProgress.SetFinishedStep(player, StoryScript.OldPacts);
        Assert.That(story.GetMark(player, sebina), Is.EqualTo(SkillQuestMark.Available));
        lines.Clear();
        story.AddTrackerLines(player, lines);
        Assert.That(lines[1].Text, Is.EqualTo("  Hablá con Sebina (Devias)"));

        StoryProgress.SetFinishedStep(player, StoryScript.OldWorld);
        lines.Clear();
        story.AddTrackerLines(player, lines);
        Assert.That(lines.Select(l => l.Text), Is.EqualTo(new[] { "Historia: Recuerdos de Kalima I", "  Hablá con la Vidente (entrada de Kalima 1)" }));

        StoryProgress.SetFinishedStep(player, StoryScript.Steps.Count);
        lines.Clear();
        story.AddTrackerLines(player, lines);
        Assert.That(lines, Is.Empty);
    }

    /// <summary>
    /// Tests that Sebina starts the class change only after her scene, and the skill quests wait for Lumen.
    /// </summary>
    [Test]
    public async ValueTask QuestsWaitForTheStoryAsync()
    {
        var (story, player) = await CreateAsync().ConfigureAwait(false);
        var classChange = new Mock<DataModel.Configuration.Quests.QuestDefinition>();
        classChange.SetupAllProperties();
        classChange.Object.QuestGiver = CreateNpc(StoryModeFeaturePlugIn.SebinaNumber, "Sebina the Priestess");

        Assert.That(story.BlocksSkillQuests(player, false), Is.True);
        Assert.That(story.BlocksSkillQuests(player, true), Is.False, "a character from before the story mode");
        Assert.That(story.GetQuestBlock(player, classChange.Object), Is.Not.Null);

        StoryProgress.SetFinishedStep(player, StoryScript.OldPacts);
        Assert.That(story.BlocksSkillQuests(player, false), Is.False);
        Assert.That(story.GetQuestBlock(player, classChange.Object), Is.Not.Null);

        StoryProgress.SetFinishedStep(player, StoryScript.SchoolOfLight);
        Assert.That(story.GetQuestBlock(player, classChange.Object), Is.Null);
    }

    /// <summary>
    /// Tests that the stranger never tells that Kundun was Mephis, so that the players think of two different persons,
    /// until the memory of the first seal shows it.
    /// </summary>
    [Test]
    public void StrangerKeepsTheSecret()
    {
        var context = new StoryTextContext("Tester", StoryClassFamily.Knight, true, "Hanzo", "Lorencia");
        var texts = StoryScript.Steps
            .Where(step => step.Actor == StoryActor.Stranger && step.Number < StoryScript.ThirdMemory)
            .SelectMany(step => step.Text(context).Append(step.LockedText).Append(step.ProgressText ?? string.Empty).Concat(step.TurnInText?.Invoke(context) ?? []))
            .ToList();
        Assert.That(texts, Has.None.Contains("Mephis"));
        Assert.That(texts, Has.None.Contains("Lemuria"));
        Assert.That(texts, Has.Some.Contains("Kundun"));
        Assert.That(StoryScript.Steps.Single(step => step.Number == StoryScript.Dungeon).Text(context), Has.Some.Contains("Artorias"));
    }

    /// <summary>
    /// Tests a mission: it counts only after it was accepted, the mark and the tracker follow it, and finishing the step
    /// forgets it.
    /// </summary>
    [Test]
    public async ValueTask MissionAsync()
    {
        var (story, player) = await CreateAsync().ConfigureAwait(false);
        var character = player.SelectedCharacter!;
        var stranger = CreateNpc(479, StoryScript.StrangerName);
        player.Attributes![Stats.Resets] = 60;
        StoryProgress.SetFinishedStep(player, StoryScript.Ring);
        var devotees = story.GetNextStep(player)!;
        Assert.That(devotees.Kind, Is.EqualTo(StoryStepKind.Errand));
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.Available));

        await story.OnDungeonFinishedAsync(player, 2).ConfigureAwait(false);
        Assert.That(StoryProgress.GetMissionCount(character), Is.EqualTo(0), "not accepted yet");

        Assert.That(StoryProgress.AcceptMission(player), Is.True);
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.InProgress));
        var lines = new List<SkillQuestLine>();
        story.AddTrackerLines(player, lines);
        Assert.That(lines.Select(l => l.Text), Is.EqualTo(new[] { "Historia: Los devotos", "  Carta sin firma: 0/1", "  Completá la dungeon de Tarkan" }));

        await story.OnDungeonFinishedAsync(player, 3).ConfigureAwait(false);
        Assert.That(StoryProgress.GetMissionCount(character), Is.EqualTo(0), "another dungeon");
        await story.OnDungeonFinishedAsync(player, 2).ConfigureAwait(false);
        await story.OnDungeonFinishedAsync(player, 2).ConfigureAwait(false);
        Assert.That(StoryProgress.GetMissionCount(character), Is.EqualTo(1), "it stops at the count of the objective");
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.Ready));
        lines.Clear();
        story.AddTrackerLines(player, lines);
        Assert.That(lines[^1].Text, Is.EqualTo("  Volvé con Artorias (Lorencia)"));

        StoryProgress.SetFinishedStep(player, StoryScript.Devotees);
        Assert.That(StoryProgress.GetFlags(character).HasFlag(StoryFlags.MissionAccepted), Is.False);
        Assert.That(StoryProgress.GetMissionCount(character), Is.EqualTo(0));
        Assert.That(story.GetNextStep(player)?.Number, Is.EqualTo(StoryScript.ThirdMemory));
    }

    /// <summary>
    /// Tests a mission which the player brings to another actor: Rhea only takes part when it's her turn.
    /// </summary>
    [Test]
    public async ValueTask MissionToAnotherActorAsync()
    {
        var (story, player) = await CreateAsync().ConfigureAwait(false);
        var stranger = CreateNpc(479, StoryScript.StrangerName);
        var rhea = CreateNpc(StoryModeFeaturePlugIn.RheaNumber, "Rhea");
        player.Attributes![Stats.Resets] = 75;
        StoryProgress.SetFinishedStep(player, StoryScript.ThirdMemory);
        Assert.That(story.GetNextStep(player)?.Number, Is.EqualTo(StoryScript.RunedilSpell));
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.Available));
        Assert.That(story.GetMark(player, rhea), Is.EqualTo(SkillQuestMark.None));

        StoryProgress.AcceptMission(player);
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.None));
        Assert.That(story.GetMark(player, rhea), Is.EqualTo(SkillQuestMark.Ready));
        var lines = new List<SkillQuestLine>();
        story.AddTrackerLines(player, lines);
        Assert.That(lines.Select(l => l.Text), Is.EqualTo(new[] { "Historia: El hechizo de Runedil", "  Llevaselo a Rhea (Elbeland)" }));

        StoryProgress.SetFinishedStep(player, StoryScript.RunedilSpell);
        Assert.That(story.GetMark(player, rhea), Is.EqualTo(SkillQuestMark.None));
    }

    /// <summary>
    /// Tests a mission with a duel after the objective: the duel won counts one above the objective.
    /// </summary>
    [Test]
    public async ValueTask MissionWithDuelAsync()
    {
        var (story, player) = await CreateAsync().ConfigureAwait(false);
        var stranger = CreateNpc(479, StoryScript.StrangerName);
        player.Attributes![Stats.Resets] = 90;
        StoryProgress.SetFinishedStep(player, StoryScript.RunedilSpell);
        var step = story.GetNextStep(player)!;
        Assert.That(step is { Number: StoryScript.SonOfGaion, DuelAfterTurnIn: true }, Is.True);
        StoryProgress.AcceptMission(player);
        StoryProgress.SetMissionCount(player, 299);
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.InProgress));
        StoryProgress.SetMissionCount(player, 300);
        Assert.That(story.GetMark(player, stranger), Is.EqualTo(SkillQuestMark.Ready));
        var lines = new List<SkillQuestLine>();
        story.AddTrackerLines(player, lines);
        Assert.That(lines[^1].Text, Is.EqualTo("  Batite a duelo con Artorias (Lorencia)"));

        StoryProgress.SetMissionCount(player, 301);
        lines.Clear();
        story.AddTrackerLines(player, lines);
        Assert.That(lines[^1].Text, Is.EqualTo("  Volvé con Artorias (Lorencia)"));
    }

    /// <summary>
    /// Tests that the count of a mission doesn't touch the flags, and the other way around.
    /// </summary>
    [Test]
    public async ValueTask MissionCountKeepsTheFlagsAsync()
    {
        var (_, player) = await CreateAsync().ConfigureAwait(false);
        var character = player.SelectedCharacter!;
        StoryProgress.AddFlag(player, StoryFlags.DungeonFinished);
        StoryProgress.AcceptMission(player);
        StoryProgress.SetMissionCount(player, 300);
        StoryProgress.AddFlag(player, StoryFlags.SecondPartOrder);
        Assert.That(StoryProgress.GetMissionCount(character), Is.EqualTo(300));
        Assert.That(StoryProgress.GetFlags(character), Is.EqualTo(StoryFlags.DungeonFinished | StoryFlags.MissionAccepted | StoryFlags.SecondPartOrder));
    }

    /// <summary>
    /// Tests that a character which saw the memory of the first seal when it was step 10 skips the missions which are
    /// before it now.
    /// </summary>
    [Test]
    public async ValueTask OldProgressOfTheFirstSealAsync()
    {
        var (story, player) = await CreateAsync().ConfigureAwait(false);
        var character = player.SelectedCharacter!;
        StoryProgress.SetFinishedStep(player, StoryScript.SecondMemory);
        var progress = character.Attributes.First(a => a.Definition!.Id == Stats.StoryProgress.Id);
        progress.Value = 10;
        StoryProgress.SetFlags(player, StoryFlags.DungeonFinished);
        Assert.That(StoryProgress.GetFinishedStep(character), Is.EqualTo(StoryScript.ThirdMemory));

        StoryProgress.SetFinishedStep(player, StoryScript.SunkenKingdom);
        Assert.That(StoryProgress.GetFinishedStep(character), Is.EqualTo(StoryScript.SunkenKingdom), "a new progress");
        Assert.That(story.GetNextStep(player)?.Number, Is.EqualTo(StoryScript.Ring));
    }

    /// <summary>
    /// Tests that nothing hurts a player who listens to a scene.
    /// </summary>
    [Test]
    public async ValueTask ProtectedDuringTheSceneAsync()
    {
        var (_, player) = await CreateAsync().ConfigureAwait(false);
        var attacker = new Mock<IAttacker>();
        player.Attributes![Stats.CurrentHealth] = Math.Max(player.Attributes[Stats.MaximumHealth], 1);
        var health = player.Attributes[Stats.CurrentHealth];
        Assert.That(health, Is.GreaterThanOrEqualTo(1));

        player.InvulnerableUntilUtc = DateTime.UtcNow.AddMinutes(1);
        Assert.That(player.IsInvulnerable, Is.True);
        await player.ApplyPoisonDamageAsync(attacker.Object, 1).ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(health));

        player.InvulnerableUntilUtc = default;
        await player.ApplyPoisonDamageAsync(attacker.Object, 1).ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(health - 1));
    }

    private static MonsterDefinition CreateNpc(short number, string designation)
    {
        var npc = new Mock<MonsterDefinition>();
        npc.SetupAllProperties();
        npc.Object.Number = number;
        npc.Object.Designation = designation;
        npc.Object.ObjectKind = NpcObjectKind.PassiveNpc;
        return npc.Object;
    }

    private static async ValueTask<(StoryModeFeaturePlugIn Story, Player Player)> CreateAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        foreach (var attribute in new[] { Stats.StoryProgress, Stats.StoryFlags })
        {
            gameContext.Configuration.Attributes.Add(new Persistence.BasicModel.AttributeDefinition(attribute.Id, attribute.Designation, attribute.Description));
        }
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        return (new StoryModeFeaturePlugIn { Configuration = new StoryConfiguration() }, player);
    }
}
