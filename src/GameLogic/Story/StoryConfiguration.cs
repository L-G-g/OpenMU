// <copyright file="StoryConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Story;

/// <summary>
/// The configuration of the <see cref="StoryModeFeaturePlugIn"/>.
/// </summary>
public class StoryConfiguration
{
    /// <summary>
    /// Gets or sets the minimum resets to duel the stranger (step 2).
    /// </summary>
    [Display(Name = "Step 2 (duel against the stranger): minimum resets", Description = "The minimum resets to duel the stranger of Lorencia. Winning opens Devias.")]
    public int StrangerDuelMinimumResets { get; set; } = 2;

    /// <summary>
    /// Gets or sets the minimum resets of step 4, in which the stranger tells its name and opens the Dungeon.
    /// </summary>
    [Display(Name = "Step 4 (Artorias, Dungeon): minimum resets", Description = "The minimum resets for the scene in which the stranger tells its name and opens the Dungeon.")]
    public int DungeonMinimumResets { get; set; } = 5;

    /// <summary>
    /// Gets or sets a value indicating whether step 4 requires the finished dungeon of Devias.
    /// </summary>
    [Display(Name = "Step 4 requires the dungeon of Devias", Description = "If enabled, the player has to finish the dungeon of Devias (be there when its last boss falls) before step 4. Characters which entered the dungeon before they started the story count as finished.")]
    public bool DungeonRequiresDeviasDungeon { get; set; } = true;

    /// <summary>
    /// Gets or sets the minimum resets of step 5, in which Artorias sends the player to Sebina.
    /// </summary>
    [Display(Name = "Step 5 (Artorias sends to Sebina): minimum resets", Description = "The minimum resets for the scene in which Artorias tells the story of Kundun and sends the player to Sebina, who opens the Lost Tower and the first class change.")]
    public int SebinaMinimumResets { get; set; } = 15;

    /// <summary>
    /// Gets or sets the minimum resets of step 7, in which Lumen opens the remaining maps.
    /// </summary>
    [Display(Name = "Step 7 (Lumen, old world): minimum resets", Description = "The minimum resets for the last scene of the first part, in which Lumen opens the remaining maps.")]
    public int OldWorldMinimumResets { get; set; } = 20;

    /// <summary>
    /// Gets or sets the minimum resets of step 8, in which the seer of Kalima 1 shows the first memory.
    /// </summary>
    [Display(Name = "Step 8 (seer of Kalima 1, first memory): minimum resets", Description = "The minimum resets to watch the first memory (the sacrifice) with the seer at the entrance of Kalima 1. The seers of the deeper levels of Kalima show it too, for players whose resets already took them further.")]
    public int FirstMemoryMinimumResets { get; set; } = 20;

    /// <summary>
    /// Gets or sets the minimum resets of step 9, in which the seer of Kalima 2 shows the second memory.
    /// </summary>
    [Display(Name = "Step 9 (seer of Kalima 2, second memory): minimum resets", Description = "The minimum resets to watch the second memory (the wedding) with the seer at the entrance of Kalima 2. The seers of the deeper levels of Kalima show it too.")]
    public int SecondMemoryMinimumResets { get; set; } = 30;

    /// <summary>
    /// Gets or sets the minimum resets of step 10, in which Artorias sends the player to Atlans.
    /// </summary>
    [Display(Name = "Step 10 (Artorias, the sunken kingdom): minimum resets", Description = "The minimum resets for the mission in which Artorias sends the player to Atlans for the scales of three Lizard King Elite.")]
    public int SunkenKingdomMinimumResets { get; set; } = 33;

    /// <summary>
    /// Gets or sets the minimum resets of step 11, in which Lumen asks for the ring of the Lost Tower.
    /// </summary>
    [Display(Name = "Step 11 (Lumen, the ring): minimum resets", Description = "The minimum resets for the mission in which Lumen asks for a ring which a Shadow Elite of the Lost Tower carries.")]
    public int RingMinimumResets { get; set; } = 40;

    /// <summary>
    /// Gets or sets the minimum resets of step 12, in which Artorias sends the player to the dungeon of Tarkan.
    /// </summary>
    [Display(Name = "Step 12 (Artorias, the devotees): minimum resets", Description = "The minimum resets for the mission in which Artorias sends the player to the dungeon of Tarkan, where a cult of Kundun gathers.")]
    public int DevoteesMinimumResets { get; set; } = 52;

    /// <summary>
    /// Gets or sets the minimum resets of step 13, in which the seer of Kalima 3 shows the third memory.
    /// </summary>
    [Display(Name = "Step 13 (seer of Kalima 3, third memory): minimum resets", Description = "The minimum resets to watch the third memory (the first seal, in the Lost Tower) with the seer at the entrance of Kalima 3. The seers of the deeper levels of Kalima show it too.")]
    public int ThirdMemoryMinimumResets { get; set; } = 75;

    /// <summary>
    /// Gets or sets a value indicating whether the story and the skill quests are one questline.
    /// </summary>
    [Display(Name = "One questline with the skill quests", Description = "If enabled, the steps of the story and the tiers of the skill quests are one line of missions: each one starts only when the ones before it are done. The order comes from the requirements (resets above, level and resets of the skill quests, the maps of their monsters, the first class change). Game masters see it with /historia orden.")]
    public bool InterleaveSkillQuests { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the maps are locked until the story opens them.
    /// </summary>
    [Display(Name = "Lock maps", Description = "If enabled, the players can't warp or walk to the maps below until the story opens them.")]
    public bool LockMaps { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether game masters can enter the locked maps.
    /// </summary>
    [Display(Name = "Game masters ignore the map locks", Description = "If enabled, game masters can always enter the locked maps. Disable it to test the story with a game master.")]
    public bool GameMastersIgnoreLocks { get; set; } = true;

    /// <summary>
    /// Gets or sets the numbers of the maps which are always open.
    /// </summary>
    [Display(Name = "Maps open from the start", Description = "The numbers of the maps which every character can enter from the start, separated by commas: Lorencia, Noria and Elbeland.")]
    public string AlwaysOpenMaps { get; set; } = "0,3,51";

    /// <summary>
    /// Gets or sets a value indicating whether step 7 opens every map which isn't open from the start or opened by an earlier step.
    /// </summary>
    [Display(Name = "Step 7 opens all other maps", Description = "If enabled, every map which isn't open from the start nor opened by steps 3, 4 or 6 stays locked until step 7 (including the maps which aren't in the list of step 7). If disabled, only the maps of the lists are locked.")]
    public bool OldWorldOpensAllOtherMaps { get; set; } = true;

    /// <summary>
    /// Gets or sets the numbers of the maps which the stranger opens after the duel (step 3).
    /// </summary>
    [Display(Name = "Maps opened by step 3 (Devias)", Description = "The numbers of the maps which the stranger opens after the duel, separated by commas.")]
    public string DeviasMaps { get; set; } = "2";

    /// <summary>
    /// Gets or sets the numbers of the maps which Artorias opens with step 4.
    /// </summary>
    [Display(Name = "Maps opened by step 4 (Dungeon)", Description = "The numbers of the maps which the stranger opens when it tells its name, separated by commas.")]
    public string DungeonMaps { get; set; } = "1";

    /// <summary>
    /// Gets or sets the numbers of the maps which Sebina opens with step 6.
    /// </summary>
    [Display(Name = "Maps opened by step 6 (Lost Tower)", Description = "The numbers of the maps which Sebina opens, separated by commas.")]
    public string LostTowerMaps { get; set; } = "4";

    /// <summary>
    /// Gets or sets the numbers of the maps which Lumen opens with step 7.
    /// </summary>
    [Display(Name = "Maps opened by step 7 (old world)", Description = "The numbers of the maps which Lumen opens at the end of the first part, separated by commas: Atlans, Tarkan, Icarus, Kalima, Aida, Crywolf, Kanturu, Barracks, Refuge, Swamp of Calmness, Raklion, Vulcanus and Karutan.")]
    public string OldWorldMaps { get; set; } = "7,8,10,24,25,26,27,28,29,33,34,36,37,38,41,42,56,57,58,63,80,81";

    /// <summary>
    /// Gets or sets a value indicating whether the first class change quest of Sebina requires step 6.
    /// </summary>
    [Display(Name = "Class change requires Sebina's scene", Description = "If enabled, Sebina only starts her quests of the first class change after her scene of the story (step 6).")]
    public bool ClassChangeRequiresStory { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the first skill quest requires the first talk to Lumen.
    /// </summary>
    [Display(Name = "Skill quests require Lumen's first scene", Description = "If enabled, a character which didn't finish any skill quest yet has to talk to Lumen (step 1) before the NPCs offer their skill quests.")]
    public bool SkillQuestsRequireStory { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum distance between the player and the NPC to play a scene.
    /// </summary>
    [Display(Name = "Interaction range", Description = "The maximum distance (in tiles) between the player and the NPC to start a scene or to press its buttons.")]
    public int InteractionRange { get; set; } = 8;

    /// <summary>
    /// Gets or sets the seconds in which nothing can hurt a player who listens to a scene.
    /// </summary>
    [Display(Name = "Scene protection (seconds)", Description = "While a player listens to a scene, the client shows the NPC instead of the character. During these seconds (at most; it ends when the scene is closed) nothing can hurt the player. 0 turns it off.")]
    public int SceneProtectionSeconds { get; set; } = 180;

    /// <summary>
    /// Gets or sets the level of the stranger in the duel.
    /// </summary>
    [Display(Name = "Stranger: level", Description = "The level of the stranger in the duel. A change takes effect at the next duel of each player.")]
    public int StrangerLevel { get; set; } = 250;

    /// <summary>
    /// Gets or sets the resets of the stranger in the duel.
    /// </summary>
    [Display(Name = "Stranger: resets", Description = "The resets of the stranger in the duel; it gets the stat points of these resets.")]
    public int StrangerResets { get; set; } = 1;

    /// <summary>
    /// Gets or sets the skill tier of the stranger in the duel.
    /// </summary>
    [Display(Name = "Stranger: skill tier", Description = "The stranger is a magic gladiator with the skills of a spectre rival of this evolution (0 to 8).")]
    public int StrangerSkillTier { get; set; } = 1;

    /// <summary>
    /// Gets or sets the level of the items of the stranger in the duel.
    /// </summary>
    [Display(Name = "Stranger: item level", Description = "The level of the armor and the sword of the stranger in the duel (0 to 15).")]
    public int StrangerItemLevel { get; set; } = 3;

    /// <summary>
    /// Gets or sets a value indicating whether the clients see the stranger of Lorencia as a magic gladiator.
    /// </summary>
    [Display(Name = "Stranger: shown as a magic gladiator", Description = "If enabled, the clients see the stranger of Lorencia (Artorias) as a character: a magic gladiator with the equipment of his next duel (Storm Crow set, and Hurricane set from the second duel on), at the item level of that duel. A click on him (cinematicas.dll) or on his mark starts his scene. If disabled, he has the look of the Doorkeeper Titus.")]
    public bool StrangerShownAsGladiator { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the stranger sends a letter to the players who can duel him for the first time.
    /// </summary>
    [Display(Name = "Stranger: letter at step 2", Description = "If enabled, a player who can duel the stranger (step 2) gets a letter from him with the place where he waits in Lorencia. Each character gets it once.")]
    public bool StrangerSendsLetter { get; set; } = true;

    /// <summary>
    /// Gets or sets the minimum resets of step 14, in which Artorias asks the player to bring his amulet to Rhea.
    /// </summary>
    [Display(Name = "Step 14 (Artorias and Rhea, the spell of Runedil): minimum resets", Description = "The minimum resets for the mission in which Artorias asks the player to bring his amulet to Rhea in Elbeland.")]
    public int RunedilSpellMinimumResets { get; set; } = 75;

    /// <summary>
    /// Gets or sets the minimum resets of step 15, the second duel against Artorias.
    /// </summary>
    [Display(Name = "Step 15 (Artorias, the son of Gaion): minimum resets", Description = "The minimum resets for the mission in which Artorias sends the player to Aida and duels it again.")]
    public int SonOfGaionMinimumResets { get; set; } = 90;

    /// <summary>
    /// Gets or sets the minimum resets of step 16, in which Lumen confesses.
    /// </summary>
    [Display(Name = "Step 16 (Lumen, the confession): minimum resets", Description = "The minimum resets for the mission in which Lumen tells who she is and asks for the feathers of the Phoenix of Darkness of Icarus.")]
    public int ConfessionMinimumResets { get; set; } = 110;

    /// <summary>
    /// Gets or sets the minimum resets of step 17, in which the seer of Kalima 4 shows the fourth memory.
    /// </summary>
    [Display(Name = "Step 17 (seer of Kalima 4, fourth memory): minimum resets", Description = "The minimum resets to watch the fourth memory (Lemuria breaks the stone, in the Lost Tower) with the seer at the entrance of Kalima 4. The seers of the deeper levels of Kalima show it too.")]
    public int FourthMemoryMinimumResets { get; set; } = 150;

    /// <summary>
    /// Gets or sets the minimum resets of step 18, in which Sebina sends the player to the dungeon of Kanturu.
    /// </summary>
    [Display(Name = "Step 18 (Sebina, the diary of Etramu): minimum resets", Description = "The minimum resets for the mission in which Sebina sends the player to the dungeon of Kanturu for the diary of Etramu.")]
    public int EtramuDiaryMinimumResets { get; set; } = 160;

    /// <summary>
    /// Gets or sets the minimum resets of step 19, in which Artorias sends the player against the army of Kundun in Karutan.
    /// </summary>
    [Display(Name = "Step 19 (Artorias, the army awakens): minimum resets", Description = "The minimum resets for the mission in which the army of Kundun invades Karutan and the player kills its three commanders.")]
    public int ArmyAwakensMinimumResets { get; set; } = 208;

    /// <summary>
    /// Gets or sets the minimum resets of step 20, in which the seer of Kalima 5 shows the fifth memory.
    /// </summary>
    [Display(Name = "Step 20 (seer of Kalima 5, fifth memory): minimum resets", Description = "The minimum resets to watch the fifth memory (the last stand of Gaion) with the seer at the entrance of Kalima 5. The seers of the deeper levels of Kalima show it too.")]
    public int FifthMemoryMinimumResets { get; set; } = 220;

    /// <summary>
    /// Gets or sets the minimum resets of step 21, in which Lumen sends the player against Balgass in Crywolf.
    /// </summary>
    [Display(Name = "Step 21 (Lumen and Artorias, the altars of the wolf): minimum resets", Description = "The minimum resets for the mission in which Lumen sends the player to Crywolf, where Balgass appears for it, and the player brings the news to Artorias.")]
    public int WolfAltarsMinimumResets { get; set; } = 252;

    /// <summary>
    /// Gets or sets the minimum resets of step 22, in which the seer of Kalima 6 shows the sixth memory.
    /// </summary>
    [Display(Name = "Step 22 (seer of Kalima 6, sixth memory): minimum resets", Description = "The minimum resets to watch the sixth memory (the seal of a thousand years) with the seer at the entrance of Kalima 6. The seer of Kalima 7 shows it too.")]
    public int SixthMemoryMinimumResets { get; set; } = 300;

    /// <summary>
    /// Gets or sets the minimum resets of step 23, in which Sebina sends the player against Selupan in Raklion.
    /// </summary>
    [Display(Name = "Step 23 (Sebina, the last page): minimum resets", Description = "The minimum resets for the mission in which Selupan appears for the player in Raklion and keeps the other half of the page of Etramu.")]
    public int LastPageMinimumResets { get; set; } = 300;

    /// <summary>
    /// Gets or sets the minimum resets of step 24, in which the seer of Kalima 7 shows the seventh memory.
    /// </summary>
    [Display(Name = "Step 24 (seer of Kalima 7, seventh memory): minimum resets", Description = "The minimum resets to watch the seventh memory (Runedil sends Artorias through the time) with the seer at the entrance of Kalima 7.")]
    public int SeventhMemoryMinimumResets { get; set; } = 360;

    /// <summary>
    /// Gets or sets the minimum resets of step 25, in which the player chooses between Artorias and Lemuria.
    /// </summary>
    [Display(Name = "Step 25 (the choice): minimum resets", Description = "The minimum resets for the choice between Artorias (in Lorencia) and Lumen (Lemuria, in the tavern). The choice is final for the character.")]
    public int ChoiceMinimumResets { get; set; } = 360;

    /// <summary>
    /// Gets or sets the minimum resets of the battles of steps 26 and 27 in the Lost Tower.
    /// </summary>
    [Display(Name = "Steps 26/27 (the battle of the seal / the bond): minimum resets", Description = "The minimum resets for the battle in the hall of the four pits of the Lost Tower, on the side of Artorias (Kundun and his guard) or of Lemuria (the four guardians of the pits).")]
    public int FinalBattleMinimumResets { get; set; } = 360;

    /// <summary>
    /// Gets or sets the minimum resets of step 28, the epilogue with Lumen.
    /// </summary>
    [Display(Name = "Step 28 (epilogue): minimum resets", Description = "The minimum resets for the last talk with Lumen.")]
    public int EpilogueMinimumResets { get; set; } = 360;

    /// <summary>
    /// Gets or sets the multiplier for the health of the foes which the story summons (steps 19, 21, 23, 26 and 27).
    /// </summary>
    [Display(Name = "Summoned foes: health multiplier", Description = "Multiplies the health of the commanders of Karutan, Balgass and Selupan which appear for a mission (on top of their own multipliers and the map difficulty scaler).")]
    public float SummonedFoesHealthMultiplier { get; set; } = 1;

    /// <summary>
    /// Gets or sets the multiplier for the damage and defense of the foes which the story summons (steps 19, 21, 23, 26 and 27).
    /// </summary>
    [Display(Name = "Summoned foes: damage and defense multiplier", Description = "Multiplies the damage and the defense of the commanders of Karutan, Balgass and Selupan which appear for a mission.")]
    public float SummonedFoesCombatMultiplier { get; set; } = 1;

    /// <summary>
    /// Gets or sets the number of the magic effect which the client (elites.dll) shows on a summoned leader.
    /// </summary>
    [Display(Name = "Summoned foes: boss effect number", Description = "The magic effect which marks the leaders of the summoned foes, so that elites.dll shows them as a boss (like the BossEffectNumber of the plugin 'Dungeon'). 0 for none.")]
    public short SummonedFoesBossEffectNumber { get; set; } = 2;

    /// <summary>
    /// Gets or sets the level of Artorias in the duel of step 15.
    /// </summary>
    [Display(Name = "Artorias (step 15): level", Description = "The level of Artorias in the second duel.")]
    public int ArtoriasDuelLevel { get; set; } = 400;

    /// <summary>
    /// Gets or sets the resets of Artorias in the duel of step 15.
    /// </summary>
    [Display(Name = "Artorias (step 15): resets", Description = "The resets of Artorias in the second duel; he gets the stat points of these resets.")]
    public int ArtoriasDuelResets { get; set; } = 55;

    /// <summary>
    /// Gets or sets the skill tier of Artorias in the duel of step 15.
    /// </summary>
    [Display(Name = "Artorias (step 15): skill tier", Description = "In the second duel, Artorias has the skills of a spectre rival of this evolution (0 to 8).")]
    public int ArtoriasDuelSkillTier { get; set; } = 3;

    /// <summary>
    /// Gets or sets the level of the items of Artorias in the duel of step 15.
    /// </summary>
    [Display(Name = "Artorias (step 15): item level", Description = "The level of the armor and the sword of Artorias in the second duel (0 to 15).")]
    public int ArtoriasDuelItemLevel { get; set; } = 9;

    /// <summary>
    /// Gets the minimum resets of a step.
    /// </summary>
    /// <param name="step">The number of the step.</param>
    /// <returns>The minimum resets.</returns>
    public int GetMinimumResets(int step) => step switch
    {
        StoryScript.StrangerDuel => this.StrangerDuelMinimumResets,
        StoryScript.Dungeon => this.DungeonMinimumResets,
        StoryScript.OldPacts => this.SebinaMinimumResets,
        StoryScript.OldWorld => this.OldWorldMinimumResets,
        StoryScript.FirstMemory => this.FirstMemoryMinimumResets,
        StoryScript.SecondMemory => this.SecondMemoryMinimumResets,
        StoryScript.SunkenKingdom => this.SunkenKingdomMinimumResets,
        StoryScript.Ring => this.RingMinimumResets,
        StoryScript.Devotees => this.DevoteesMinimumResets,
        StoryScript.ThirdMemory => this.ThirdMemoryMinimumResets,
        StoryScript.RunedilSpell => this.RunedilSpellMinimumResets,
        StoryScript.SonOfGaion => this.SonOfGaionMinimumResets,
        StoryScript.Confession => this.ConfessionMinimumResets,
        StoryScript.FourthMemory => this.FourthMemoryMinimumResets,
        StoryScript.EtramuDiary => this.EtramuDiaryMinimumResets,
        StoryScript.ArmyAwakens => this.ArmyAwakensMinimumResets,
        StoryScript.FifthMemory => this.FifthMemoryMinimumResets,
        StoryScript.WolfAltars => this.WolfAltarsMinimumResets,
        StoryScript.SixthMemory => this.SixthMemoryMinimumResets,
        StoryScript.LastPage => this.LastPageMinimumResets,
        StoryScript.SeventhMemory => this.SeventhMemoryMinimumResets,
        StoryScript.Choice => this.ChoiceMinimumResets,
        StoryScript.SealBattle or StoryScript.TheBond => this.FinalBattleMinimumResets,
        StoryScript.Epilogue => this.EpilogueMinimumResets,
        _ => 0,
    };

    /// <summary>
    /// Gets the step which opens a map.
    /// </summary>
    /// <param name="mapNumber">The number of the map.</param>
    /// <returns>The number of the step which the player has to finish to enter the map; 0, if the map is always open.</returns>
    public int GetUnlockingStep(short mapNumber)
    {
        if (Contains(this.AlwaysOpenMaps, mapNumber))
        {
            return 0;
        }

        if (Contains(this.DeviasMaps, mapNumber))
        {
            return StoryScript.Devias;
        }

        if (Contains(this.DungeonMaps, mapNumber))
        {
            return StoryScript.Dungeon;
        }

        if (Contains(this.LostTowerMaps, mapNumber))
        {
            return StoryScript.SchoolOfLight;
        }

        return this.OldWorldOpensAllOtherMaps || Contains(this.OldWorldMaps, mapNumber) ? StoryScript.OldWorld : 0;
    }

    private static bool Contains(string? list, short mapNumber)
    {
        foreach (var part in (list ?? string.Empty).Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            if (short.TryParse(part, out var number) && number == mapNumber)
            {
                return true;
            }
        }

        return false;
    }
}
