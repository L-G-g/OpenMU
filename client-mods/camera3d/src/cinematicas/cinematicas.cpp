// cinematicas.dll - Escenas de dialogo con los espectros del refugio, para el cliente MU 1.04d con camera3d.dll.
//
// En el refugio de los espectros (OpenMU, plugin "Spectres") ya no hay duelo por cercania: el jugador hace click sobre
// un espectro rival y empieza una escena. La pantalla se va a negro, la camara pasa a primera persona mirando al
// espectro, vuelve la imagen y el espectro cuenta su parte de la historia en una caja de dialogo, con los botones
// "Duelo" (si el servidor dice que se puede) y "Volver mas tarde". Al elegir, la pantalla se va a negro otra vez y la
// camara vuelve a la normal.
//
// Paquetes del servidor (ShowSpectresViewPlugIn), que el main.exe original ignora:
//   - C1 06 FD 05 [objeto, 2 bytes big endian]: ese objeto es un rival del refugio del jugador. Se repite cada pocos
//     segundos mientras esta a la vista. Un click sobre el manda /espectro hablar [objeto].
//   - C2 [largo] FD 04 [objeto, 2 bytes big endian] [se puede pelear, 0 o 1] [clase] y tres textos (Latin-1, cada uno
//     termina en 0): el nombre del rival, lo que dice y por que no se puede pelear ahora (vacio si se puede). Empieza
//     la escena. "Duelo" manda /espectro duelo [objeto].
// Los demas paquetes FD siguen a espectros.dll.
//
// El modo historia (OpenMU, plugin "Story mode") usa la misma escena con cualquier NPC:
//   - C2 [largo] FF 30 [objeto, 2 bytes big endian] [paginas] [botones] y los textos (Latin-1, cada uno termina en 0):
//     el nombre del NPC, una nota (puede estar vacia), las paginas y, por cada boton, [id] y su texto. Las paginas se
//     pasan con "Continuar" (o un click en la caja); los botones salen en la ultima. Cada boton manda
//     /historia [id] [objeto]; el id 0 (y Escape) solo cierra la escena. La camara se pone de frente al NPC. Los demas paquetes FF siguen a quests.dll y las otras.
//
// Los recuerdos de la historia (OpenMU, StorySceneContext): una escena del pasado que el jugador solo mira, actuada por
// personajes del servidor en una instancia de un mapa, con la camara fija y la misma caja de dialogo:
//   - C1 04 FF 32: telon. La pantalla se va a negro y queda asi hasta que llega el recuerdo (el servidor lleva al
//     jugador al escenario mientras tanto).
//   - C2 [largo] FF 31 [x] [y] (la casilla a la que mira la camara) [altura del piso] [giro] [inclinacion en decimas
//     de grado] [distancia] (cuatro shorts little endian) [lineas] y los textos (Latin-1, cada uno termina en 0): el
//     sonido de fondo (un .wav del cliente, o vacio), el texto del boton final y, por cada linea, [avisar, 0 o 1], el
//     nombre del que habla y lo que dice. Al mostrar una linea con aviso se manda /historia linea [numero]: el servidor
//     hace entrar a un actor. El boton final y Escape mandan /historia salir; la pantalla queda en negro hasta que el
//     jugador vuelve a su mapa.
//     Despues de las lineas puede venir [cantidad] y, por cada una, [linea] [se repite, 0 o 1] [sonido]: al mostrar esa
//     linea el sonido reemplaza al que suena (ver ChangeMusic). Los clientes viejos no leen esa parte.
//   - C1 08 FF 34 [objeto, 2 bytes big endian] [decimas de segundo, 2 bytes big endian]: ese actor se vuelve piedra
//     (ver petrify.cpp).
//   - C1 08 FF 35 [objeto, 2 bytes big endian] [x] [y]: una cadena desde el piso (x * 100, y * 100) hasta ese actor
//     (ver petrify.cpp).
//   - El sonido de fondo reemplaza a la musica del mapa mientras dura el recuerdo (ver StartMusic).
//
// Como funciona:
//   - El reparto de paquetes (0x0065FD79), el dibujo despues de la interfaz (0x004D9CCC), los eventos del mouse de las
//     ventanas (0x00860998) y el "mouse sobre la interfaz" (0x00860910) se encadenan a lo que ya haya (espectros.dll,
//     loot.dll), igual que hacen ellas.
//   - La camara: camera3d.dll llama a esta DLL despues de calcular su camara en cada cuadro (host->setCameraOverride);
//     durante la escena se pone la posicion y los angulos de la primera persona.
//   - El click: camera3d.dll avisa en cada paso de logica, despues de que el juego actualiza su tabla de teclas. Si se
//     aprieta el boton izquierdo con el mouse sobre un rival marcado (el personaje elegido bajo el mouse, 0x00E61730),
//     se manda /espectro hablar y el personaje no ve el click (no camina ni ataca).
//   - Durante la escena el personaje propio no se dibuja (byte Visible en 0) y el mouse es de la caja de dialogo.

#include "../shared.h"
#include "../ui/peroniaui.h"
#include "petrify.h"

#include <GL/gl.h>
#include <mmsystem.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <deque>
#include <string>
#include <vector>

namespace
{
    // --- Direcciones del main.exe 1.04d ---
    constexpr DWORD DispatchCallSite = 0x0065FD79;     // CALL al reparto al recibir cada paquete
    constexpr DWORD DrawCallSite = 0x004D9CCC;         // CALL despues de dibujar la interfaz
    constexpr DWORD MouseCallSite = 0x00860998;        // CALL: eventos del mouse de las ventanas
    constexpr DWORD MouseOnUiFunction = 0x00860910;    // char __thiscall (sistema de ventanas): mouse sobre la interfaz
    const BYTE MouseOnUiPrologue[] = { 0x55, 0x8B, 0xEC, 0x51, 0x89, 0x4D, 0xFC };
    HWND* const MainWindow = reinterpret_cast<HWND*>(0x00E8C578);
    constexpr BYTE KeyUp = 0, KeyPressed = 2, KeyHeld = 3; // estados de la tabla de teclas
    constexpr DWORD SendChatFunction = 0x005BDE40;     // void __cdecl (const char* texto): C1 00
    constexpr DWORD IsReleaseFunction = 0x00790F00;    // bool __cdecl(int tecla): recien soltada
    constexpr DWORD SetFontFunction = 0x00420120;      // void __thiscall CUIRenderText::SetFont(HFONT)
    constexpr DWORD RenderTextFunction = 0x00420150;   // void __thiscall (x, y, texto, ancho, alto, orden, SIZE*)
    constexpr DWORD EnableAlphaBlendFunction = 0x00635FD0; // void __cdecl(bool)
    constexpr DWORD DisableAlphaBlendFunction = 0x00635F50; // void __cdecl()
    constexpr DWORD WindowManagerMouse = 0x38;         // administrador de ventanas: la ventana con el mouse
    constexpr int ChatReady = 0x32;                    // el chat sale si la espera es como mucho esto
    constexpr int SortLeft = 1, SortCenter = 3;

    BYTE* const RenderText = reinterpret_cast<BYTE*>(0x00E8203C); // CUIRenderText: +4 el que dibuja
    HFONT* const NormalFont = reinterpret_cast<HFONT*>(0x00E8C588);
    HFONT* const BoldFont = reinterpret_cast<HFONT*>(0x00E8C58C);
    int* const MouseX = reinterpret_cast<int*>(0x0879340C); // 640x480
    int* const MouseY = reinterpret_cast<int*>(0x08793410);
    BYTE* const LeftButtonFlags = reinterpret_cast<BYTE*>(0x08793384); // apretado recien, soltado, sostenido
    int* const WindowWidth = reinterpret_cast<int*>(0x00E61E58);
    int* const WindowHeight = reinterpret_cast<int*>(0x00E61E5C);
    int* const ChatWait = reinterpret_cast<int*>(0x08793728);
    int* const CurrentMap = reinterpret_cast<int*>(0x00E61E18);
    int* const SelectedCharacter = reinterpret_cast<int*>(0x00E61730); // personaje bajo el mouse (indice), -1 ninguno
    DWORD* const CharacterManager = reinterpret_cast<DWORD*>(0x00E7C224); // personajes: [+8], 400 de 0x598 bytes
    DWORD* const HeroPointer = reinterpret_cast<DWORD*>(0x07BC4F04);

    constexpr int CharacterCount = 400;
    constexpr DWORD CharacterSize = 0x598;
    constexpr DWORD CharKey = 0x7E, CharObject = 0x308, CharLive = 0x30C;
    constexpr DWORD CharVisible = 0x314; // el juego solo dibuja a los personajes con este byte en 1
    constexpr DWORD CharSafeZone = 0x0E, CharRun = 0x25; // zona segura; contador de correr (0x0054F710)
    constexpr BYTE RunCounter = 40;                       // con 40 o mas, 0x0054F710 elige correr
    constexpr DWORD ObjLive = 0x04, ObjAlpha = 0x98, ObjPosition = 0xFC, ObjAngle = 0x108;

    // Monturas y mascotas: se dibujan aparte del personaje y no miran su byte Visible, pero si el alfa de su objeto.
    BYTE* const PetList = reinterpret_cast<BYTE*>(0x08791550);
    constexpr int PetCount = 10;
    constexpr DWORD PetSize = 0x288, PetOwner = 0x1D8; // PetOwner: el OBJECT del dueno
    constexpr WORD IdMask = 0x7FFF;

    // --- Paquetes ---
    constexpr int CodeSpectres = 0xFD;
    constexpr int CodeIllusionTemple = 0xBF;
    constexpr BYTE SubCodeDialogue = 0x04, SubCodeRival = 0x05;
    constexpr DWORD RivalMarkDuration = 10000; // la marca se repite cada 4 segundos
    constexpr int CodeInterface = 0xFF;        // interfaz de PeroniaMU
    constexpr BYTE SubCodeStoryScene = 0x30;
    constexpr BYTE SubCodeMemory = 0x31, SubCodeCurtain = 0x32, SubCodeRunner = 0x33, SubCodePetrify = 0x34, SubCodePointChain = 0x35;
    constexpr DWORD CurtainSceneTimeout = 15000; // ms de telon esperando el recuerdo
    constexpr DWORD CurtainExitTimeout = 8000;   // ms de telon esperando volver al mapa
    constexpr float MemoryLookHeight = 60.0f;    // la camara del recuerdo mira a esta altura sobre el piso

    // --- Musica (main.exe 1.04d) ---
    // El juego llama en cada cuadro a PlayMp3(tabla[mapa]) (0x004CF050), que no hace nada si ese nombre ya es el que
    // suena (0x00E8C2A8). Durante un recuerdo con sonido, toda la tabla apunta a un nombre que no existe y ese nombre
    // queda como "el que suena": la musica del mapa se calla sin tocar el codigo. Al reponer la tabla, el juego vuelve
    // a poner la musica del mapa por su cuenta.
    char** const Mp3Table = reinterpret_cast<char**>(0x00E609F0);
    constexpr int Mp3Count = 47;
    char* const CurrentMp3 = reinterpret_cast<char*>(0x00E8C2A8);
    int* const MusicEnabled = reinterpret_cast<int*>(0x00E8C26C);
    char g_silentMp3[] = "data\\music\\_recuerdo_.mp3";
    constexpr size_t MaxButtons = 3;

    // --- Escena ---
    constexpr DWORD FadeDuration = 400;    // ms de cada fundido a negro
    // El encuadre es siempre el mismo: el espectro de pie, con casi todo el cuerpo entre las bandas y la caja. El personaje
    // propio no se dibuja, asi que la distancia no depende de donde esta.
    constexpr float EyeHeight = 135.0f;    // altura de la camara sobre los pies del espectro
    constexpr float FrameHeight = 97.0f;   // altura del espectro a la que apunta la camara (con aire para el vuelo)
    constexpr float ViewDistance = 690.0f; // distancia de la camara al espectro
    constexpr float MountedFrameHeight = 113.0f, MountedViewDistance = 820.0f; // con montura es mas alto
    constexpr float MountedTurn = 45.0f;   // y mira a un costado, asi la cabeza de la montura no lo tapa
    constexpr float CharsPerSecond = 45.0f; // el texto aparece de a poco
    constexpr DWORD MaxSceneDuration = 10 * 60 * 1000;

    using DispatchType = int(__cdecl*)(int, BYTE*, int, int);
    using DrawType = void(__cdecl*)();
    using MouseType = int(__fastcall*)(BYTE* manager, void* unused);
    using MouseOnUiType = char(__fastcall*)(BYTE** system, void* unused);
    using SendChatType = void(__cdecl*)(const char* text);
    using KeyStateType = bool(__cdecl*)(int key);
    using SetFontType = void(__fastcall*)(BYTE* text, void* unused, HFONT font);
    using RenderTextType = void(__fastcall*)(BYTE* text, void* unused, int x, int y, const char* string, int width,
        int height, int sort, SIZE* size);

    enum class Phase
    {
        Idle,      // sin escena
        Waiting,   // se mando /espectro hablar, esperando el dialogo
        FadeIn,    // pantalla a negro, camara normal
        Showing,   // camara en el espectro, la imagen vuelve y se ve la caja
        FadeOut,   // eligio: pantalla a negro, camara en el espectro
        Returning, // camara normal, la imagen vuelve
        Curtain,   // recuerdo: pantalla en negro mientras el servidor mueve al jugador
    };

    LogFunction g_log = nullptr;
    DispatchType g_nextDispatch = nullptr;
    DrawType g_nextDraw = nullptr;
    MouseType g_nextMouse = nullptr;
    MouseOnUiType g_nextMouseOnUi = nullptr;
    std::deque<std::string> g_pendingChat;
    DWORD g_rivals[IdMask + 1] = {}; // GetTickCount de la ultima marca de rival de cada objeto
    int g_suppressedKey = 0;

    Phase g_phase = Phase::Idle;
    DWORD g_phaseStart = 0;
    DWORD g_sceneStart = 0;
    int g_sceneMap = -1;
    WORD g_rival = 0;
    struct SceneButton
    {
        std::string label;
        std::string command; // lo que se manda por chat al elegirlo; vacio solo cierra la escena
    };

    std::vector<SceneButton> g_buttons;  // los de la ultima pagina, de izquierda a derecha
    std::vector<std::string> g_pages;
    size_t g_page = 0;
    std::string g_chosenCommand;
    std::string g_closeCommand;       // lo que se manda al cerrar con Escape
    std::string g_title;
    std::string g_reason;
    std::deque<std::string> g_lines; // el texto, cortado al ancho de la caja
    size_t g_textLength = 0;
    float g_revealed = 0.0f;          // caracteres visibles del texto
    DWORD g_lastDraw = 0;
    bool g_loggedCamera = false;
    bool g_rivalMounted = false;
    bool g_turnedRival = false;
    float g_rivalAngle = 0.0f;        // el giro de un espectro con montura, cuando empezo la escena
    bool g_frontal = false;           // escena de la historia: la camara se pone de frente al NPC, este donde este el jugador
    bool g_frontCaptured = false;
    float g_frontAngle = 0.0f;        // el giro del NPC cuando empezo la escena
    bool g_staged = false;            // recuerdo: camara fija, cada pagina con su titulo
    std::vector<WORD> g_runners;      // recuerdo: actores que se van corriendo (C1 06 FF 33)
    std::vector<std::string> g_pageTitles;
    std::vector<bool> g_pageNotify;   // paginas que se avisan al servidor
    size_t g_notifiedPages = 0;       // paginas ya avisadas
    float g_stageTarget[3] = {};      // a donde mira la camara del recuerdo
    float g_stageYaw = 0.0f, g_stageTilt = 48.5f, g_stageDistance = 1000.0f;
    std::string g_stageSound;
    bool g_stageLoops = true;         // el sonido actual se repite (si no, suena una vez)
    std::vector<std::string> g_pageSounds; // sonido que empieza en cada pagina (vacio: sigue el que suena)
    std::vector<bool> g_pageLoops;
    bool g_curtainForScene = false;   // el telon espera el recuerdo (si no, espera el cambio de mapa)
    int g_curtainMap = -1;
    bool g_musicReplaced = false;
    char* g_savedMp3[Mp3Count] = {};
    bool g_musicOption = true;        // [Cinematicas] Music
    bool g_frontalEnabled = true;     // [Cinematicas] Frontal
    float g_frontOffset = 0.0f;       // [Cinematicas] FrontAngle: grados que se suman al giro del NPC

    BYTE* g_hiddenHero = nullptr;
    BYTE g_heroVisible = 1;
    float g_petAlpha[PetCount] = {};
    bool g_petHidden[PetCount] = {};

    // --- Caja (coordenadas de 640x480) ---
    constexpr float BarHeight = 46.0f;
    constexpr float BoxLeft = 60.0f, BoxWidth = 520.0f, BoxTop = 316.0f, BoxHeight = 150.0f;
    constexpr float LineHeight = 13.0f;
    constexpr size_t LineChars = 92;
    constexpr float ButtonWidth = 110.0f, ButtonHeight = 22.0f;
    constexpr float BoxPadding = 14.0f, TitleHeight = 24.0f;

    using Rect = PeroniaUi::Rect;

    constexpr int ButtonNone = -1;
    constexpr int ButtonClose = -2; // Escape: cierra sin elegir

    bool LastPage()
    {
        return g_page + 1 >= g_pages.size();
    }

    // Los botones a la vista: en la ultima pagina los de la escena, antes solo "Continuar".
    int VisibleButtons()
    {
        return LastPage() ? static_cast<int>(g_buttons.size()) : 1;
    }

    // Alineados a la derecha, en orden.
    Rect ButtonRect(int button)
    {
        const float top = BoxTop + BoxHeight - ButtonHeight - 8.0f;
        const float right = BoxLeft + BoxWidth - 10.0f;
        const int fromRight = VisibleButtons() - 1 - button;
        return Rect{ right - ButtonWidth - fromRight * (ButtonWidth + 8.0f), top, ButtonWidth, ButtonHeight };
    }

    bool Inside(const Rect& rect, float x, float y)
    {
        return x >= rect.left && x < rect.left + rect.width && y >= rect.top && y < rect.top + rect.height;
    }

    bool SceneVisible()
    {
        return g_phase == Phase::Showing || g_phase == Phase::FadeOut;
    }

    // La camara esta en el espectro.
    bool CameraOnRival()
    {
        return g_phase == Phase::Showing || g_phase == Phase::FadeOut;
    }

    bool ButtonsEnabled()
    {
        return g_phase == Phase::Showing && GetTickCount() - g_phaseStart >= FadeDuration;
    }

    int HitButton()
    {
        if (!ButtonsEnabled())
        {
            return ButtonNone;
        }

        const float x = static_cast<float>(*MouseX);
        const float y = static_cast<float>(*MouseY);
        for (int button = 0; button < VisibleButtons(); button++)
        {
            if (Inside(ButtonRect(button), x, y))
            {
                return button;
            }
        }

        return ButtonNone;
    }

    bool MouseInBox()
    {
        return Inside({ BoxLeft, BoxTop, BoxWidth, BoxHeight }, static_cast<float>(*MouseX), static_cast<float>(*MouseY));
    }

    // --- Chat ---
    void QueueChat(const char* text)
    {
        g_pendingChat.push_back(text);
        g_log("Cinematicas: %s", text);
    }

    void SendPendingChat()
    {
        if (!g_pendingChat.empty() && *ChatWait <= ChatReady)
        {
            const std::string text = g_pendingChat.front();
            g_pendingChat.pop_front();
            reinterpret_cast<SendChatType>(SendChatFunction)(text.c_str());
        }
    }

    // --- Personajes ---
    BYTE* Characters()
    {
        const DWORD manager = *CharacterManager;
        return manager != 0 ? *reinterpret_cast<BYTE**>(manager + 8) : nullptr;
    }

    BYTE* FindCharacter(WORD id)
    {
        BYTE* characters = Characters();
        if (characters == nullptr)
        {
            return nullptr;
        }

        for (int i = 0; i < CharacterCount; i++)
        {
            BYTE* character = characters + i * CharacterSize;
            if (character[CharLive] && (*reinterpret_cast<const WORD*>(character + CharKey) & IdMask) == id)
            {
                return character;
            }
        }

        return nullptr;
    }

    bool IsRival(WORD id)
    {
        const DWORD mark = g_rivals[id & IdMask];
        return mark != 0 && GetTickCount() - mark <= RivalMarkDuration;
    }

    // --- Escena ---
    void SetPhase(Phase phase)
    {
        g_phase = phase;
        g_phaseStart = GetTickCount();
    }

    void Wrap(const char* text)
    {
        g_lines.clear();
        g_textLength = 0;
        std::string line;
        std::string word;
        auto flushWord = [&]()
        {
            if (word.empty())
            {
                return;
            }

            if (!line.empty() && line.size() + 1 + word.size() > LineChars)
            {
                g_lines.push_back(line);
                line.clear();
            }

            line += line.empty() ? word : " " + word;
            word.clear();
        };

        for (const char* c = text; *c != 0; c++)
        {
            if (*c == ' ' || *c == '\n')
            {
                flushWord();
            }
            else
            {
                word += *c;
            }
        }

        flushWord();
        if (!line.empty())
        {
            g_lines.push_back(line);
        }

        for (const std::string& l : g_lines)
        {
            g_textLength += l.size();
        }
    }

    // --- Musica del recuerdo ---
    void StopMusic()
    {
        if (!g_musicReplaced)
        {
            return;
        }

        g_musicReplaced = false;
        PlaySoundA(nullptr, nullptr, 0);
        for (int i = 0; i < Mp3Count; i++)
        {
            if (g_savedMp3[i] != nullptr)
            {
                Mp3Table[i] = g_savedMp3[i];
                g_savedMp3[i] = nullptr;
            }
        }
    }

    void StartMusic()
    {
        if (g_musicReplaced || g_stageSound.empty())
        {
            return;
        }

        // Suena aunque la musica del juego este apagada: el recuerdo la necesita y es un .wav, no la musica del mapa.
        if (!g_musicOption || GetFileAttributesA(g_stageSound.c_str()) == INVALID_FILE_ATTRIBUTES)
        {
            g_stageSound.clear(); // apagado en camera3d.ini, o el cliente no tiene el archivo
            return;
        }

        g_musicReplaced = true;
        if (*MusicEnabled != 0)
        {
            // Con la musica del juego apagada no hay que callarla, y wzAudioStop falla porque el audio no se inicio.
            for (int i = 0; i < Mp3Count; i++)
            {
                g_savedMp3[i] = Mp3Table[i];
                if (Mp3Table[i] != nullptr)
                {
                    Mp3Table[i] = g_silentMp3;
                }
            }

            strcpy_s(CurrentMp3, sizeof(g_silentMp3), g_silentMp3);
            const HMODULE audio = GetModuleHandleA("wzAudio.dll");
            const FARPROC stop = audio != nullptr ? GetProcAddress(audio, "wzAudioStop") : nullptr;
            if (stop != nullptr)
            {
                reinterpret_cast<void(__cdecl*)()>(stop)();
            }
        }

        PlaySoundA(g_stageSound.c_str(), nullptr, SND_FILENAME | SND_ASYNC | (g_stageLoops ? SND_LOOP : 0) | SND_NODEFAULT);
        g_log("Cinematicas: sonido del recuerdo %s.", g_stageSound.c_str());
    }

    bool IsSafeSoundPath(const std::string& path)
    {
        return path.find("..") == std::string::npos && path.find(':') == std::string::npos;
    }

    // Una linea del recuerdo que cambia la musica: reemplaza a la que suena.
    void ChangeMusic(const std::string& path, bool loops)
    {
        if (!g_musicOption || !IsSafeSoundPath(path) || GetFileAttributesA(path.c_str()) == INVALID_FILE_ATTRIBUTES)
        {
            return; // sigue la que suena
        }

        g_stageSound = path;
        g_stageLoops = loops;
        if (g_musicReplaced)
        {
            PlaySoundA(g_stageSound.c_str(), nullptr, SND_FILENAME | SND_ASYNC | (loops ? SND_LOOP : 0) | SND_NODEFAULT);
            g_log("Cinematicas: sonido del recuerdo %s.", g_stageSound.c_str());
        }

        // Si todavia no empezo, StartMusic lo arranca en el proximo cuadro.
    }

    void EndSceneNow()
    {
        if (g_phase != Phase::Idle)
        {
            g_log("Cinematicas: fin de la escena.");
        }

        StopMusic();
        g_staged = false;
        g_runners.clear();
        Petrify::Clear();
        SetPhase(Phase::Idle);
        g_loggedCamera = false;
    }

    void ShowPage(size_t page)
    {
        g_page = page;
        Wrap(g_page < g_pages.size() ? g_pages[g_page].c_str() : "");
        g_revealed = 0.0f;
        if (g_staged && g_page < g_pageTitles.size())
        {
            g_title = g_pageTitles[g_page];
            if (g_page < g_pageSounds.size() && !g_pageSounds[g_page].empty())
            {
                ChangeMusic(g_pageSounds[g_page], g_pageLoops[g_page]);
            }

            // Cada aviso una sola vez, en orden.
            for (; g_notifiedPages <= g_page; g_notifiedPages++)
            {
                if (g_notifiedPages < g_pageNotify.size() && g_pageNotify[g_notifiedPages])
                {
                    char command[32];
                    sprintf_s(command, "/historia linea %u", static_cast<unsigned>(g_notifiedPages));
                    QueueChat(command);
                }
            }
        }
    }

    void Choose(int button)
    {
        if (button == ButtonNone)
        {
            return;
        }

        if (button >= 0 && !LastPage())
        {
            ShowPage(g_page + 1); // "Continuar"
            return;
        }

        g_chosenCommand = button >= 0 && button < static_cast<int>(g_buttons.size()) ? g_buttons[button].command
            : g_closeCommand;
        SetPhase(Phase::FadeOut);
    }

    void StartScene(WORD id)
    {
        g_rival = id;
        g_chosenCommand.clear();
        ShowPage(0);
        g_sceneMap = *CurrentMap;
        g_sceneStart = GetTickCount();
        if (CameraOnRival() || g_phase == Phase::Curtain)
        {
            SetPhase(Phase::Showing); // otro dialogo durante la escena, o el telon ya esta en negro: sin fundido
        }
        else
        {
            SetPhase(Phase::FadeIn);
        }
    }

    void OnDialogue(const BYTE* packet, int size)
    {
        if (size < 13)
        {
            return;
        }

        const WORD id = static_cast<WORD>(((packet[5] << 8) | packet[6]) & IdMask);
        const bool canDuel = packet[7] != 0;
        StopMusic();
        g_staged = false;
        g_frontal = false;
        g_closeCommand.clear();
        g_rivalMounted = (packet[9] & 1) != 0;
        g_turnedRival = false;
        const char* strings[3] = { "", "", "" };
        int offset = 10;
        for (int i = 0; i < 3 && offset < size; i++)
        {
            strings[i] = reinterpret_cast<const char*>(packet + offset);
            const size_t length = strnlen(strings[i], static_cast<size_t>(size - offset));
            if (offset + static_cast<int>(length) >= size)
            {
                return; // sin el 0 del final
            }

            offset += static_cast<int>(length) + 1;
        }

        g_title = strings[0];
        g_reason = strings[2];
        g_pages.assign(1, strings[1]);
        g_buttons.clear();
        if (canDuel)
        {
            char command[48];
            sprintf_s(command, "/espectro duelo %d", id);
            g_buttons.push_back({ "Duelo", command });
        }

        g_buttons.push_back({ "Volver m\xE1s tarde", "" });
        StartScene(id);
        g_log("Cinematicas: dialogo de %s (objeto %d, duelo %d).", g_title.c_str(), id, canDuel ? 1 : 0);
    }

    // Lee un texto terminado en 0; devuelve false si el paquete se corta antes.
    bool ReadText(const BYTE* packet, int size, int& offset, std::string& text)
    {
        if (offset >= size)
        {
            return false;
        }

        const char* start = reinterpret_cast<const char*>(packet + offset);
        const size_t length = strnlen(start, static_cast<size_t>(size - offset));
        if (offset + static_cast<int>(length) >= size)
        {
            return false; // sin el 0 del final
        }

        text.assign(start, length);
        offset += static_cast<int>(length) + 1;
        return true;
    }

    // C2 [largo] FF 30 [objeto] [paginas] [botones] titulo, nota, paginas y botones ([id] texto).
    void OnStoryScene(const BYTE* packet, int size)
    {
        if (size < 11)
        {
            return;
        }

        const WORD id = static_cast<WORD>(((packet[5] << 8) | packet[6]) & IdMask);
        const int pageCount = packet[7];
        const int buttonCount = packet[8];
        int offset = 9;
        std::string title, note, text;
        std::vector<std::string> pages;
        std::vector<SceneButton> buttons;
        if (pageCount < 1 || !ReadText(packet, size, offset, title) || !ReadText(packet, size, offset, note))
        {
            return;
        }

        for (int i = 0; i < pageCount; i++)
        {
            if (!ReadText(packet, size, offset, text))
            {
                return;
            }

            pages.push_back(text);
        }

        for (int i = 0; i < buttonCount; i++)
        {
            if (offset >= size)
            {
                return;
            }

            const int buttonId = packet[offset++];
            if (!ReadText(packet, size, offset, text))
            {
                return;
            }

            if (buttons.size() < MaxButtons)
            {
                // Tambien el que solo cierra (id 0): el servidor protege al jugador mientras dura la escena.
                char command[48] = "";
                sprintf_s(command, "/historia %d %d", buttonId, id);

                buttons.push_back({ text, command });
            }
        }

        char closeCommand[48];
        sprintf_s(closeCommand, "/historia 0 %d", id);
        if (buttons.empty())
        {
            buttons.push_back({ "Cerrar", closeCommand });
        }

        if (!g_frontal || !CameraOnRival() || id != g_rival)
        {
            g_frontCaptured = false; // otra escena del mismo NPC sin salir de la camara: no se mueve
        }

        StopMusic();
        g_staged = false;
        g_frontal = true;
        g_closeCommand = closeCommand;
        g_title = title;
        g_reason = note;
        g_pages = pages;
        g_buttons = buttons;
        g_rivalMounted = false;
        g_turnedRival = false;
        StartScene(id);
        g_log("Cinematicas: escena de %s (objeto %d, %d paginas, %d botones).", g_title.c_str(), id, pageCount,
            static_cast<int>(g_buttons.size()));
    }

    // C1 04 FF 32: la pantalla se va a negro hasta que llega el recuerdo.
    void OnCurtain()
    {
        g_curtainForScene = true;
        g_curtainMap = *CurrentMap;
        SetPhase(Phase::Curtain);
        g_log("Cinematicas: telon.");
    }

    // C1 06 FF 33 [id alto] [id bajo]: en un recuerdo, el actor con ese id se va corriendo.
    void OnRunner(const BYTE* packet)
    {
        const WORD id = static_cast<WORD>((packet[4] << 8 | packet[5]) & IdMask);
        for (const WORD runner : g_runners)
        {
            if (runner == id)
            {
                return;
            }
        }

        g_runners.push_back(id);
    }

    // C2 [largo] FF 31: un recuerdo (ver arriba).
    void OnMemory(const BYTE* packet, int size)
    {
        if (size < 18)
        {
            return;
        }

        g_runners.clear();

        auto readShort = [packet](int offset)
        {
            return static_cast<float>(static_cast<short>(packet[offset] | (packet[offset + 1] << 8)));
        };
        const int lineCount = packet[15];
        int offset = 16;
        std::string sound, endLabel, title, text;
        std::vector<std::string> titles, pages;
        std::vector<bool> notify;
        if (lineCount < 1 || !ReadText(packet, size, offset, sound) || !ReadText(packet, size, offset, endLabel))
        {
            return;
        }

        for (int i = 0; i < lineCount; i++)
        {
            if (offset >= size)
            {
                return;
            }

            const bool tell = packet[offset++] != 0;
            if (!ReadText(packet, size, offset, title) || !ReadText(packet, size, offset, text))
            {
                return;
            }

            notify.push_back(tell);
            titles.push_back(title);
            pages.push_back(text);
        }

        // Opcional: lineas que cambian la musica ([cantidad], y por cada una [linea] [se repite] [sonido]).
        std::vector<std::string> pageSounds(lineCount);
        std::vector<bool> pageLoops(lineCount, true);
        if (offset < size)
        {
            const int soundCount = packet[offset++];
            for (int i = 0; i < soundCount && offset + 2 <= size; i++)
            {
                const int line = packet[offset++];
                const bool loops = packet[offset++] != 0;
                std::string path;
                if (!ReadText(packet, size, offset, path))
                {
                    break;
                }

                if (line < lineCount)
                {
                    pageSounds[line] = path;
                    pageLoops[line] = loops;
                }
            }
        }

        StopMusic();
        g_stageTarget[0] = packet[5] * 100.0f + 50.0f;
        g_stageTarget[1] = packet[6] * 100.0f + 50.0f;
        g_stageTarget[2] = readShort(7) + MemoryLookHeight;
        g_stageYaw = readShort(9);
        g_stageTilt = readShort(11) / 10.0f;
        g_stageDistance = readShort(13);
        g_stageSound = IsSafeSoundPath(sound) ? sound : "";
        g_stageLoops = true;
        g_pageSounds = pageSounds;
        g_pageLoops = pageLoops;
        g_staged = true;
        g_frontal = false;
        g_rivalMounted = false;
        g_turnedRival = false;
        g_closeCommand = "/historia salir";
        g_reason.clear();
        g_pageTitles = titles;
        g_pageNotify = notify;
        g_notifiedPages = 0;
        g_pages = pages;
        g_buttons.assign(1, SceneButton{ endLabel.empty() ? "Volver" : endLabel, g_closeCommand });
        StartScene(0);
        g_log("Cinematicas: recuerdo de %d lineas, camara en (%.0f, %.0f) giro %.0f.", lineCount, g_stageTarget[0],
            g_stageTarget[1], g_stageYaw);
    }

    void OnSpectresPacket(const BYTE* packet, int size)
    {
        if (packet[0] == 0xC1 && size >= 6 && packet[3] == SubCodeRival)
        {
            g_rivals[((packet[4] << 8) | packet[5]) & IdMask] = GetTickCount();
        }
        else if (packet[0] == 0xC2 && size >= 5 && packet[4] == SubCodeDialogue)
        {
            OnDialogue(packet, size);
        }
    }

    int __cdecl PacketHook(int code, BYTE* packet, int size, int encrypted)
    {
        // Las cadenas de Illusion Temple: se dibujan aca y el juego tambien las recibe (pose del lanzador).
        if (code == CodeIllusionTemple && packet != nullptr && size >= 11 && packet[0] == 0xC1 && packet[3] == 0x02)
        {
            Petrify::OnChainPacket(packet);
        }

        if (code == CodeSpectres && packet != nullptr && size >= 5)
        {
            const BYTE subCode = packet[0] == 0xC1 ? packet[3] : packet[4];
            if (subCode == SubCodeDialogue || subCode == SubCodeRival)
            {
                OnSpectresPacket(packet, size);
                return 1;
            }
        }
        else if (code == CodeInterface && packet != nullptr && size >= 5 && packet[0] == 0xC2
            && packet[4] == SubCodeStoryScene)
        {
            OnStoryScene(packet, size);
            return 1;
        }
        else if (code == CodeInterface && packet != nullptr && size >= 5 && packet[0] == 0xC2
            && packet[4] == SubCodeMemory)
        {
            OnMemory(packet, size);
            return 1;
        }
        else if (code == CodeInterface && packet != nullptr && size >= 4 && packet[0] == 0xC1
            && packet[3] == SubCodeCurtain)
        {
            OnCurtain();
            return 1;
        }
        else if (code == CodeInterface && packet != nullptr && size >= 6 && packet[0] == 0xC1
            && packet[3] == SubCodeRunner)
        {
            OnRunner(packet);
            return 1;
        }
        else if (code == CodeInterface && packet != nullptr && size >= 8 && packet[0] == 0xC1
            && packet[3] == SubCodePetrify)
        {
            Petrify::OnPacket(packet);
            return 1;
        }
        else if (code == CodeInterface && packet != nullptr && size >= 8 && packet[0] == 0xC1
            && packet[3] == SubCodePointChain)
        {
            Petrify::OnPointChainPacket(packet);
            return 1;
        }

        return g_nextDispatch(code, packet, size, encrypted);
    }

    // Avanza las fases por tiempo y termina la escena si el jugador cambio de mapa o el espectro ya no esta.
    void UpdatePhase()
    {
        const DWORD now = GetTickCount();
        const DWORD elapsed = now - g_phaseStart;
        if (g_phase != Phase::Idle && g_phase != Phase::Waiting && g_phase != Phase::Curtain
            && (*CurrentMap != g_sceneMap || now - g_sceneStart > MaxSceneDuration || *HeroPointer == 0))
        {
            EndSceneNow();
            return;
        }

        switch (g_phase)
        {
        case Phase::Waiting:
            if (elapsed > 3000)
            {
                EndSceneNow(); // el servidor no contesto
            }

            break;
        case Phase::FadeIn:
            if (elapsed >= FadeDuration)
            {
                SetPhase(g_staged || FindCharacter(g_rival) != nullptr ? Phase::Showing : Phase::Returning);
            }

            break;
        case Phase::Showing:
            if (g_staged)
            {
                StartMusic();
            }
            else if (FindCharacter(g_rival) == nullptr)
            {
                SetPhase(Phase::Returning);
            }

            break;
        case Phase::Curtain:
            // El recuerdo lo levanta (StartScene); la vuelta, el cambio de mapa. Si no llegan, se levanta solo.
            if (elapsed > (g_curtainForScene ? CurtainSceneTimeout : CurtainExitTimeout)
                || (!g_curtainForScene && *CurrentMap != g_curtainMap))
            {
                g_staged = false;
                g_sceneMap = *CurrentMap;
                g_sceneStart = now;
                SetPhase(Phase::Returning);
            }

            break;
        case Phase::FadeOut:
            if (elapsed >= FadeDuration)
            {
                if (!g_chosenCommand.empty())
                {
                    QueueChat(g_chosenCommand.c_str());
                    g_chosenCommand.clear();
                }

                if (g_staged)
                {
                    // En negro hasta que el servidor devuelve al jugador a su mapa.
                    StopMusic();
                    g_curtainForScene = false;
                    g_curtainMap = *CurrentMap;
                    SetPhase(Phase::Curtain);
                    break;
                }

                SetPhase(Phase::Returning);
            }

            break;
        case Phase::Returning:
            if (elapsed >= FadeDuration)
            {
                EndSceneNow();
            }

            break;
        default:
            break;
        }
    }

    // Que tan negra esta la pantalla (0 a 1).
    float Darkness()
    {
        const float t = static_cast<float>(GetTickCount() - g_phaseStart) / FadeDuration;
        const float clamped = t < 0.0f ? 0.0f : (t > 1.0f ? 1.0f : t);
        switch (g_phase)
        {
        case Phase::FadeIn:
        case Phase::FadeOut:
            return clamped;
        case Phase::Showing:
        case Phase::Returning:
            return 1.0f - clamped;
        case Phase::Curtain:
            return g_curtainForScene ? clamped : 1.0f;
        default:
            return 0.0f;
        }
    }

    // --- Camara (llamada por camera3d.dll en cada cuadro, despues de su camara) ---
    void RestoreHero()
    {
        if (g_hiddenHero != nullptr)
        {
            g_hiddenHero[CharVisible] = g_heroVisible;
            g_hiddenHero = nullptr;
            for (int i = 0; i < PetCount; i++)
            {
                if (g_petHidden[i])
                {
                    *reinterpret_cast<float*>(PetList + i * PetSize + ObjAlpha) = g_petAlpha[i];
                    g_petHidden[i] = false;
                }
            }
        }
    }

    void HideHero()
    {
        const DWORD hero = *HeroPointer;
        if (hero == 0)
        {
            return;
        }

        BYTE* character = reinterpret_cast<BYTE*>(hero);
        if (g_hiddenHero != character)
        {
            RestoreHero();
            g_hiddenHero = character;
            g_heroVisible = character[CharVisible]; // si no se dibujo la interfaz desde el cuadro anterior, ya estaba guardado
            for (int i = 0; i < PetCount; i++)
            {
                BYTE* pet = PetList + i * PetSize;
                if (pet[ObjLive] && *reinterpret_cast<const DWORD*>(pet + PetOwner) == hero + CharObject)
                {
                    g_petHidden[i] = true;
                    g_petAlpha[i] = *reinterpret_cast<const float*>(pet + ObjAlpha);
                }
            }
        }

        character[CharVisible] = 0;
        for (int i = 0; i < PetCount; i++)
        {
            if (g_petHidden[i])
            {
                *reinterpret_cast<float*>(PetList + i * PetSize + ObjAlpha) = 0.0f;
            }
        }
    }

    // Forma de los angulos de la camara del juego (deducida de su matriz de vista): inclinacion 0 mira hacia abajo y -90
    // mira al horizonte; con la inclinacion -90 el giro Y mira hacia (sin Y, cos Y).
    bool SetCamera(float* position, float* angle)
    {
        if (g_staged)
        {
            // Fija: mira a un punto del mapa como la camara del juego mira al personaje, pero girada.
            const float yaw = g_stageYaw * 3.14159265f / 180.0f;
            const float tilt = g_stageTilt * 3.14159265f / 180.0f;
            position[0] = g_stageTarget[0] - sinf(yaw) * sinf(tilt) * g_stageDistance;
            position[1] = g_stageTarget[1] - cosf(yaw) * sinf(tilt) * g_stageDistance;
            position[2] = g_stageTarget[2] + cosf(tilt) * g_stageDistance;
            angle[0] = -g_stageTilt;
            angle[1] = 0.0f;
            angle[2] = g_stageYaw;
            return *HeroPointer != 0;
        }

        const DWORD hero = *HeroPointer;
        BYTE* rival = FindCharacter(g_rival);
        if (hero == 0 || rival == nullptr)
        {
            return false;
        }

        const float* heroPosition = reinterpret_cast<const float*>(hero + CharObject + ObjPosition);
        const float* rivalPosition = reinterpret_cast<const float*>(rival + CharObject + ObjPosition);
        if (!g_loggedCamera)
        {
            // Para comprobar la forma de los angulos: la camara normal mira hacia el personaje.
            g_loggedCamera = true;
            g_log("Cinematicas: camara normal pos (%.0f, %.0f, %.0f) angulos (%.1f, %.1f, %.1f), heroe (%.0f, %.0f, %.0f).",
                position[0], position[1], position[2], angle[0], angle[1], angle[2], heroPosition[0], heroPosition[1],
                heroPosition[2]);
        }

        float dx = heroPosition[0] - rivalPosition[0];
        float dy = heroPosition[1] - rivalPosition[1];
        float distance = sqrtf(dx * dx + dy * dy);
        if (distance < 1.0f)
        {
            dx = 0.0f;
            dy = -1.0f;
            distance = 1.0f;
        }

        dx /= distance;
        dy /= distance;
        if (g_frontal && g_frontalEnabled)
        {
            // De frente al NPC, haya hablado el jugador desde donde haya hablado. El giro Z de un objeto del juego:
            // con 0 mira hacia -Y, y avanza hacia (sin, -cos) (el juego mueve a los personajes con ese vector).
            if (!g_frontCaptured)
            {
                g_frontCaptured = true;
                g_frontAngle = reinterpret_cast<const float*>(rival + CharObject + ObjAngle)[2];
                g_log("Cinematicas: NPC con giro %.1f; camara de frente.", g_frontAngle);
            }

            const float facing = (g_frontAngle + g_frontOffset) * 3.14159265f / 180.0f;
            dx = sinf(facing);
            dy = -cosf(facing);
        }

        const float viewDistance = g_rivalMounted ? MountedViewDistance : ViewDistance;
        const float frameHeight = g_rivalMounted ? MountedFrameHeight : FrameHeight;
        if (g_rivalMounted)
        {
            // En cada cuadro: el casteo del espectro lo vuelve a girar hacia el personaje.
            float* rivalAngle = reinterpret_cast<float*>(rival + CharObject + ObjAngle);
            if (!g_turnedRival)
            {
                g_turnedRival = true;
                g_rivalAngle = rivalAngle[2];
            }

            rivalAngle[2] = g_rivalAngle + MountedTurn;
        }

        const float eye[3] = {
            rivalPosition[0] + dx * viewDistance,
            rivalPosition[1] + dy * viewDistance,
            rivalPosition[2] + EyeHeight,
        };

        // Mira hacia el espectro: la direccion es -d.
        const float yaw = atan2f(-dx, -dy) * 180.0f / 3.14159265f;
        const float pitch = -90.0f + atan2f(EyeHeight - frameHeight, viewDistance) * 180.0f / 3.14159265f;
        position[0] = eye[0];
        position[1] = eye[1];
        position[2] = eye[2];
        angle[0] = pitch;
        angle[1] = 0.0f;
        angle[2] = yaw;
        return true;
    }

    // Sin objetos con destructor: puede usar __try.
    bool __cdecl OverrideCamera(float* position, float* angle)
    {
        __try
        {
            UpdatePhase();
            if (!CameraOnRival())
            {
                return false;
            }

            if (!SetCamera(position, angle))
            {
                return false;
            }

            HideHero();
            return true;
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
            EndSceneNow();
            return false;
        }
    }

    // --- Mouse y teclado ---
    int __fastcall MouseHook(BYTE* manager, void* unused)
    {
        SendPendingChat();
        if (g_phase == Phase::Idle || g_phase == Phase::Waiting)
        {
            return g_nextMouse(manager, unused);
        }

        // Durante la escena el mouse es de la caja: ninguna ventana lo tiene.
        *reinterpret_cast<DWORD*>(manager + WindowManagerMouse) = 0;
        if (reinterpret_cast<KeyStateType>(IsReleaseFunction)(VK_LBUTTON))
        {
            const int button = HitButton();
            if (button != ButtonNone)
            {
                Choose(button);
            }
            else if (g_phase == Phase::Showing && g_revealed < g_textLength)
            {
                g_revealed = static_cast<float>(g_textLength); // un click muestra todo el texto
            }
            else if (ButtonsEnabled() && !LastPage() && MouseInBox())
            {
                ShowPage(g_page + 1); // un click en la caja pasa de pagina
            }
        }

        return 1;
    }

    char __fastcall MouseOnUiHook(BYTE** system, void* unused)
    {
        if (g_phase != Phase::Idle && g_phase != Phase::Waiting)
        {
            return 1;
        }

        if (g_nextMouseOnUi != nullptr)
        {
            return g_nextMouseOnUi(system, unused);
        }

        const BYTE* manager = *system;
        return manager != nullptr && *reinterpret_cast<const DWORD*>(manager + WindowManagerMouse) != 0 ? 1 : 0;
    }

    bool IsDown(const BYTE* keyStates, int key)
    {
        return keyStates[key] == KeyPressed || keyStates[key] == KeyHeld;
    }

    // El personaje bajo el mouse, si es un rival marcado.
    int HoveredRival()
    {
        BYTE* characters = Characters();
        const int index = *SelectedCharacter;
        if (characters == nullptr || index < 0 || index >= CharacterCount)
        {
            return -1;
        }

        BYTE* character = characters + index * CharacterSize;
        const WORD id = *reinterpret_cast<const WORD*>(character + CharKey) & IdMask;
        return character[CharLive] && IsRival(id) ? id : -1;
    }

    void __cdecl KeyTick(BYTE* keyStates)
    {
        __try
        {
            if (g_suppressedKey != 0)
            {
                if (IsDown(keyStates, g_suppressedKey))
                {
                    keyStates[g_suppressedKey] = KeyUp;
                    return;
                }

                g_suppressedKey = 0;
            }

            if (g_phase != Phase::Idle && g_phase != Phase::Waiting)
            {
                // El personaje no ve los clicks de la escena.
                memset(LeftButtonFlags, 0, 3);
                if (keyStates[VK_ESCAPE] == KeyPressed && GetFocus() == *MainWindow)
                {
                    g_suppressedKey = VK_ESCAPE;
                    keyStates[VK_ESCAPE] = KeyUp;
                    if (g_phase == Phase::Showing)
                    {
                        Choose(ButtonClose);
                    }
                }

                return;
            }

            // El click real cambia la tabla de teclas; el de muauto.dll (cliente de prueba), solo los botones del juego.
            if ((keyStates[VK_LBUTTON] != KeyPressed && LeftButtonFlags[0] == 0) || g_phase == Phase::Waiting)
            {
                return;
            }

            const int rival = HoveredRival();
            if (rival < 0)
            {
                return;
            }

            char text[48];
            sprintf_s(text, "/espectro hablar %d", rival);
            QueueChat(text);
            SetPhase(Phase::Waiting);
            memset(LeftButtonFlags, 0, 3); // que el personaje no camine ni ataque
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
            EndSceneNow();
        }
    }

    // --- Dibujo ---
    float ToPixelsX(float x)
    {
        return x * *WindowWidth / 640.0f;
    }

    // Proyeccion 2D del juego: pixeles con el origen abajo.
    float ToPixelsY(float y)
    {
        return *WindowHeight - y * *WindowHeight / 480.0f;
    }

    void Quad(const Rect& rect)
    {
        glVertex2f(ToPixelsX(rect.left), ToPixelsY(rect.top));
        glVertex2f(ToPixelsX(rect.left + rect.width), ToPixelsY(rect.top));
        glVertex2f(ToPixelsX(rect.left + rect.width), ToPixelsY(rect.top + rect.height));
        glVertex2f(ToPixelsX(rect.left), ToPixelsY(rect.top + rect.height));
    }

    void Fill(const Rect& rect, float r, float g, float b, float a)
    {
        glColor4f(r, g, b, a);
        glBegin(GL_QUADS);
        Quad(rect);
        glEnd();
    }

    void Outline(const Rect& rect, float r, float g, float b, float a)
    {
        glColor4f(r, g, b, a);
        glBegin(GL_LINE_LOOP);
        Quad(rect);
        glEnd();
    }

    void BeginShapes()
    {
        glPushAttrib(GL_ENABLE_BIT | GL_CURRENT_BIT | GL_COLOR_BUFFER_BIT | GL_LINE_BIT);
        glDisable(GL_TEXTURE_2D);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_ALPHA_TEST);
        glDisable(GL_CULL_FACE);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        glLineWidth(1.0f);
    }

    // El estilo de la ventana de las quests (quests.dll): fondo negro, doble linea dorada, separador bajo el titulo y
    // los botones de peroniaui.
    void DrawShapes(int hover)
    {
        BeginShapes();
        if (SceneVisible())
        {
            // Bandas de cine arriba y abajo, y la caja.
            Fill({ 0, 0, 640, BarHeight }, 0.0f, 0.0f, 0.0f, 1.0f);
            Fill({ 0, 480 - BarHeight, 640, BarHeight }, 0.0f, 0.0f, 0.0f, 1.0f);
            const Rect box = { BoxLeft, BoxTop, BoxWidth, BoxHeight };
            Fill(box, 0.0f, 0.0f, 0.0f, 0.88f);
            Outline(box, 0.8f, 0.65f, 0.35f, 0.9f);
            Outline({ box.left + 2, box.top + 2, box.width - 4, box.height - 4 }, 0.45f, 0.35f, 0.18f, 0.7f);
            Fill({ box.left + BoxPadding, box.top + TitleHeight - 2, box.width - BoxPadding * 2, 1 }, 0.8f, 0.65f, 0.35f, 0.6f);
        }

        glPopAttrib();
        if (SceneVisible() && ButtonsEnabled())
        {
            PeroniaUi::BeginShapes();
            for (int button = 0; button < VisibleButtons(); button++)
            {
                // El primero es el que sigue la historia (o el duelo): con resplandor, salvo que solo cierre.
                const Rect rect = ButtonRect(button);
                const bool main = button == 0
                    && (!LastPage() || (!g_buttons[0].command.empty() && g_buttons[0].command != g_closeCommand));
                if (main)
                {
                    PeroniaUi::Glow(rect, button == hover ? 1.0f : 0.6f);
                }

                PeroniaUi::MetalButton(rect, PeroniaUi::StateOf(rect, true));
                if (main)
                {
                    PeroniaUi::Shine(rect);
                }
            }

            PeroniaUi::EndShapes();
        }

        const float darkness = Darkness();
        if (darkness > 0.0f)
        {
            BeginShapes();
            Fill({ 0, 0, 640, 480 }, 0.0f, 0.0f, 0.0f, darkness);
            glPopAttrib();
        }
    }

    DWORD Color(BYTE red, BYTE green, BYTE blue)
    {
        return red | (green << 8) | (blue << 16) | 0xFF000000;
    }

    void Text(const char* text, float left, float top, float width, int sort, DWORD color, bool bold)
    {
        BYTE* const renderer = *reinterpret_cast<BYTE**>(RenderText + 4);
        *reinterpret_cast<DWORD*>(renderer + 0x10) = color;
        *reinterpret_cast<DWORD*>(renderer + 0x14) = 0; // sin fondo
        reinterpret_cast<SetFontType>(SetFontFunction)(RenderText, nullptr, bold ? *BoldFont : *NormalFont);
        reinterpret_cast<RenderTextType>(RenderTextFunction)(RenderText, nullptr, static_cast<int>(left),
            static_cast<int>(top), text, static_cast<int>(width), 0, sort, nullptr);
    }

    void DrawTexts()
    {
        BYTE* const renderer = *reinterpret_cast<BYTE**>(RenderText + 4);
        if (renderer == nullptr || g_phase != Phase::Showing)
        {
            return; // durante los fundidos solo se ve la caja
        }

        reinterpret_cast<void(__cdecl*)(bool)>(EnableAlphaBlendFunction)(true);
        glColor4f(1.0f, 1.0f, 1.0f, 1.0f);
        const DWORD savedText = *reinterpret_cast<DWORD*>(renderer + 0x10);
        const DWORD savedBackground = *reinterpret_cast<DWORD*>(renderer + 0x14);
        Text(g_title.c_str(), BoxLeft + BoxPadding, BoxTop + 7, BoxWidth - BoxPadding * 2, SortLeft, PeroniaUi::GoldText, true);

        // El texto aparece de a poco.
        float top = BoxTop + TitleHeight + 6;
        size_t remaining = static_cast<size_t>(g_revealed);
        char line[LineChars + 1];
        for (const std::string& full : g_lines)
        {
            if (remaining == 0)
            {
                break;
            }

            const size_t count = full.size() < remaining ? full.size() : remaining;
            memcpy(line, full.c_str(), count);
            line[count] = 0;
            remaining -= count;
            Text(line, BoxLeft + BoxPadding, top, BoxWidth - BoxPadding * 2, SortLeft, Color(230, 230, 230), false);
            top += LineHeight;
        }

        if (g_pages.size() > 1)
        {
            char pageNumber[24];
            sprintf_s(pageNumber, "%u / %u", static_cast<unsigned>(g_page + 1), static_cast<unsigned>(g_pages.size()));
            Text(pageNumber, BoxLeft + BoxWidth - 72, BoxTop + 7, 60, SortCenter, Color(150, 140, 130), false);
        }

        if (ButtonsEnabled())
        {
            if (LastPage() && !g_reason.empty() && g_revealed >= g_textLength)
            {
                Text(g_reason.c_str(), BoxLeft + BoxPadding, BoxTop + BoxHeight - ButtonHeight - 26, BoxWidth - BoxPadding * 2, SortLeft,
                    Color(255, 150, 110), false);
            }
        }

        *reinterpret_cast<DWORD*>(renderer + 0x10) = savedText;
        *reinterpret_cast<DWORD*>(renderer + 0x14) = savedBackground;
        reinterpret_cast<SetFontType>(SetFontFunction)(RenderText, nullptr, *NormalFont);
        reinterpret_cast<void(__cdecl*)()>(DisableAlphaBlendFunction)();

        // Los textos de los botones, con el estilo de peroniaui (despues de reponer el texto del juego).
        if (ButtonsEnabled())
        {
            for (int button = 0; button < VisibleButtons(); button++)
            {
                const Rect rect = ButtonRect(button);
                const auto state = PeroniaUi::StateOf(rect, true);
                PeroniaUi::ButtonText(rect, LastPage() ? g_buttons[button].label.c_str() : "Continuar",
                    state == PeroniaUi::ButtonState::Normal ? PeroniaUi::GoldText : PeroniaUi::GoldTextHover, button == 0,
                    state == PeroniaUi::ButtonState::Pressed);
            }
        }
    }

    // Sin objetos con destructor: puede usar __try.
    void DrawScene()
    {
        __try
        {
            const DWORD now = GetTickCount();
            if (g_phase == Phase::Showing && g_lastDraw != 0)
            {
                g_revealed += (now - g_lastDraw) * CharsPerSecond / 1000.0f;
                if (g_revealed > g_textLength)
                {
                    g_revealed = static_cast<float>(g_textLength);
                }
            }

            g_lastDraw = now;
            const int hover = HitButton();
            DrawShapes(hover);
            DrawTexts();
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
        }
    }

    void RestoreHeroSafely()
    {
        __try
        {
            RestoreHero();
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
            g_hiddenHero = nullptr;
            memset(g_petHidden, 0, sizeof(g_petHidden));
        }
    }

    // En un recuerdo, los actores que se van (C1 06 FF 33) corren aunque el escenario sea zona segura: 0x0054F710 (la
    // accion al caminar) solo elige correr con el byte de zona segura en 0 y el contador de correr en 40 o mas.
    void ForceRunnersToRun()
    {
        __try
        {
            const DWORD hero = *HeroPointer;
            for (const WORD id : g_runners)
            {
                BYTE* character = FindCharacter(id);
                if (character != nullptr && reinterpret_cast<DWORD>(character) != hero)
                {
                    character[CharSafeZone] = 0;
                    if (character[CharRun] < RunCounter)
                    {
                        character[CharRun] = RunCounter;
                    }
                }
            }
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
        }
    }

    void __cdecl DrawHook()
    {
        RestoreHeroSafely();
        if (g_staged)
        {
            ForceRunnersToRun();
        }

        Petrify::Frame();

        if (g_phase != Phase::Idle && g_phase != Phase::Waiting)
        {
            DrawScene();
        }
        else
        {
            g_lastDraw = 0;
        }

        g_nextDraw(); // despues: el cursor del juego queda arriba de la escena
    }

    DWORD CallTarget(DWORD callSite)
    {
        const BYTE* code = reinterpret_cast<const BYTE*>(callSite);
        return code[0] == 0xE8 ? callSite + 5 + *reinterpret_cast<const DWORD*>(code + 1) : 0;
    }

    DWORD JumpTarget(DWORD address)
    {
        const BYTE* code = reinterpret_cast<const BYTE*>(address);
        return code[0] == 0xE9 ? address + 5 + *reinterpret_cast<const DWORD*>(code + 1) : 0;
    }

    bool RedirectCall(DWORD callSite, const void* target)
    {
        BYTE call[5] = { 0xE8 };
        *reinterpret_cast<DWORD*>(call + 1) = reinterpret_cast<DWORD>(target) - (callSite + 5);
        return WriteCode(callSite, call, sizeof(call));
    }
}

extern "C" __declspec(dllexport) bool StartCinematicas(const CinematicasHost* host)
{
    if (host == nullptr || host->version != CinematicasHostVersion)
    {
        return false;
    }

    g_log = host->log;
    g_frontalEnabled = GetPrivateProfileIntA("Cinematicas", "Frontal", 1, host->iniPath) != 0;
    g_frontOffset = static_cast<float>(GetPrivateProfileIntA("Cinematicas", "FrontAngle", 0, host->iniPath));
    g_musicOption = GetPrivateProfileIntA("Cinematicas", "Music", 1, host->iniPath) != 0;
    const DWORD dispatch = CallTarget(DispatchCallSite);
    const DWORD draw = CallTarget(DrawCallSite);
    const DWORD mouse = CallTarget(MouseCallSite);
    const DWORD mouseOnUi = JumpTarget(MouseOnUiFunction);
    if (dispatch == 0 || draw == 0 || mouse == 0
        || (mouseOnUi == 0
            && memcmp(reinterpret_cast<const void*>(MouseOnUiFunction), MouseOnUiPrologue, sizeof(MouseOnUiPrologue)) != 0))
    {
        g_log("Cinematicas: el juego no coincide; desactivado.");
        return false;
    }

    g_nextDispatch = reinterpret_cast<DispatchType>(dispatch);
    g_nextDraw = reinterpret_cast<DrawType>(draw);
    g_nextMouse = reinterpret_cast<MouseType>(mouse);
    g_nextMouseOnUi = reinterpret_cast<MouseOnUiType>(mouseOnUi);
    PeroniaUi::Initialize(host->iniPath, host->log);
    BYTE jump[5] = { 0xE9 };
    *reinterpret_cast<DWORD*>(jump + 1) = reinterpret_cast<DWORD>(&MouseOnUiHook) - (MouseOnUiFunction + 5);
    if (!WriteCode(MouseOnUiFunction, jump, sizeof(jump)) || !RedirectCall(MouseCallSite, &MouseHook)
        || !RedirectCall(DrawCallSite, &DrawHook) || !RedirectCall(DispatchCallSite, &PacketHook))
    {
        g_log("Cinematicas: no se pudo instalar.");
        return false;
    }

    Petrify::Install(host->iniPath, host->log);
    host->setCameraOverride(&OverrideCamera);
    host->setKeyTick(&KeyTick);
    g_log("Cinematicas listas (click en un espectro del refugio).");
    return true;
}

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        DisableThreadLibraryCalls(module);
    }
    else if (reason == DLL_PROCESS_DETACH)
    {
        PlaySoundA(nullptr, nullptr, 0);
    }

    return TRUE;
}
