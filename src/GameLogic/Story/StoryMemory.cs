// <copyright file="StoryMemory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

using MUnique.OpenMU.GameLogic.Spectres;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// An actor of a <see cref="StoryMemory"/>: a character with its class and equipment, see <see cref="RivalPlayer"/>.
/// </summary>
/// <param name="Name">The short name, which is the name of the character for the clients (at most 10 characters).</param>
/// <param name="Title">The name which the client shows above the actor and in the dialogue box.</param>
/// <param name="Kind">The kind, which is the class.</param>
/// <param name="ItemLevel">The level of the items.</param>
/// <param name="Equipment">The items, as group and number.</param>
/// <param name="Spot">Where the actor stands when it appears.</param>
/// <param name="LooksAt">The point which the actor faces when it appears.</param>
/// <param name="IsSitting">If set to <c>true</c>, the actor sits (on the chair of its spot).</param>
/// <param name="EntersAtLine">The index of the line at which the actor appears; 0 if it's there from the start.</param>
/// <param name="WalksTo">Where the actor walks to after it appeared, or <c>null</c>.</param>
/// <param name="NpcNumber">If above 0, the actor is an NPC with the look of this monster number (for example an NPC of a town)
/// instead of a character; then <paramref name="Kind"/>, <paramref name="ItemLevel"/> and <paramref name="Equipment"/> don't matter,
/// and the NPC doesn't move, unless it's a monster (it can walk and leave with the cues).</param>
/// <param name="IsVoice">If set to <c>true</c>, the actor is only a voice: it says lines, but it never appears on the stage.</param>
public sealed record StoryMemoryActor(
    string Name,
    string Title,
    SpectreKind Kind,
    byte ItemLevel,
    IReadOnlyList<(byte Group, short Number)> Equipment,
    Point Spot,
    Point LooksAt,
    bool IsSitting = false,
    int EntersAtLine = 0,
    Point? WalksTo = null,
    short NpcNumber = 0,
    bool IsVoice = false)
{
    /// <summary>
    /// Gets a value indicating whether the actor is an NPC, see <see cref="NpcNumber"/>.
    /// </summary>
    public bool IsNpc => this.NpcNumber > 0;

    /// <summary>
    /// Gets a value indicating whether the actor is a character with class and equipment.
    /// </summary>
    public bool IsCharacter => !this.IsNpc && !this.IsVoice;
}

/// <summary>
/// A line of a <see cref="StoryMemory"/>.
/// </summary>
/// <param name="Actor">The index of the actor who says it.</param>
/// <param name="Text">The text (Latin-1).</param>
/// <param name="Sound">The sound of the client which starts when the line is shown (it replaces the one before), or <c>null</c>
/// to keep the one which plays. The sound of the first line is <see cref="StoryMemory.Sound"/>.</param>
/// <param name="LoopsSound">If set to <c>false</c>, the <paramref name="Sound"/> plays once and silence follows.</param>
public sealed record StoryMemoryLine(int Actor, string Text, string? Sound = null, bool LoopsSound = true);

/// <summary>
/// What an actor does in a <see cref="StoryMemoryCue"/>.
/// </summary>
public enum StoryMemoryCueKind
{
    /// <summary>
    /// The actor plays an animation (<see cref="StoryMemoryCue.Animation"/>). If it's a pose which lasts, like kneeling,
    /// it's shown again to the clients which see the actor later.
    /// </summary>
    Animate,

    /// <summary>
    /// The actor gets up from its pose and stands.
    /// </summary>
    StandUp,

    /// <summary>
    /// The actor turns towards <see cref="StoryMemoryCue.Target"/>, without moving.
    /// </summary>
    Turn,

    /// <summary>
    /// The actor walks to <see cref="StoryMemoryCue.Target"/>.
    /// </summary>
    Walk,

    /// <summary>
    /// The actor walks to <see cref="StoryMemoryCue.Target"/> and disappears there, for example through a door.
    /// </summary>
    Leave,

    /// <summary>
    /// The actor casts the skill <see cref="StoryMemoryCue.Skill"/> towards <see cref="StoryMemoryCue.TargetActor"/>: the
    /// clients show its animation, nobody gets hurt.
    /// </summary>
    Cast,

    /// <summary>
    /// The actor binds <see cref="StoryMemoryCue.TargetActor"/> with the chains of light of the Illusion Temple (its skill
    /// "Spell of Restriction"); the chains are cast again every few seconds until an <see cref="Unchain"/> or a
    /// <see cref="Petrify"/> of the target.
    /// </summary>
    Chain,

    /// <summary>
    /// A chain (drawn by cinematicas.dll) binds the actor to a point of the floor (<see cref="StoryMemoryCue.Target"/>,
    /// the corner between four tiles), <see cref="StoryMemoryCue.Seconds"/> after the line is shown, until a
    /// <see cref="Petrify"/> of the actor.
    /// </summary>
    ChainToPoint,

    /// <summary>
    /// The chains of the actor (see <see cref="Chain"/>) aren't cast again.
    /// </summary>
    Unchain,

    /// <summary>
    /// The actor turns into stone (cinematicas.dll): it keeps its pose, and its body gets the texture of stone in
    /// <see cref="StoryMemoryCue.Seconds"/>.
    /// </summary>
    Petrify,
}

/// <summary>
/// Something which an actor of a <see cref="StoryMemory"/> does when the client shows a line.
/// </summary>
/// <param name="Line">The index of the line.</param>
/// <param name="Actor">The index of the actor.</param>
/// <param name="Kind">What the actor does.</param>
/// <param name="Target">Where the actor walks to (<see cref="StoryMemoryCueKind.Walk"/>, <see cref="StoryMemoryCueKind.Leave"/>) or looks at (<see cref="StoryMemoryCueKind.Turn"/>).</param>
/// <param name="Animation">The animation, for <see cref="StoryMemoryCueKind.Animate"/>.</param>
/// <param name="Holds">If set to <c>true</c>, the <paramref name="Animation"/> is a pose which the actor keeps until the next cue.</param>
/// <param name="TargetActor">The index of the actor at which a <see cref="StoryMemoryCueKind.Cast"/> or a <see cref="StoryMemoryCueKind.Chain"/> aims.</param>
/// <param name="Skill">The number of the skill of a <see cref="StoryMemoryCueKind.Cast"/>.</param>
/// <param name="Seconds">How long a <see cref="StoryMemoryCueKind.Petrify"/> takes until the actor is all stone, or how long after the line a <see cref="StoryMemoryCueKind.ChainToPoint"/> starts.</param>
public sealed record StoryMemoryCue(int Line, int Actor, StoryMemoryCueKind Kind, Point? Target = null, byte Animation = 0, bool Holds = false, int TargetActor = -1, short Skill = 0, float Seconds = 3);

/// <summary>
/// The camera of a <see cref="StoryMemory"/>: it doesn't move, and looks at a point of the map like the camera of the game
/// looks at the character, but turned.
/// </summary>
/// <param name="Target">The point of the map at which the camera looks.</param>
/// <param name="Height">The height of the ground at the <paramref name="Target"/>, in units of the client (100 per tile).</param>
/// <param name="Yaw">The direction in which the camera looks, in degrees: 0 looks towards +Y, 90 towards +X. The camera of the game has -45.</param>
/// <param name="Tilt">The angle between the camera and the vertical, in degrees: 0 looks down, 90 to the horizon. The camera of the game has 48.5.</param>
/// <param name="Distance">The distance between the camera and the <paramref name="Target"/>, in units of the client.</param>
public sealed record StoryMemoryCamera(Point Target, short Height, short Yaw, float Tilt, short Distance);

/// <summary>
/// A memory of the story mode: a scene of the past which a player watches, played by actors in an instance of a map
/// (<see cref="StorySceneContext"/>). The client (cinematicas.dll) shows it with a fixed camera and the dialogue box of the
/// story; the player only goes on to the next line.
/// </summary>
/// <param name="Title">The title, which the player sees when the scene starts (without accents: a message of the game).</param>
/// <param name="ViewerSpot">Where the (hidden) character of the player stands: the actors must be in its view range.</param>
/// <param name="Camera">The camera.</param>
/// <param name="Actors">The actors.</param>
/// <param name="Lines">The lines, in their order.</param>
/// <param name="EndLabel">The text of the button after the last line.</param>
/// <param name="Sound">The sound of the client which replaces the music of the map during the memory (a path below the folder of the client), or <c>null</c>.</param>
/// <param name="Cues">What the actors do at the lines, or <c>null</c>.</param>
/// <param name="StageLevel">The game level of the definition of the stage (a mini game of the type
/// <see cref="MiniGameType.StoryScene"/>): 1 is the instance of Devias, 2 the one of the Lost Tower.</param>
public sealed record StoryMemory(
    string Title,
    Point ViewerSpot,
    StoryMemoryCamera Camera,
    IReadOnlyList<StoryMemoryActor> Actors,
    IReadOnlyList<StoryMemoryLine> Lines,
    string EndLabel,
    string? Sound = null,
    IReadOnlyList<StoryMemoryCue>? Cues = null,
    byte StageLevel = 1)
{
    /// <summary>
    /// The name of the NPC at the entrance of each level of Kalima which shows the memories.
    /// </summary>
    public const string SeerName = "Vidente";

    /// <summary>
    /// The number of the map of the <see cref="Sacrifice"/>: Devias.
    /// </summary>
    public const short SacrificeMapNumber = 2;

    private const int Muren = 0;
    private const int Etramu = 1;
    private const int Mephis = 2;

    private const int SealMephis = 0;
    private const int SealEtramu = 1;
    private const int SealMuren = 2;
    private const int FirstMage = 3;
    private const int Secneum = 7;
    private const int FirstShadow = 8;

    private const int WeddingEntrance = 6;

    private const int BrideStone = 0;
    private const int BrideLemuria = 1;
    private const int BrideSecneum = 2;
    private const int BrideKundun = 3;
    private const int BrideShadow = 4;
    private const int BrideGaion = 5;
    private const int BrideBreak = 5;
    private const int BrideDrop = 11;

    private const int StandKundun = 0;
    private const int StandGaion = 1;
    private const int StandGuard = 2;
    private const int StandArtorias = 4;
    private const int StandSecneum = 5;

    private const int SealedKundun = 0;
    private const int SealedEtramu = 1;
    private const int SealedMuren = 2;
    private const int SealedMage = 3;
    private const int SealedSecneum = 5;
    private const int SealedLemuria = 6;
    private const int SealedLemuriaEnters = 15;
    private const int DepartureRunedil = 0;
    private const int DepartureArtorias = 1;
    private const int DepartureMuren = 2;
    private const int ClimaxKundun = 0;
    private const int ClimaxArtorias = 1;
    private const int ClimaxSecneum = 2;
    private const int ClimaxLemuria = 3;
    private const int ClimaxSebina = 4;
    private const int SealClimaxLemuriaEnters = 5;
    private const int SealClimaxSacrifice = 6;
    private const int BondClimaxArtoriasEnters = 6;
    private const int BondClimaxSacrifice = 8;
    private const int Groom = 0;
    private const int WeddingBride = 1;
    private const int Seliane = 2;
    private const int Daveth = 3;
    private const int Ilsa = 4;
    private const int Kreol = 5;
    private const int Bishop = 6;

    /// <summary>
    /// The number of the map of the <see cref="Seal"/>: the Lost Tower.
    /// </summary>
    public const short SealMapNumber = 4;

    /// <summary>
    /// The game level of the stage of the <see cref="Seal"/> (the instance of the Lost Tower).
    /// </summary>
    public const byte SealStageLevel = 2;

    /// <summary>
    /// The numbers of the maps of Kalima 1 to 7: the seer stands at the entrance of each level, and the memory of a step
    /// is shown on its level (<see cref="StoryStep.KalimaLevel"/>) and on the deeper ones.
    /// </summary>
    public static IReadOnlyList<short> KalimaMapNumbers { get; } = [24, 25, 26, 27, 28, 29, 36];

    /// <summary>
    /// Gets what the seer says before it shows the <see cref="Sacrifice"/>.
    /// </summary>
    public static IReadOnlyList<string> SeerText { get; } =
    [
        "Kalima no es un lugar: es una herida. Son las tierras que el sello arrancó del mundo hace mil años, y sus piedras todavía recuerdan lo que vieron. Cuanto más hondo bajes, más viejos serán los recuerdos que guardan. Yo solo aprendí a escucharlos.",
        "En este primer nivel hay uno que no deja de volver: una sala de piedra en el norte helado, un rey en su trono y una decisión que cambió el destino del continente. Puedo mostrártelo, si quieres verlo.",
    ];

    /// <summary>
    /// Gets what the seer says before it shows the <see cref="Wedding"/>.
    /// </summary>
    public static IReadOnlyList<string> WeddingSeerText { get; } =
    [
        "Bajaste un nivel más, y las piedras hablan de algo más viejo todavía. Antes del trono y del sacrificio hubo una iglesia en Devias, llena de flores, y una promesa que nunca llegó a cumplirse.",
        "Es un recuerdo triste. Pero si quieres entender lo que vino después, tienes que verlo. ¿Te lo muestro?",
    ];

    /// <summary>
    /// Gets what the seer says before it shows the <see cref="Seal"/>.
    /// </summary>
    public static IReadOnlyList<string> SealSeerText { get; } =
    [
        "Las piedras de este nivel están frías, y no por la profundidad. Guardan el recuerdo de un rito en una torre de fuego, la noche en que el Imperio encerró al titán.",
        "Ahí vas a escuchar un nombre que el Imperio quiso borrar. Mira con atención. ¿Te lo muestro?",
    ];

    /// <summary>
    /// Gets what the seer says before it shows the <see cref="Bride"/> memory.
    /// </summary>
    public static IReadOnlyList<string> BrideSeerText { get; } =
    [
        "Aquí abajo las piedras tiemblan. Recuerdan una noche, poco después del sello, en que alguien bajó sola a lo más hondo de la torre. Buscaba a quien amaba, y no le importaba lo que tuviera que romper para encontrarlo.",
        "Lo que viene después de esa noche lo pagaron muchos. ¿Te lo muestro?",
    ];

    /// <summary>
    /// Gets what the seer says before it shows the <see cref="LastStand"/> memory.
    /// </summary>
    public static IReadOnlyList<string> GaionSeerText { get; } =
    [
        "Estas piedras huelen a hierro. Recuerdan la noche del cuerno de guerra: un general que bajó a la torre con lo que le quedaba de guardia, para que nada saliera de esa sala.",
        "Y recuerdan a un muchacho que no debía estar allí. ¿Te lo muestro?",
    ];

    /// <summary>
    /// Gets what the seer says before it shows the <see cref="ThousandYears"/> memory.
    /// </summary>
    public static IReadOnlyList<string> ThousandYearsSeerText { get; } =
    [
        "Este nivel no es tierra como la de arriba. Es tierra arrancada. ¿Nunca te preguntaste por qué Kalima flota sobre la nada?",
        "Te lo dije la primera vez: Kalima no es un lugar, es una herida. Ahora vas a ver quién la abrió. ¿Te lo muestro?",
    ];

    /// <summary>
    /// Gets what the seer says before it shows the <see cref="Departure"/> memory.
    /// </summary>
    public static IReadOnlyList<string> DepartureSeerText { get; } =
    [
        "Llegaste al fondo. Estas son las piedras más viejas de Kalima, y la última cosa que recuerdan de arriba es una iglesia vacía, la noche después del sello.",
        "Un emperador, un mago de las dimensiones y un muchacho que acababa de perder a su padre. Lo que decidieron esa noche te trajo hasta aquí. ¿Te lo muestro?",
    ];

    /// <summary>
    /// Gets what the seer says when the player watches a memory again.
    /// </summary>
    public static IReadOnlyList<string> SeerAgainText { get; } =
    [
        "Los recuerdos no se gastan. Si quieres, las piedras de Kalima pueden mostrártelo otra vez.",
    ];

    /// <summary>
    /// Gets the level of Kalima (1 to 7) of a map.
    /// </summary>
    /// <param name="mapNumber">The number of the map.</param>
    /// <returns>The level, or 0 if the map isn't Kalima.</returns>
    public static int GetKalimaLevel(short mapNumber)
    {
        for (var i = 0; i < KalimaMapNumbers.Count; i++)
        {
            if (KalimaMapNumbers[i] == mapNumber)
            {
                return i + 1;
            }
        }

        return 0;
    }

    /// <summary>
    /// The animation of a character which falls on its knees: the one of sitting, which on flat ground is a kneel.
    /// </summary>
    public const byte KneelAnimation = 0x80;

    /// <summary>
    /// The animation of a character which cries.
    /// </summary>
    public const byte CryAnimation = 0x89;

    /// <summary>
    /// The number of the NPC whose look the bishop of the <see cref="Wedding"/> has: the Seed Master.
    /// </summary>
    public const short BishopLookNumber = 452;

    /// <summary>
    /// The number of the monster whose look the shadows of Secneum in the <see cref="Seal"/> have: the Shadow of the Lost Tower.
    /// </summary>
    public const short ShadowLookNumber = 36;

    /// <summary>
    /// The number of the monster whose look Kundun has in the memories after the seal breaks (Kalima 4 on): Illusion of
    /// Kundun 7, the boss of Kalima 7.
    /// </summary>
    public const short KundunLookNumber = 275;

    /// <summary>
    /// The skill which the mages of the <see cref="Seal"/> cast at Mephis: Aqua Beam.
    /// </summary>
    public const short AquaBeamSkill = 12;

    /// <summary>
    /// The skill which Lemuria casts at the stone in the <see cref="Bride"/>: Heal, the magic of an elf without a weapon.
    /// </summary>
    public const short HealSkill = 26;

    /// <summary>
    /// The skill which Etramu casts at Mephis when the seal closes: Lightning.
    /// </summary>
    public const short LightningSkill = 3;

    /// <summary>
    /// The skill which Runedil casts at Artorias when he sends him through the time: Sleep, the purple magic of a summoner.
    /// </summary>
    public const short SleepSkill = 219;

    /// <summary>
    /// The animation of a character which stands, which ends a pose.
    /// </summary>
    public const byte StandAnimation = 0x7A;

    /// <summary>
    /// The equipment of the general Gaion, a magic gladiator: the Volcano set (gladiators wear no helm) and an Explosion Blade.
    /// </summary>
    public static readonly IReadOnlyList<(byte Group, short Number)> GaionEquipment = [(8, 32), (9, 32), (10, 32), (11, 32), (0, 23)];

    /// <summary>
    /// Gets the first memory: in the throne room of the castle of Devias, a thousand years ago, Emperor Muren Rexmillon and
    /// the wizard Etramu Renos have run out of ways to contain the titan Secneum, and Mephis offers himself as the sacrifice.
    /// </summary>
    /// <remarks>
    /// The throne room: the hall at 218..231 / 225..238 of Devias. Its doors are at 224..227 / 222..224, the carpet runs
    /// along +Y from the doors to the dais with the two thrones (chairs at 225 and 226 / 237, which face the doors).
    /// The camera is turned like in the picture of the request: the dais at the top left, the doors at the bottom right.
    /// </remarks>
    public static StoryMemory Sacrifice { get; } = new(
        "Hace mil años, en el castillo de Devias...",
        new Point(225, 231),
        new StoryMemoryCamera(new Point(226, 232), 165, 60, 48.5f, 1150),
        [
            // Glorious set; a king needs no weapon on his throne.
            new StoryMemoryActor("Muren", "Rey Muren Rexmillon", SpectreKind.Lord, 13, [(7, 38), (8, 38), (9, 38), (10, 38), (11, 38)], new Point(225, 237), new Point(225, 230), IsSitting: true),

            // Venom Mist set and Platina Staff.
            new StoryMemoryActor("Etramu", "Etramu Renos", SpectreKind.Mage, 13, [(7, 30), (8, 30), (9, 30), (10, 30), (11, 30), (5, 13)], new Point(227, 234), new Point(225, 237)),

            // Legendary set and Legendary Staff. He comes in through the doors.
            new StoryMemoryActor("Mephis", "Mephis", SpectreKind.Mage, 13, [(7, 3), (8, 3), (9, 3), (10, 3), (11, 3), (5, 5)], new Point(225, 219), new Point(225, 237), EntersAtLine: 8, WalksTo: new Point(225, 230)),
        ],
        [
            new(Muren, "Dímelo sin rodeos, Etramu. ¿Cuánto tiempo le queda al sello?"),
            new(Etramu, "Días, majestad. Quizás menos. Las runas de contención se quiebran más rápido de lo que podemos restaurarlas. Secneum está despertando."),
            new(Muren, "Entonces refuércenlas. Tienes a todos los magos del Imperio a tu disposición."),
            new(Etramu, "Ya lo intentamos todo: los sellos de luz, las cadenas rúnicas, las barreras de los antiguos. Nada resiste. No quedan más alternativas."),
            new(Muren, "Siempre queda otra alternativa."),
            new(Etramu, "Esta vez no. El colapso es inminente. Solo nos queda el rito antiguo: encerrar al titán dentro de un recipiente vivo. Un sacrificio."),
            new(Muren, "¿Y quién podría contener a un titán sin ser consumido en el acto?"),
            new(Etramu, "Alguien con un poder que casi no existe en este mundo. Y debemos encontrarlo pronto, antes de que no quede continente que salvar."),
            new(Mephis, "No hace falta que sigan buscando."),
            new(Etramu, "¡Mephis! Esta audiencia no te concierne."),
            new(Mephis, "Me concierne más que a nadie. Puedo sentirla, majestad: la energía oscura invade el continente como una marea, y cada noche está más cerca."),
            new(Mephis, "Sé lo que exige el rito. Y sé que soy el único capaz de evitar la devastación."),
            new(Mephis, "Estoy listo para el sacrificio."),
        ],
        "Volver a Kalima",
        "Data\\Sound\\RecuerdoSacrificio.wav"); // a file of the PeroniaMU client, not of the original one

    /// <summary>
    /// Gets the second memory (shown in Kalima 2, although it happened before the <see cref="Sacrifice"/>): in the church
    /// of Devias, Mephis and Lemuria are getting married, when Mephis feels Secneum awake and leaves the altar.
    /// </summary>
    /// <remarks>
    /// The church: the nave at 13..29 / 24..27 of Devias, between two rows of pillars (y 23 and 28). The altar is at
    /// 12 / 24..27 with room for the bishop behind it (10..11 / 25..26), the door is at its other end (30 / 24..27).
    /// </remarks>
    public static StoryMemory Wedding { get; } = new(
        "Hace mil años, en la iglesia de Devias...",
        new Point(20, 21),
        new StoryMemoryCamera(new Point(15, 26), 165, -45, 48.5f, 1350),
        [
            // Legendary set, like in the memory of the sacrifice, but no staff at his wedding.
            new StoryMemoryActor("Mephis", "Mephis", SpectreKind.Mage, 13, [(7, 3), (8, 3), (9, 3), (10, 3), (11, 3)], new Point(29, 26), new Point(13, 26), EntersAtLine: WeddingEntrance, WalksTo: new Point(15, 26)),

            // Guardian set.
            new StoryMemoryActor("Lemuria", "Lemuria", SpectreKind.Elf, 13, [(7, 14), (8, 14), (9, 14), (10, 14), (11, 14)], new Point(29, 25), new Point(13, 25), EntersAtLine: WeddingEntrance, WalksTo: new Point(15, 25)),

            // The guests outside the carpet, behind the pillars, who whisper about the bride and the groom.
            new StoryMemoryActor("Seliane", "Dama Seliane", SpectreKind.Elf, 9, [(7, 19), (8, 19), (9, 19), (10, 19), (11, 19)], new Point(18, 22), new Point(19, 22)),
            new StoryMemoryActor("Daveth", "Sir Daveth", SpectreKind.Warrior, 9, [(7, 1), (8, 1), (9, 1), (10, 1), (11, 1)], new Point(19, 22), new Point(18, 22)),
            new StoryMemoryActor("Ilsa", "Ilsa, la invocadora", SpectreKind.Summoner, 9, [(7, 40), (8, 40), (9, 40), (10, 40), (11, 40)], new Point(18, 29), new Point(19, 29)),
            new StoryMemoryActor("Kreol", "Baron Kreol", SpectreKind.Lord, 9, [(7, 25), (8, 25), (9, 25), (10, 25), (11, 25)], new Point(19, 29), new Point(18, 29)),

            // The bishop behind the altar: an NPC with the look of the Seed Master.
            new StoryMemoryActor("Obispo", "Obispo", SpectreKind.Mage, 0, [], new Point(11, 26), new Point(13, 26), NpcNumber: BishopLookNumber),
        ],
        [
            new(Seliane, "¿Ya lo viste? Dicen que el novio es Mephis en persona."),
            new(Daveth, "El mismo. Uno de los magos más poderosos del Imperio, y de los más especiales. Ni los sabios de la torre de Etramu entienden del todo de dónde saca su poder."),
            new(Ilsa, "¿Y la novia? Me contaron que llegó a su torre siendo apenas una aprendiz."),
            new(Kreol, "Lemuria. Primero fue su discípula, después su amante, y hoy será su esposa. Y no te dejes engañar por el vestido: su poder no se queda atrás del de él."),
            new(Seliane, "Que los dioses protejan Devias el día que esos dos discutan..."),
            new(Daveth, "Silencio. Ya empieza."),
            new(Bishop, "Queridos hermanos: bajo la luz del Imperio nos reunimos hoy para unir en matrimonio a Mephis y a Lemuria. Que se acerquen los novios.", "Data\\Sound\\BodaCeremonia.wav"),
            new(Bishop, "Mephis, Lemuria: el camino que los trajo hasta este altar empezó entre libros y hechizos, en una torre donde uno enseñaba y la otra aprendía. Hoy ese camino se vuelve uno solo."),
            new(Bishop, "Que el lazo que hoy los une sea más fuerte que cualquier sello y más duradero que cualquier hechizo."),
            new(Bishop, "Lemuria, ¿aceptas a Mephis como esposo, para caminar a su lado en la luz y en la oscuridad, hasta el final de tus días?"),
            new(WeddingBride, "Acepto. Hoy, mañana y siempre."),
            new(Bishop, "Mephis, ¿aceptas a Lemuria como esposa, para caminar a su lado en la luz y en la oscuridad, hasta el final de tus días?"),
            new(Groom, "Yo... ¡Ngh!", "Data\\Sound\\BodaPresencia.wav"),
            new(WeddingBride, "¡Mephis! ¿Qué te pasa? ¡Mírame!"),
            new(Groom, "Esa presencia... La siento bajo la tierra, como una marea negra que sube. Es Secneum. Está despertando."),
            new(Groom, "Lemuria... perdóname, mi amor. Tengo un deber que cumplir, y no puede esperar."),
            new(WeddingBride, "¿Un deber? ¡Mephis, es nuestra boda! ¡No te vayas!"),
            new(Groom, "Perdóname."),
            new(WeddingBride, "No... no, no... ¡Mephis!", "Data\\Sound\\BodaLlanto.wav"),
            new(WeddingBride, "Te esperé toda mi vida... y te vas así, sin mirar atrás..."),
            new(WeddingBride, "No. No voy a perderte. No me importa lo que cueste ni cuánto tenga que esperar. Te juro que no voy a perderte."),
            new(WeddingBride, "Espérame, Mephis."),
        ],
        "Volver a Kalima",
        "Data\\Sound\\BodaSusurros.wav", // files of the PeroniaMU client, not of the original one
        [
            // The guests stop whispering and look at the carpet, where the bride and the groom come in.
            new(WeddingEntrance, Seliane, StoryMemoryCueKind.Turn, new Point(18, 26)),
            new(WeddingEntrance, Daveth, StoryMemoryCueKind.Turn, new Point(19, 26)),
            new(WeddingEntrance, Ilsa, StoryMemoryCueKind.Turn, new Point(18, 25)),
            new(WeddingEntrance, Kreol, StoryMemoryCueKind.Turn, new Point(19, 25)),

            // When the groom falls, the guests look at the altar.
            new(12, Seliane, StoryMemoryCueKind.Turn, new Point(15, 25)),
            new(12, Daveth, StoryMemoryCueKind.Turn, new Point(15, 25)),
            new(12, Ilsa, StoryMemoryCueKind.Turn, new Point(15, 26)),
            new(12, Kreol, StoryMemoryCueKind.Turn, new Point(15, 26)),

            // He falls on his knees, then gets up, takes a breath and leaves the church.
            new(12, Groom, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),
            new(15, Groom, StoryMemoryCueKind.StandUp),
            new(17, Groom, StoryMemoryCueKind.Leave, new Point(30, 26)),

            // She falls on her knees and cries there (the animation of crying would get her up), then gets up and follows him.
            new(18, WeddingBride, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),
            new(20, WeddingBride, StoryMemoryCueKind.StandUp),
            new(21, WeddingBride, StoryMemoryCueKind.Leave, new Point(30, 25)),
        ]);

    /// <summary>
    /// Gets the third memory (shown in Kalima 3): in the hall of the four pits of fire of the Lost Tower, Etramu and four
    /// mages of the Empire bind Secneum to Mephis with the chains of light, Mephis tells his whole name (Mephis Kundun) and
    /// turns into stone.
    /// </summary>
    /// <remarks>
    /// The hall (client EncTerrain5.att): four pits at 25..28 / 207..210, 32..35 / 207..210, 25..28 / 214..217 and
    /// 32..35 / 214..217, around a cross of walkways (29..31 / 206..218 and 21..39 / 211..213) with the middle at 30 / 212.
    /// The floor is at the height 218. The camera looks to the north, so Etramu and the emperor stand at the left (west).
    /// </remarks>
    public static StoryMemory Seal { get; } = new(
        "Hace mil años, en la Torre Perdida...",
        new Point(27, 212),
        new StoryMemoryCamera(new Point(28, 212), 218, 0, 48.5f, 1500),
        [
            // Legendary set and Legendary Staff, like in the memory of the sacrifice. He faces Etramu.
            new StoryMemoryActor("Mephis", "Mephis", SpectreKind.Mage, 13, [(7, 3), (8, 3), (9, 3), (10, 3), (11, 3), (5, 5)], new Point(30, 212), new Point(25, 212)),

            // Venom Mist set and Platina Staff.
            new StoryMemoryActor("Etramu", "Etramu Renos", SpectreKind.Mage, 13, [(7, 30), (8, 30), (9, 30), (10, 30), (11, 30), (5, 13)], new Point(25, 212), new Point(30, 212)),

            // Glorious set; he only watches, a step behind Etramu.
            new StoryMemoryActor("Muren", "Emperador Muren", SpectreKind.Lord, 13, [(7, 38), (8, 38), (9, 38), (10, 38), (11, 38)], new Point(24, 213), new Point(30, 212)),

            // The four mages of the Empire, one at each pit: Sphinx set and Gorgon Staff.
            new StoryMemoryActor("Mago1", "Mago del Imperio", SpectreKind.Mage, 9, [(7, 7), (8, 7), (9, 7), (10, 7), (11, 7), (5, 4)], new Point(29, 209), new Point(30, 212)),
            new StoryMemoryActor("Mago2", "Mago del Imperio", SpectreKind.Mage, 9, [(7, 7), (8, 7), (9, 7), (10, 7), (11, 7), (5, 4)], new Point(31, 209), new Point(30, 212)),
            new StoryMemoryActor("Mago3", "Mago del Imperio", SpectreKind.Mage, 9, [(7, 7), (8, 7), (9, 7), (10, 7), (11, 7), (5, 4)], new Point(29, 215), new Point(30, 212)),
            new StoryMemoryActor("Mago4", "Mago del Imperio", SpectreKind.Mage, 9, [(7, 7), (8, 7), (9, 7), (10, 7), (11, 7), (5, 4)], new Point(31, 215), new Point(30, 212)),

            // The titan has no body of its own: it talks from the pits.
            new StoryMemoryActor("Secneum", "Secneum", SpectreKind.Mage, 0, [], new Point(30, 212), new Point(30, 212), IsVoice: true),

            // Its shadows rise from the pits (on the lava, next to the mages: the server puts them there after the spawn on
            // a walkable spot) and go into Mephis.
            new StoryMemoryActor("Sombra1", "Sombra", SpectreKind.Mage, 0, [], new Point(28, 209), new Point(30, 212), EntersAtLine: 5, NpcNumber: ShadowLookNumber),
            new StoryMemoryActor("Sombra2", "Sombra", SpectreKind.Mage, 0, [], new Point(32, 209), new Point(30, 212), EntersAtLine: 5, NpcNumber: ShadowLookNumber),
            new StoryMemoryActor("Sombra3", "Sombra", SpectreKind.Mage, 0, [], new Point(28, 215), new Point(30, 212), EntersAtLine: 5, NpcNumber: ShadowLookNumber),
            new StoryMemoryActor("Sombra4", "Sombra", SpectreKind.Mage, 0, [], new Point(32, 215), new Point(30, 212), EntersAtLine: 5, NpcNumber: ShadowLookNumber),
        ],
        [
            new(SealEtramu, "Que nadie rompa el círculo. Si una sola fosa se apaga, el titán quedará libre a medias, y eso es peor que no haber empezado."),
            new(SealMuren, "Etramu, ¿estás seguro de que puede soportarlo?"),
            new(SealEtramu, "Nadie puede estar seguro de eso, majestad. Pero no existe otro cuerpo en este mundo capaz de contenerlo."),
            new(SealMephis, "Basta de dudas. Mientras hablamos, el Reino se hunde un poco más. Comienza."),
            new(SealEtramu, "Magos del Imperio: ¡abran las fosas!"),
            new(Secneum, "¿Quién se atreve a llamarme desde la superficie...?"),
            new(Secneum, "Pequeños insectos. Llevo eras durmiendo bajo sus ciudades, y ninguna de sus cadenas me ha detenido jamás."),
            new(SealEtramu, "Estas cadenas no fueron hechas para detenerte, titán. Fueron hechas para atarte a él."),
            new(SealMephis, "¡Ngh...! Ven, Secneum. Aquí tienes tu nueva prisión."),
            new(Secneum, "¿Un humano? ¿Pretendes encerrarme dentro de esa carne débil?"),
            new(SealMephis, "No soy un humano cualquiera."),
            new(SealMephis, "Yo, Mephis Kundun, me sacrifico por el Imperio, por esta tierra y por todos los que viven en ella. ¡Que mi cuerpo sea tu tumba!"),
            new(FirstMage, "¿Kundun...? Maestro Etramu, ¿escuchó ese nombre?"),
            new(SealEtramu, "¡Concéntrate! Que no se apague tu fosa."),
            new(Secneum, "¡No...! ¡Esta carne arde! ¡Me ahogo en su voluntad!"),
            new(SealEtramu, "¡Ahora! ¡Sellen el recipiente, todos juntos!"),
            new(Secneum, "Recuérdenlo bien... ninguna prisión es eterna. Alguien vendrá por mí... alguien vendrá por él..."),
            new(SealMephis, "Lemuria... perdóname..."),
            new(SealEtramu, "Está hecho."),
            new(SealMuren, "¿Vive?"),
            new(SealEtramu, "Vive, majestad. Mientras su corazón lata, la piedra lo contendrá. Y mientras la piedra lo contenga, Secneum dormirá."),
            new(SealMuren, "¿Por cuánto tiempo?"),
            new(SealEtramu, "Para siempre, si nadie rompe el sello."),
            new(SealMuren, "Entonces que nadie lo rompa. Lleven la piedra a lo más profundo de esta torre, y que nadie fuera de esta sala sepa lo que pasó hoy."),
            new(SealEtramu, "Perdóname tú también, viejo amigo. Le di a tu nombre una tumba de piedra."),
        ],
        "Volver a Kalima",
        null,
        [
            // "¡Abran las fosas!": the mages cast at Mephis.
            new(4, FirstMage, StoryMemoryCueKind.Cast, TargetActor: SealMephis, Skill: AquaBeamSkill),
            new(4, FirstMage + 1, StoryMemoryCueKind.Cast, TargetActor: SealMephis, Skill: AquaBeamSkill),
            new(4, FirstMage + 2, StoryMemoryCueKind.Cast, TargetActor: SealMephis, Skill: AquaBeamSkill),
            new(4, FirstMage + 3, StoryMemoryCueKind.Cast, TargetActor: SealMephis, Skill: AquaBeamSkill),

            // Etramu binds Mephis with the chains of light until the seal closes.
            new(7, SealEtramu, StoryMemoryCueKind.Chain, TargetActor: SealMephis),

            // The shadows go into Mephis: one, another one, and the last two when he tells his name.
            new(8, FirstShadow, StoryMemoryCueKind.Leave, new Point(29, 212)),
            new(9, FirstShadow + 1, StoryMemoryCueKind.Leave, new Point(31, 212)),
            new(11, FirstShadow + 2, StoryMemoryCueKind.Leave, new Point(29, 212)),
            new(11, FirstShadow + 3, StoryMemoryCueKind.Leave, new Point(31, 212)),

            // Each shadow which goes into Mephis leaves a chain from its pit (the middle of the pit) to him.
            new(8, SealMephis, StoryMemoryCueKind.ChainToPoint, new Point(27, 209), Seconds: 2),
            new(9, SealMephis, StoryMemoryCueKind.ChainToPoint, new Point(34, 209), Seconds: 2),
            new(11, SealMephis, StoryMemoryCueKind.ChainToPoint, new Point(27, 216), Seconds: 2),
            new(11, SealMephis, StoryMemoryCueKind.ChainToPoint, new Point(34, 216), Seconds: 2),

            // The mage who heard the name looks at Etramu, and back to his pit.
            new(12, FirstMage, StoryMemoryCueKind.Turn, new Point(25, 212)),
            new(13, FirstMage, StoryMemoryCueKind.Turn, new Point(30, 212)),

            // Mephis falls on his knees.
            new(14, SealMephis, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),

            // "¡Sellen el recipiente!": all of them cast at Mephis.
            new(15, SealEtramu, StoryMemoryCueKind.Cast, TargetActor: SealMephis, Skill: LightningSkill),
            new(15, FirstMage, StoryMemoryCueKind.Cast, TargetActor: SealMephis, Skill: AquaBeamSkill),
            new(15, FirstMage + 1, StoryMemoryCueKind.Cast, TargetActor: SealMephis, Skill: AquaBeamSkill),
            new(15, FirstMage + 2, StoryMemoryCueKind.Cast, TargetActor: SealMephis, Skill: AquaBeamSkill),
            new(15, FirstMage + 3, StoryMemoryCueKind.Cast, TargetActor: SealMephis, Skill: AquaBeamSkill),

            // His last words: the chains go and he turns into stone, on his knees.
            new(17, SealEtramu, StoryMemoryCueKind.Unchain),
            new(17, SealMephis, StoryMemoryCueKind.Petrify, Seconds: 4),

            // The mages lower their arms; the emperor leaves to the west.
            new(18, FirstMage, StoryMemoryCueKind.StandUp),
            new(18, FirstMage + 1, StoryMemoryCueKind.StandUp),
            new(18, FirstMage + 2, StoryMemoryCueKind.StandUp),
            new(18, FirstMage + 3, StoryMemoryCueKind.StandUp),
            new(23, SealMuren, StoryMemoryCueKind.Leave, new Point(21, 213)),
        ],
        SealStageLevel);

    /// <summary>
    /// Gets the fourth memory (shown in Kalima 4): Lemuria goes down alone to the stone of Mephis in the hall of the four
    /// pits, breaks it, and finds that the one who wakes up talks with the voice of Secneum. A drop of the titan goes into
    /// her (that's why she's immortal), and the war horn of Gaion sounds above.
    /// </summary>
    /// <remarks>
    /// The hall and the camera of the <see cref="Seal"/>. The stone is an actor who is stone from the first line on; when it
    /// breaks, it disappears and another actor, the awake Kundun, takes its place (cinematicas.dll keeps a stone per object).
    /// </remarks>
    public static StoryMemory Bride { get; } = new(
        "Hace mil años, en lo más hondo de la Torre Perdida...",
        new Point(27, 212),
        new StoryMemoryCamera(new Point(28, 212), 218, 0, 48.5f, 1500),
        [
            // The stone: Mephis on his knees, as the seal left him.
            new StoryMemoryActor("Piedra", "Mephis", SpectreKind.Mage, 13, [(7, 3), (8, 3), (9, 3), (10, 3), (11, 3)], new Point(30, 212), new Point(25, 212)),

            // Guardian set, like at the wedding. She comes down from the west.
            new StoryMemoryActor("Lemuria", "Lemuria", SpectreKind.Elf, 13, [(7, 14), (8, 14), (9, 14), (10, 14), (11, 14)], new Point(22, 212), new Point(30, 212)),

            new StoryMemoryActor("Secneum", "Secneum", SpectreKind.Mage, 0, [], new Point(30, 212), new Point(30, 212), IsVoice: true),

            // What wakes up where the stone was.
            new StoryMemoryActor("Kundun", "Kundun", SpectreKind.Mage, 0, [], new Point(30, 212), new Point(27, 212), EntersAtLine: BrideBreak, NpcNumber: KundunLookNumber),

            // The drop of the titan, which rises from a pit and goes into her.
            new StoryMemoryActor("Gota", "Sombra", SpectreKind.Mage, 0, [], new Point(32, 209), new Point(28, 212), EntersAtLine: BrideDrop, NpcNumber: ShadowLookNumber),

            new StoryMemoryActor("Gaion", "General Gaion", SpectreKind.Warrior, 0, [], new Point(22, 212), new Point(30, 212), IsVoice: true),
        ],
        [
            new(BrideLemuria, "Mephis... Tres lunas bajando sola esta escalera, y siempre te encuentro igual. De rodillas, de piedra, con los ojos cerrados."),
            new(BrideLemuria, "Pero yo te escucho. Cada noche me llamas desde la piedra. Dices mi nombre como lo decías en la torre, cuando yo era tu aprendiz."),
            new(BrideLemuria, "Etramu dice que si rompo el sello, el mundo se acaba. Que se acabe. El mundo nunca hizo nada por nosotros."),
            new(BrideLemuria, "Te juré en el altar que no iba a perderte. No me importa lo que cueste."),
            new(BrideLemuria, "¡Despierta, Mephis!"),
            new(BrideKundun, "Le... mu... ria..."),
            new(BrideSecneum, "Mil gracias, pequeña. Llevo una eternidad esperando que alguien me abriera la puerta."),
            new(BrideLemuria, "¿Mephis? Esa... esa no es tu voz."),
            new(BrideSecneum, "Tu Mephis duerme. Yo no. Y ahora ninguna piedra me detiene."),
            new(BrideLemuria, "¡No! ¡Devuélvemelo! ¡Mephis, sé que estás ahí!"),
            new(BrideKundun, "Lemuria... huye..."),
            new(BrideSecneum, "Llévate un recuerdo de esta noche, pequeña. Una gota de mí. Así nunca vas a olvidar lo que hiciste."),
            new(BrideLemuria, "¡Ah...! Está fría... La siento por dentro, como hielo en las venas..."),
            new(BrideSecneum, "Vivirás mientras yo viva. Mil años, diez mil... Tendrás tiempo de sobra para arrepentirte."),
            new(BrideGaion, "(Un cuerno de guerra suena en lo alto de la torre.) ¡Guardia imperial, conmigo! ¡Que nada salga de esa sala!"),
            new(BrideLemuria, "Gaion... No... ¿Qué hice?"),
        ],
        "Volver a Kalima",
        null,
        [
            // The stone is there from the start: on his knees, and stone at once.
            new(0, BrideStone, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),
            new(0, BrideStone, StoryMemoryCueKind.Petrify, Seconds: 0.1f),
            new(0, BrideLemuria, StoryMemoryCueKind.Walk, new Point(27, 212)),

            // She breaks the stone; it disappears where the awake one stands up.
            new(4, BrideLemuria, StoryMemoryCueKind.Cast, TargetActor: BrideStone, Skill: HealSkill),
            new(BrideBreak, BrideStone, StoryMemoryCueKind.Leave, new Point(30, 212)),

            // She steps back when the voice isn't his, and falls on her knees when the drop goes into her.
            new(7, BrideLemuria, StoryMemoryCueKind.Walk, new Point(25, 212)),
            new(10, BrideKundun, StoryMemoryCueKind.Turn, new Point(25, 212)),
            new(BrideDrop, BrideShadow, StoryMemoryCueKind.Leave, new Point(26, 212)),
            new(12, BrideLemuria, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),

            // The horn: the awake one turns to the stairs.
            new(14, BrideKundun, StoryMemoryCueKind.Turn, new Point(21, 212)),
        ],
        SealStageLevel);

    /// <summary>
    /// Gets the fifth memory (shown in Kalima 5): the general Gaion and the last of the imperial guard stop the awakened
    /// Kundun in the hall of the four pits. Kundun talks with the voice of Mephis, Gaion hesitates for a moment, and that
    /// moment kills him, while his young son Artorias watches from the far end of the hall.
    /// </summary>
    /// <remarks>
    /// The hall and the camera of the <see cref="Seal"/>; it follows the <see cref="Bride"/>: Kundun stands where the stone
    /// was and looks to the stairs (west), where Gaion comes down.
    /// </remarks>
    public static StoryMemory LastStand { get; } = new(
        "Hace mil años, la noche del cuerno de guerra...",
        new Point(27, 212),
        new StoryMemoryCamera(new Point(28, 212), 218, 0, 48.5f, 1500),
        [
            new StoryMemoryActor("Kundun", "Kundun", SpectreKind.Mage, 0, [], new Point(30, 212), new Point(21, 212), NpcNumber: KundunLookNumber),

            // A magic gladiator with the Volcano set and an Explosion Blade; he and his two guards come down from the stairs.
            new StoryMemoryActor("Gaion", "General Gaion", SpectreKind.Gladiator, 13, GaionEquipment, new Point(22, 212), new Point(30, 212)),
            new StoryMemoryActor("Guardia1", "Guardia imperial", SpectreKind.Warrior, 9, [(7, 9), (8, 9), (9, 9), (10, 9), (11, 9), (0, 5)], new Point(22, 211), new Point(30, 212)),
            new StoryMemoryActor("Guardia2", "Guardia imperial", SpectreKind.Warrior, 9, [(7, 9), (8, 9), (9, 9), (10, 9), (11, 9), (0, 5)], new Point(22, 213), new Point(30, 212)),

            // The boy, at the far end of the north walkway: a magic gladiator like his father, Leather set (gladiators wear no helm), no weapon.
            new StoryMemoryActor("Artorias", "Artorias", SpectreKind.Gladiator, 0, [(8, 5), (9, 5), (10, 5), (11, 5)], new Point(30, 217), new Point(30, 212)),

            new StoryMemoryActor("Secneum", "Secneum", SpectreKind.Mage, 0, [], new Point(30, 212), new Point(30, 212), IsVoice: true),
        ],
        [
            new(StandGaion, "¡Guardia imperial, en formación! Que nada salga de esta sala."),
            new(StandSecneum, "Más insectos. Bajan de a uno, como si así doliera menos."),
            new(StandGaion, "Mephis. Sé que sigues ahí dentro. Te vi ofrecerte en el trono cuando nadie más se atrevía."),
            new(StandKundun, "Gai... on..."),
            new(StandArtorias, "(Al fondo de la sala, escondido, un muchacho mira sin respirar.) Padre..."),
            new(StandGaion, "¡Al frente! ¡Ahora!"),
            new(StandSecneum, "¿Esto es lo que queda del Imperio?"),
            new(StandGaion, "¡No! ¡Atrás, los dos!"),
            new(StandGaion, "Mephis, escúchame. Si todavía eres tú, apártate. Déjame terminar con esto."),
            new(StandKundun, "Gaion... no me dejes salir."),
            new(StandGaion, "(El general baja la espada un instante.) ...Viejo amigo."),
            new(StandSecneum, "Un segundo, general. Eso cuesta un corazón blando."),
            new(StandArtorias, "¡Padre! ¡No!"),
            new(StandGaion, "Artorias... no te acerques. Vive. Y termina... lo que yo no pude."),
            new(StandKundun, "Perdóname... Gaion..."),
            new(StandSecneum, "Corre, cachorro. Algún día nos volveremos a ver."),
            new(StandArtorias, "Lo juro, padre. Aunque tenga que esperar mil años."),
        ],
        "Volver a Kalima",
        null,
        [
            // They come down the stairs before the first line.
            new(0, StandGaion, StoryMemoryCueKind.Walk, new Point(25, 212)),
            new(0, StandGuard, StoryMemoryCueKind.Walk, new Point(25, 211)),
            new(0, StandGuard + 1, StoryMemoryCueKind.Walk, new Point(25, 213)),

            // The guards charge, and fall.
            new(5, StandGuard, StoryMemoryCueKind.Walk, new Point(28, 211)),
            new(5, StandGuard + 1, StoryMemoryCueKind.Walk, new Point(28, 213)),
            new(6, StandKundun, StoryMemoryCueKind.Cast, TargetActor: StandGuard, Skill: LightningSkill),
            new(6, StandGuard, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),
            new(7, StandKundun, StoryMemoryCueKind.Cast, TargetActor: StandGuard + 1, Skill: LightningSkill),
            new(7, StandGuard + 1, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),

            // Gaion steps forward, hesitates, and the titan strikes.
            new(8, StandGaion, StoryMemoryCueKind.Walk, new Point(27, 212)),
            new(11, StandKundun, StoryMemoryCueKind.Cast, TargetActor: StandGaion, Skill: AquaBeamSkill),
            new(11, StandGaion, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),

            // The boy runs a step towards his father; Kundun turns to him.
            new(12, StandArtorias, StoryMemoryCueKind.Walk, new Point(30, 215)),
            new(15, StandKundun, StoryMemoryCueKind.Turn, new Point(30, 215)),
        ],
        SealStageLevel);

    /// <summary>
    /// Gets the sixth memory (shown in Kalima 6): Etramu, the emperor and two mages seal Kundun below the Lost Tower for a
    /// thousand years. The rite tears pieces of land out of the world (Kalima is born), the emperor orders to found Lorencia
    /// and to forget, and Lemuria watches from the stairs and flees alone.
    /// </summary>
    /// <remarks>
    /// The hall and the camera of the <see cref="Seal"/>. Kundun sinks into the seal: he disappears at his spot.
    /// </remarks>
    public static StoryMemory ThousandYears { get; } = new(
        "Hace mil años, después de la muerte de Gaion...",
        new Point(27, 212),
        new StoryMemoryCamera(new Point(28, 212), 218, 0, 48.5f, 1500),
        [
            new StoryMemoryActor("Kundun", "Kundun", SpectreKind.Mage, 0, [], new Point(30, 212), new Point(25, 212), NpcNumber: KundunLookNumber),
            new StoryMemoryActor("Etramu", "Etramu Renos", SpectreKind.Mage, 13, [(7, 30), (8, 30), (9, 30), (10, 30), (11, 30), (5, 13)], new Point(25, 212), new Point(30, 212)),
            new StoryMemoryActor("Muren", "Emperador Muren", SpectreKind.Lord, 13, [(7, 38), (8, 38), (9, 38), (10, 38), (11, 38)], new Point(24, 213), new Point(30, 212)),

            // The two mages of the Empire who are left, at two of the pits.
            new StoryMemoryActor("Mago1", "Mago del Imperio", SpectreKind.Mage, 9, [(7, 7), (8, 7), (9, 7), (10, 7), (11, 7), (5, 4)], new Point(29, 209), new Point(30, 212)),
            new StoryMemoryActor("Mago2", "Mago del Imperio", SpectreKind.Mage, 9, [(7, 7), (8, 7), (9, 7), (10, 7), (11, 7), (5, 4)], new Point(31, 215), new Point(30, 212)),

            new StoryMemoryActor("Secneum", "Secneum", SpectreKind.Mage, 0, [], new Point(30, 212), new Point(30, 212), IsVoice: true),

            // Guardian set, like at the wedding; she appears at the stairs at the end.
            new StoryMemoryActor("Lemuria", "Lemuria", SpectreKind.Elf, 13, [(7, 14), (8, 14), (9, 14), (10, 14), (11, 14)], new Point(21, 211), new Point(30, 212), EntersAtLine: SealedLemuriaEnters),
        ],
        [
            new(SealedEtramu, "¡Rápido, antes de que termine de despertar! Magos, a las fosas que siguen encendidas."),
            new(SealedMuren, "Gaion cayó. La mitad de mi guardia cayó con él. Etramu, dime que esta vez va a resistir."),
            new(SealedEtramu, "No puedo matarlo, majestad. Si rompo el cuerpo, el titán queda libre. Solo puedo encerrarlo otra vez, más hondo."),
            new(SealedSecneum, "Otra vez las cadenas. Qué poca imaginación tienen los hombres."),
            new(SealedKundun, "Etramu... hazlo... no te detengas por mí."),
            new(SealedEtramu, "Te lo prometo, amigo. Este sello lo voy a pagar con todo lo que tengo."),
            new(SealedEtramu, "Por la sangre del Imperio y la luz de las cuatro fosas: duerme bajo esta torre mil años, ni un día más."),
            new(SealedSecneum, "¿Mil años? Para mí es un parpadeo. Los esperaré."),
            new(SealedMuren, "¿Qué es ese temblor? ¡La torre entera se mueve!"),
            new(SealedEtramu, "Es el precio del rito. El sello necesita tierra donde agarrarse, y la está arrancando del mundo."),
            new(SealedEtramu, "Pedazos enteros de nuestra tierra se desprenden y caen a la nada. Allí quedará una herida que no se va a cerrar nunca."),
            new(SealedMuren, "Entonces que nadie la encuentre. Que nadie recuerde este día."),
            new(SealedMuren, "Levantaremos una ciudad nueva, lejos de esta torre. Se llamará Lorencia. Y quien hable de Mephis, del titán o de este lugar será desterrado."),
            new(SealedEtramu, "Majestad, si borramos la memoria, dentro de mil años nadie sabrá qué hacer cuando el sello se agote."),
            new(SealedMuren, "Dentro de mil años no estaremos aquí para verlo. Es una orden, Etramu."),
            new(SealedEtramu, "(En voz baja.) Entonces lo escribiré donde nadie mire."),
            new(SealedLemuria, "(Desde la escalera, una mujer lo vio todo.) Mil años... Te esperaré, Mephis. Aunque tenga que esperar sola."),
        ],
        "Volver a Kalima",
        null,
        [
            // The chains of light.
            new(3, SealedEtramu, StoryMemoryCueKind.Chain, TargetActor: SealedKundun),
            new(3, SealedMage, StoryMemoryCueKind.Chain, TargetActor: SealedKundun),
            new(3, SealedMage + 1, StoryMemoryCueKind.Chain, TargetActor: SealedKundun),

            // The words of the seal: he falls on his knees, and all of them cast at him.
            new(6, SealedKundun, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),
            new(6, SealedEtramu, StoryMemoryCueKind.Cast, TargetActor: SealedKundun, Skill: LightningSkill),
            new(6, SealedMage, StoryMemoryCueKind.Cast, TargetActor: SealedKundun, Skill: AquaBeamSkill),
            new(6, SealedMage + 1, StoryMemoryCueKind.Cast, TargetActor: SealedKundun, Skill: AquaBeamSkill),

            // He sinks into the seal.
            new(9, SealedEtramu, StoryMemoryCueKind.Unchain),
            new(9, SealedMage, StoryMemoryCueKind.Unchain),
            new(9, SealedMage + 1, StoryMemoryCueKind.Unchain),
            new(9, SealedKundun, StoryMemoryCueKind.Leave, new Point(30, 212)),

            // The emperor leaves to the west, and so does Lemuria after him.
            new(14, SealedMuren, StoryMemoryCueKind.Leave, new Point(21, 213)),
            new(16, SealedLemuria, StoryMemoryCueKind.Leave, new Point(21, 212)),
        ],
        SealStageLevel);

    /// <summary>
    /// Gets the seventh memory (shown in Kalima 7): the night after the seal, in the church of Devias, Emperor Muren and the
    /// dimension wizard Runedil send Artorias, the son of Gaion, a thousand years ahead. The spell binds his life to the seal,
    /// and the emperor pays the jump with what is left of his own life.
    /// </summary>
    public static StoryMemory Departure { get; } = new(
        "Hace mil años, la noche despues del sello...",
        new Point(20, 21),
        new StoryMemoryCamera(new Point(15, 26), 165, -45, 48.5f, 1350),
        [
            // Demonic set and Book of Lagle, behind the altar like the bishop of the wedding.
            new StoryMemoryActor("Runedil", "Runedil", SpectreKind.Summoner, 11, [(7, 42), (8, 42), (9, 42), (10, 42), (11, 42), (5, 23)], new Point(11, 26), new Point(13, 26)),

            // Storm Crow set and Lightning Sword, like the stranger of the present; he comes in through the door.
            new StoryMemoryActor("Artorias", "Artorias", SpectreKind.Gladiator, 9, [(8, 15), (9, 15), (10, 15), (11, 15), (0, 14)], new Point(29, 26), new Point(13, 26), EntersAtLine: 1, WalksTo: new Point(16, 26)),

            new StoryMemoryActor("Muren", "Emperador Muren", SpectreKind.Lord, 13, [(7, 38), (8, 38), (9, 38), (10, 38), (11, 38)], new Point(14, 25), new Point(12, 25)),
        ],
        [
            new(DepartureMuren, "No hay cuerpo que enterrar. La torre se quedó con Gaion, como se quedó con Mephis. Este altar es todo lo que el Imperio le puede dar."),
            new(DepartureArtorias, "Me mandó llamar, majestad. Si es para darme el pésame, ya lo escuché de cien bocas."),
            new(DepartureMuren, "No. Es para pedirte algo que no le pediría a nadie más. Runedil, díselo tú."),
            new(DepartureRunedil, "El sello de Etramu va a durar mil años, ni uno más. Y cuando caiga, nadie en ese tiempo va a recordar qué hay bajo la torre. El emperador se encargó de eso."),
            new(DepartureRunedil, "Puedo abrir un camino a través del tiempo. Pero el que lo cruce necesita un ancla, y el único ancla que tengo es el sello. Vivirás lo que él dure. Ni un día más."),
            new(DepartureArtorias, "Entonces viviremos lo mismo, él y yo. Me parece justo: él se llevó a mi padre."),
            new(DepartureRunedil, "No es tan simple. Un salto de mil años se come una vida entera, y la tuya recién empieza. No alcanza."),
            new(DepartureMuren, "La mía sí. Lo que me queda de ella, al menos."),
            new(DepartureArtorias, "¡Majestad! No puede..."),
            new(DepartureMuren, "Puedo, y es una orden. Fui yo quien mandó borrar este día de la memoria de todos. Que al menos uno de nosotros esté ahí cuando haga falta recordarlo."),
            new(DepartureMuren, "Ve, hijo de Gaion. Busca aliados en ese tiempo, y cuando llegue el día, termina lo que nosotros no pudimos."),
            new(DepartureRunedil, "Arrodíllate ante el altar. No sentirás dolor... al principio."),
            new(DepartureArtorias, "Padre... nos vemos en mil años."),
            new(DepartureRunedil, "(La luz violeta se lo lleva. El emperador cae de rodillas, más viejo de lo que era un momento antes.) Está hecho, majestad."),
            new(DepartureMuren, "Mil años... Que los dioses lo acompañen. Nadie más va a poder."),
        ],
        "Volver a Kalima",
        null,
        [
            // He walks to the altar, kneels, and the spell takes him.
            new(11, DepartureArtorias, StoryMemoryCueKind.Walk, new Point(13, 26)),
            new(12, DepartureArtorias, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),
            new(12, DepartureRunedil, StoryMemoryCueKind.Cast, TargetActor: DepartureArtorias, Skill: SleepSkill),
            new(13, DepartureArtorias, StoryMemoryCueKind.Leave, new Point(13, 26)),
            new(13, DepartureMuren, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),
        ]);

    /// <summary>
    /// Gets the end of the side of Artorias (step <see cref="StoryScript.SealBattle"/>): in the hall of the four pits,
    /// Kundun is on his knees after the battle, Artorias can't kill him without freeing the titan, and Lemuria comes;
    /// then the common end (<see cref="GetSacrificeLines"/>).
    /// </summary>
    public static StoryMemory SealClimax { get; } = new(
        "Hoy, en la sala de las cuatro fosas...",
        new Point(27, 212),
        new StoryMemoryCamera(new Point(28, 212), 218, 0, 48.5f, 1500),
        GetClimaxActors(lemuriaSpot: new Point(25, 211), lemuriaEntersAtLine: SealClimaxLemuriaEnters, artoriasSpot: new Point(26, 212), artoriasEntersAtLine: 0, sebinaEntersAtLine: SealClimaxSacrifice),
        [
            new(ClimaxKundun, "Hijo de Gaion... Tienes sus ojos. Él también me miró así, antes de caer."),
            new(ClimaxArtorias, "No hables de él. Tú no. Mil años crucé para este momento."),
            new(ClimaxSecneum, "¿Para qué? Mortal, todavía no lo entiendes. Si rompes este cuerpo, yo quedo libre. Si lo dejas, termino de despertar en él. Elige cómo quieres perder."),
            new(ClimaxArtorias, "(Artorias levanta la espada sobre Kundun... y se detiene.)"),
            new(ClimaxKundun, "Hazlo, muchacho. Etramu no pudo. Muren no pudo. Que al menos alguien pueda."),
            new(ClimaxLemuria, "¡No! ¡Artorias, baja esa espada! ¡Es él, todavía es él!"),
            .. GetSacrificeLines(),
        ],
        "Volver",
        null,
        [
            new(2, ClimaxKundun, StoryMemoryCueKind.Cast, TargetActor: ClimaxArtorias),
            new(3, ClimaxArtorias, StoryMemoryCueKind.Walk, new Point(28, 212)),
            .. GetSacrificeCues(SealClimaxSacrifice),
        ],
        SealStageLevel);

    /// <summary>
    /// Gets the end of the side of Lemuria (step <see cref="StoryScript.TheBond"/>): the pits are dark, Lemuria calls Mephis
    /// with the vow of the wedding, he answers, but he can't come back; Artorias arrives, and then the common end
    /// (<see cref="GetSacrificeLines"/>).
    /// </summary>
    public static StoryMemory BondClimax { get; } = new(
        "Hoy, en la sala de las cuatro fosas...",
        new Point(27, 212),
        new StoryMemoryCamera(new Point(28, 212), 218, 0, 48.5f, 1500),
        GetClimaxActors(lemuriaSpot: new Point(26, 212), lemuriaEntersAtLine: 0, artoriasSpot: new Point(21, 211), artoriasEntersAtLine: BondClimaxArtoriasEnters, sebinaEntersAtLine: BondClimaxSacrifice, artoriasWalksTo: new Point(26, 211)),
        [
            new(ClimaxLemuria, "Las fosas se apagaron. Mephis... ¿me escuchas? Soy yo. Volví por ti."),
            new(ClimaxKundun, "Le... muria..."),
            new(ClimaxSecneum, "La novia otra vez. Mil años, y sigues golpeando la misma puerta. Ábrela, entonces: yo también te estaba esperando."),
            new(ClimaxLemuria, "No te hablo a ti. Mephis, mírame. Me prometiste caminar a mi lado en la luz y en la oscuridad. ¿Lo aceptas todavía?"),
            new(ClimaxKundun, "Acepto. Hoy, mañana y siempre."),
            new(ClimaxKundun, "Lemuria... déjame ir. No puedo volver contigo. Si salgo de esta piedra, él sale conmigo."),
            new(ClimaxArtorias, "Ya lo ves. Viste lo mismo que mi padre, y él murió por no creerlo."),
            new(ClimaxLemuria, "¡No te acerques! No vas a matarlo. No mientras yo respire."),
            .. GetSacrificeLines(),
        ],
        "Volver",
        null,
        [
            new(2, ClimaxKundun, StoryMemoryCueKind.Cast, TargetActor: ClimaxLemuria),
            new(4, ClimaxLemuria, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),
            new(7, ClimaxLemuria, StoryMemoryCueKind.StandUp),
            .. GetSacrificeCues(BondClimaxSacrifice),
        ],
        SealStageLevel);

    private static IReadOnlyList<StoryMemoryActor> GetClimaxActors(Point lemuriaSpot, int lemuriaEntersAtLine, Point artoriasSpot, int artoriasEntersAtLine, int sebinaEntersAtLine, Point? artoriasWalksTo = null)
    {
        var lemuriaWalksTo = lemuriaEntersAtLine > 0 ? lemuriaSpot : (Point?)null;
        return
        [
            new StoryMemoryActor("Kundun", "Kundun", SpectreKind.Mage, 0, [], new Point(30, 212), new Point(25, 212), NpcNumber: KundunLookNumber),

            // Hurricane set and Rune Blade, the look of Artorias in the present.
            new StoryMemoryActor("Artorias", "Artorias", SpectreKind.Gladiator, 13, [(8, 23), (9, 23), (10, 23), (11, 23), (0, 31)], artoriasSpot, new Point(30, 212), EntersAtLine: artoriasEntersAtLine, WalksTo: artoriasWalksTo),
            new StoryMemoryActor("Secneum", "Secneum", SpectreKind.Mage, 0, [], new Point(30, 212), new Point(30, 212), IsVoice: true),

            // Guardian set, like at the wedding; on the side of Artorias she runs in from the stairs.
            new StoryMemoryActor("Lemuria", "Lumen (Lemuria)", SpectreKind.Elf, 13, [(7, 14), (8, 14), (9, 14), (10, 14), (11, 14)], lemuriaEntersAtLine > 0 ? new Point(21, 212) : lemuriaSpot, new Point(30, 212), EntersAtLine: lemuriaEntersAtLine, WalksTo: lemuriaWalksTo),

            // Sebina with the whole page of Etramu.
            new StoryMemoryActor("Sebina", "Sebina", SpectreKind.Mage, 0, [], new Point(24, 213), new Point(30, 212), EntersAtLine: sebinaEntersAtLine, NpcNumber: StoryModeFeaturePlugIn.SebinaNumber),
        ];
    }

    /// <summary>
    /// Gets the lines of the end which both sides share: Sebina reads the whole sentence of Etramu, Artorias understands
    /// that Kalima is the seal outside the world, refuses the immortality which Lemuria offers him, and takes Kundun there.
    /// </summary>
    private static IReadOnlyList<StoryMemoryLine> GetSacrificeLines() =>
    [
        new(ClimaxSebina, "¡Esperen! (Sebina llega corriendo, con las dos mitades de la página unidas.) La frase de Etramu... la frase entera. Escuchen."),
        new(ClimaxSebina, "«No se lo puede matar sin liberarlo. No se lo puede liberar sin perderlo. Solo queda una puerta: un sello que no viva en este mundo.»"),
        new(ClimaxArtorias, "Un sello que no viva en este mundo... Kalima. La herida. Tierra arrancada del mundo, flotando sobre la nada."),
        new(ClimaxSebina, "Si lo encierran allí, el titán no tendrá un mundo donde despertar. Pero alguien tiene que sostener el sello desde adentro, para siempre."),
        new(ClimaxLemuria, "Entonces que sea yo. Lo esperé mil años; puedo esperar el resto de la eternidad a su lado."),
        new(ClimaxArtorias, "No. Tú tienes que quedarte a recordarlo. Fue lo que nos faltó la última vez: alguien que recordara."),
        new(ClimaxArtorias, "Yo vivo lo que dura el sello. Runedil me ató a él. Cuando este sello se cierre, mi vida se cierra con él. Siempre fue mi camino."),
        new(ClimaxLemuria, "Puedo darte lo que me dio a mí la espera: una vida que no se acaba. Quédate, Artorias. Ya pagaste bastante."),
        new(ClimaxArtorias, "Una vida que no se acaba, esperando a alguien que no vuelve... Tú sabes mejor que nadie lo que cuesta. No, gracias."),
        new(ClimaxArtorias, "(Artorias clava la espada en el suelo y abraza a Kundun.) Ven, Mephis. Vamos a un lugar donde nadie te pueda usar."),
        new(ClimaxKundun, "Gracias... hijo de Gaion."),
        new(ClimaxSecneum, "¡No! ¡Suéltame, mortal! ¡NO!"),
        new(ClimaxArtorias, "Ahora sabes lo que cuesta un sello. No dejes que lo olviden otra vez."),
        new(ClimaxSebina, "(La sala queda en silencio. Muy lejos, bajo los pies, Kalima tiembla una última vez.) Se fueron. Los dos."),
        new(ClimaxLemuria, "Adiós, Mephis. Adiós, Artorias. Esta vez no voy a esperar sola: voy a recordar."),
    ];

    private static IReadOnlyList<StoryMemoryCue> GetSacrificeCues(int first) =>
    [
        // The two women look at Sebina when she reads.
        new(first, ClimaxLemuria, StoryMemoryCueKind.Turn, new Point(24, 213)),
        new(first, ClimaxArtorias, StoryMemoryCueKind.Turn, new Point(24, 213)),
        new(first + 4, ClimaxArtorias, StoryMemoryCueKind.Turn, new Point(30, 212)),

        // He walks to Kundun and binds him and himself with the chains of light.
        new(first + 9, ClimaxArtorias, StoryMemoryCueKind.Walk, new Point(29, 212)),
        new(first + 11, ClimaxArtorias, StoryMemoryCueKind.Chain, TargetActor: ClimaxKundun),
        new(first + 11, ClimaxKundun, StoryMemoryCueKind.Cast, TargetActor: ClimaxArtorias),

        // Both sink into the seal.
        new(first + 13, ClimaxArtorias, StoryMemoryCueKind.Unchain),
        new(first + 13, ClimaxArtorias, StoryMemoryCueKind.Leave, new Point(30, 212)),
        new(first + 13, ClimaxKundun, StoryMemoryCueKind.Leave, new Point(30, 212)),
        new(first + 14, ClimaxLemuria, StoryMemoryCueKind.Animate, Animation: KneelAnimation, Holds: true),
    ];
}
