// <copyright file="StoryScript.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

/// <summary>
/// The script of the story mode of PeroniaMU: its steps and what the actors say.
/// </summary>
/// <remarks>
/// The story, as the players find it out: a thousand years ago the wizard Mephis Kundun of the Empire of Mu sealed the
/// dark titan Secneum within himself. His apprentice and lover Lemuria broke the seal, which woke up a Kundun corrupted
/// by the titan. Emperor Muren Rexmillon sent General Gaion against him; Gaion died, and the wizard of light Etramu
/// Renos sealed Kundun again, for a thousand years. The emperor built Lorencia far away and erased the memory of its
/// people, who later founded Noria and Elbeland. Lemuria gave her magic for immortality and waits in Lorencia, now as
/// Lumen the Barmaid, to lead its people to the old world so that Kundun comes back. Artorias, the son of Gaion, was
/// sent to this time by the dimension wizard Runedil and the sacrifice of the emperor, and looks for allies to destroy
/// Kundun for good: he's "the stranger".
/// <para>
/// The first part has seven steps; the second part starts with the memories of Kalima and the missions of its first act. A paragraph of a text is a page of the scene, unless it's longer than
/// <see cref="MaximumPageLength"/> (see <see cref="Paginate"/>). The texts of the scenes are Latin-1.
/// </para>
/// </remarks>
public static class StoryScript
{
    /// <summary>
    /// The maximum length of a page of a scene: what fits into the dialogue box of the client.
    /// </summary>
    public const int MaximumPageLength = 440;

    /// <summary>
    /// The number of the step of the first talk to Lumen.
    /// </summary>
    public const int Awakening = 1;

    /// <summary>
    /// The number of the step of the duel against the stranger.
    /// </summary>
    public const int StrangerDuel = 2;

    /// <summary>
    /// The number of the step in which the stranger tells about Devias.
    /// </summary>
    public const int Devias = 3;

    /// <summary>
    /// The number of the step in which the stranger tells its name and about the Dungeon.
    /// </summary>
    public const int Dungeon = 4;

    /// <summary>
    /// The number of the step in which Artorias sends the player to Sebina.
    /// </summary>
    public const int OldPacts = 5;

    /// <summary>
    /// The number of the step in which Sebina tells about the pact of the class and opens the Lost Tower.
    /// </summary>
    public const int SchoolOfLight = 6;

    /// <summary>
    /// The number of the step in which Lumen opens the old world.
    /// </summary>
    public const int OldWorld = 7;

    /// <summary>
    /// The number of the step of the first memory, which the seer of Kalima 1 shows.
    /// </summary>
    public const int FirstMemory = 8;

    /// <summary>
    /// The number of the step of the second memory (the wedding), which the seer of Kalima 2 shows.
    /// </summary>
    public const int SecondMemory = 9;

    /// <summary>
    /// The number of the step in which Artorias sends the player to Atlans and tells that he comes from the past.
    /// </summary>
    public const int SunkenKingdom = 10;

    /// <summary>
    /// The number of the step in which Lumen asks for the ring of the Lost Tower.
    /// </summary>
    public const int Ring = 11;

    /// <summary>
    /// The number of the step in which Artorias sends the player to the cult of the dungeon of Tarkan.
    /// </summary>
    public const int Devotees = 12;

    /// <summary>
    /// The number of the step of the third memory (the first seal), which the seer of Kalima 3 shows. It was step 10
    /// before the steps of the first act of the second part (see <see cref="StoryProgress.GetFinishedStep"/>).
    /// </summary>
    public const int ThirdMemory = 13;

    /// <summary>
    /// The number of the step in which Artorias sends his amulet to Rhea, who recognizes the spell of Runedil.
    /// </summary>
    public const int RunedilSpell = 14;

    /// <summary>
    /// The number of the step of the second duel against Artorias, who tells that Lumen is Lemuria.
    /// </summary>
    public const int SonOfGaion = 15;

    /// <summary>
    /// The number of the step in which Lumen confesses that she is Lemuria.
    /// </summary>
    public const int Confession = 16;

    /// <summary>
    /// The number of the step of the fourth memory (Lemuria breaks the stone), which the seer of Kalima 4 shows.
    /// </summary>
    public const int FourthMemory = 17;

    /// <summary>
    /// The number of the step in which Sebina sends the player to the dungeon of Kanturu for the diary of Etramu.
    /// </summary>
    public const int EtramuDiary = 18;

    /// <summary>
    /// The number of the step in which the army of Kundun invades Karutan and Artorias sends the player against its commanders.
    /// </summary>
    public const int ArmyAwakens = 19;

    /// <summary>
    /// The number of the step of the fifth memory (the last stand of Gaion), which the seer of Kalima 5 shows.
    /// </summary>
    public const int FifthMemory = 20;

    /// <summary>
    /// The number of the step in which Lumen sends the player against Balgass in Crywolf, and Artorias hears about it.
    /// </summary>
    public const int WolfAltars = 21;

    /// <summary>
    /// The number of the step of the sixth memory (the seal of a thousand years), which the seer of Kalima 6 shows.
    /// </summary>
    public const int SixthMemory = 22;

    /// <summary>
    /// The number of the step in which Sebina sends the player against Selupan in Raklion for the rest of the page of Etramu.
    /// </summary>
    public const int LastPage = 23;

    /// <summary>
    /// The number of the step of the seventh memory (the journey of Artorias), which the seer of Kalima 7 shows.
    /// </summary>
    public const int SeventhMemory = 24;

    /// <summary>
    /// The number of the step in which the player chooses between Artorias and Lemuria.
    /// </summary>
    public const int Choice = 25;

    /// <summary>
    /// The number of the step of the side of Artorias: the battle of the seal in the Lost Tower.
    /// </summary>
    public const int SealBattle = 26;

    /// <summary>
    /// The number of the step of the side of Lemuria: the bond, the rite of the four pits in the Lost Tower.
    /// </summary>
    public const int TheBond = 27;

    /// <summary>
    /// The number of the last step: the epilogue with Lumen.
    /// </summary>
    public const int Epilogue = 28;

    /// <summary>
    /// The number of the last step of the first part, in which Lumen opens the old world.
    /// </summary>
    public const int EndOfFirstPart = OldWorld;

    /// <summary>
    /// What an actor says when the player has to finish another mission of the questline first (see <see cref="Questline"/>).
    /// </summary>
    public const string QuestlineLockedText = "Todavía no es el momento. Antes tienes otra tarea pendiente: termínala y vuelve a buscarme.";

    /// <summary>
    /// The name of the stranger before the player knows who it is.
    /// </summary>
    public const string StrangerName = "Forastero";

    /// <summary>
    /// The name of the stranger for the players who know who it is.
    /// </summary>
    public const string StrangerRealName = "Artorias";

    /// <summary>
    /// The subject of the letter of the stranger, which tells where he waits (before the duel of step 2).
    /// </summary>
    public const string StrangerLetterSubject = "Te estoy buscando";

    private const short IcarusNumber = 10;

    private const short AidaNumber = 33;

    /// <summary>
    /// The number of the dungeon of Tarkan (see <c>DungeonDefaults.TarkanDungeonNumber</c>).
    /// </summary>
    private const byte TarkanDungeonNumber = 2;

    /// <summary>
    /// The number of the dungeon of Kanturu Ruins (see <c>DungeonDefaults.KanturuDungeonNumber</c>).
    /// </summary>
    private const byte KanturuDungeonNumber = 3;

    private const short LostTowerNumber = 4;

    /// <summary>
    /// The place of the climax in the Lost Tower: the hall of the four pits (see <see cref="StoryMemory.Seal"/>).
    /// </summary>
    private const byte SealHallX = 30;

    private const byte SealHallY = 212;

    private const short AtlansNumber = 7;

    private const short KarutanNumber = 80;

    private const short CrywolfNumber = 34;

    private const short RaklionNumber = 57;

    /// <summary>
    /// Gets the steps of the story, in their order.
    /// </summary>
    public static IReadOnlyList<StoryStep> Steps { get; } =
    [
        new(
            Awakening,
            "El despertar",
            StoryActor.Lumen,
            StoryStepKind.Talk,
            "Lo prometo",
            c =>
            [
                $"¡Mira quién se ha levantado al fin! Ya no eres ningún niño, {c.PlayerName}. En Lorencia, cuando alguien alcanza tu edad, deja de vivir de la sopa de los demás y sale a ganarse la vida. Hoy te toca a ti.",
                "No pongas esa cara. Llevo tantos años detrás de esta barra que he visto partir a todos: a tus padres, a tus abuelos... Nadie recuerda desde cuándo estoy aquí, y es mejor así. Digamos que Lorencia y yo somos viejas amigas.",
                $"Fuera de las murallas hay arañas, toros y cosas peores. Antes de alejarte, busca a {c.Teacher} en {c.TeacherPlace}. Dile que vas de mi parte: te pondrá a prueba y te enseñará a pelear como es debido.",
                "Y ahora, mi precio por el consejo. No quiero zen: quiero una promesa. Algún día, muy lejos de aquí, quizás oigas un nombre: Mephis. Si llegas a encontrarlo, no le temas, digan lo que digan de él. Prométeme que lo salvarás.",
                $"No preguntes quién es. Todavía no. Solo recuerda su nombre cuando el mundo te parezca más grande de lo que te contaron. Anda, que {c.Teacher} no espera a nadie.",
            ],
            "Todavía no tengo nada para ti.",
            null),
        new(
            StrangerDuel,
            "El forastero",
            StoryActor.Stranger,
            StoryStepKind.Duel,
            "Duelo",
            _ =>
            [
                "Tú. Sí, tú. Te he visto marcharte y volver, una y otra vez, más fuerte de lo que te fuiste. Aquí lo llaman renacer y nadie se pregunta por qué ocurre. Yo sí me lo pregunto.",
                "No soy de Lorencia. No me preguntes de dónde vengo, ni de cuándo: no puedo decir demasiado. En este pueblo hay oídos que llevan siglos escuchando, y me cuido de ellos.",
                "Solo te diré esto: se acerca un terror antiguo, algo que este pueblo fue construido para olvidar. Y el mundo es mucho más grande de lo que te enseñaron. Lorencia, Noria, Elbeland... son apenas el patio de una casa enorme.",
                "Pero la verdad pesa, y no se la entrego a quien no puede cargarla. Desenvaina. Si logras vencerme, te revelaré un secreto.",
            ],
            "No te conozco, y tú no me conoces a mí. Sigue tu camino... y vuelve cuando hayas renacido un par de veces. Entonces hablaremos.",
            null),
        new(
            Devias,
            "El secreto del forastero",
            StoryActor.Stranger,
            StoryStepKind.Talk,
            "Continuar",
            _ =>
            [
                "Basta. Es suficiente... Hacía mucho tiempo que nadie me obligaba a retroceder. Tienes la mano de los que no se conforman.",
                "Lo prometido: al norte, más allá de las montañas, hay un bosque de hielo que tus mapas no muestran. Se llama Devias. Los guardias te dirán que allí no hay nada. Mienten, o les enseñaron a mentir sin que lo sepan.",
                "Desde hoy el camino está abierto para ti. Si logras sobrevivir al bosque de hielo, y a la reina que lo gobierna, podrás conocer qué les ocurre a aquellos que buscan la verdad. Vuelve a verme cuando lo hayas visto con tus propios ojos.",
            ],
            "Aún me debes un duelo.",
            "Se abrio el camino a Devias."),
        new(
            Dungeon,
            "Los que buscaron la verdad",
            StoryActor.Stranger,
            StoryStepKind.Talk,
            "Continuar",
            c =>
            [
                $"Has vuelto. Y todavía traes el frío de la Reina de Hielo en la armadura. Eres digno, {c.PlayerName}. Mi nombre es Artorias.",
                "El Imperio, aquí, está corrupto. Los soldados que llevan su estandarte ya no sirven a nadie. No dudes ante ellos. Desde hoy, el camino a su calabozo está abierto para ti: la entrada está al sur de Lorencia.",
                "Busco aliados para volver a mi tierra y evitar la devastación de un ser llamado Kundun. Hazte más fuerte. Cuando llegue el momento, volveremos a hablar.",
            ],
            "Aún no. Sobrevive al bosque de hielo y a su reina, renace unas veces más, y vuelve a verme.",
            "Se abrio el camino a Dungeon."),
        new(
            OldPacts,
            "La sacerdotisa de Devias",
            StoryActor.Stranger,
            StoryStepKind.Talk,
            "Continuar",
            c =>
            [
                $"Has crecido, {c.PlayerName}. Ya eres el aliado que buscaba. Pero para enfrentar a Kundun no alcanza con la fuerza: necesitas recuperar lo que tu sangre olvidó.",
                "En Devias vive Sebina, sacerdotisa de la escuela de la Luz. Su familia guarda la memoria de los pactos antiguos. Ve a verla y dile que te envía Artorias.",
            ],
            "Todavía no estás listo para el resto de la historia. Hazte más fuerte y vuelve.",
            null),
        new(
            SchoolOfLight,
            "Los viejos pactos",
            StoryActor.Sebina,
            StoryStepKind.Talk,
            "Continuar",
            c =>
            [
                "Así que Artorias te envía... Mi familia guardó esa profecía durante mil años sin poder pronunciarla. Soy Sebina, de la escuela de la Luz. Por mis venas corre la sangre de Etramu Renos.",
                "El olvido de Lorencia no nos alcanzó del todo: los discípulos de Etramu juramos recordar. Y recordamos que tu oficio no nació en ese pueblo. Nació de un pacto con el Imperio de Mu.",
                GetPact(c.Family),
                c.HasClassChange
                    ? "Para reconectarte con ese pacto tendrás que superar las pruebas de tu orden. Te pediré reliquias de los viejos tiempos; algunas duermen en la Torre Perdida, que desde hoy ya no te está vedada. Cuando estés listo, háblame y comenzaremos."
                    : "No tengo pruebas para ti, pero sí un consejo: desde hoy la Torre Perdida ya no te está vedada. Sube por ella. Lo que hay en su cima es más viejo que Lorencia.",
            ],
            "Que la Luz te acompañe. Todavía no es momento de que hablemos.",
            "Se abrio el camino a Lost Tower."),
        new(
            OldWorld,
            "El camino al viejo mundo",
            StoryActor.Lumen,
            StoryStepKind.Talk,
            "Continuar",
            c =>
            [
                $"Mírate, {c.PlayerName}. Saliste de aquí con un arma prestada y vuelves con el paso de los que ya no le temen a nada. Te has vuelto muy poderoso. Más de lo que este pueblo puede contener.",
                "Sé que te abrieron la Torre Perdida. Si la subes entera, hasta lo más alto, llegarás al viejo mundo. Al salir de la torre te espera un reino sumergido: Atlans. Está lleno de peligros, pero ya no queda tiempo para tener miedo. El tiempo se acaba.",
                "Y sé también con quién has estado hablando. Ese forastero... Artorias. Escúchame bien: es un traidor al Imperio. Llena de mentiras la cabeza de los jóvenes para que le hagan el trabajo sucio. No debes creerle.",
                "Tú me hiciste una promesa. Más allá del mar, en el viejo mundo, está Mephis. Lleva mil años esperando. Ve, hazte fuerte, y cuando lo encuentres... sálvalo. Desde hoy, todos los caminos están abiertos para ti.",
            ],
            "Sigue haciéndote fuerte. Cuando llegue el momento, tendré algo más que decirte.",
            "Se abrieron todos los caminos del viejo mundo."),
        new(
            FirstMemory,
            "Recuerdos de Kalima I",
            StoryActor.Seer,
            StoryStepKind.Memory,
            "Ver el recuerdo",
            _ => StoryMemory.SeerText,
            "Las piedras de Kalima todavía no me hablan de ti. Vuelve cuando estés listo.",
            "Viste el primer recuerdo de Kalima.",
            StoryMemory.Sacrifice,
            1),
        new(
            SecondMemory,
            "Recuerdos de Kalima II",
            StoryActor.Seer,
            StoryStepKind.Memory,
            "Ver el recuerdo",
            _ => StoryMemory.WeddingSeerText,
            "Las piedras de este nivel todavía no me hablan de ti. Vuelve cuando estés listo.",
            "Viste el segundo recuerdo de Kalima.",
            StoryMemory.Wedding,
            2),
        new(
            SunkenKingdom,
            "El reino sumergido",
            StoryActor.Stranger,
            StoryStepKind.Errand,
            "Acepto",
            c =>
            [
                "Has vuelto. Y por tu mirada, el viejo mundo ya te mostró alguna de sus heridas. Lumen te habrá dicho que soy un traidor. No voy a discutirlo: prefiero mostrarte algo, y que decidas tú.",
                "Al salir de la Torre Perdida está Atlans, el reino sumergido. Sus criaturas no siempre fueron monstruos. Los Lizard King eran soldados del Imperio: la guardia de las costas. Algo los pudrió por dentro.",
                $"Tres de ellos son más fuertes que el resto. Los llaman Lizard King Elite. Mátalos y tráeme sus escamas, las del cuello, las que brillan. Quiero que veas con tus propios ojos lo que tienen grabado, {c.PlayerName}.",
            ],
            "Todavía no estás listo para lo que hay en el viejo mundo. Hazte más fuerte y vuelve.",
            "Entregaste las escamas del sello.",
            Objective: new(StoryObjectiveKind.KillMonster, 3, "Escamas del sello", "Lizard King Elite en Atlans", "Lizard King Elite", AtlansNumber),
            ProgressText: "Tres escamas de los Lizard King Elite de Atlans. No vuelvas con menos.",
            TurnInText: c =>
            [
                "Míralas de cerca. ¿Ves esas líneas, como venas negras bajo el brillo? No es una enfermedad. Es la marca de un sello que se agrieta.",
                "Hace mil años, un mago llamado Etramu Renos encerró a Kundun. Sebina ya te habrá hablado de él. Su sello no era eterno: lo hizo para durar mil años, ni un día más. Y esos mil años se están acabando.",
                "Cuando el sello se debilita, lo primero que se pudre es lo que estuvo cerca de Kundun. Los soldados de Atlans juraron defender al Imperio, y hoy ni siquiera recuerdan quiénes fueron.",
                $"Te preguntarás cómo sé todo esto. Lo sé porque yo estaba ahí. Vengo de hace mil años, {c.PlayerName}. Crucé el tiempo para estar aquí el día que el sello se rompa. Y ese día está cerca.",
            ],
            TurnInLabel: "Continuar"),
        new(
            Ring,
            "El anillo",
            StoryActor.Lumen,
            StoryStepKind.Errand,
            "Lo traeré",
            c =>
            [
                $"{c.PlayerName}, ven, siéntate un momento. No, hoy no te voy a cobrar. Quiero pedirte un favor, y es de los que no se pagan con zen.",
                "Hace mucho, mucho tiempo, alguien perdió un anillo en la Torre Perdida. Un anillo sencillo, de plata. Las sombras de la torre se quedan con todo lo que brilla, y una de ellas lo lleva encima desde entonces: la recorre desde el primer piso, como si todavía lo buscara a él.",
                "Busca a la sombra más fuerte, la que llaman Shadow Elite, y tráeme ese anillo. No me preguntes por qué lo quiero. Y no se lo muestres a nadie. A nadie, ¿me entiendes?",
            ],
            "Sigue haciéndote fuerte. Cuando llegue el momento, tendré algo que pedirte.",
            "Le entregaste el anillo a Lumen.",
            Objective: new(StoryObjectiveKind.KillMonster, 1, "Anillo grabado", "Shadow Elite en Lost Tower 1", "Shadow Elite", LostTowerNumber),
            ProgressText: "El anillo lo lleva una Shadow Elite, en el primer piso de la Torre Perdida. Ten cuidado: las sombras no sueltan fácil lo que guardan.",
            TurnInText: c =>
            [
                "Lo encontraste... Dámelo. Despacio.",
                "(Lumen mira el anillo en silencio durante un largo rato. Por dentro tiene dos letras grabadas: M y L.)",
                $"Era de alguien a quien le prometieron un para siempre que nunca llegó. Es todo lo que voy a decir. Gracias, {c.PlayerName}. No sabes lo que esto significa para mí.",
                "Y ahora vete, antes de que esta vieja tabernera se ponga a llorar delante de los clientes. Anda.",
            ],
            TurnInLabel: "Continuar"),
        new(
            Devotees,
            "Los devotos",
            StoryActor.Stranger,
            StoryStepKind.Errand,
            "Acepto",
            _ =>
            [
                "Hay algo que no te conté. No todos en este mundo quieren que Kundun siga encerrado. Hay quienes lo adoran. Se hacen llamar los devotos, y se esconden en las ruinas del desierto de Tarkan.",
                "Hace semanas que los sigo. Se reúnen en lo más profundo de la dungeon de Tarkan, y su jefe recibe órdenes de alguien. Quiero saber de quién.",
                "Entra, acaba con su jefe y busca entre sus cosas: cualquier papel, cualquier marca. Yo no puedo entrar. Me conocen.",
            ],
            "Todavía no. Hazte más fuerte y vuelve a buscarme.",
            "Artorias quemo la carta de los devotos.",
            Objective: new(StoryObjectiveKind.FinishDungeon, 1, "Carta sin firma", "Completá la dungeon de Tarkan", DungeonNumber: TarkanDungeonNumber),
            ProgressText: "Los devotos se esconden en la dungeon de Tarkan. Llega hasta el final y tráeme lo que encuentres en su jefe.",
            TurnInText: _ =>
            [
                "Una carta. Sin firma, claro. Léela tú.",
                "(La carta dice: «Su devoción no pasa inadvertida. El oro llegará con la próxima luna. Sigan debilitando el sello, como acordamos. Él volverá, y los que lo esperaron serán recordados.»)",
                "(Artorias la lee dos veces. Después la acerca a una antorcha y la deja arder hasta que no queda nada.)",
                "Ya sé quién es. Todavía no es momento. Si te lo digo ahora, harás algo de lo que te vas a arrepentir... y quien firmó esto sin firmar lo sabría antes de que cruzaras la puerta. Hazte fuerte. Cuando llegue la hora, vas a tener que elegir sabiendo la verdad.",
            ],
            TurnInLabel: "Continuar"),
        new(
            ThirdMemory,
            "Recuerdos de Kalima III",
            StoryActor.Seer,
            StoryStepKind.Memory,
            "Ver el recuerdo",
            _ => StoryMemory.SealSeerText,
            "Las piedras de este nivel todavía no me hablan de ti. Vuelve cuando estés listo.",
            "Viste el tercer recuerdo de Kalima.",
            StoryMemory.Seal,
            3),
        new(
            RunedilSpell,
            "El hechizo de Runedil",
            StoryActor.Stranger,
            StoryStepKind.Errand,
            "Lo llevaré",
            _ =>
            [
                "Necesito pedirte algo, y no quiero preguntas. Toma este amuleto. Es lo único que traje de mi tiempo, además de la espada.",
                "En Elbeland vive una mujer llamada Rhea. Entiende de magia dimensional como pocos en esta época. Llévale el amuleto y pregúntale si todavía funciona. No le digas de quién es.",
                "Y no se lo cuentes a nadie. A nadie, ¿me oíste?",
            ],
            "Todavía no. Hazte más fuerte y vuelve a buscarme.",
            "Rhea reconocio la magia de Runedil.",
            ProgressText: "Rhea está en Elbeland. Llévale el amuleto. No pierdas el tiempo conmigo.",
            TurnInText: c =>
            [
                "Un amuleto... A ver. (Rhea lo hace girar entre los dedos y la piedra se enciende con una luz violeta.) Esto no es de esta época. Ni de la anterior.",
                "Conozco esta magia. Es de Runedil, el mago dimensional del Imperio. Las invocadoras todavía estudiamos sus escritos, aunque nadie creía que fueran más que leyendas.",
                "El amuleto guarda un hechizo que ata a una persona a un sello. Mientras el sello dure, el que lo lleva vive. Por eso pudo cruzar mil años sin envejecer un día.",
                "¿Entiendes lo que eso significa? Cuando el sello caiga, él se va a ir con él. No morirá peleando: simplemente dejará de estar.",
                $"(Rhea te devuelve el amuleto.) Dile a tu amigo que su secreto está a salvo conmigo. Pero ahora tú también lo sabes, {c.PlayerName}, y eso pesa.",
            ],
            TurnInLabel: "Continuar",
            TurnInActor: StoryActor.Rhea),
        new(
            SonOfGaion,
            "El hijo de Gaion",
            StoryActor.Stranger,
            StoryStepKind.Errand,
            "Acepto",
            c =>
            [
                $"{c.PlayerName}. Lo que te contó Rhea... no hace falta que digas nada. Sé que lo sabes. No cambia nada: tengo una tarea, y la voy a terminar.",
                "Pero para terminarla necesito a alguien que no tiemble. En Aida, el bosque de los espíritus, los muertos ya no descansan. El sello se agrieta y ellos lo sienten antes que nadie.",
                "Limpia ese bosque: trescientos monstruos de Aida. Después vuelve. Quiero ver cuánto creciste desde la primera vez que me enfrentaste.",
            ],
            "Todavía no. Hazte más fuerte y vuelve a buscarme.",
            "Artorias revelo quien es Lumen.",
            Objective: new(StoryObjectiveKind.KillMonster, 300, "Monstruos de Aida", "Cualquier monstruo de Aida", MapNumber: AidaNumber),
            ProgressText: "Trescientos monstruos de Aida. Cuando termines, vuelve y desenvaina.",
            TurnInText: _ =>
            [
                "Volviste. Y hueles a bosque muerto. Bien.",
                "Te voy a contar algo que nunca le conté a nadie en esta época. Mi padre era el general Gaion, el hombre más valiente que conocí. Murió por culpa de una mujer que amó demasiado. Ella abrió una puerta que tenía que quedar cerrada, y mi padre fue el que se puso delante.",
                "Ahora, desenvaina. Esta vez no me voy a contener.",
            ],
            TurnInLabel: "Duelo",
            DuelAfterTurnIn: true,
            AfterDuelText: c =>
            [
                "Basta... Basta. Me ganaste de verdad. Mi padre te habría dado un lugar en su guardia.",
                "Te ganaste el derecho a saber. La mujer que abrió aquella puerta se llamaba Lemuria. Era la aprendiz del mago del Imperio, y su prometida.",
                $"Y no murió, {c.PlayerName}. Sigue viva, mil años después. La tabernera que te sirve cerveza en Lorencia se llama Lemuria.",
                "No le hagas nada. Todavía no. Si es quien creo, ella misma te lo va a contar. Mírala a los ojos cuando lo haga.",
            ]),
        new(
            Confession,
            "La confesión",
            StoryActor.Lumen,
            StoryStepKind.Errand,
            "Las traeré",
            _ =>
            [
                "Él te lo contó, ¿verdad? Lo veo en tu cara. Siéntate. Hace mil años que nadie me mira así.",
                "Sí. Me llamo Lemuria. Fui la aprendiz de Mephis, y iba a ser su esposa. Tú viste la boda en Kalima: sabes que nunca terminó.",
                "Rompí el sello. Escuchaba a Mephis llamarme desde la piedra, noche tras noche, y no pude más. Lo que salió no era él. Gaion murió por mi culpa, y lo cargo cada día desde entonces. Nunca quise que muriera nadie.",
                "Pero el obispo lo dijo en el altar: que el lazo que nos unía fuera más fuerte que cualquier sello. Yo le creo. Si ese lazo todavía me ata a Mephis, puede sacarlo del titán.",
                "Para el rito necesito plumas del Fénix de la Oscuridad, el que anida en Icarus. Tres. Tráemelas... y después decide tú si sigo siendo una traidora.",
            ],
            "Sigue haciéndote fuerte. Cuando llegue el momento, tendré algo que contarte.",
            "Lumen te conto su verdad.",
            Objective: new(StoryObjectiveKind.KillMonster, 3, "Plumas del Fénix", "Phoenix of Darkness en Icarus", "Dark Phoenix", IcarusNumber),
            ProgressText: "Tres plumas del Fénix de la Oscuridad (Phoenix of Darkness), en Icarus. Cuídate de sus llamas.",
            TurnInText: c =>
            [
                $"Tres plumas... Siguen tibias. Gracias, {c.PlayerName}.",
                "No te pido que me perdones. Te pido que recuerdes tu promesa: dijiste que lo salvarías. Mephis sigue ahí dentro. Lo sé, porque todavía lo escucho.",
                "Cuando llegue el día, vas a tener que elegir. Artorias quiere destruirlo. Yo quiero traerlo de vuelta. Los dos tenemos razón, y ese es el problema.",
            ],
            TurnInLabel: "Continuar"),
        new(
            FourthMemory,
            "Recuerdos de Kalima IV",
            StoryActor.Seer,
            StoryStepKind.Memory,
            "Ver el recuerdo",
            _ => StoryMemory.BrideSeerText,
            "Las piedras de este nivel todavía no me hablan de ti. Vuelve cuando estés listo.",
            "Viste el cuarto recuerdo de Kalima.",
            StoryMemory.Bride,
            4),
        new(
            EtramuDiary,
            "El diario de Etramu",
            StoryActor.Sebina,
            StoryStepKind.Errand,
            "Acepto",
            c =>
            [
                $"Volviste, {c.PlayerName}. Tengo noticias, y no son buenas. El sello de Etramu se debilita más rápido de lo que mi familia calculaba. Lo siento en las velas del templo: ya no arden derecho.",
                "Mi antepasado tenía un observatorio en las ruinas de Kanturu, lejos de los ojos del Imperio. Allí escribía lo que no se atrevía a decir en voz alta. Si dejó instrucciones para el día en que el sello se agotara, están en su diario.",
                $"Las ruinas están tomadas por las máquinas de guerra de Kanturu. Completa su dungeon y tráeme el diario. Y, {c.PlayerName}... no se lo muestres a nadie hasta que yo lo lea.",
            ],
            "Que la Luz te acompañe. Todavía no es momento de que hablemos.",
            "Recuperaste el diario de Etramu.",
            Objective: new(StoryObjectiveKind.FinishDungeon, 1, "Diario de Etramu", "Completá la dungeon de Kanturu", DungeonNumber: KanturuDungeonNumber),
            ProgressText: "El observatorio de Etramu está en lo profundo de las ruinas de Kanturu. Completa su dungeon y tráeme el diario.",
            TurnInText: _ =>
            [
                "El diario... Tiene su sello en la tapa. Déjame leerlo.",
                "(Sebina pasa las páginas en silencio. Al llegar a la última, se detiene. Está quemada a la mitad.)",
                "Escucha lo que dice: «No se lo puede matar sin liberarlo. No se lo puede liberar sin perderlo. Solo queda una puerta...» Y nada más. El fuego se llevó el resto.",
                "No sé qué puerta es. Y hasta que lo sepa, esto no sale de aquí. Ni Artorias ni Lumen deben leerlo: cada uno haría con la mitad de la verdad algo peor que con ninguna.",
            ],
            TurnInLabel: "Continuar"),
        new(
            ArmyAwakens,
            "El ejército despierta",
            StoryActor.Stranger,
            StoryStepKind.Errand,
            "Acepto",
            c =>
            [
                $"Llegas justo, {c.PlayerName}. Mis exploradores no volvieron de Karutan. El último que vi con vida decía lo mismo una y otra vez: «marchan en formación».",
                "Los monstruos no marchan en formación. Los soldados sí. Es el ejército de Kundun: lo que quedó de la guardia que cayó con él hace mil años. El sello se agrieta y ellos despiertan primero.",
                "Tienen tres comandantes. Sin ellos, el resto es una jauría sin dueño. Ve a Karutan y mátalos a los tres. Cuando llegues, se van a mostrar: te estaban esperando.",
            ],
            "Todavía no. Lo que viene es más grande que tú. Hazte más fuerte.",
            "Mataste a los comandantes del ejercito de Kundun.",
            Objective: new(
                StoryObjectiveKind.SummonedFoes,
                3,
                "Comandantes del ejército",
                "Comandantes en Karutan 1 (45, 70)",
                MapNumber: KarutanNumber,
                Foes:
                [
                    new(574, 8, 1.5f, 573, 3), // Crypos with Crypta
                    new(575, 8, 1.5f, 572, 3), // Condra with Gollock
                    new(576, 8, 1.5f, 571, 3), // Narcondra with Orcus
                ],
                SpotX: 45,
                SpotY: 70),
            ProgressText: "Tres comandantes en Karutan. Se van a mostrar cuando llegues. No dejes ninguno en pie.",
            TurnInText: c =>
            [
                "Los tres. Bien. Por unos días, Karutan va a tener paz.",
                "¿Sabes qué es lo peor? Esos soldados llevaban los colores del Imperio. Los mismos que llevaba mi padre. Kundun no solo despertó a su ejército: se quedó con el nuestro.",
                "(Artorias guarda silencio un momento.) Yo estaba en el trono el día del sacrificio. Vi a Mephis ofrecerse solo, cuando nadie más se atrevía. Mi padre lo admiraba. Decía que era el hombre más valiente de la corte.",
                $"A veces ya no sé si odio a Kundun... o a lo que le hicieron. No me mires así, {c.PlayerName}. No cambia lo que hay que hacer.",
            ],
            TurnInLabel: "Continuar"),
        new(
            FifthMemory,
            "Recuerdos de Kalima V",
            StoryActor.Seer,
            StoryStepKind.Memory,
            "Ver el recuerdo",
            _ => StoryMemory.GaionSeerText,
            "Las piedras de este nivel todavía no me hablan de ti. Vuelve cuando estés listo.",
            "Viste el quinto recuerdo de Kalima.",
            StoryMemory.LastStand,
            5),
        new(
            WolfAltars,
            "Los altares del lobo",
            StoryActor.Lumen,
            StoryStepKind.Errand,
            "Iré",
            _ =>
            [
                "Siéntate. Esta vez no te traigo cerveza: te traigo un pedido.",
                "Los altares de Crywolf no son lo que parecen. Etramu los levantó como anclas de su sello: mientras su fuego arda, el sello no se abre. Y mientras no se abra, Mephis sigue preso.",
                "Balgass, el señor de los lobos, está allí. Si cae, los altares se debilitan. Mátalo. Y si ves a Artorias por el fuerte... no le digas que te mandé yo. Todavía no.",
            ],
            "Todavía no, querido. Crywolf es para los que ya vieron mucho.",
            "Lumen y Artorias se encontraron en Crywolf.",
            Objective: new(
                StoryObjectiveKind.SummonedFoes,
                1,
                "Balgass",
                "Balgass en Crywolf (50, 194)",
                MapNumber: CrywolfNumber,
                Foes:
                [
                    new(349, 1, 1, 315, 4), // Balgass with Werewolf Heroes
                ],
                SpotX: 50,
                SpotY: 194),
            ProgressText: "Balgass te espera en Crywolf. Cuando caiga, ve a contárselo a Artorias: él también estaba allí.",
            TurnInText: c =>
            [
                $"Así que fuiste tú. Yo le pedí a la guardia del fuerte que defendiera los altares de Balgass, y tú lo mataste por pedido de ella. Pedíamos lo mismo, {c.PlayerName}, por motivos opuestos.",
                "(Artorias aprieta los puños.) Ella estaba allí, en el fuerte. Cara a cara, por primera vez en mil años. Me dijo: «Tu padre era un buen hombre. Lo siento».",
                "Le contesté que se guardara el perdón para cuando lo mereciera. Y se fue sin decir nada más.",
                "Ella te contará su versión. Yo te doy la mía: mi padre murió porque dudó un segundo. Yo no voy a dudar. Cuando llegue el día, vas a tener que elegir con quién estás.",
            ],
            TurnInLabel: "Continuar",
            TurnInActor: StoryActor.Stranger),
        new(
            SixthMemory,
            "Recuerdos de Kalima VI",
            StoryActor.Seer,
            StoryStepKind.Memory,
            "Ver el recuerdo",
            _ => StoryMemory.ThousandYearsSeerText,
            "Las piedras de este nivel todavía no me hablan de ti. Vuelve cuando estés listo.",
            "Viste el sexto recuerdo de Kalima.",
            StoryMemory.ThousandYears,
            6),
        new(
            LastPage,
            "La última página",
            StoryActor.Sebina,
            StoryStepKind.Errand,
            "Acepto",
            c =>
            [
                $"{c.PlayerName}, encontré la otra mitad. O sé dónde está. Etramu no quemó la última página: la partió en dos, y escondió una mitad lejos de su observatorio.",
                "Los registros del templo hablan de un nido en el hielo de Raklion, donde la reina araña guarda todo lo que brilla. Selupan. Lleva siglos sobre esa media página sin saber lo que es.",
                "Ve a Raklion. Cuando llegues, ella va a salir a buscarte: siente el sello en ti, como todos los que llevan mucho tiempo cerca de Kundun. Mátala y tráeme la página.",
            ],
            "Que la Luz te acompañe. Todavía no es momento de que hablemos.",
            "Sebina leyo la frase completa de Etramu.",
            Objective: new(
                StoryObjectiveKind.SummonedFoes,
                1,
                "Media página de Etramu",
                "Selupan en Raklion (160, 212)",
                MapNumber: RaklionNumber,
                Foes:
                [
                    new(459, 1, 1, 456, 3), // Selupan with Ice Giants
                ],
                SpotX: 160,
                SpotY: 212),
            ProgressText: "Selupan guarda la media página en Raklion. Va a salir a tu encuentro cuando llegues.",
            TurnInText: c =>
            [
                "La tienes. Déjame juntarlas... Encajan. Es su letra, sin duda.",
                "«No se lo puede matar sin liberarlo. No se lo puede liberar sin perderlo. Solo queda una puerta: un sello que no viva en este mundo.»",
                "Un sello que no viva en este mundo... No sé qué significa. Etramu murió sin decirlo, y yo no sé leer lo que él no escribió.",
                "(La tierra tiembla. Las velas del templo se apagan de golpe.) ¿Lo sentiste? Ya empezó. El sello se está rompiendo.",
                $"Pronto vas a tener que ir con ellos, {c.PlayerName}. Con Lumen y con Artorias. Ya no puedo protegerte de elegir.",
                "Pero antes busca a la vidente en lo más hondo de Kalima. Si alguien sabe qué hay del otro lado de este mundo, son esas piedras.",
            ],
            TurnInLabel: "Continuar"),
        new(
            SeventhMemory,
            "Recuerdos de Kalima VII",
            StoryActor.Seer,
            StoryStepKind.Memory,
            "Ver el recuerdo",
            _ => StoryMemory.DepartureSeerText,
            "Las piedras de este nivel todavía no me hablan de ti. Vuelve cuando estés listo.",
            "Viste el septimo recuerdo de Kalima.",
            StoryMemory.Departure,
            7),
        new(
            Choice,
            "La elección",
            StoryActor.Stranger,
            StoryStepKind.Choice,
            "Ir con Artorias",
            c =>
            [
                "¿Lo sientes? La tierra tiembla bajo la Torre Perdida. El sello se rompe, y ya no quedan días: quedan horas.",
                $"Cuando caiga, alguien tiene que terminar esto. Mi padre murió por no hacerlo. Dudó un segundo, {c.PlayerName}, y ese segundo le costó la vida. Yo no voy a dudar.",
                "No te pido que la odies a ella. Te pido que bajes conmigo a la sala de las cuatro fosas y me cubras la espalda mientras termino lo que él empezó.",
                "Ve a escucharla, si quieres. Es justo. Pero cuando elijas, elige para siempre: no hay vuelta atrás.",
            ],
            "Todavía no. La vidente de Kalima tiene algo que mostrarte antes. Ve a verla.",
            null,
            SecondActor: StoryActor.Lumen,
            SecondText: c =>
            [
                $"{c.PlayerName}. Siéntate. ¿Ves cómo tiembla la copa? Nadie la toca. Es él. Se está despertando.",
                "Me prometiste que lo salvarías. Fue lo primero que me diste, antes de saber quién eras y quién era yo. Hoy vengo a cobrarte esa promesa.",
                "Ayúdame a abrir el sello y yo lo traeré de vuelta. Con el lazo de la boda, con las plumas, con todo lo que tengo. Mil años preparé este día.",
                "Artorias quiere matarlo. Si vas con él, Mephis muere por segunda vez, y esta vez para siempre. Elige... y elige con el corazón.",
            ],
            SecondAcceptLabel: "Ir con Lemuria"),
        new(
            SealBattle,
            "La batalla del sello",
            StoryActor.Stranger,
            StoryStepKind.Errand,
            "Vamos",
            c =>
            [
                $"Sabía que vendrías, {c.PlayerName}. Escucha bien, porque no lo voy a repetir.",
                "En lo más hondo de la Torre Perdida está la sala de las cuatro fosas. Ahí lo encerró Etramu, y ahí se está despertando. Su ejército ya lo rodea.",
                "Entra con quien quieras a tu lado. Acaba con su guardia, y cuando Kundun se ponga de pie, no le des tiempo de hablar. Su voz es lo más peligroso que tiene.",
                "Yo voy a estar ahí. Esta vez, alguien termina lo que empezó.",
            ],
            "Todavía no. Hazte más fuerte: lo que hay en esa sala no perdona.",
            "Kundun quedo sellado en Kalima.",
            StoryMemory.SealClimax,
            Objective: new(
                StoryObjectiveKind.SummonedFoes,
                3,
                "Kundun y su guardia",
                "Sala de las cuatro fosas, Lost Tower (30, 212)",
                MapNumber: LostTowerNumber,
                Foes:
                [
                    new(335, 4, 1.5f, 334, 3), // Necron 7 with Death Angels 7
                    new(336, 4, 1.5f, 333, 3), // Death Centurion 7 with Blood Soldiers 7
                    new(StoryMemory.KundunLookNumber, 8, 1.5f, 332, 4, FallsAtHealth: 0.1f), // Kundun with Rogue Centurions 7; he falls at 10 %
                ],
                SpotX: SealHallX,
                SpotY: SealHallY),
            ProgressText: "La sala de las cuatro fosas, en lo más hondo de la Torre Perdida. Acaba con su guardia, y con él.",
            TurnInText: _ =>
            [
                "Volviste de la sala. Lo que pasó ahí abajo... todavía no sé cómo contarlo. Mira, y entiende.",
            ],
            TurnInLabel: "Continuar",
            Side: StorySide.Artorias),
        new(
            TheBond,
            "El lazo",
            StoryActor.Lumen,
            StoryStepKind.Errand,
            "Vamos",
            c =>
            [
                $"Gracias, {c.PlayerName}. Sabía que no ibas a romper tu promesa.",
                "Escúchame. Las cuatro fosas de la Torre Perdida todavía arden: son el fuego del sello de Etramu. Él dejó guardianes de piedra en cada una, para que nadie las apagara.",
                "Destruye a los cuatro guardianes y las fosas se apagarán. Cuando la última se apague, yo voy a estar en el centro de la sala, cantando. Él me va a escuchar.",
                "Las sombras van a salir de las fosas. No dejes que me toquen hasta que termine. Por favor.",
            ],
            "Todavía no, querido. Hazte más fuerte: esas fosas no perdonan.",
            "Kundun quedo sellado en Kalima.",
            StoryMemory.BondClimax,
            Objective: new(
                StoryObjectiveKind.SummonedFoes,
                4,
                "Guardianes de las fosas",
                "Sala de las cuatro fosas, Lost Tower (30, 212)",
                MapNumber: LostTowerNumber,
                Foes:
                [
                    new(551, 9, 1.5f, StoryMemory.ShadowLookNumber, 3), // Bloody Golem with Shadows
                    new(551, 9, 1.5f, StoryMemory.ShadowLookNumber, 3),
                    new(551, 9, 1.5f, StoryMemory.ShadowLookNumber, 3),
                    new(551, 9, 1.5f, StoryMemory.ShadowLookNumber, 3),
                ],
                SpotX: SealHallX,
                SpotY: SealHallY),
            ProgressText: "Los cuatro guardianes de piedra, en la sala de las cuatro fosas de la Torre Perdida. Rómpelos y las fosas se apagarán.",
            TurnInText: _ =>
            [
                "Las fosas se apagaron... Lo sentí desde aquí. Ven, mira lo que pasó después.",
            ],
            TurnInLabel: "Continuar",
            Side: StorySide.Lemuria),
        new(
            Epilogue,
            "Lo que queda",
            StoryActor.Lumen,
            StoryStepKind.Talk,
            "Continuar",
            c => c.Side == StorySide.Lemuria
                ?
                [
                    $"Volviste, {c.PlayerName}. Siéntate. Esta vez invito yo, y no me discutas.",
                    "Lo escuché decir que sí. «Acepto. Hoy, mañana y siempre.» Mil años esperé escuchar esas palabras, y las dijo en el peor lugar del mundo, con un titán en la garganta.",
                    "No pude traerlo de vuelta. Nadie podía: ya no era él ni el titán, era los dos. Artorias lo supo antes que yo. Y aun así se lo llevó con cuidado, como a un amigo.",
                    "(Lumen saca el anillo de plata del bolsillo del delantal. M y L.) Esto me lo quedo. Algunas promesas se cumplen tarde, pero se cumplen.",
                    "Gracias por ir conmigo. Ahora ve a vivir. Y si algún día bajas a lo más hondo de Kalima, salúdalos de mi parte.",
                ]
                :
                [
                    $"Volviste, {c.PlayerName}. Siéntate. Esta vez invito yo, y no me discutas.",
                    "No te culpo. Elegiste lo que creíste justo, y tenías razón. Él tampoco te culparía: Mephis se ofreció primero, hace mil años, cuando nadie más se atrevía.",
                    "No se lo podía salvar. Ya no era él ni el titán, era los dos. Artorias lo supo, y aun así se lo llevó con cuidado, como a un amigo. Su padre habría estado orgulloso.",
                    "(Lumen saca el anillo de plata del bolsillo del delantal. M y L.) Esto me lo quedo. Algunas promesas no se cumplen, pero se guardan.",
                    "Gracias por terminar lo que nosotros empezamos. Ahora ve a vivir. Y si algún día bajas a lo más hondo de Kalima, salúdalos de mi parte.",
                ],
            "Sigue tu camino, querido. Cuando todo termine, ven a verme.",
            "Terminaste la historia de PeroniaMU."),
    ];

    /// <summary>
    /// Gets what an actor says when it has nothing to tell to the player right now.
    /// </summary>
    /// <param name="actor">The actor.</param>
    /// <param name="finishedStep">The last step which the player finished.</param>
    /// <returns>The text.</returns>
    public static string GetIdleText(StoryActor actor, int finishedStep) => actor switch
    {
        StoryActor.Stranger when finishedStep >= SeventhMemory => "La vidente te mostró de dónde vengo. Ya sabes lo que me espera. Ahora decide con quién vas.",
        StoryActor.Lumen when finishedStep >= Epilogue => "Esta copa va por ellos dos. Ahora anda, que el mundo no se va a recorrer solo.",
        StoryActor.Lumen when finishedStep >= SeventhMemory => "La copa tiembla sola. Ya no queda tiempo, querido.",
        StoryActor.Stranger when finishedStep >= WolfAltars => "Ya elegí mi bando hace mil años. Tú todavía estás a tiempo de elegir el tuyo.",
        StoryActor.Stranger when finishedStep >= ArmyAwakens => "Karutan tiene paz por ahora. Aprovéchala: no va a durar.",
        StoryActor.Stranger when finishedStep >= SonOfGaion => "Ya sabes quién es ella. Lo que hagas con eso es cosa tuya.",
        StoryActor.Stranger when finishedStep >= RunedilSpell => "Rhea te lo contó, ¿verdad? Entonces no perdamos el tiempo que me queda.",
        StoryActor.Lumen when finishedStep >= WolfAltars => "Lo vi en el fuerte. Tiene los ojos de su padre. Ojalá algún día me deje explicarle.",
        StoryActor.Lumen when finishedStep >= Confession => "Las plumas ya están a salvo. Ahora anda, y no me mires así: sigo siendo tu tabernera.",
        StoryActor.Stranger when finishedStep >= Devotees => "Sigue renaciendo. La vidente de Kalima tiene cosas que mostrarte que yo no sabría contar.",
        StoryActor.Stranger when finishedStep >= SunkenKingdom => "Ya sabes de dónde vengo. No pierdas el tiempo conmigo: el sello no espera.",
        StoryActor.Lumen when finishedStep >= Ring => "Gracias otra vez por el anillo. Ahora anda, que el mundo no se va a recorrer solo.",
        StoryActor.Stranger when finishedStep >= EndOfFirstPart => "Lumen te habrá dicho cosas sobre mí. Júzgame por lo que has visto, no por lo que te cuenten. Volveremos a hablar cuando el viejo mundo te haya mostrado sus heridas.",
        StoryActor.Stranger when finishedStep >= Dungeon => "Hazte más fuerte. Nos queda poco tiempo, y un camino muy largo.",
        StoryActor.Stranger when finishedStep >= Devias => "El bosque de hielo te espera al norte. Vuelve cuando hayas visto a su reina.",
        StoryActor.Stranger => "No tengo nada que decirte. Todavía.",
        StoryActor.Sebina when finishedStep >= TheBond => "Un sello que no viva en este mundo. Etramu lo sabía, y Artorias lo entendió. Mi familia por fin puede descansar.",
        StoryActor.Sebina when finishedStep >= LastPage => "Un sello que no viva en este mundo... Lo repito cada noche y sigo sin entenderlo.",
        StoryActor.Sebina when finishedStep >= EtramuDiary => "La última página del diario me quita el sueño. Si encuentras algo más de Etramu, tráemelo.",
        StoryActor.Sebina => "Que la Luz te acompañe.",
        StoryActor.Seer when finishedStep >= TheBond => "Lo que enfrentas en lo más hondo de Kalima es lo que se filtra del sello de Artorias. Cada vez que lo vences, el sello se sostiene un poco más. Por eso vuelve, y por eso hay que volver a vencerlo.",
        StoryActor.Seer => "Las piedras de este lugar todavía no me muestran nada para ti. Sigue tu camino; cuando estés listo, me hablarán.",
        _ => "Anda, que el mundo no se va a recorrer solo.",
    };

    /// <summary>
    /// Gets the letter of the stranger to a player who can duel him now (step 2): where he waits. It has no accents,
    /// like the other messages of the game.
    /// </summary>
    /// <param name="playerName">The name of the player.</param>
    /// <param name="x">The x coordinate of the stranger in Lorencia.</param>
    /// <param name="y">The y coordinate of the stranger in Lorencia.</param>
    /// <returns>The text of the letter.</returns>
    public static string GetStrangerLetter(string playerName, byte x, byte y)
        => $"{playerName}: te vi irte y volver, una y otra vez, mas fuerte de lo que te fuiste. Tenemos que hablar, pero no en la taberna: alli hay oidos que escuchan demasiado. "
           + $"Te espero en Lorencia, en la puerta de un patio amurallado, fuera de la zona segura. Coordenadas: {x}, {y}. "
           + "Ven armado. -- Un forastero";

    /// <summary>
    /// Gets the step with a number.
    /// </summary>
    /// <param name="number">The number.</param>
    /// <returns>The step, or <c>null</c> if the story has no such step.</returns>
    public static StoryStep? GetStep(int number) => number >= 1 && number <= Steps.Count ? Steps[number - 1] : null;

    /// <summary>
    /// Splits paragraphs into the pages of a scene: a paragraph which is longer than <see cref="MaximumPageLength"/>
    /// continues on the next page, after the end of a sentence if possible.
    /// </summary>
    /// <param name="paragraphs">The paragraphs.</param>
    /// <returns>The pages.</returns>
    public static IReadOnlyList<string> Paginate(IEnumerable<string> paragraphs)
    {
        var pages = new List<string>();
        foreach (var paragraph in paragraphs)
        {
            var rest = paragraph.Trim();
            while (rest.Length > MaximumPageLength)
            {
                var cut = rest.LastIndexOfAny(['.', '!', '?', ':'], MaximumPageLength - 1);
                if (cut < MaximumPageLength / 3)
                {
                    cut = rest.LastIndexOf(' ', MaximumPageLength - 1);
                }

                if (cut <= 0)
                {
                    cut = MaximumPageLength - 1;
                }

                pages.Add(rest[..(cut + 1)].Trim());
                rest = rest[(cut + 1)..].Trim();
            }

            if (rest.Length > 0)
            {
                pages.Add(rest);
            }
        }

        return pages;
    }

    private static string GetPact(StoryClassFamily family) => family switch
    {
        StoryClassFamily.Knight => "Los guerreros como tú fueron la guardia imperial. Marchaban bajo el mando del general Gaion y eran el muro entre el Imperio y la oscuridad. Tu espada recuerda ese juramento, aunque tú lo hayas olvidado.",
        StoryClassFamily.Elf => "Las elfas como tú sellaron una alianza con el Imperio: gracias a ellas pudo domar la naturaleza rebelde del continente. Los bosques escuchaban su voz, y sus flechas cuidaban cada camino.",
        StoryClassFamily.Wizard => "Los altos magos como tú prestaron al Imperio su poder y su erudición. Los lideraba el propio Etramu Renos, mi antepasado. De sus torres salió la magia que selló a Kundun.",
        StoryClassFamily.Summoner => "Las invocadoras como tú le explicaron al Imperio cómo manejar la magia dimensional, ese don que solo unos pocos traen de nacimiento. Runedil, el mago que le abrió el camino a Artorias, era uno de los tuyos.",
        StoryClassFamily.MagicGladiator => "Los gladiadores mágicos fueron la élite del Imperio: la espada y la magia en la misma mano. El propio general Gaion era uno de ellos, y su guardia lo seguía a donde fuera. Tu linaje nunca rompió ese pacto: no tienes nada que renovar, solo que recordarlo.",
        StoryClassFamily.DarkLord => "Los señores oscuros descienden de los comandantes del Imperio, los que aprendieron a mandar ejércitos y bestias. Tu linaje nunca rompió su pacto: no tienes nada que renovar, solo que recordarlo.",
        _ => "Los luchadores vienen de los reinos hermanos del Imperio: guerreros de puño y espíritu que pelearon junto a la guardia de Gaion. Tu pacto es de sangre, no de palabra, y no necesita renovarse.",
    };
}
