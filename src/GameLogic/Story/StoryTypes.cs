// <copyright file="StoryTypes.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

/// <summary>
/// The characters which tell the story.
/// </summary>
public enum StoryActor
{
    /// <summary>
    /// Lumen the Barmaid of Lorencia.
    /// </summary>
    Lumen,

    /// <summary>
    /// The stranger of Lorencia, who is Artorias.
    /// </summary>
    Stranger,

    /// <summary>
    /// Sebina the Priestess of Devias.
    /// </summary>
    Sebina,

    /// <summary>
    /// The seer, who stands at the entrance of each level of Kalima and shows the memories of the old world (see
    /// <see cref="StoryMemory"/>): a step of the kind <see cref="StoryStepKind.Memory"/>.
    /// </summary>
    Seer,

    /// <summary>
    /// Rhea of Elbeland, who knows the dimensional magic. She also gives skill quests and sells, so she only takes part
    /// in a scene when she is the actor of the current step of the player (see <see cref="StoryStep.TurnInActor"/>).
    /// </summary>
    Rhea,
}

/// <summary>
/// What a player does in a step of the story.
/// </summary>
public enum StoryStepKind
{
    /// <summary>
    /// The player listens to the actor; the step is finished with the button of the last page.
    /// </summary>
    Talk,

    /// <summary>
    /// The player listens to the actor and duels it; the step is finished by winning the duel.
    /// </summary>
    Duel,

    /// <summary>
    /// The seer shows a memory (<see cref="StoryStep.Memory"/>); the step is finished when the player saw its last line.
    /// </summary>
    Memory,

    /// <summary>
    /// A mission: the actor tells the task (<see cref="StoryStep.Text"/>) and the player accepts it, does what the
    /// <see cref="StoryStep.Objective"/> asks, and comes back to the actor, who says <see cref="StoryStep.TurnInText"/>;
    /// the button of its last page finishes the step. With a <see cref="StoryStep.Memory"/>, the memory plays when the
    /// objective is done (right after the battle of <see cref="StoryObjectiveKind.SummonedFoes"/>, or at the turn in), and
    /// its last line finishes the step.
    /// </summary>
    Errand,

    /// <summary>
    /// The player chooses a side: <see cref="StoryStep.Actor"/> and <see cref="StoryStep.SecondActor"/> both tell why the
    /// player should go with them (<see cref="StoryStep.Text"/>, <see cref="StoryStep.SecondText"/>), and the button of
    /// the actor which the player picks finishes the step (see <see cref="StorySide"/>).
    /// </summary>
    Choice,
}

/// <summary>
/// The side which a player chose in the step <see cref="StoryScript.Choice"/>.
/// </summary>
public enum StorySide
{
    /// <summary>
    /// Not chosen yet.
    /// </summary>
    None,

    /// <summary>
    /// With Artorias: destroy Kundun.
    /// </summary>
    Artorias,

    /// <summary>
    /// With Lemuria (Lumen): bring Mephis back.
    /// </summary>
    Lemuria,
}

/// <summary>
/// What the player has to do in a step of the kind <see cref="StoryStepKind.Errand"/>.
/// </summary>
public enum StoryObjectiveKind
{
    /// <summary>
    /// Kill monsters with the designation <see cref="StoryObjective.Target"/> (every monster, if it's <c>null</c>) on the map
    /// <see cref="StoryObjective.MapNumber"/>.
    /// </summary>
    KillMonster,

    /// <summary>
    /// Be in the dungeon number <see cref="StoryObjective.DungeonNumber"/> (normal or extreme) when its last boss falls.
    /// </summary>
    FinishDungeon,

    /// <summary>
    /// Kill the leaders of the <see cref="StoryObjective.Foes"/>, which the story summons for the player at
    /// <see cref="StoryObjective.SpotX"/>, <see cref="StoryObjective.SpotY"/> on the map <see cref="StoryObjective.MapNumber"/> while the mission is in progress.
    /// The <see cref="StoryObjective.Count"/> is the number of the foes.
    /// </summary>
    SummonedFoes,
}

/// <summary>
/// A foe which the story summons for a mission of the kind <see cref="StoryObjectiveKind.SummonedFoes"/>: a leader,
/// which the client shows as a boss, with its escort of normal monsters.
/// </summary>
/// <param name="Leader">The number of the monster of the leader.</param>
/// <param name="HealthMultiplier">The multiplier for the maximum health of the leader.</param>
/// <param name="CombatMultiplier">The multiplier for the damage and the defense of the leader.</param>
/// <param name="Escort">The number of the monster of the escort, or 0 for none.</param>
/// <param name="EscortCount">How many monsters escort the leader.</param>
/// <param name="FallsAtHealth">If above 0, the leader falls (it counts as killed and leaves the battle) when its health goes down to this
/// fraction of the maximum, e.g. 0.1 for Kundun, who can't be killed.</param>
public sealed record StoryFoe(short Leader, float HealthMultiplier = 1, float CombatMultiplier = 1, short Escort = 0, int EscortCount = 0, float FallsAtHealth = 0);

/// <summary>
/// The objective of a mission (<see cref="StoryStepKind.Errand"/>): each kill or finished dungeon gives the player one
/// <paramref name="ItemName"/>, until it has <paramref name="Count"/> of them. The items aren't items of the inventory,
/// the story counts them (see <see cref="StoryProgress.GetMissionCount"/>).
/// </summary>
/// <param name="Kind">What the player has to do.</param>
/// <param name="Count">How many times.</param>
/// <param name="ItemName">The name of what the player gets each time, for the messages and the tracker, e.g. "Escamas del sello".</param>
/// <param name="Hint">What the tracker tells while the player isn't done, e.g. "Lizard King Elite en Atlans".</param>
/// <param name="Target">The designation of the monster, for <see cref="StoryObjectiveKind.KillMonster"/>.</param>
/// <param name="MapNumber">The number of the map of the monster, for <see cref="StoryObjectiveKind.KillMonster"/>; -1 for every map.</param>
/// <param name="DungeonNumber">The number of the dungeon, for <see cref="StoryObjectiveKind.FinishDungeon"/>.</param>
/// <param name="Foes">The foes, for <see cref="StoryObjectiveKind.SummonedFoes"/>.</param>
/// <param name="SpotX">The x coordinate of the place where the <paramref name="Foes"/> appear.</param>
/// <param name="SpotY">The y coordinate of the place where the <paramref name="Foes"/> appear.</param>
public sealed record StoryObjective(
    StoryObjectiveKind Kind,
    int Count,
    string ItemName,
    string Hint,
    string? Target = null,
    short MapNumber = -1,
    byte DungeonNumber = 0,
    IReadOnlyList<StoryFoe>? Foes = null,
    byte SpotX = 0,
    byte SpotY = 0);

/// <summary>
/// The flags of a character in the story mode, kept in the attribute <see cref="Attributes.Stats.StoryFlags"/>.
/// </summary>
[Flags]
public enum StoryFlags
{
    /// <summary>
    /// No flag.
    /// </summary>
    None = 0,

    /// <summary>
    /// The character finished the dungeon of Devias (it was there when the last boss fell).
    /// </summary>
    DungeonFinished = 1,

    /// <summary>
    /// The stranger sent the letter in which he tells where he waits (before the duel of step 2).
    /// </summary>
    StrangerLetterSent = 2,

    /// <summary>
    /// The character accepted the mission of its next step (<see cref="StoryStepKind.Errand"/>).
    /// </summary>
    MissionAccepted = 4,

    /// <summary>
    /// The progress of the character counts the steps in the order since the first act of the second part (the missions
    /// 10 to 12 before the memory of the first seal, which was step 10 before). See <see cref="StoryProgress.GetFinishedStep"/>.
    /// </summary>
    SecondPartOrder = 8,

    /// <summary>
    /// The character went with Artorias in the step <see cref="StoryScript.Choice"/>.
    /// </summary>
    SideArtorias = 16,

    /// <summary>
    /// The character went with Lemuria in the step <see cref="StoryScript.Choice"/>.
    /// </summary>
    SideLemuria = 32,
}

/// <summary>
/// The family of a character class, which decides some texts of the story.
/// </summary>
public enum StoryClassFamily
{
    /// <summary>Dark Wizard, Soul Master, Grand Master.</summary>
    Wizard,

    /// <summary>Dark Knight, Blade Knight, Blade Master.</summary>
    Knight,

    /// <summary>Fairy Elf, Muse Elf, High Elf.</summary>
    Elf,

    /// <summary>Magic Gladiator, Duel Master.</summary>
    MagicGladiator,

    /// <summary>Dark Lord, Lord Emperor.</summary>
    DarkLord,

    /// <summary>Summoner, Bloody Summoner, Dimension Master.</summary>
    Summoner,

    /// <summary>Rage Fighter, Fist Master.</summary>
    RageFighter,
}

/// <summary>
/// What a text of the story may depend on.
/// </summary>
/// <param name="PlayerName">The name of the character.</param>
/// <param name="Family">The family of its class.</param>
/// <param name="HasClassChange">If set to <c>true</c>, the class has the first class change quest of Sebina.</param>
/// <param name="Teacher">The NPC with the first skill quest of the class, e.g. "Hanzo".</param>
/// <param name="TeacherPlace">The map of the <paramref name="Teacher"/>, e.g. "Lorencia".</param>
/// <param name="Side">The side which the player chose in the step <see cref="StoryScript.Choice"/>.</param>
public sealed record StoryTextContext(string PlayerName, StoryClassFamily Family, bool HasClassChange, string Teacher, string TeacherPlace, StorySide Side = StorySide.None);

/// <summary>
/// A step of the story: a scene with an actor, which a player can play when it finished the previous steps and meets
/// the requirements of the <see cref="StoryConfiguration"/>.
/// </summary>
/// <param name="Number">The number, starting with 1; the steps are played in this order.</param>
/// <param name="Chapter">The title of the chapter, e.g. for the tracker.</param>
/// <param name="Actor">The actor of the scene.</param>
/// <param name="Kind">What the player does.</param>
/// <param name="AcceptLabel">The text of the button which finishes the step, or starts the duel.</param>
/// <param name="Text">The paragraphs which the actor says.</param>
/// <param name="LockedText">What the actor says when the player doesn't meet the requirements yet.</param>
/// <param name="Reward">The message when the step is finished (without accents: it's a message of the chat), or <c>null</c>.</param>
/// <param name="Memory">The memory which the seer shows in a step of the kind <see cref="StoryStepKind.Memory"/>.</param>
/// <param name="KalimaLevel">The level of Kalima (1 to 7) where the seer shows the <paramref name="Memory"/>; the seers of
/// the deeper levels show it too, for players whose resets already took them further.</param>
/// <param name="Objective">What the player has to do in a step of the kind <see cref="StoryStepKind.Errand"/>.</param>
/// <param name="ProgressText">What the actor of a mission says while the player isn't done.</param>
/// <param name="TurnInText">What the actor of a mission says when the player comes back with the objective done.</param>
/// <param name="TurnInLabel">The text of the button which finishes a mission.</param>
/// <param name="Place">Where the actor stands, for the tracker; <c>null</c> for the usual place of the actor.</param>
/// <param name="TurnInActor">The actor to whom the player brings a mission, if it's another one than <paramref name="Actor"/>.</param>
/// <param name="DuelAfterTurnIn">If set to <c>true</c>, the button of <paramref name="TurnInText"/> starts a duel against the
/// stranger (see <see cref="StoryConfiguration.ArtoriasDuelLevel"/>), and winning it leads to <paramref name="AfterDuelText"/>.</param>
/// <param name="AfterDuelText">What the actor says after the duel of the mission; the button of its last page finishes the step.</param>
/// <param name="SecondActor">The other actor of a step of the kind <see cref="StoryStepKind.Choice"/>.</param>
/// <param name="SecondText">What the <paramref name="SecondActor"/> says in a step of the kind <see cref="StoryStepKind.Choice"/>.</param>
/// <param name="SecondAcceptLabel">The text of the button with which the player goes with the <paramref name="SecondActor"/>.</param>
/// <param name="Side">The side of the step: only the players of this side play it, the others skip it (<see cref="StorySide.None"/> for everyone).</param>
public sealed record StoryStep(
    int Number,
    string Chapter,
    StoryActor Actor,
    StoryStepKind Kind,
    string AcceptLabel,
    Func<StoryTextContext, IReadOnlyList<string>> Text,
    string LockedText,
    string? Reward,
    StoryMemory? Memory = null,
    int KalimaLevel = 0,
    StoryObjective? Objective = null,
    string? ProgressText = null,
    Func<StoryTextContext, IReadOnlyList<string>>? TurnInText = null,
    string? TurnInLabel = null,
    string? Place = null,
    StoryActor? TurnInActor = null,
    bool DuelAfterTurnIn = false,
    Func<StoryTextContext, IReadOnlyList<string>>? AfterDuelText = null,
    StoryActor? SecondActor = null,
    Func<StoryTextContext, IReadOnlyList<string>>? SecondText = null,
    string? SecondAcceptLabel = null,
    StorySide Side = StorySide.None);

/// <summary>
/// A button of a <see cref="StoryScene"/>.
/// </summary>
/// <param name="Id">The id which the client sends back with <c>/historia</c>; 0 just closes the scene.</param>
/// <param name="Label">The text.</param>
public readonly record struct StoryButton(byte Id, string Label)
{
    /// <summary>
    /// The id of the button which closes the scene without telling the server.
    /// </summary>
    public const byte CloseId = 0;

    /// <summary>
    /// The id of the button which finishes a <see cref="StoryStepKind.Talk"/> step.
    /// </summary>
    public const byte FinishId = 1;

    /// <summary>
    /// The id of the button which starts the duel of a <see cref="StoryStepKind.Duel"/> step.
    /// </summary>
    public const byte DuelId = 2;

    /// <summary>
    /// The id of the button of the seer which starts a memory (see <see cref="StoryMemory"/>).
    /// </summary>
    public const byte MemoryId = 3;

    /// <summary>
    /// The id of the button which accepts the mission of a <see cref="StoryStepKind.Errand"/> step.
    /// </summary>
    public const byte AcceptId = 4;

    /// <summary>
    /// The id of the button with which the player goes with the actor of the scene, in a step of the kind <see cref="StoryStepKind.Choice"/>.
    /// </summary>
    public const byte ChooseId = 5;
}

/// <summary>
/// A scene of the story, which the client (cinematicas.dll) shows in first person: the actor says the pages one after
/// another, and the last page has the buttons.
/// </summary>
/// <param name="Title">The name of the actor.</param>
/// <param name="Pages">The pages of text.</param>
/// <param name="Buttons">The buttons of the last page.</param>
/// <param name="Note">A note below the text of the last page, e.g. the missing requirement, or <c>null</c>.</param>
public sealed record StoryScene(string Title, IReadOnlyList<string> Pages, IReadOnlyList<StoryButton> Buttons, string? Note);
