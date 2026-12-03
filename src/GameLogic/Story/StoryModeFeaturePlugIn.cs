// <copyright file="StoryModeFeaturePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.PlayerActions.MiniGames;
using MUnique.OpenMU.GameLogic.MiniGames.Dungeon;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.SkillQuests;
using MUnique.OpenMU.GameLogic.Spectres;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The story mode of PeroniaMU: Lumen, the stranger and Sebina tell the story of the game in scenes, which open the
/// maps step by step (see <see cref="StoryScript"/>).
/// </summary>
/// <remarks>
/// It builds on two other features:
/// <list type="bullet">
///   <item>The marks above the NPCs and the tracker of the skill quests (<see cref="SkillQuestFeaturePlugIn"/>, quests.dll):
///         the actor of the next step gets a mark, and the tracker tells what to do next. A click on the mark starts the scene.</item>
///   <item>The first person scenes and the duels of the spectre hub (cinematicas.dll, <see cref="SpectreDuelContext"/>):
///         the actor talks in a scene, and the duel against the stranger is a <see cref="StoryDuel"/>.</item>
/// </list>
/// The progress of a character is the number of its last finished step (<see cref="StoryProgress"/>). The client answers
/// the buttons of a scene with the chat command <c>/historia</c> (see <see cref="StoryChatCommandPlugIn"/>).
/// </remarks>
[PlugIn]
[Display(Name = PlugInName, Description = PlugInDescription)]
[Guid("7E4B1D93-2C6A-4F58-B3E7-9A1C5D8F2B46")]
public class StoryModeFeaturePlugIn : IFeaturePlugIn, IWarpGateEnteringPlugIn, IAttackableGotKilledPlugIn, IAttackableGotHitPlugIn, IDisabledByDefault,
    IObjectAddedToMapPlugIn, IObjectRemovedFromMapPlugIn, ISupportCustomConfiguration<StoryConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <summary>
    /// The number of Lumen the Barmaid.
    /// </summary>
    public const short LumenNumber = 255;

    /// <summary>
    /// The number of Sebina the Priestess.
    /// </summary>
    public const short SebinaNumber = 235;

    /// <summary>
    /// The number of Rhea of Elbeland.
    /// </summary>
    public const short RheaNumber = 416;

    internal const string PlugInName = "Story mode";

    internal const string PlugInDescription = "Lumen, the stranger of Lorencia and Sebina tell the story of the game in first person scenes (cinematicas.dll), with a duel against the stranger. The steps open the maps: Devias, Dungeon, Lost Tower and then the rest. Needs the update 'Story Mode', the plugin 'Skill quests' (marks and tracker of quests.dll) and the spectre hub (duel).";

    private const short LorenciaNumber = 0;

    /// <summary>
    /// The equipment of the stranger, a magic gladiator like his father Gaion, until the second duel: the Storm Crow set
    /// (gladiators wear no helm) and a Lightning Sword.
    /// </summary>
    private static readonly (byte Group, short Number)[] StrangerEquipment = [(8, 15), (9, 15), (10, 15), (11, 15), (0, 14)];

    /// <summary>
    /// The equipment of Artorias from the second duel on (<see cref="StoryScript.SonOfGaion"/>): the Hurricane set and a Rune Blade.
    /// </summary>
    private static readonly (byte Group, short Number)[] ArtoriasEquipment = [(8, 23), (9, 23), (10, 23), (11, 23), (0, 31)];

    private static readonly TimeSpan TitleInterval = TimeSpan.FromSeconds(4);

    private static readonly TimeSpan BattleTryInterval = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The time after the last leader of a battle fell, until the players go back to the map.
    /// </summary>
    private static readonly TimeSpan BattleExitDelay = TimeSpan.FromSeconds(15);

    private static readonly ConditionalWeakTable<Player, ViewState> PlayerStates = new();

    private readonly StoryFoes _foes = new();

    /// <summary>
    /// Gets or sets the configuration.
    /// </summary>
    public StoryConfiguration? Configuration { get; set; }

    private StoryConfiguration CurrentConfiguration => this.Configuration ??= new StoryConfiguration();

    /// <summary>
    /// Gets the active story mode of a game.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The story mode, or <c>null</c> if it's not active or the game configuration lacks its data.</returns>
    public static StoryModeFeaturePlugIn? Get(IGameContext gameContext)
    {
        return gameContext.FeaturePlugIns.GetPlugIn<StoryModeFeaturePlugIn>() is { } feature
               && StoryProgress.IsAvailable(gameContext.Configuration)
            ? feature
            : null;
    }

    /// <summary>
    /// Gets the actor which an NPC plays.
    /// </summary>
    /// <param name="npc">The definition of the NPC.</param>
    /// <returns>The actor, or <c>null</c> if the NPC has no part in the story.</returns>
    public static StoryActor? GetActor(MonsterDefinition npc)
    {
        if (npc.ObjectKind == NpcObjectKind.Monster)
        {
            return null;
        }

        if (npc.Designation.ValueInNeutralLanguage == StoryScript.StrangerName)
        {
            return StoryActor.Stranger;
        }

        if (npc.Designation.ValueInNeutralLanguage == StoryMemory.SeerName)
        {
            return StoryActor.Seer;
        }

        return npc.Number switch
        {
            LumenNumber => StoryActor.Lumen,
            SebinaNumber => StoryActor.Sebina,
            RheaNumber => StoryActor.Rhea,
            _ => null,
        };
    }

    /// <summary>
    /// Gets the family of a character class.
    /// </summary>
    /// <param name="characterClass">The character class.</param>
    /// <returns>The family.</returns>
    public static StoryClassFamily GetFamily(CharacterClass? characterClass) => ((characterClass?.Number ?? 4) / 4) switch
    {
        0 => StoryClassFamily.Wizard,
        1 => StoryClassFamily.Knight,
        2 => StoryClassFamily.Elf,
        3 => StoryClassFamily.MagicGladiator,
        4 => StoryClassFamily.DarkLord,
        5 => StoryClassFamily.Summoner,
        _ => StoryClassFamily.RageFighter,
    };

    /// <inheritdoc />
    public object CreateDefaultConfig() => new StoryConfiguration();

    /// <inheritdoc />
    public async ValueTask AttackableGotKilledAsync(IAttackable killed, IAttacker? killer)
    {
        if (killed is not Monster { SummonedBy: null } monster
            || monster.CurrentMap is not { } map)
        {
            return;
        }

        var battleMap = this._foes.GetBattleOfLeader(monster);
        this._foes.OnKilled(monster);
        if (battleMap is not null)
        {
            await this.OnLeaderDownAsync(battleMap).ConfigureAwait(false);
            return;
        }

        var killingPlayer = killer switch
        {
            Player player => player,
            Monster { SummonedBy: { } owner } => owner,
            _ => null,
        };

        if (killingPlayer is null)
        {
            return;
        }

        // The killer and the members of its party on the same map.
        var players = killingPlayer.Party?.PartyList.OfType<Player>().Where(p => p.CurrentMap == killingPlayer.CurrentMap).ToList() ?? [];
        if (!players.Contains(killingPlayer))
        {
            players.Add(killingPlayer);
        }

        var designation = monster.Definition.Designation.ValueInNeutralLanguage;
        var mapNumber = (short)map.MapId;
        foreach (var player in players)
        {
            await this.AdvanceMissionAsync(
                player,
                o => o.Kind == StoryObjectiveKind.KillMonster
                     && (o.Target is null || o.Target == designation)
                     && (o.MapNumber < 0 || o.MapNumber == mapNumber)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    /// <remarks>A leader which falls before it dies (like Kundun, see <see cref="StoryFoe.FallsAtHealth"/>) leaves the battle and counts as killed.</remarks>
    public void AttackableGotHit(IAttackable attackable, IAttacker attacker, HitInfo hitInfo)
    {
        if (attackable is not Monster monster
            || !this._foes.TryFall(monster)
            || this._foes.GetBattleOfLeader(monster) is not { } battleMap)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                this._foes.OnKilled(monster);
                var name = monster.Definition.Number == StoryMemory.KundunLookNumber ? "Kundun" : monster.Definition.Designation.ValueInNeutralLanguage;
                foreach (var player in battleMap.GetPlayers())
                {
                    await player.ShowGoldenMessageAsync($"{name} cae de rodillas.").ConfigureAwait(false);
                }

                if (monster.CurrentMap is { } map)
                {
                    await map.RemoveAsync(monster).ConfigureAwait(false);
                }

                monster.Dispose();
                await this.OnLeaderDownAsync(battleMap).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        });
    }

    /// <inheritdoc />
    public ValueTask ObjectAddedToMapAsync(GameMap map, ILocateable addedObject)
    {
        if (addedObject is Player player)
        {
            this.SummonFoesIfNeeded(player);
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public async ValueTask ObjectRemovedFromMapAsync(GameMap map, ILocateable removedObject)
    {
        if (removedObject is Player player)
        {
            await this._foes.OnPlayerLeftAsync(player, map).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask WarpGateEnteringAsync(Player player, ExitGate targetGate, CancelEventArgs eventArgs)
    {
        if (eventArgs.Cancel
            || targetGate.Map is not { } map
            || this.GetMapLock(player, map.Number) is not { } step)
        {
            return;
        }

        eventArgs.Cancel = true;
        var mapName = map.Name.GetTranslation(player.Culture) ?? "ese mapa";
        await player.ShowBlueMessageAsync($"Todavia no conoces el camino a {mapName}. Segui la historia: {step.Chapter}.").ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the step which a player has to finish before it can enter a map.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="mapNumber">The number of the map.</param>
    /// <returns>The step which locks the map for the player; <c>null</c>, if the player can enter.</returns>
    public StoryStep? GetMapLock(Player player, short mapNumber)
    {
        var configuration = this.CurrentConfiguration;
        if (!configuration.LockMaps
            || !IsStoryPlayer(player)
            || player.SelectedCharacter is not { } character
            || (configuration.GameMastersIgnoreLocks && character.CharacterStatus >= CharacterStatus.GameMaster)
            || !StoryProgress.IsAvailable(player.GameContext.Configuration))
        {
            return null;
        }

        var unlockingStep = configuration.GetUnlockingStep(mapNumber);
        return unlockingStep > StoryProgress.GetFinishedStep(character) ? StoryScript.GetStep(unlockingStep) : null;
    }

    /// <summary>
    /// Gets why a quest can't be started yet because of the story.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="quest">The quest.</param>
    /// <returns>The message for the player; <c>null</c>, if the story doesn't block the quest.</returns>
    public string? GetQuestBlock(Player player, QuestDefinition quest)
    {
        if (!this.CurrentConfiguration.ClassChangeRequiresStory
            || quest.IsSkillQuest()
            || quest.QuestGiver?.Number != SebinaNumber
            || !IsStoryPlayer(player)
            || player.SelectedCharacter is not { } character
            || !StoryProgress.IsAvailable(player.GameContext.Configuration)
            || StoryProgress.GetFinishedStep(character) >= StoryScript.SchoolOfLight)
        {
            return null;
        }

        return "Sebina todavia no puede ponerte a prueba. Segui la historia.";
    }

    /// <summary>
    /// Determines whether the skill quests have to wait for the first step of the story.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="hasFinishedSkillQuest">If set to <c>true</c>, the character finished or started a skill quest before.</param>
    /// <returns><c>true</c>, if the player has to talk to Lumen first.</returns>
    public bool BlocksSkillQuests(Player player, bool hasFinishedSkillQuest)
    {
        return this.CurrentConfiguration.SkillQuestsRequireStory
               && !hasFinishedSkillQuest
               && IsStoryPlayer(player)
               && player.SelectedCharacter is { } character
               && StoryProgress.IsAvailable(player.GameContext.Configuration)
               && StoryProgress.GetFinishedStep(character) < StoryScript.Awakening;
    }

    /// <summary>
    /// Gets why a player can't start a skill quest yet because of the story: with the questline
    /// (<see cref="StoryConfiguration.InterleaveSkillQuests"/>), a story step before the tier of the quest isn't done yet;
    /// otherwise, the player didn't talk to Lumen yet (see <see cref="BlocksSkillQuests"/>).
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="tier">The number of the skill quest, which is its tier.</param>
    /// <param name="hasStartedSkillQuests">If set to <c>true</c>, the character finished or started a skill quest before.</param>
    /// <returns>The message for the quest window; <c>null</c>, if the story doesn't block the quest.</returns>
    public string? GetSkillQuestBlock(Player player, int tier, bool hasStartedSkillQuests)
    {
        if (!this.CurrentConfiguration.InterleaveSkillQuests)
        {
            return this.BlocksSkillQuests(player, hasStartedSkillQuests) ? "Primero hablá con Lumen en Lorencia." : null;
        }

        if (!IsStoryPlayer(player)
            || player.SelectedCharacter is not { } character
            || !StoryProgress.IsAvailable(player.GameContext.Configuration))
        {
            return null;
        }

        var entries = this.GetQuestline(player.GameContext);
        var index = Questline.IndexOf(entries, QuestlineEntryKind.SkillTier, tier);
        var first = Questline.GetFirstOpenEntry(entries, e => IsDone(player, e));
        if (index < 0 || first < 0 || first >= index || entries[first].Kind != QuestlineEntryKind.Story
            || StoryScript.GetStep(entries[first].Number) is not { } step)
        {
            // A skill tier before it is open: the skill quests tell that themselves.
            return null;
        }

        return $"Primero seguí la historia: hablá con {GetActorName(step.Actor, StoryProgress.GetFinishedStep(character), true)} ({GetActorPlace(step)}).";
    }

    /// <summary>
    /// Gets the questline: the steps of the story and the tiers of the skill quests in their order.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The entries of the questline.</returns>
    public IReadOnlyList<QuestlineEntry> GetQuestline(IGameContext gameContext)
    {
        var skills = gameContext.FeaturePlugIns.GetPlugIn<SkillQuestFeaturePlugIn>();
        return Questline.Get(gameContext.Configuration, this.CurrentConfiguration, skills is null ? null : skills.Configuration ?? new SkillQuestConfiguration());
    }

    /// <summary>
    /// Gets the current mission of a player in the questline.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The index of the first entry which the player didn't do, and the questline; the index is -1 if it did all.</returns>
    public (int Index, IReadOnlyList<QuestlineEntry> Entries) GetCurrentMission(Player player)
    {
        var entries = this.GetQuestline(player.GameContext);
        return (Questline.GetFirstOpenEntry(entries, e => IsDone(player, e)), entries);
    }

    /// <summary>
    /// Gets the mark above an NPC for a player: the actor of the next step of the player has one.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="npc">The NPC.</param>
    /// <returns>The mark.</returns>
    public SkillQuestMark GetMark(Player player, NonPlayerCharacter npc)
    {
        if (GetActor(npc.Definition) == StoryActor.Seer
            && this.GetNextStep(player) is { } step
            && !ShowsMemoryOf(npc, step))
        {
            // A seer of a level of Kalima above the one of the memory.
            return SkillQuestMark.None;
        }

        return this.GetMark(player, npc.Definition);
    }

    /// <summary>
    /// Gets the mark above an NPC for a player, without regard to the map where it stands.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="npc">The definition of the NPC.</param>
    /// <returns>The mark.</returns>
    public SkillQuestMark GetMark(Player player, MonsterDefinition npc)
    {
        if (GetActor(npc) is not { } actor
            || this.GetNextStep(player) is not { } step
            || player.SelectedCharacter is not { } character
            || (GetCurrentActor(character, step) != actor && !IsSecondActor(step, actor)))
        {
            return SkillQuestMark.None;
        }

        if (this.GetMissingRequirement(player, step) is not null)
        {
            return actor == StoryActor.Rhea ? SkillQuestMark.None : SkillQuestMark.Locked;
        }

        if (step.Kind == StoryStepKind.Errand)
        {
            return GetErrandPhase(character, step) switch
            {
                ErrandPhase.NotAccepted => SkillQuestMark.Available,
                ErrandPhase.InProgress => SkillQuestMark.InProgress,
                _ => SkillQuestMark.Ready,
            };
        }

        // After the duel, the stranger owes the answer.
        return StoryScript.GetStep(step.Number - 1)?.Kind == StoryStepKind.Duel ? SkillQuestMark.Ready : SkillQuestMark.Available;
    }

    /// <summary>
    /// Adds the lines of the story to the tracker of the quests.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="lines">The lines of the tracker.</param>
    public void AddTrackerLines(Player player, List<SkillQuestLine> lines)
    {
        if (this.GetNextStep(player) is not { } step || player.SelectedCharacter is not { } character)
        {
            this.AddSkillTierTrackerLines(player, lines);
            return;
        }

        if (this.CurrentConfiguration.InterleaveSkillQuests
            && this.GetCurrentMission(player) is var (index, entries)
            && index >= 0
            && entries[index] is { Kind: QuestlineEntryKind.SkillTier })
        {
            // The current mission is a skill tier: the skill quests show it (active or available), or the line below.
            this.AddSkillTierTrackerLines(player, lines);
            return;
        }

        var missing = this.GetMissingRequirement(player, step);
        lines.Add(new(missing is null ? SkillQuestTextColor.Gold : SkillQuestTextColor.Gray, $"Historia: {step.Chapter}"));
        if (missing is null
            && step.Kind == StoryStepKind.Errand
            && GetErrandPhase(character, step) is var phase and not ErrandPhase.NotAccepted)
        {
            if (step.Objective is { } objective)
            {
                var count = Math.Min(StoryProgress.GetMissionCount(character), objective.Count);
                lines.Add(new(count < objective.Count ? SkillQuestTextColor.White : SkillQuestTextColor.Green, $"  {objective.ItemName}: {count}/{objective.Count}"));
                if (phase == ErrandPhase.InProgress)
                {
                    lines.Add(new(SkillQuestTextColor.Gray, $"  {objective.Hint}"));
                    return;
                }
            }

            var turnInActor = GetCurrentActor(character, step);
            var verb = phase == ErrandPhase.ReadyToTurnIn && step.DuelAfterTurnIn ? "Batite a duelo con" : turnInActor == step.Actor ? "Volvé con" : "Llevaselo a";
            lines.Add(new(SkillQuestTextColor.White, $"  {verb} {GetActorName(turnInActor, StoryProgress.GetFinishedStep(character), false)} ({GetActorPlace(step, turnInActor)})"));
            return;
        }

        if (missing is null && step is { Kind: StoryStepKind.Choice, SecondActor: { } secondActor })
        {
            var finished = StoryProgress.GetFinishedStep(character);
            lines.Add(new(SkillQuestTextColor.White, $"  Elegí: {GetActorName(step.Actor, finished, false)} o {GetActorName(secondActor, finished, false)} ({GetActorPlace(step)})"));
            return;
        }

        lines.Add(missing is null
            ? new(SkillQuestTextColor.White, $"  Hablá con {GetActorName(step.Actor, StoryProgress.GetFinishedStep(character), true)} ({GetActorPlace(step)})")
            : new(SkillQuestTextColor.Gray, $"  {missing}"));
    }

    /// <summary>
    /// Sends what only the story shows about the NPCs near the player: the name of the stranger.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="npcs">The NPCs near the player.</param>
    /// <returns>The task.</returns>
    public async ValueTask UpdatePlayerAsync(Player player, IEnumerable<NonPlayerCharacter> npcs)
    {
        if (!IsStoryPlayer(player) || player.SelectedCharacter is not { } character)
        {
            return;
        }

        var state = PlayerStates.GetOrCreateValue(player);
        var now = DateTime.UtcNow;
        if (now - state.LastBattleTryUtc >= BattleTryInterval)
        {
            state.LastBattleTryUtc = now;
            await this.EnterBattleIfNeededAsync(player).ConfigureAwait(false);
        }

        if (now - state.LastTitlesUtc < TitleInterval)
        {
            return;
        }

        state.LastTitlesUtc = now;
        var finishedStep = StoryProgress.GetFinishedStep(character);
        foreach (var npc in npcs)
        {
            if (GetActor(npc.Definition) is { } actor and (StoryActor.Stranger or StoryActor.Seer)
                && !IsGone(actor, finishedStep))
            {
                var name = GetActorName(actor, finishedStep, false);
                await player.InvokeViewPlugInAsync<IShowSpectresPlugIn>(p => p.ShowTitleAsync(npc, name)).ConfigureAwait(false);
                if (actor == StoryActor.Stranger && this.CurrentConfiguration.StrangerShownAsGladiator)
                {
                    // The client sees him as a character, which it doesn't let talk: cinematicas.dll sends /espectro hablar
                    // for a click on him, like for a rival of the spectre hub.
                    await player.InvokeViewPlugInAsync<IShowSpectresPlugIn>(p => p.ShowRivalAsync(npc)).ConfigureAwait(false);
                }
            }
        }

        await this.SendStrangerLetterIfNeededAsync(player, character).ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether a player doesn't see an NPC of the story anymore: Artorias, after he sealed Kundun in Kalima.
    /// </summary>
    /// <param name="npc">The NPC.</param>
    /// <param name="observer">The player who would see it.</param>
    /// <returns><c>true</c>, if the client of the player doesn't get the NPC.</returns>
    public bool IsHiddenFor(NonPlayerCharacter npc, Player observer)
    {
        return npc.Definition is { } definition
               && GetActor(definition) is { } actor
               && IsStoryPlayer(observer)
               && IsGone(actor, StoryProgress.GetFinishedStep(observer.SelectedCharacter!));
    }

    /// <summary>
    /// Gets how the clients see an NPC of the story, if they see it as a character: the stranger, a magic gladiator.
    /// </summary>
    /// <param name="npc">The NPC.</param>
    /// <param name="observer">The player who sees the NPC.</param>
    /// <returns>The look and the name of the character; <c>null</c> if the NPC looks like its monster definition.</returns>
    public (IAppearanceData Appearance, string Name)? GetPlayerLook(NonPlayerCharacter npc, Player observer)
    {
        var configuration = this.CurrentConfiguration;
        if (!configuration.StrangerShownAsGladiator
            || npc.Definition is not { } definition
            || GetActor(definition) != StoryActor.Stranger)
        {
            return null;
        }

        var finishedStep = observer.SelectedCharacter is { } character ? StoryProgress.GetFinishedStep(character) : 0;
        var look = finishedStep >= StoryScript.SonOfGaion - 1
            ? StoryNpcLook.Create(observer.GameContext.Configuration, SpectreKind.Gladiator, (byte)Math.Clamp(configuration.ArtoriasDuelItemLevel, 0, 15), ArtoriasEquipment)
            : StoryNpcLook.Create(observer.GameContext.Configuration, SpectreKind.Gladiator, (byte)Math.Clamp(configuration.StrangerItemLevel, 0, 15), StrangerEquipment);
        return (look, GetActorName(StoryActor.Stranger, finishedStep, false));
    }

    /// <summary>
    /// Shows the scene of an NPC to a player, if the NPC is an actor of the story.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="npc">The NPC.</param>
    /// <param name="onlyNextStep">If set to <c>true</c>, the scene is only shown when the NPC is the actor of the next
    /// step of the player; otherwise, the actor also says something when it has nothing to tell.</param>
    /// <returns><c>true</c>, if the story handled it.</returns>
    public async ValueTask<bool> TryShowSceneAsync(Player player, NonPlayerCharacter npc, bool onlyNextStep)
    {
        if (GetActor(npc.Definition) is not { } actor
            || !IsStoryPlayer(player)
            || player.SelectedCharacter is not { } character
            || npc.CurrentMap != player.CurrentMap)
        {
            return false;
        }

        if (IsGone(actor, StoryProgress.GetFinishedStep(character)))
        {
            return false;
        }

        var step = this.GetNextStep(player);
        var isCurrentActor = step is not null && (GetCurrentActor(character, step) == actor || step.Actor == actor || IsSecondActor(step, actor));
        if ((onlyNextStep || actor == StoryActor.Rhea) && !isCurrentActor)
        {
            // Rhea is a merchant and teaches skills: she only talks about the story when it's her turn.
            return false;
        }

        if (actor == StoryActor.Rhea && this.GetMissingRequirement(player, step!) is not null)
        {
            return false;
        }

        if (player.GetDistanceTo(npc) > this.CurrentConfiguration.InteractionRange)
        {
            await player.ShowBlueMessageAsync("Acercate para hablar.").ConfigureAwait(false);
            return true;
        }

        var scene = this.CreateScene(player, character, npc, actor, step);
        player.InvulnerableUntilUtc = DateTime.UtcNow.AddSeconds(Math.Clamp(this.CurrentConfiguration.SceneProtectionSeconds, 0, 3600));
        await player.InvokeViewPlugInAsync<IStorySceneViewPlugIn>(p => p.ShowSceneAsync(npc, scene)).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Handles a button of a scene.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="npc">The NPC of the scene.</param>
    /// <param name="buttonId">The id of the button.</param>
    /// <returns>The task.</returns>
    public async ValueTask HandleButtonAsync(Player player, NonPlayerCharacter npc, byte buttonId)
    {
        // Every button closes the scene (the client also sends the ones which only close it).
        player.InvulnerableUntilUtc = default;
        if (GetActor(npc.Definition) is not { } actor
            || !IsStoryPlayer(player)
            || npc.CurrentMap != player.CurrentMap
            || player.GetDistanceTo(npc) > this.CurrentConfiguration.InteractionRange)
        {
            return;
        }

        if (actor == StoryActor.Seer)
        {
            if (buttonId != StoryButton.MemoryId || player.SelectedCharacter is not { } viewer)
            {
                return;
            }

            if (this.GetNextStep(player) is { Kind: StoryStepKind.Memory, Memory: { } memory } memoryStep
                && ShowsMemoryOf(npc, memoryStep)
                && this.GetMissingRequirement(player, memoryStep) is null)
            {
                await this.StartMemoryAsync(player, npc, memory, memoryStep).ConfigureAwait(false);
            }
            else if (GetWatchedMemory(StoryProgress.GetFinishedStep(viewer), GetKalimaLevel(npc)) is { Memory: { } watched })
            {
                await this.StartMemoryAsync(player, npc, watched, null).ConfigureAwait(false);
            }

            return;
        }

        if (this.GetNextStep(player) is not { } step
            || player.SelectedCharacter is not { } stepCharacter
            || this.GetMissingRequirement(player, step) is not null)
        {
            return;
        }

        if (step.Kind == StoryStepKind.Errand)
        {
            await this.HandleErrandButtonAsync(player, stepCharacter, npc, actor, step, buttonId).ConfigureAwait(false);
            return;
        }

        if (step.Kind == StoryStepKind.Choice)
        {
            if (buttonId == StoryButton.ChooseId && (step.Actor == actor || IsSecondActor(step, actor)))
            {
                await this.ChooseSideAsync(player, step, actor == StoryActor.Lumen ? StorySide.Lemuria : StorySide.Artorias).ConfigureAwait(false);
            }

            return;
        }

        if (step.Actor != actor)
        {
            return;
        }

        switch (step.Kind)
        {
            case StoryStepKind.Talk when buttonId == StoryButton.FinishId:
                await this.FinishStepAsync(player, step).ConfigureAwait(false);
                break;
            case StoryStepKind.Duel when buttonId == StoryButton.DuelId:
                await this.StartDuelAsync(player, step, npc).ConfigureAwait(false);
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Remembers that a player finished a dungeon: the dungeon of Devias opens step 4, and missions may ask for others.
    /// </summary>
    /// <param name="player">The player who was in the dungeon when its last boss fell.</param>
    /// <param name="dungeonNumber">The number of the dungeon.</param>
    /// <returns>The task.</returns>
    public async ValueTask OnDungeonFinishedAsync(Player player, byte dungeonNumber)
    {
        await this.AdvanceMissionAsync(player, o => o.Kind == StoryObjectiveKind.FinishDungeon && o.DungeonNumber == dungeonNumber).ConfigureAwait(false);
        if (dungeonNumber != MiniGames.Dungeon.DungeonDefaults.DeviasDungeonNumber
            || !IsStoryPlayer(player)
            || player.SelectedCharacter is not { } character
            || StoryProgress.GetFlags(character).HasFlag(StoryFlags.DungeonFinished)
            || !StoryProgress.AddFlag(player, StoryFlags.DungeonFinished))
        {
            return;
        }

        if (this.GetNextStep(player) is { Number: StoryScript.Dungeon })
        {
            await player.ShowBlueMessageAsync("Historia: el Forastero querra saber que sobreviviste al bosque de hielo.").ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Completes the objective of the mission of the next step of a player (for game masters, to test the turn-in):
    /// the mission is accepted, if it wasn't, and the count reaches the objective.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c>, if the next step is a mission with an objective.</returns>
    public async ValueTask<bool> CompleteObjectiveAsync(Player player)
    {
        if (player.SelectedCharacter is not { } character
            || this.GetNextStep(player) is not { Kind: StoryStepKind.Errand, Objective: { } objective } step)
        {
            return false;
        }

        if (!StoryProgress.GetFlags(character).HasFlag(StoryFlags.MissionAccepted))
        {
            StoryProgress.AcceptMission(player);
        }

        if (StoryProgress.GetMissionCount(character) < objective.Count)
        {
            StoryProgress.SetMissionCount(player, objective.Count);
        }

        player.Logger.LogInformation("Story: a game master completed the objective of the step {Step} for {Character}.", step.Number, character.Name);
        var actor = GetCurrentActor(character, step);
        await player.ShowBlueMessageAsync($"Historia: objetivo cumplido ({RemoveAccents(objective.ItemName)} {objective.Count}/{objective.Count}). Volve con {GetActorName(actor, StoryProgress.GetFinishedStep(character), false)} ({RemoveAccents(GetActorPlace(step, actor))}).").ConfigureAwait(false);
        if (player.CurrentMiniGame is StoryBattleContext && player.CurrentMap is { } battleMap)
        {
            LeaveBattleLater(battleMap);
        }

        await RefreshAsync(player).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Sets the progress of a player, for tests by a game master.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="finishedStep">The number of the last finished step.</param>
    /// <returns>The task.</returns>
    public async ValueTask SetProgressAsync(Player player, int finishedStep)
    {
        finishedStep = Math.Clamp(finishedStep, 0, StoryScript.Steps.Count);
        if (!StoryProgress.SetFinishedStep(player, finishedStep))
        {
            return;
        }

        if (finishedStep == 0)
        {
            StoryProgress.SetFlags(player, StoryFlags.None);
        }

        await RefreshAsync(player).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the next step of a player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The next step; <c>null</c>, if the player finished the story or doesn't take part.</returns>
    public StoryStep? GetNextStep(Player player)
    {
        if (!IsStoryPlayer(player)
            || player.SelectedCharacter is not { } character
            || !StoryProgress.IsAvailable(player.GameContext.Configuration))
        {
            return null;
        }

        return StoryScript.GetStep(StoryProgress.GetFinishedStep(character) + 1);
    }

    /// <summary>
    /// Gets what a player is missing to play a step.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="step">The step.</param>
    /// <returns>The missing requirement, as a text for the tracker; <c>null</c>, if the player can play the step.</returns>
    public string? GetMissingRequirement(Player player, StoryStep step)
    {
        var configuration = this.CurrentConfiguration;
        if (this.GetQuestlineBlock(player, step) is { } block)
        {
            return block;
        }

        var minimumResets = configuration.GetMinimumResets(step.Number);
        var resets = (int)(player.Attributes?[Stats.Resets] ?? 0);
        if (resets < minimumResets)
        {
            return minimumResets == 1 ? "Necesitás 1 reset" : $"Necesitás {minimumResets} resets";
        }

        if (step.Number == StoryScript.Dungeon
            && configuration.DungeonRequiresDeviasDungeon
            && player.SelectedCharacter is { } character
            && !StoryProgress.GetFlags(character).HasFlag(StoryFlags.DungeonFinished))
        {
            return "Completá la dungeon de Devias";
        }

        return null;
    }

    /// <summary>
    /// Sends the letter of the stranger to a player who can duel him now (step 2) and didn't get it yet: it tells where he waits.
    /// </summary>
    private async ValueTask SendStrangerLetterIfNeededAsync(Player player, Character character)
    {
        if (!this.CurrentConfiguration.StrangerSendsLetter
            || StoryProgress.GetFlags(character).HasFlag(StoryFlags.StrangerLetterSent)
            || this.GetNextStep(player) is not { Number: StoryScript.StrangerDuel } step
            || this.GetMissingRequirement(player, step) is not null
            || player.GameContext is not IGameServerContext gameServerContext)
        {
            return;
        }

        // The flag first: the letter is sent once, even if something fails below.
        if (!StoryProgress.AddFlag(player, StoryFlags.StrangerLetterSent))
        {
            return;
        }

        var (x, y) = GetStrangerPosition(player.GameContext.Configuration) ?? (141, 208);
        var message = StoryScript.GetStrangerLetter(character.Name, x, y);
        try
        {
            LetterHeader letter;
            using (var context = player.GameContext.PersistenceContextProvider.CreateNewPlayerContext(player.GameContext.Configuration))
            {
                letter = context.CreateNew<LetterHeader>();
                letter.LetterDate = DateTime.UtcNow;
                letter.SenderName = StoryScript.StrangerName;
                letter.ReceiverName = character.Name;
                letter.Subject = StoryScript.StrangerLetterSubject;
                var body = context.CreateNew<LetterBody>();
                body.Header = letter;
                body.Message = message;
                body.SenderAppearance = context.CreateNew<AppearanceData>();
                var look = StoryNpcLook.Create(player.GameContext.Configuration, SpectreKind.Gladiator, (byte)Math.Clamp(this.CurrentConfiguration.StrangerItemLevel, 0, 15), StrangerEquipment);
                body.SenderAppearance.CharacterClass = look.CharacterClass;
                look.EquippedItems.Select(i => i.MakePersistent(context, player.GameContext.Configuration)).ForEach(body.SenderAppearance.EquippedItems.Add);
                if (!await context.CanSaveLetterAsync(letter).ConfigureAwait(false))
                {
                    player.Logger.LogWarning("Story: the letter of the stranger to {Character} couldn't be saved.", character.Name);
                    return;
                }

                await context.SaveChangesAsync().ConfigureAwait(false);
            }

            await gameServerContext.FriendServer.ForwardLetterAsync(letter).ConfigureAwait(false);
            await player.ShowBlueMessageAsync("Historia: recibiste una carta del Forastero. Abrila con la tecla F.").ConfigureAwait(false);
            player.Logger.LogInformation("Story: the stranger sent his letter to {Character}.", character.Name);
        }
        catch (Exception ex)
        {
            player.Logger.LogError(ex, "Story: error while sending the letter of the stranger to {Character}.", character.Name);
        }
    }

    /// <summary>
    /// Gets where the stranger stands in Lorencia.
    /// </summary>
    private static (byte X, byte Y)? GetStrangerPosition(GameConfiguration configuration)
    {
        var spawn = configuration.Maps
            .Where(m => m.Number == LorenciaNumber)
            .SelectMany(m => m.MonsterSpawns)
            .FirstOrDefault(s => s.MonsterDefinition is { } definition && GetActor(definition) == StoryActor.Stranger);
        return spawn is null ? null : (spawn.X1, spawn.Y1);
    }

    /// <summary>
    /// Adds the next skill quest to the tracker when it's the current mission of the questline but the player can't start
    /// it yet (the skill quests only show the quests which are active or can be started).
    /// </summary>
    private void AddSkillTierTrackerLines(Player player, List<SkillQuestLine> lines)
    {
        if (!this.CurrentConfiguration.InterleaveSkillQuests
            || player.SelectedCharacter is not { } character
            || player.GameContext.FeaturePlugIns.GetPlugIn<SkillQuestFeaturePlugIn>() is not { } skills)
        {
            return;
        }

        var (index, entries) = this.GetCurrentMission(player);
        if (index < 0
            || entries[index] is not { Kind: QuestlineEntryKind.SkillTier } entry
            || skills.GetOpenQuestOfTier(player, entry.Number) is not var (quest, missing)
            || missing is null
            || character.QuestStates.Any(s => s.ActiveQuest == quest))
        {
            return;
        }

        lines.Add(new(SkillQuestTextColor.Gray, $"Próxima misión: {quest.Name.GetTranslation(player.Culture)}"));
        lines.Add(new(SkillQuestTextColor.Gray, $"  {missing}"));
    }

    /// <summary>
    /// Determines whether a player did an entry of the questline.
    /// </summary>
    private static bool IsDone(Player player, QuestlineEntry entry) => entry.Kind switch
    {
        QuestlineEntryKind.Story => player.SelectedCharacter is { } character && StoryProgress.GetFinishedStep(character) >= entry.Number,
        _ => SkillQuestFeaturePlugIn.IsTierFinished(player, entry.Number),
    };

    /// <summary>
    /// Gets the level of Kalima of the map of an NPC.
    /// </summary>
    private static int GetKalimaLevel(NonPlayerCharacter npc) => npc.CurrentMap is { } map ? StoryMemory.GetKalimaLevel((short)map.MapId) : 0;

    /// <summary>
    /// Determines whether a seer shows the memory of a step: it stands on the level of Kalima of the step, or deeper.
    /// </summary>
    private static bool ShowsMemoryOf(NonPlayerCharacter npc, StoryStep step)
    {
        var level = GetKalimaLevel(npc);
        return step.Kind == StoryStepKind.Memory && level > 0 && level >= step.KalimaLevel;
    }

    /// <summary>
    /// Gets the deepest memory which a player already saw and which a seer of a level of Kalima can show again.
    /// </summary>
    private static StoryStep? GetWatchedMemory(int finishedStep, int kalimaLevel)
    {
        return StoryScript.Steps
            .Where(s => s.Kind == StoryStepKind.Memory && s.Memory is not null && s.Number <= finishedStep && s.KalimaLevel <= kalimaLevel && kalimaLevel > 0)
            .OrderByDescending(s => s.KalimaLevel)
            .ThenByDescending(s => s.Number)
            .FirstOrDefault();
    }

    /// <summary>
    /// Gets which skill quest of the questline a player has to finish before a step of the story.
    /// </summary>
    private string? GetQuestlineBlock(Player player, StoryStep step)
    {
        if (!this.CurrentConfiguration.InterleaveSkillQuests
            || player.GameContext.FeaturePlugIns.GetPlugIn<SkillQuestFeaturePlugIn>() is not { } skills)
        {
            return null;
        }

        var (first, entries) = this.GetCurrentMission(player);
        var index = Questline.IndexOf(entries, QuestlineEntryKind.Story, step.Number);
        if (first < 0 || index < 0 || first >= index || entries[first].Kind != QuestlineEntryKind.SkillTier
            || skills.GetOpenQuestOfTier(player, entries[first].Number) is not var (quest, _))
        {
            return null;
        }

        var giver = quest.QuestGiver?.Designation.GetTranslation(player.Culture) ?? "tu maestro";
        return $"Primero terminá \"{quest.Name.GetTranslation(player.Culture)}\" con {giver}";
    }

    /// <summary>
    /// Gets how far a character is with the mission of a step.
    /// </summary>
    private static ErrandPhase GetErrandPhase(Character character, StoryStep step)
    {
        if (!StoryProgress.GetFlags(character).HasFlag(StoryFlags.MissionAccepted))
        {
            return ErrandPhase.NotAccepted;
        }

        var needed = step.Objective?.Count ?? 0;
        var count = StoryProgress.GetMissionCount(character);
        if (count < needed)
        {
            return ErrandPhase.InProgress;
        }

        // After the objective, the count goes one above it when the duel of the mission is won.
        return step.DuelAfterTurnIn && count > needed ? ErrandPhase.DuelWon : ErrandPhase.ReadyToTurnIn;
    }

    /// <summary>
    /// Gets the actor whom the player has to talk to for a step: the one to whom it brings an accepted mission, if that's another one.
    /// </summary>
    private static StoryActor GetCurrentActor(Character character, StoryStep step)
    {
        return step is { Kind: StoryStepKind.Errand, TurnInActor: { } turnInActor }
               && GetErrandPhase(character, step) is not ErrandPhase.NotAccepted
            ? turnInActor
            : step.Actor;
    }

    private async ValueTask HandleErrandButtonAsync(Player player, Character character, NonPlayerCharacter npc, StoryActor actor, StoryStep step, byte buttonId)
    {
        var phase = GetErrandPhase(character, step);
        if (phase == ErrandPhase.NotAccepted)
        {
            if (actor == step.Actor && buttonId == StoryButton.AcceptId)
            {
                await this.AcceptMissionAsync(player, step).ConfigureAwait(false);
            }

            return;
        }

        if (actor != GetCurrentActor(character, step))
        {
            return;
        }

        switch (phase)
        {
            case ErrandPhase.ReadyToTurnIn when step.DuelAfterTurnIn && buttonId == StoryButton.DuelId:
                await this.StartDuelAsync(player, step, npc).ConfigureAwait(false);
                break;
            case ErrandPhase.ReadyToTurnIn when !step.DuelAfterTurnIn && buttonId == StoryButton.FinishId && step.Memory is { } memory:
                // The end of the mission is a memory of what happened; watching it finishes the step.
                await this.StartMemoryAsync(player, npc, memory, step).ConfigureAwait(false);
                break;
            case ErrandPhase.ReadyToTurnIn when !step.DuelAfterTurnIn && buttonId == StoryButton.FinishId:
            case ErrandPhase.DuelWon when buttonId == StoryButton.FinishId:
                await this.FinishStepAsync(player, step).ConfigureAwait(false);
                break;
            default:
                break;
        }
    }

    private async ValueTask AcceptMissionAsync(Player player, StoryStep step)
    {
        if (player.SelectedCharacter is not { } character
            || StoryProgress.GetFlags(character).HasFlag(StoryFlags.MissionAccepted)
            || !StoryProgress.AcceptMission(player))
        {
            return;
        }

        player.Logger.LogInformation("Story: {Character} accepted the mission of the step {Step} ({Chapter}).", character.Name, step.Number, step.Chapter);
        await player.ShowBlueMessageAsync($"Mision aceptada: {RemoveAccents(step.Chapter)}.").ConfigureAwait(false);
        await RefreshAsync(player).ConfigureAwait(false);
        this.SummonFoesIfNeeded(player);
    }

    /// <summary>
    /// Counts a leader of a battle which fell for everyone in it: the player and its party.
    /// </summary>
    private async ValueTask OnLeaderDownAsync(GameMap battleMap)
    {
        var mapNumberOfBattle = (short)battleMap.MapId;
        foreach (var player in battleMap.GetPlayers())
        {
            await this.AdvanceMissionAsync(player, o => o.Kind == StoryObjectiveKind.SummonedFoes && o.MapNumber == mapNumberOfBattle).ConfigureAwait(false);
        }

        if (!this._foes.HasLivingLeaders(battleMap))
        {
            LeaveBattleLater(battleMap);
        }
    }

    /// <summary>
    /// Takes the players of a battle back to the map, a while after its last leader fell.
    /// </summary>
    private static void LeaveBattleLater(GameMap battleMap)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                foreach (var player in battleMap.GetPlayers())
                {
                    await player.ShowBlueMessageAsync($"Historia: el enemigo cayo. Volves en {(int)BattleExitDelay.TotalSeconds} segundos.").ConfigureAwait(false);
                }

                await Task.Delay(BattleExitDelay).ConfigureAwait(false);
                foreach (var player in battleMap.GetPlayers())
                {
                    if (player.CurrentMiniGame is StoryBattleContext && player.CurrentMap == battleMap)
                    {
                        await player.WarpToSafezoneAsync().ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        });
    }

    /// <summary>
    /// Takes a player into the battle of its mission (a <see cref="StoryBattleContext"/>), when it walks out of the safezone of
    /// the map of the mission. Dying there takes it back to the safezone, from where it can come back.
    /// </summary>
    private async ValueTask EnterBattleIfNeededAsync(Player player)
    {
        if (player.SelectedCharacter is not { } character
            || player.CurrentMap is not { } map
            || player.CurrentMiniGame is not null
            || player.DuelRoom is not null
            || !player.IsAlive
            || player.PlayerState.CurrentState != PlayerState.EnteredWorld
            || player.IsAtSafezone()
            || this.GetNextStep(player) is not { Kind: StoryStepKind.Errand, Objective: { Kind: StoryObjectiveKind.SummonedFoes } objective } step
            || map.MapId != objective.MapNumber
            || GetErrandPhase(character, step) != ErrandPhase.InProgress
            || this.GetMissingRequirement(player, step) is not null)
        {
            return;
        }

        var definition = player.GameContext.Configuration.MiniGameDefinitions.FirstOrDefault(d =>
            d.Type == MiniGameType.StoryScene
            && d.GameLevel >= StoryBattleContext.FirstGameLevel
            && d.Entrance?.Map?.Number == objective.MapNumber);
        if (definition?.Entrance is not { } entrance)
        {
            player.Logger.LogWarning("Story: no battle for the map {Map}; apply the update of the story mode.", objective.MapNumber);
            return;
        }

        var game = await player.GameContext.MiniGames.GetOrCreateAsync(definition, player).ConfigureAwait(false);
        if (game is not StoryBattleContext)
        {
            return;
        }

        var result = await game.TryEnterAsync(player).ConfigureAwait(false);
        if (result != EnterResult.Success)
        {
            player.Logger.LogWarning("Story: {Player} couldn't enter the battle of the step {Step}: {Result}.", player, step.Number, result);
            await player.ShowBlueMessageAsync("Historia: la batalla anterior se esta cerrando, espera unos segundos.").ConfigureAwait(false);
            return;
        }

        await SpectreFeaturePlugIn.DismissAllAsync(player).ConfigureAwait(false);
        await player.ShowGoldenMessageAsync(RemoveAccents(step.Chapter)).ConfigureAwait(false);
        await player.WarpToAsync(entrance).ConfigureAwait(false);
    }

    /// <summary>
    /// Lets the foes of the mission of a player appear, if it needs them in the battle where it is.
    /// </summary>
    private void SummonFoesIfNeeded(Player player)
    {
        if (!IsStoryPlayer(player)
            || player.SelectedCharacter is not { } character
            || player.CurrentMap is not { } map
            || player.CurrentMiniGame is not StoryBattleContext
            || this.GetNextStep(player) is not { Kind: StoryStepKind.Errand, Objective: { Kind: StoryObjectiveKind.SummonedFoes } objective } step
            || map.MapId != objective.MapNumber
            || GetErrandPhase(character, step) != ErrandPhase.InProgress
            || this.GetMissingRequirement(player, step) is not null)
        {
            return;
        }

        var remaining = objective.Count - StoryProgress.GetMissionCount(character);
        this._foes.SummonLater(
            player,
            objective,
            remaining,
            this.CurrentConfiguration,
            () => player.SelectedCharacter == character
                  && this.GetNextStep(player)?.Number == step.Number
                  && GetErrandPhase(character, step) == ErrandPhase.InProgress);
    }

    /// <summary>
    /// Counts one more for the mission of a player, if it accepted it, isn't done yet, and its objective matches.
    /// </summary>
    private async ValueTask AdvanceMissionAsync(Player player, Func<StoryObjective, bool> matches)
    {
        if (!IsStoryPlayer(player)
            || player.SelectedCharacter is not { } character
            || this.GetNextStep(player) is not { Kind: StoryStepKind.Errand, Objective: { } objective } step
            || !matches(objective)
            || GetErrandPhase(character, step) != ErrandPhase.InProgress
            || this.GetMissingRequirement(player, step) is not null)
        {
            return;
        }

        var count = StoryProgress.GetMissionCount(character) + 1;
        if (!StoryProgress.SetMissionCount(player, count))
        {
            return;
        }

        await player.ShowGoldenMessageAsync($"{RemoveAccents(objective.ItemName)}: {count}/{objective.Count}").ConfigureAwait(false);
        if (count >= objective.Count)
        {
            var turnInActor = GetCurrentActor(character, step);
            var actor = GetActorName(turnInActor, StoryProgress.GetFinishedStep(character), false);
            await player.ShowBlueMessageAsync($"Historia: volve con {actor} ({RemoveAccents(GetActorPlace(step, turnInActor))}).").ConfigureAwait(false);
        }

        await RefreshAsync(player).ConfigureAwait(false);
    }

    private static string RemoveAccents(string text)
    {
        return text.Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o').Replace('ú', 'u').Replace('ñ', 'n');
    }

    private static bool IsStoryPlayer(Player player)
    {
        return player is not OfflinePlayer
               && player.Account?.IsBot != true
               && player.SelectedCharacter is not null;
    }

    private static string GetActorName(StoryActor actor, int finishedStep, bool withArticle) => actor switch
    {
        StoryActor.Lumen => "Lumen",
        StoryActor.Sebina => "Sebina",
        StoryActor.Rhea => "Rhea",
        StoryActor.Seer => withArticle ? "la " + StoryMemory.SeerName : StoryMemory.SeerName,
        _ when finishedStep >= StoryScript.Dungeon => StoryScript.StrangerRealName,
        _ => withArticle ? "el " + StoryScript.StrangerName : StoryScript.StrangerName,
    };

    private static string GetActorPlace(StoryStep step) => GetActorPlace(step, step.Actor);

    private static string GetActorPlace(StoryStep step, StoryActor actor) => (actor == step.Actor ? step.Place : null) ?? actor switch
    {
        StoryActor.Rhea => "Elbeland",
        StoryActor.Sebina => "Devias",
        StoryActor.Seer => $"entrada de Kalima {Math.Max(step.KalimaLevel, 1)}",
        _ => "Lorencia",
    };

    private static async ValueTask RefreshAsync(Player player)
    {
        PlayerStates.GetOrCreateValue(player).LastTitlesUtc = default;
        if (player.GameContext.FeaturePlugIns.GetPlugIn<SkillQuestFeaturePlugIn>() is { } skillQuests)
        {
            await skillQuests.RefreshPlayerAsync(player).ConfigureAwait(false);
        }
    }

    private static StoryTextContext CreateTextContext(Player player, Character character)
    {
        var (teacher, place) = SkillQuestFeaturePlugIn.GetFirstTeacher(player) ?? ("tu maestro", "el pueblo");
        return new StoryTextContext(
            character.Name,
            GetFamily(character.CharacterClass),
            HasClassChange(character.CharacterClass),
            teacher,
            place,
            GetSide(character));
    }

    private static bool HasClassChange(CharacterClass? characterClass)
        => GetFamily(characterClass) is StoryClassFamily.Wizard or StoryClassFamily.Knight or StoryClassFamily.Elf or StoryClassFamily.Summoner;

    private StoryScene CreateScene(Player player, Character character, NonPlayerCharacter npc, StoryActor actor, StoryStep? step)
    {
        var finishedStep = StoryProgress.GetFinishedStep(character);
        var title = GetActorName(actor, finishedStep, false);
        if (actor == StoryActor.Seer)
        {
            return this.CreateSeerScene(player, character, npc, step, title);
        }

        if (step is { Kind: StoryStepKind.Errand } errand
            && (errand.Actor == actor || GetCurrentActor(character, errand) == actor)
            && this.GetMissingRequirement(player, errand) is null)
        {
            return this.CreateErrandScene(player, character, errand, actor, title);
        }

        if (step is { Kind: StoryStepKind.Choice } choice && (choice.Actor == actor || IsSecondActor(choice, actor)))
        {
            return this.CreateChoiceScene(player, character, choice, actor, title);
        }

        if (step is null || step.Actor != actor)
        {
            return new StoryScene(title, StoryScript.Paginate([StoryScript.GetIdleText(actor, finishedStep)]), [new(StoryButton.CloseId, "Cerrar")], null);
        }

        if (this.GetMissingRequirement(player, step) is { } missing)
        {
            // The text of the step talks about its own requirements; a mission before it has another text.
            var text = this.GetQuestlineBlock(player, step) is null ? step.LockedText : StoryScript.QuestlineLockedText;
            return new StoryScene(title, StoryScript.Paginate([text]), [new(StoryButton.CloseId, "Cerrar")], missing);
        }

        var pages = StoryScript.Paginate(step.Text(CreateTextContext(player, character)));
        IReadOnlyList<StoryButton> buttons = step.Kind == StoryStepKind.Duel
            ? [new(StoryButton.DuelId, step.AcceptLabel), new(StoryButton.CloseId, "Volver más tarde")]
            : [new(StoryButton.FinishId, step.AcceptLabel)];
        return new StoryScene(title, pages, buttons, null);
    }

    /// <summary>
    /// Creates the scene of a mission: the task with the button to accept it, what the actor says while the player isn't
    /// done, what the actor of the turn in says when the player comes back with the objective done (and, with a duel,
    /// after the duel).
    /// </summary>
    private StoryScene CreateErrandScene(Player player, Character character, StoryStep step, StoryActor actor, string title)
    {
        var context = CreateTextContext(player, character);
        var phase = GetErrandPhase(character, step);
        if (phase == ErrandPhase.NotAccepted)
        {
            return new StoryScene(title, StoryScript.Paginate(step.Text(context)), [new(StoryButton.AcceptId, step.AcceptLabel), new(StoryButton.CloseId, "Más tarde")], null);
        }

        if (phase == ErrandPhase.InProgress || actor != GetCurrentActor(character, step) || step.TurnInText is null)
        {
            var objective = step.Objective;
            var note = objective is null ? null : $"{objective.ItemName}: {Math.Min(StoryProgress.GetMissionCount(character), objective.Count)}/{objective.Count}";
            return new StoryScene(title, StoryScript.Paginate([step.ProgressText ?? objective?.Hint ?? string.Empty]), [new(StoryButton.CloseId, "Cerrar")], note);
        }

        if (phase == ErrandPhase.DuelWon && step.AfterDuelText is { } afterDuel)
        {
            return new StoryScene(title, StoryScript.Paginate(afterDuel(context)), [new(StoryButton.FinishId, "Continuar")], null);
        }

        var turnIn = StoryScript.Paginate(step.TurnInText(context));
        return step.DuelAfterTurnIn
            ? new StoryScene(title, turnIn, [new(StoryButton.DuelId, step.TurnInLabel ?? "Duelo"), new(StoryButton.CloseId, "Volver más tarde")], null)
            : new StoryScene(title, turnIn, [new(StoryButton.FinishId, step.TurnInLabel ?? "Continuar")], null);
    }

    /// <summary>
    /// Creates the scene of one of the two actors of the choice: what it asks, with the button to go with it.
    /// </summary>
    private StoryScene CreateChoiceScene(Player player, Character character, StoryStep step, StoryActor actor, string title)
    {
        if (this.GetMissingRequirement(player, step) is { } missing)
        {
            var text = this.GetQuestlineBlock(player, step) is null ? step.LockedText : StoryScript.QuestlineLockedText;
            return new StoryScene(title, StoryScript.Paginate([text]), [new(StoryButton.CloseId, "Cerrar")], missing);
        }

        var context = CreateTextContext(player, character);
        var isSecond = actor != step.Actor;
        var lines = isSecond && step.SecondText is { } secondText ? secondText(context) : step.Text(context);
        var label = isSecond ? step.SecondAcceptLabel ?? step.AcceptLabel : step.AcceptLabel;
        return new StoryScene(title, StoryScript.Paginate(lines), [new(StoryButton.ChooseId, label), new(StoryButton.CloseId, "Volver más tarde")], null);
    }

    /// <summary>
    /// Takes the choice of a player: the side is final, and the step of the other side is skipped.
    /// </summary>
    private async ValueTask ChooseSideAsync(Player player, StoryStep step, StorySide side)
    {
        if (player.SelectedCharacter is not { } character
            || StoryProgress.GetFinishedStep(character) != step.Number - 1
            || GetSide(character) != StorySide.None
            || !StoryProgress.AddFlag(player, side == StorySide.Lemuria ? StoryFlags.SideLemuria : StoryFlags.SideArtorias))
        {
            return;
        }

        player.Logger.LogInformation("Story: {Character} chose the side of {Side}.", character.Name, side);
        await player.ShowGoldenMessageAsync(side == StorySide.Lemuria ? "Elegiste ir con Lemuria." : "Elegiste ir con Artorias.").ConfigureAwait(false);
        await this.FinishStepAsync(player, step).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the side which a character chose in the step <see cref="StoryScript.Choice"/>.
    /// </summary>
    private static StorySide GetSide(Character character)
    {
        var flags = StoryProgress.GetFlags(character);
        return flags.HasFlag(StoryFlags.SideLemuria) ? StorySide.Lemuria
            : flags.HasFlag(StoryFlags.SideArtorias) ? StorySide.Artorias
            : StorySide.None;
    }

    /// <summary>
    /// Determines whether an actor is the second one of a step of the kind <see cref="StoryStepKind.Choice"/>.
    /// </summary>
    private static bool IsSecondActor(StoryStep step, StoryActor actor) => step is { Kind: StoryStepKind.Choice, SecondActor: { } second } && second == actor;

    /// <summary>
    /// Determines whether an actor isn't in the world anymore for a player: Artorias, after the end of the story.
    /// </summary>
    private static bool IsGone(StoryActor actor, int finishedStep) => actor == StoryActor.Stranger && finishedStep >= StoryScript.TheBond;

    /// <summary>
    /// Finishes the steps of the side which the player didn't choose, which follow its last finished step.
    /// </summary>
    private static void SkipStepsOfOtherSide(Player player, Character character)
    {
        var side = GetSide(character);
        if (side == StorySide.None)
        {
            return;
        }

        while (StoryScript.GetStep(StoryProgress.GetFinishedStep(character) + 1) is { Side: not StorySide.None } next
               && next.Side != side
               && StoryProgress.SetFinishedStep(player, next.Number))
        {
        }
    }

    private StoryScene CreateSeerScene(Player player, Character character, NonPlayerCharacter npc, StoryStep? step, string title)
    {
        if (step is { Actor: StoryActor.Seer } && ShowsMemoryOf(npc, step))
        {
            if (this.GetMissingRequirement(player, step) is { } missing)
            {
                var text = this.GetQuestlineBlock(player, step) is null ? step.LockedText : StoryScript.QuestlineLockedText;
                return new StoryScene(title, StoryScript.Paginate([text]), [new(StoryButton.CloseId, "Cerrar")], missing);
            }

            var pages = StoryScript.Paginate(step.Text(CreateTextContext(player, character)));
            return new StoryScene(title, pages, [new(StoryButton.MemoryId, step.AcceptLabel), new(StoryButton.CloseId, "Más tarde")], null);
        }

        if (GetWatchedMemory(StoryProgress.GetFinishedStep(character), GetKalimaLevel(npc)) is not null)
        {
            return new StoryScene(title, StoryScript.Paginate(StoryMemory.SeerAgainText), [new(StoryButton.MemoryId, "Verlo otra vez"), new(StoryButton.CloseId, "Cerrar")], null);
        }

        return new StoryScene(title, StoryScript.Paginate([StoryScript.GetIdleText(StoryActor.Seer, StoryProgress.GetFinishedStep(character))]), [new(StoryButton.CloseId, "Cerrar")], null);
    }

    private async ValueTask FinishStepAsync(Player player, StoryStep step)
    {
        if (player.SelectedCharacter is not { } character
            || StoryProgress.GetFinishedStep(character) != step.Number - 1
            || !StoryProgress.SetFinishedStep(player, step.Number))
        {
            return;
        }

        if (step.Number == StoryScript.Awakening && DungeonEntryAction.GetLastEntry(character) is not null)
        {
            // A character from before the story mode, which already knows the dungeon of Devias.
            StoryProgress.AddFlag(player, StoryFlags.DungeonFinished);
        }

        SkipStepsOfOtherSide(player, character);
        player.Logger.LogInformation("Story: {Character} finished the step {Step} ({Chapter}).", character.Name, step.Number, step.Chapter);
        if (step.Reward is { } reward)
        {
            await player.ShowGoldenMessageAsync(reward).ConfigureAwait(false);
        }

        switch (step.Number)
        {
            case StoryScript.Awakening:
                await player.ShowBlueMessageAsync("Historia: busca a tu maestro para aprender tus primeras skills.").ConfigureAwait(false);
                break;
            case StoryScript.SchoolOfLight when HasClassChange(character.CharacterClass):
                await player.ShowBlueMessageAsync("Sebina ya puede ponerte a prueba para tu cambio de clase.").ConfigureAwait(false);
                break;
            case StoryScript.OldWorld:
                await player.ShowBlueMessageAsync("Fin de la primera parte de la historia. Una vidente te espera en la entrada de Kalima 1.").ConfigureAwait(false);
                break;
            case StoryScript.SeventhMemory:
                await player.ShowGoldenMessageAsync("La tierra tiembla bajo la Torre Perdida...").ConfigureAwait(false);
                await player.ShowBlueMessageAsync("Historia: llego la hora de elegir. Artorias y Lumen te esperan en Lorencia.").ConfigureAwait(false);
                break;
            case StoryScript.SealBattle:
            case StoryScript.TheBond:
                await player.ShowBlueMessageAsync("Historia: Lumen te espera en la taberna de Lorencia.").ConfigureAwait(false);
                break;
            case StoryScript.Epilogue:
                await player.ShowBlueMessageAsync("Fin de la historia. Gracias por jugarla.").ConfigureAwait(false);
                break;
            default:
                break;
        }

        await RefreshAsync(player).ConfigureAwait(false);
    }

    private async ValueTask StartDuelAsync(Player player, StoryStep step, NonPlayerCharacter npc)
    {
        if (player.CurrentMiniGame is not null || player.DuelRoom is not null || !player.IsAlive
            || player.PlayerState.CurrentState != PlayerState.EnteredWorld)
        {
            await player.ShowBlueMessageAsync("Ahora no podes empezar el duelo.").ConfigureAwait(false);
            return;
        }

        var configuration = this.CurrentConfiguration;
        var returnPosition = npc.Position;
        var isArtorias = step.Kind == StoryStepKind.Errand;
        var name = isArtorias ? StoryScript.StrangerRealName : StoryScript.StrangerName;
        var duel = new StoryDuel
        {
            RivalName = name,
            RivalNameWithArticle = isArtorias ? name : "el " + name,
            Kind = SpectreKind.Gladiator,
            Level = isArtorias ? configuration.ArtoriasDuelLevel : configuration.StrangerLevel,
            Resets = isArtorias ? configuration.ArtoriasDuelResets : configuration.StrangerResets,
            SkillTier = Math.Clamp(isArtorias ? configuration.ArtoriasDuelSkillTier : configuration.StrangerSkillTier, 0, SpectreEvolution.EvolutionCount),
            ItemLevel = (byte)Math.Clamp(isArtorias ? configuration.ArtoriasDuelItemLevel : configuration.StrangerItemLevel, 0, 15),
            Equipment = isArtorias ? ArtoriasEquipment : StrangerEquipment,
            FinishedAsync = (owner, won) => this.OnDuelFinishedAsync(owner, step, won),
            ReturnAsync = owner => ReturnToStrangerAsync(owner, returnPosition),
        };

        if (!await SpectreHub.EnterStoryDuelAsync(player, duel).ConfigureAwait(false))
        {
            player.Logger.LogWarning("Story: the duel of {Player} against the stranger couldn't start.", player);
        }
    }

    /// <summary>
    /// Starts a memory: the player goes to the stage of the memory (<see cref="StorySceneContext"/>), and comes back to
    /// the NPC afterwards.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="npc">The seer.</param>
    /// <param name="memory">The memory.</param>
    /// <param name="step">The step which is finished when the player saw the last line, or <c>null</c> if the player watches it again.</param>
    private async ValueTask StartMemoryAsync(Player player, NonPlayerCharacter npc, StoryMemory memory, StoryStep? step)
    {
        var definition = player.GameContext.Configuration.MiniGameDefinitions.FirstOrDefault(d => d.Type == MiniGameType.StoryScene && d.GameLevel == memory.StageLevel);
        if (definition?.Entrance is not { } entrance
            || player.CurrentMiniGame is not null || player.DuelRoom is not null || !player.IsAlive
            || player.PlayerState.CurrentState != PlayerState.EnteredWorld
            || player.CurrentMap?.Definition is not { } returnMap)
        {
            await player.ShowBlueMessageAsync("Ahora no podes ver el recuerdo.").ConfigureAwait(false);
            return;
        }

        var returnPosition = GetReturnPosition(player, npc);
        var returnGate = new ExitGate
        {
            Map = returnMap,
            X1 = returnPosition.X,
            X2 = returnPosition.X,
            Y1 = returnPosition.Y,
            Y2 = returnPosition.Y,
            Direction = player.Rotation,
        };

        // Nobody else on the stage: the spectres of the player stay behind.
        await SpectreFeaturePlugIn.DismissAllAsync(player).ConfigureAwait(false);
        var game = await player.GameContext.MiniGames.GetOrCreateAsync(definition, player).ConfigureAwait(false);
        if (game is not StorySceneContext stage)
        {
            return;
        }

        Func<Player, ValueTask>? completedAsync = step is null ? null : owner => this.FinishStepAsync(owner, step);
        stage.Prepare(memory, owner => owner.WarpToAsync(returnGate), completedAsync);
        var result = await game.TryEnterAsync(player).ConfigureAwait(false);
        if (result != EnterResult.Success)
        {
            player.Logger.LogWarning("Story: {Player} couldn't enter the stage of a memory: {Result}.", player, result);
            await player.ShowBlueMessageAsync("Ahora no podes ver el recuerdo.").ConfigureAwait(false);
            return;
        }

        // The stage is a map with monsters around; the player only watches.
        player.InvulnerableUntilUtc = DateTime.UtcNow.Add(definition.GameDuration + TimeSpan.FromMinutes(1));
        await player.InvokeViewPlugInAsync<IStorySceneViewPlugIn>(p => p.ShowCurtainAsync()).ConfigureAwait(false);
        await player.WarpToAsync(entrance).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets where the player comes back to after a memory: where he stood, but not right next to the seer (the client
    /// walks to the NPC before it talks, and the player would come back on top of it): a few steps away from it, if
    /// there is a walkable spot there.
    /// </summary>
    private static Pathfinding.Point GetReturnPosition(Player player, NonPlayerCharacter npc)
    {
        const int minimumDistance = 3;
        var position = player.Position;
        if (player.CurrentMap?.Terrain is not { } terrain || position.EuclideanDistanceTo(npc.Position) >= minimumDistance)
        {
            return position;
        }

        var dx = Math.Sign(position.X - npc.Position.X);
        var dy = Math.Sign(position.Y - npc.Position.Y);
        if (dx == 0 && dy == 0)
        {
            dy = 1;
        }

        for (var distance = minimumDistance + 1; distance >= minimumDistance - 1; distance--)
        {
            var x = npc.Position.X + (dx * distance);
            var y = npc.Position.Y + (dy * distance);
            if (x is >= 0 and <= byte.MaxValue && y is >= 0 and <= byte.MaxValue && terrain.WalkMap[x, y])
            {
                return new Pathfinding.Point((byte)x, (byte)y);
            }
        }

        return position;
    }

    private static async ValueTask ReturnToStrangerAsync(Player player, Pathfinding.Point strangerPosition)
    {
        if (player.GameContext.Configuration.Maps.FirstOrDefault(m => m.Number == LorenciaNumber && m.Discriminator == 0) is not { } lorencia)
        {
            await player.WarpToSafezoneAsync().ConfigureAwait(false);
            return;
        }

        // In front of the stranger, who looks to the south west (towards smaller Y coordinates).
        var gate = new ExitGate
        {
            Map = lorencia,
            X1 = strangerPosition.X,
            X2 = (byte)Math.Clamp(strangerPosition.X + 1, 0, 255),
            Y1 = (byte)Math.Clamp(strangerPosition.Y - 3, 0, 255),
            Y2 = (byte)Math.Clamp(strangerPosition.Y - 2, 0, 255),
            Direction = Direction.NorthEast,
        };
        await player.WarpToAsync(gate).ConfigureAwait(false);
    }

    private async ValueTask OnDuelFinishedAsync(Player player, StoryStep step, bool won)
    {
        if (!won)
        {
            return;
        }

        if (step.Kind == StoryStepKind.Errand)
        {
            await player.ShowGoldenMessageAsync("Venciste a Artorias!").ConfigureAwait(false);
            if (player.SelectedCharacter is { } errandCharacter
                && StoryProgress.GetFinishedStep(errandCharacter) == step.Number - 1
                && GetErrandPhase(errandCharacter, step) == ErrandPhase.ReadyToTurnIn
                && StoryProgress.SetMissionCount(player, (step.Objective?.Count ?? 0) + 1))
            {
                player.Logger.LogInformation("Story: {Character} won the duel of the step {Step}.", errandCharacter.Name, step.Number);
                await player.ShowBlueMessageAsync("Historia: habla con Artorias.").ConfigureAwait(false);
                await RefreshAsync(player).ConfigureAwait(false);
            }

            return;
        }

        await player.ShowGoldenMessageAsync("Venciste al Forastero!").ConfigureAwait(false);
        if (player.SelectedCharacter is { } character
            && StoryProgress.GetFinishedStep(character) == step.Number - 1
            && StoryProgress.SetFinishedStep(player, step.Number))
        {
            player.Logger.LogInformation("Story: {Character} won the duel of the step {Step}.", character.Name, step.Number);
            await player.ShowBlueMessageAsync("Historia: habla con el Forastero para conocer su secreto.").ConfigureAwait(false);
        }
    }

    /// <summary>
    /// How far a character is with a mission.
    /// </summary>
    private enum ErrandPhase
    {
        /// <summary>The player didn't accept the mission yet.</summary>
        NotAccepted,

        /// <summary>The player accepted it, but the objective isn't done yet.</summary>
        InProgress,

        /// <summary>The objective is done: the player brings the mission to the actor (or duels it).</summary>
        ReadyToTurnIn,

        /// <summary>The player won the duel of the mission.</summary>
        DuelWon,
    }

    private sealed class ViewState
    {
        public DateTime LastTitlesUtc { get; set; }

        public DateTime LastBattleTryUtc { get; set; }
    }
}
