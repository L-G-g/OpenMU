// espectros.dll - Ventana de espectros y espectros transparentes para el cliente MU 1.04d con camera3d.dll.
//
// En OpenMU (plugin "Spectres") cada personaje puede invocar espectros de guerrero, mago, elfa, gladiador, lord,
// invocadora y peleador: bots que lo siguen, lo buffean y cazan con el. Primero hay que desbloquearlos venciendolos
// en duelo en el refugio de los espectros (el Guardian en Lorencia), y cada nueva victoria los hace evolucionar. El servidor (ShowSpectresViewPlugIn) manda paquetes que el main.exe original
// ignora (su reparto de paquetes devuelve 1 para los codigos mayores a 0xF9):
//   - C1 05 FD 01 [objeto, 2 bytes big endian]: ese objeto es un espectro. Se repite cada 2 segundos mientras
//     esta a la vista.
//   - C2 [largo] FD 00 y una entrada por espectro (las 7 clases): el estado de los espectros del jugador
//     (invocado, nombre, nivel, resets, puntos, estadisticas con el comando del lord, porcentajes, victorias contra
//     su rival y los 12 items equipados). Llega al invocar, retirar, equipar, quitar, cambiar porcentajes, resetear,
//     subir de nivel, ganar un duelo del refugio y al pedirlo.
//   - C2 [largo] FD 02 y un texto (lineas separadas por \n, termina en 0): la historia que cuenta el Guardian de los
//     espectros. Se muestra en una ventana con Entrar (manda /espectro refugio) y Cerrar.
//   - C2 [largo] FD 06 [clase][zen, int32 LE][cantidad] y por item [casilla 0-63][12 bytes del item]: la bolsa del
//     espectro (lo que lootea).
//   - C2 [largo] FD 07 [espectro][clase del cliente][257 bytes: configuracion del MU Helper][cantidad] y por skill
//     [id u16 LE]: el helper del espectro y las skills que conoce. El boton Helper abre con eso la ventana del MU Helper
//     del juego (la de la Z), con todas sus opciones; al guardar va al espectro (C2 AE con marca 0x10 + espectro).
// La ventana contesta con el comando de chat /espectro, que el servidor ya entiende.
//
// La ventana (Shift+S) son dos ventanas con el marco del juego: a la izquierda los datos del espectro (pestanas por
// clase, invocar o retirar, resetear, estadisticas y porcentajes, boton Helper); a la derecha su
// inventario con el mismo diseno que el del personaje (siluetas del equipo, bolsa de 8x8 y zen). Click izquierdo en
// un item equipado o de la bolsa lo pasa al inventario propio; click derecho en uno de la bolsa se lo equipa; click en
// el zen lo pasa al personaje. Con la ventana abierta, un click derecho sobre un item del inventario propio se lo da
// al espectro (lo equipa si puede, si no va a su bolsa). Al pasar el mouse por un item se ve la descripcion del juego.

// Como funciona:
//   - La llamada al reparto de paquetes (0x0065FD79), el dibujo despues de la interfaz (0x004D9CCC) y la llamada a
//     los eventos del mouse de las ventanas (0x00860998) ya pueden estar redirigidos por otras DLL (por ejemplo
//     loot.dll): se lee a donde apuntan y se llama a eso. El "mouse sobre la interfaz" (0x00860910) tambien puede
//     estar reemplazado por un salto (loot.dll): se salta a eso, o si no se hace lo mismo que el original.
//   - Teclado: camera3d.dll avisa en cada paso de logica, despues de que el juego actualiza su tabla de teclas
//     (GetAsyncKeyState de las 256). Shift+S abre o cierra la ventana y Esc la cierra; la tecla se borra de la
//     tabla mientras siga apretada, asi ninguna ventana la ve (S sola, con el inventario abierto, abre la tienda
//     personal). Solo si el foco es la ventana principal del juego (0x00E8C578): escribiendo en el chat, el foco
//     es la caja del chat.
//   - Items: se dibujan en 3D con la funcion del juego (0x005CF310, la del item agarrado con el mouse), con la misma
//     preparacion que hace el juego para ese item (0x004D5C60): matrices, vista y perspectiva propias.
//   - Transparencia: al empezar cada cuadro (camera3d.dll) el alfa de los espectros a la vista (OBJECT +0x98, el
//     que el juego usa para desvanecer objetos) se pone en [Espectros] Alpha; despues de la interfaz se vuelve a
//     poner el que tenian.
//   - Click derecho: camera3d.dll pregunta antes de equipar un item del inventario (filtro).
//   - El chat y los textos, como loot.dll.

#include "../shared.h"
#include "../tokenshop/icons.h"
#include "../ui/peroniaui.h"

#include <GL/gl.h>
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
    constexpr DWORD DrawCallSite = 0x004D9CCC;         // CALL 0x004D5EC0 despues de dibujar la interfaz
    constexpr DWORD MouseCallSite = 0x00860998;        // CALL 0x00815880: eventos del mouse de las ventanas
    constexpr DWORD MouseOnUiFunction = 0x00860910;    // char __thiscall (sistema de ventanas): mouse sobre la interfaz
    const BYTE MouseOnUiPrologue[] = { 0x55, 0x8B, 0xEC, 0x51, 0x89, 0x4D, 0xFC };
    HWND* const MainWindow = reinterpret_cast<HWND*>(0x00E8C578);
    constexpr BYTE KeyUp = 0, KeyPressed = 2, KeyHeld = 3; // estados de la tabla de teclas
    constexpr DWORD SendChatFunction = 0x005BDE40;     // void __cdecl (const char* texto): C1 00
    constexpr DWORD IsReleaseFunction = 0x00790F00;    // bool __cdecl(int tecla): recien soltada
    constexpr DWORD SetFontFunction = 0x00420120;      // void __thiscall CUIRenderText::SetFont(HFONT)
    constexpr DWORD RenderTextFunction = 0x00420150;   // void __thiscall (x, y, texto, ancho, alto, orden, SIZE*)
    constexpr DWORD EnableAlphaBlendFunction = 0x00635FD0; // void __cdecl(bool): mezcla con alfa (estado del juego)
    constexpr DWORD DisableAlphaBlendFunction = 0x00635F50; // void __cdecl(): sin mezcla (estado del juego)
    constexpr DWORD RenderItem3DFunction = 0x005CF310; // void __cdecl (x, y, ancho, alto, tipo, nivel, exc, ancient, agarrado)
    constexpr DWORD ViewportFunction = 0x006363D0;     // void __cdecl (x, y, ancho, alto)
    constexpr DWORD PerspectiveFunction = 0x006358A0;  // void __cdecl (fov, aspecto, cerca, lejos)
    constexpr DWORD CameraRotationFunction = 0x00635830; // void __cdecl (float* angulos)
    constexpr DWORD EnableDepthTestFunction = 0x00635DE0; // void __cdecl()
    constexpr DWORD EnableDepthMaskFunction = 0x00635E40; // void __cdecl()
    constexpr DWORD CameraMatrixFunction = 0x00636720; // void __cdecl(): vuelve a poner la camara
    float* const CameraAngles = reinterpret_cast<float*>(0x087933A0);
    float* const NearPlane = reinterpret_cast<float*>(0x00E61E38);
    float* const FarPlane = reinterpret_cast<float*>(0x00E61E3C);
    constexpr DWORD WindowManagerMouse = 0x38;         // administrador de ventanas: la ventana con el mouse
    constexpr int ChatReady = 0x32;                    // el chat sale si la espera es como mucho esto
    constexpr int SortLeft = 1, SortRight = 2, SortCenter = 3; // RenderText: lugar del texto en la caja

    BYTE* const RenderText = reinterpret_cast<BYTE*>(0x00E8203C); // CUIRenderText: +4 el que dibuja
    HFONT* const NormalFont = reinterpret_cast<HFONT*>(0x00E8C588);
    HFONT* const BoldFont = reinterpret_cast<HFONT*>(0x00E8C58C);
    int* const MouseX = reinterpret_cast<int*>(0x0879340C); // 640x480
    int* const MouseY = reinterpret_cast<int*>(0x08793410);
    int* const WindowWidth = reinterpret_cast<int*>(0x00E61E58);
    int* const WindowHeight = reinterpret_cast<int*>(0x00E61E5C);
    int* const ChatWait = reinterpret_cast<int*>(0x08793728);
    DWORD* const CharacterManager = reinterpret_cast<DWORD*>(0x00E7C224); // personajes: [+8], 400 de 0x598 bytes

    constexpr int CharacterCount = 400;
    constexpr DWORD CharacterSize = 0x598;
    constexpr DWORD CharName = 0x38, CharKey = 0x7E, CharObject = 0x308, CharLive = 0x30C;
    constexpr size_t NameSize = 32; // lugar del nombre en el personaje; el protocolo manda 10 caracteres
    constexpr DWORD ObjAlpha = 0x98;
    constexpr WORD IdMask = 0x7FFF;

    // --- Paquetes ---
    constexpr int CodeSpectres = 0xFD;
    constexpr BYTE SubCodePanel = 0x00, SubCodeSpectre = 0x01, SubCodeStory = 0x02, SubCodeTitle = 0x03;
    constexpr BYTE SubCodeBag = 0x06, SubCodeHelper = 0x07, SubCodeRelease = 0x08, SubCodeSpots = 0x09;
    constexpr int BagHeaderLength = 11;                 // C2, largo (2), FD, 06, clase, zen (4), cantidad
    constexpr int BagItemLength = 1 + 12;               // lugar y los datos del item
    constexpr int BagCells = 64;
    constexpr int HelperDataLength = 257; // configuracion del MU Helper: marca de inicio y 256 bytes
    constexpr int HelperHeaderLength = 7 + HelperDataLength + 1; // C2, largo (2), FD, 07, espectro, clase, datos, cantidad
    constexpr int MaxSkills = 60;
    constexpr int KindCount = 7;
    constexpr int StatCount = 5; // fuerza, agilidad, vitalidad, energia y comando (solo el lord)
    constexpr int EvolutionCount = 8;
    constexpr int SlotCount = 12;
    constexpr int NameLength = 11;
    constexpr int ItemDataLength = 12;
    constexpr int DescriptionLength = 40;
    constexpr int SlotLength = 6 + ItemDataLength + DescriptionLength;
    constexpr int StatsOffset = 21;
    constexpr int PercentagesOffset = StatsOffset + StatCount * 4;
    constexpr int VictoriesOffset = PercentagesOffset + StatCount;
    constexpr int EntryHeaderLength = VictoriesOffset + 2;
    constexpr int EntryLength = EntryHeaderLength + SlotCount * SlotLength;
    constexpr DWORD MarkDuration = 5000; // la marca se repite cada 2 segundos
    constexpr DWORD TitleDuration = 10000; // el nombre largo se repite cada pocos segundos; despues el numero puede ser de otro

    // --- Interfaz del juego (lo que usa el inventario, CNewUIMyInventory) ---
    constexpr DWORD RenderImageFunction = 0x00790A00;  // void __cdecl (imagen, x, y, ancho, alto): la imagen desde su esquina
    constexpr DWORD RenderBitmapFunction = 0x00637C60; // void __cdecl (imagen, x, y, ancho, alto, u, v, uAncho, vAlto, escala, escala, alfa)
    constexpr DWORD RenderColorFunction = 0x006378A0;  // void __cdecl (x, y, ancho, alto, 0, 0): rectangulo del color actual
    constexpr DWORD EndRenderColorFunction = 0x00637A30; // void __cdecl ()
    constexpr DWORD DisableDepthTestFunction = 0x00635E10; // void __cdecl ()
    constexpr DWORD BitmapsObject = 0x09816AA0;        // las imagenes cargadas
    constexpr DWORD GetBitmapFunction = 0x0042CFE0;    // BITMAP* __thiscall (imagenes, numero): +0x104 ancho, +0x108 alto
    constexpr DWORD UiSystem = 0x09867090;             // CNewUISystem: +0x24 administrador de items, +0x134 descripcion de items
    constexpr DWORD UiSystemReady = 0x098671D4;        // bit 0: ya creado
    constexpr DWORD CreateItemFunction = 0x007E19C0;   // ITEM* __thiscall (administrador, datos del item de 12 bytes)
    constexpr DWORD DeleteItemFunction = 0x007E1D80;   // void __thiscall (administrador, ITEM*)
    constexpr DWORD ItemTooltipFunction = 0x007E3CE0;  // void __thiscall (descripcion, x, y, ITEM*, 0, 0, 0): x, y el centro del item
    constexpr DWORD ItemTypeFunction = 0x0058AA80;     // int __cdecl (datos del item): tipo
    DWORD* const ItemAttributes = reinterpret_cast<DWORD*>(0x08128AC0); // por tipo 0x54 bytes: +0x26 ancho, +0x27 alto
    // Imagenes que carga el inventario al empezar el juego.
    constexpr int ImageWindowBack = 0x7A5A, ImageWindowTop = 0x7A7A, ImageWindowTopOther = 0x7A79, ImageWindowLeft = 0x7A7B,
        ImageWindowRight = 0x7A7C, ImageWindowBottom = 0x7A7D;
    constexpr int ImageBoots = 0x7A7E, ImageCap = 0x7A7F, ImageFairy = 0x7A80, ImageWing = 0x7A81, ImageWeaponLeft = 0x7A82,
        ImageWeaponRight = 0x7A83, ImageUpper = 0x7A84, ImageGloves = 0x7A85, ImageLower = 0x7A86, ImageRing = 0x7A87,
        ImageNecklace = 0x7A88, ImageMoney = 0x7A89, ImageExit = 0x7A8A;
    constexpr int ImageCell = 0x7A6B, ImageTableTopLeft = 0x7A6C, ImageTableTopRight = 0x7A6D, ImageTableBottomLeft = 0x7A6E,
        ImageTableBottomRight = 0x7A6F, ImageTableTop = 0x7A70, ImageTableBottom = 0x7A71, ImageTableLeft = 0x7A72,
        ImageTableRight = 0x7A73;
    constexpr int ImageButton = 0x7A5E, ImageButtonSmall = 0x7A5F, ImageButtonVerySmall = 0x7A61; // 3 estados uno debajo del otro
    constexpr int ImageCheck = 0x7B69;                 // newui_option_check: sin marcar arriba, marcada abajo

    using DispatchType = int(__cdecl*)(int, BYTE*, int, int);
    using DrawType = void(__cdecl*)();
    using MouseType = int(__fastcall*)(BYTE* manager, void* unused);
    using MouseOnUiType = char(__fastcall*)(BYTE** system, void* unused);
    using SendChatType = void(__cdecl*)(const char* text);
    using KeyStateType = bool(__cdecl*)(int key);
    using SetFontType = void(__fastcall*)(BYTE* text, void* unused, HFONT font);
    using RenderTextType = void(__fastcall*)(BYTE* text, void* unused, int x, int y, const char* string, int width,
        int height, int sort, SIZE* size);
    using RenderItem3DType = void(__cdecl*)(float x, float y, float width, float height, int type, int level,
        int excellent, int ancient, bool picked);

    // --- Estado ---
    struct Item
    {
        bool present;
        int type;
        BYTE data[ItemDataLength];
        char description[DescriptionLength + 1];
    };

    // Un item de la bolsa (el inventario de 8x8 del espectro).
    struct BagItem
    {
        int slot;   // lugar del servidor: 12 + fila * 8 + columna
        int type;
        int width;  // en casilleros
        int height;
        BYTE data[ItemDataLength];
    };

    struct Spectre
    {
        bool summoned;
        char name[NameLength + 1];
        int level;
        int resets;
        int points;
        int stats[StatCount];
        int percentages[StatCount];
        int victories; // 0 bloqueado, 1 desbloqueado, 2 a 9 evoluciones 1 a 8
        int release;   // ReleaseAllowed (tiene los resets para liberarlo) | ReleaseActive (esta liberado)
        Item items[SlotCount];
        BagItem bag[BagCells];
        int bagCount;
        int money;
        bool helperReceived;
        BYTE clientClass;               // la clase como la guarda el cliente
        BYTE helper[HelperDataLength];  // la configuracion del MU Helper del espectro (0xFF al empezar: sin datos)
        WORD skills[MaxSkills];         // las skills que conoce
        int skillCount;
    };

    const char* const KindName[KindCount] = { "Guerrero", "Mago", "Elfa", "Gladiador", "Lord", "Invocadora", "Peleador" };
    // Icono de cada pestana en la tira de tokenshop.dll (DK, DW, Elf, SUM, MG, DL, RF).
    const int KindIcon[KindCount] = { 0, 1, 2, 4, 5, 3, 6 };
    const char* const KindCommand[KindCount] = { "g", "m", "e", "d", "l", "i", "p" };
    const char* const StatName[StatCount] = { "FUE", "AGI", "VIT", "ENE", "CMD" };
    constexpr int LordKind = 4;

    LogFunction g_log = nullptr;
    DispatchType g_nextDispatch = nullptr;
    DrawType g_nextDraw = nullptr;
    MouseType g_nextMouse = nullptr;
    MouseOnUiType g_nextMouseOnUi = nullptr; // otra DLL ya reemplazo 0x00860910 (o nullptr)
    int g_suppressedKey = 0;                 // tecla que se borra de la tabla hasta que se suelte
    std::deque<std::string> g_pendingChat;
    bool g_open = false;
    bool g_mouseOver = false;
    bool g_received = false;
    int g_tab = 0;
    bool g_gameHelperReady = false;  // la ventana del MU Helper del juego se puede usar para los espectros
    int g_helperKind = -1;           // espectro cuyo helper muestra la ventana del MU Helper del juego, o -1
    Spectre g_spectres[KindCount] = {};
    int g_edit[KindCount][StatCount] = {}; // porcentajes que el jugador esta cambiando
    bool g_editing[KindCount] = {};  // los cambio y todavia no los aplico
    DWORD g_marked[IdMask + 1] = {}; // GetTickCount de la ultima marca de espectro de cada objeto

    // El nombre largo de cada objeto (p. ej. "Invocadora Recuperada") y cuando llego.
    struct Title
    {
        DWORD time;
        char name[NameSize];
    };

    Title g_titles[IdMask + 1] = {};
    float g_alpha = 0.5f;            // [Espectros] Alpha
    float g_infoLeft = 70.0f;        // [Espectros] InfoLeft: la ventana del espectro (datos o helper)
    float g_inventoryLeft = 260.0f;  // [Espectros] InventoryLeft: el inventario del espectro (a la izquierda del propio)
    float g_windowTop = 0.0f;        // [Espectros] WindowTop
    float g_ox = 0.0f;               // esquina de la ventana que se dibuja
    float g_oy = 0.0f;
    bool g_storyOpen = false;        // la historia del Guardian
    std::deque<std::string> g_story; // sus lineas, ya cortadas al ancho de la ventana

    // El ITEM del juego del item bajo el mouse, para su descripcion: se crea con los datos del item y se borra cuando
    // el mouse deja el item (asi nunca queda un ITEM guardado si el juego vacia su administrador de items).
    BYTE* g_tooltipItem = nullptr;
    BYTE g_tooltipData[ItemDataLength] = {};

    struct SavedAlpha
    {
        BYTE* object;
        float alpha;
    };

    SavedAlpha g_savedAlpha[CharacterCount];
    int g_savedAlphaCount = 0;

    // --- Ventanas (en coordenadas de 640x480) ---
    // Las dos ventanas tienen el tamano y el marco del inventario del juego (CNewUIMyInventory, 0x00836D70).
    constexpr float FrameWidth = 190.0f, FrameHeight = 429.0f;
    constexpr float StoryWidth = 380.0f, StoryLineHeight = 13.0f, StoryLeft = (640.0f - StoryWidth) / 2, StoryTop = 70.0f;
    constexpr size_t StoryLineChars = 70;

    struct Rect
    {
        float left;
        float top;
        float width;
        float height;
    };

    // Casilleros de equipo, como el inventario del juego (0x008363C0): 0 arma, 1 escudo, 2 casco, 3 armadura,
    // 4 pantalones, 5 guantes, 6 botas, 7 alas, 8 mascota, 9 colgante, 10 y 11 anillos. Con su imagen de fondo.
    const Rect SlotRect[SlotCount] = {
        { 15, 87, 46, 66 },   // arma
        { 135, 87, 46, 66 },  // escudo
        { 75, 44, 46, 46 },   // casco
        { 75, 87, 46, 66 },   // armadura
        { 75, 150, 46, 46 },  // pantalones
        { 15, 150, 46, 46 },  // guantes
        { 135, 150, 46, 46 }, // botas
        { 120, 44, 61, 46 },  // alas
        { 15, 44, 46, 46 },   // mascota
        { 54, 87, 28, 28 },   // colgante
        { 54, 150, 28, 28 },  // anillo
        { 114, 150, 28, 28 }, // anillo
    };
    const int SlotImage[SlotCount] = {
        ImageWeaponLeft, ImageWeaponRight, ImageCap, ImageUpper, ImageLower, ImageGloves, ImageBoots, ImageWing,
        ImageFairy, ImageNecklace, ImageRing, ImageRing,
    };

    constexpr float GridLeft = 15.0f, GridTop = 200.0f, CellSize = 20.0f; // la grilla de 8x8, como la del inventario
    constexpr int GridColumns = 8, GridRows = 8;
    constexpr float MoneyLeft = 11.0f, MoneyTop = 364.0f, MoneyWidth = 170.0f, MoneyHeight = 26.0f;
    constexpr float MoneyTextLeft = 50.0f, MoneyTextTop = 371.0f;
    constexpr float BottomButtonTop = 391.0f; // los botones de abajo del inventario
    // La X del marco de arriba (la dibuja la imagen del marco, como en el inventario del juego): tambien cierra.
    constexpr Rect TopCloseRect = { 166, 4, 18, 18 };
    constexpr int PercentStep = 5;

    // Controles de las ventanas. Se arman en cada cuadro segun lo que muestran (BuildControls); el dibujo y el mouse
    // usan la misma lista.
    enum ControlId
    {
        CtlNone = -1,
        CtlTab = 0,            // + espectro
        CtlSummon = 10,
        CtlReset = 11,
        CtlRelease = 12,       // Liberar (o Mover, si ya esta liberado): abre el mapa de la liberacion
        CtlMinus = 20,         // + estadistica
        CtlPlus = 30,          // + estadistica
        CtlApply = 40,
        CtlHelper = 41,
        CtlInfoClose = 42,
        CtlInfoCloseTop = 43,  // la X de arriba a la derecha del marco
        CtlInventoryClose = 90,
        CtlInventoryCloseTop = 93,
        CtlTakeAll = 91,
        CtlMoney = 92,
        CtlEquip = 100,        // + casillero de equipo
        CtlMapRow = 200,       // + fila visible de la lista de mapas de la liberacion
        CtlMapUp = 240,
        CtlMapDown = 241,
        CtlMinimap = 242,
        CtlReleaseSend = 243,
        CtlReleaseClose = 244,
    };

    enum ControlKind
    {
        KindButton,      // boton del juego (newui_btn_empty...) con texto
        KindSmallButton, // boton chico (-, +, <, >)
        KindExit,        // boton de cerrar del inventario
        KindCheck,       // casilla de opcion, con su texto a la derecha
        KindTabButton,         // pestana de espectro
        KindArea,        // zona sin dibujo propio (casilleros, zen)
    };

    struct Control
    {
        int id;
        ControlKind kind;
        Rect rect; // absoluto, 640x480
        const char* text;
        bool enabled;
        bool checked;
    };

    constexpr int MaxControls = 80;
    Control g_controls[MaxControls];
    int g_controlCount = 0;

    // --- Liberacion (liberacion.inl): el mapa donde se elige a que spot va un espectro liberado ---
    constexpr int ReleaseAllowed = 1, ReleaseActive = 2;
    bool g_releaseOpen = false;
    bool MouseOverRelease();
    void BuildReleaseControls();
    void OpenRelease(int kind);
    void CloseRelease();
    void ClickRelease(int id);
    void ReadRelease(const BYTE* packet, int size);
    void ReadSpots(const BYTE* packet, int size);
    void DrawReleaseBack(int hover);
    void DrawReleaseTexts(int hover);
    const char* ReleasedMapName(int kind);

    bool Inside(const Rect& rect, float x, float y)
    {
        return x >= rect.left && x < rect.left + rect.width && y >= rect.top && y < rect.top + rect.height;
    }

    float MouseXf()
    {
        return static_cast<float>(*MouseX);
    }

    float MouseYf()
    {
        return static_cast<float>(*MouseY);
    }

    Rect InfoWindow()
    {
        return { g_infoLeft, g_windowTop, FrameWidth, FrameHeight };
    }

    Rect InventoryWindow()
    {
        return { g_inventoryLeft, g_windowTop, FrameWidth, FrameHeight };
    }

    // Con la ventana del MU Helper abierta para un espectro no se muestra su inventario: la lista de skills del
    // MU Helper se abre en ese lugar.
    bool InventoryShown()
    {
        return g_helperKind < 0 && !g_releaseOpen;
    }

    bool MouseOverPanel()
    {
        return g_open && (Inside(InfoWindow(), MouseXf(), MouseYf()) || (InventoryShown() && Inside(InventoryWindow(), MouseXf(), MouseYf()))
            || MouseOverRelease());
    }

    float StoryHeight()
    {
        return 40.0f + g_story.size() * StoryLineHeight + 26.0f;
    }

    enum StoryButton
    {
        StoryNone = -1,
        StoryEnter = 0,
        StoryClose = 1,
    };

    Rect StoryButtonRect(int button)
    {
        const float top = StoryHeight() - 22.0f;
        return button == StoryEnter
            ? Rect{ StoryWidth / 2 - 84, top, 80, 16 }
            : Rect{ StoryWidth / 2 + 4, top, 80, 16 };
    }

    bool MouseOverStory()
    {
        return g_storyOpen && Inside({ StoryLeft, StoryTop, StoryWidth, StoryHeight() }, MouseXf(), MouseYf());
    }

    // Boton de la historia bajo el mouse, o StoryNone.
    int HitStoryButton()
    {
        if (!MouseOverStory())
        {
            return StoryNone;
        }

        const float x = MouseXf() - StoryLeft;
        const float y = MouseYf() - StoryTop;
        for (int button : { StoryEnter, StoryClose })
        {
            if (Inside(StoryButtonRect(button), x, y))
            {
                return button;
            }
        }

        return StoryNone;
    }

    // Solo el lord reparte puntos en comando.
    int StatsOf(int kind)
    {
        return kind == LordKind ? StatCount : StatCount - 1;
    }

    int EditTotal(int kind)
    {
        int total = 0;
        for (int stat = 0; stat < StatsOf(kind); stat++)
        {
            total += g_edit[kind][stat];
        }

        return total;
    }

    bool IsLocked(int kind)
    {
        return g_received && g_spectres[kind].victories == 0;
    }

    int ReadShort(const BYTE* data)
    {
        return data[0] | (data[1] << 8);
    }

    void AddControl(int id, ControlKind kind, const Rect& window, Rect rect, const char* text, bool enabled = true,
        bool checked = false)
    {
        if (g_controlCount >= MaxControls)
        {
            return;
        }

        rect.left += window.left;
        rect.top += window.top;
        g_controls[g_controlCount++] = { id, kind, rect, text, enabled, checked };
    }

    void BuildInfoControls(const Rect& window)
    {
        const Spectre& spectre = g_spectres[g_tab];
        AddControl(CtlInfoClose, KindExit, window, { 13, BottomButtonTop, 36, 29 }, nullptr);
        AddControl(CtlInfoCloseTop, KindArea, window, TopCloseRect, nullptr);
        for (int tab = 0; tab < KindCount; tab++)
        {
            const int row = tab / 4;
            const int column = tab % 4;
            const float left = row == 0 ? 22.0f + column * 37.0f : 40.5f + column * 37.0f;
            AddControl(CtlTab + tab, KindTabButton, window, { left, 36.0f + row * 25.0f, 35, 23 }, nullptr, true, tab == g_tab);
        }

        const bool released = spectre.summoned && (spectre.release & ReleaseActive) != 0;
        AddControl(CtlSummon, KindButton, window, { 26, 124, 64, 24 }, released ? "Traer" : spectre.summoned ? "Retirar" : "Invocar", !IsLocked(g_tab));
        AddControl(CtlReset, KindButton, window, { 100, 124, 64, 24 }, "Reset", spectre.summoned);
        if (spectre.summoned)
        {
            for (int stat = 0; stat < StatsOf(g_tab); stat++)
            {
                const float top = 162.0f + stat * 20.0f;
                AddControl(CtlMinus + stat, KindSmallButton, window, { 104, top, 16, 16 }, "-", g_edit[g_tab][stat] >= PercentStep);
                AddControl(CtlPlus + stat, KindSmallButton, window, { 150, top, 16, 16 }, "+", g_edit[g_tab][stat] + PercentStep <= 100);
            }

            AddControl(CtlApply, KindButton, window, { 100, 264, 64, 24 }, "Aplicar", g_editing[g_tab] && EditTotal(g_tab) == 100);
            AddControl(CtlRelease, KindButton, window, { 100, 290, 64, 24 }, released ? "Mover" : "Liberar",
                (spectre.release & (ReleaseAllowed | ReleaseActive)) != 0 && g_helperKind < 0);
            AddControl(CtlHelper, KindButton, window, { (FrameWidth - 108) / 2, 320, 108, 29 }, g_helperKind == g_tab ? "Helper abierto" : "Helper",
                spectre.helperReceived && g_gameHelperReady);
        }
    }

    void BuildInventoryControls(const Rect& window)
    {
        const Spectre& spectre = g_spectres[g_tab];
        AddControl(CtlInventoryClose, KindExit, window, { 13, BottomButtonTop, 36, 29 }, nullptr);
        AddControl(CtlInventoryCloseTop, KindArea, window, TopCloseRect, nullptr);
        AddControl(CtlTakeAll, KindButton, window, { 56, BottomButtonTop + 2, 76, 24 }, "Sacar todo", spectre.summoned && spectre.bagCount > 0);
        AddControl(CtlMoney, KindArea, window, { MoneyLeft, MoneyTop, MoneyWidth, MoneyHeight }, nullptr, spectre.summoned && spectre.money > 0);
        for (int slot = 0; slot < SlotCount; slot++)
        {
            AddControl(CtlEquip + slot, KindArea, window, SlotRect[slot], nullptr, spectre.summoned && spectre.items[slot].present);
        }
    }

    void BuildControls()
    {
        g_controlCount = 0;
        BuildInfoControls(InfoWindow());
        if (InventoryShown())
        {
            BuildInventoryControls(InventoryWindow());
        }

        BuildReleaseControls();
    }

    // Control bajo el mouse, o CtlNone.
    int HitControl()
    {
        if (!MouseOverPanel())
        {
            return CtlNone;
        }

        for (int i = 0; i < g_controlCount; i++)
        {
            if (Inside(g_controls[i].rect, MouseXf(), MouseYf()))
            {
                return g_controls[i].id;
            }
        }

        return CtlNone;
    }

    const Control* FindControl(int id)
    {
        for (int i = 0; i < g_controlCount; i++)
        {
            if (g_controls[i].id == id)
            {
                return &g_controls[i];
            }
        }

        return nullptr;
    }

    Rect BagItemRect(const BagItem& item)
    {
        const Rect window = InventoryWindow();
        const int column = (item.slot - SlotCount) % GridColumns;
        const int row = (item.slot - SlotCount) / GridColumns;
        return { window.left + GridLeft + column * CellSize, window.top + GridTop + row * CellSize,
            item.width * CellSize, item.height * CellSize };
    }

    // Indice del item de la bolsa bajo el mouse, o -1.
    int HitBagItem()
    {
        const Spectre& spectre = g_spectres[g_tab];
        if (!g_open || !spectre.summoned || !InventoryShown())
        {
            return -1;
        }

        for (int i = 0; i < spectre.bagCount; i++)
        {
            if (Inside(BagItemRect(spectre.bag[i]), MouseXf(), MouseYf()))
            {
                return i;
            }
        }

        return -1;
    }

    // --- Arrastrar items, como en el inventario del juego ---
    // Un item del espectro (bolsa o equipo) se agarra con el boton izquierdo: apretando y soltando en otro lugar, o con
    // un click y otro click donde va. Se suelta en el inventario propio (sacar/quitar al casillero elegido), en otro
    // lugar de la bolsa o en un casillero de equipo (mover). Un item agarrado del inventario propio (el del juego,
    // 0x09816F7C) que se suelta sobre las ventanas del espectro se le da (dar/guardar/equipar) y vuelve a su lugar con
    // 0x007DD0E0, como cuando el juego lo devuelve; el servidor lo saca del inventario si lo pudo pasar.
    constexpr DWORD PickedItemAddress = 0x09816F7C;      // CNewUIPickedItem*: +0x08 grilla de origen, +0x0C el ITEM
    constexpr DWORD BackupPickedItemFunction = 0x007DD0E0;
    constexpr DWORD PickedSource = 0x08, PickedItem = 0x0C;
    constexpr DWORD ItemCellX = 0x43, ItemCellY = 0x44;  // ITEM: casillero en su grilla
    BYTE* const KeyTable = reinterpret_cast<BYTE*>(0x09816C00); // estados de las teclas del juego
    constexpr DWORD VtMyInventory = 0x00D46F6C;          // CNewUIMyInventory entre las ventanas del sistema
    constexpr DWORD WindowVisible = 0x08, InventoryGrids = 0x18;
    constexpr DWORD GridX = 0x28, GridY = 0x2C, GridColumnsOffset = 0x38, GridRowsOffset = 0x3C;
    constexpr float OwnInventoryLeft = 640.0f - FrameWidth;

    void QueueChat(const char* text);
    void ReleaseTooltipItem();
    void ItemSize(int type, int& width, int& height);

    struct Held
    {
        bool active;
        bool clickMode;  // se agarro con un click: se suelta con el proximo click
        int kind;
        int slot;        // lugar del servidor: < 12 equipo, si no bolsa
        int type;
        int width;
        int height;
        BYTE data[ItemDataLength];
    };

    Held g_held = {};
    bool g_ignoreRelease = false; // se solto al apretar: el soltar que sigue no es un click

    bool IsLeftPressed()
    {
        return KeyTable[VK_LBUTTON] == KeyPressed;
    }

    // La ventana del inventario propio, si esta abierta.
    DWORD OwnInventory()
    {
        if ((*reinterpret_cast<DWORD*>(UiSystemReady) & 1) == 0)
        {
            return 0;
        }

        for (DWORD offset = 4; offset < 0x400; offset += 4)
        {
            const DWORD window = *reinterpret_cast<DWORD*>(UiSystem + offset);
            if (window >= 0x10000 && *reinterpret_cast<DWORD*>(window) == VtMyInventory)
            {
                return *reinterpret_cast<BYTE*>(window + WindowVisible) != 0 ? window : 0;
            }
        }

        return 0;
    }

    // Casillero de arriba a la izquierda para un item de ese tamano soltado con el mouse en su centro, o false.
    bool DropCell(float gridLeft, float gridTop, int columns, int rows, int width, int height, int& column, int& row)
    {
        const float x = MouseXf() - gridLeft;
        const float y = MouseYf() - gridTop;
        if (x < 0 || y < 0 || x >= columns * CellSize || y >= rows * CellSize)
        {
            return false;
        }

        column = static_cast<int>(floorf((x - width * CellSize / 2) / CellSize + 0.5f));
        row = static_cast<int>(floorf((y - height * CellSize / 2) / CellSize + 0.5f));
        column = column < 0 ? 0 : (column > columns - width ? columns - width : column);
        row = row < 0 ? 0 : (row > rows - height ? rows - height : row);
        return column >= 0 && row >= 0;
    }

    // Casillero de equipo bajo el mouse en el inventario del espectro, o -1.
    int HitEquipSlot()
    {
        const Rect window = InventoryWindow();
        for (int slot = 0; slot < SlotCount; slot++)
        {
            const Rect& rect = SlotRect[slot];
            if (Inside({ window.left + rect.left, window.top + rect.top, rect.width, rect.height }, MouseXf(), MouseYf()))
            {
                return slot;
            }
        }

        return -1;
    }

    bool MouseOverBagGrid(int width, int height, int& target)
    {
        const Rect window = InventoryWindow();
        int column;
        int row;
        if (!InventoryShown() || !DropCell(window.left + GridLeft, window.top + GridTop, GridColumns, GridRows, width, height, column, row))
        {
            return false;
        }

        target = SlotCount + row * GridColumns + column;
        return true;
    }

    void CancelHeld()
    {
        g_held.active = false;
    }

    // Agarra el item del espectro bajo el mouse, si hay uno.
    bool PickSpectreItem()
    {
        const Spectre& spectre = g_spectres[g_tab];
        if (!spectre.summoned || !InventoryShown())
        {
            return false;
        }

        Held held = {};
        const int bagItem = HitBagItem();
        const int equip = bagItem < 0 ? HitEquipSlot() : -1;
        if (bagItem >= 0)
        {
            const BagItem& item = spectre.bag[bagItem];
            held = { true, false, g_tab, item.slot, item.type, item.width, item.height };
            memcpy(held.data, item.data, ItemDataLength);
        }
        else if (equip >= 0 && spectre.items[equip].present)
        {
            const Item& item = spectre.items[equip];
            int width;
            int height;
            ItemSize(item.type, width, height);
            held = { true, false, g_tab, equip, item.type, width, height };
            memcpy(held.data, item.data, ItemDataLength);
        }
        else
        {
            return false;
        }

        g_held = held;
        ReleaseTooltipItem();
        return true;
    }

    // Suelta el item agarrado del espectro donde esta el mouse.
    void DropSpectreItem()
    {
        const Held held = g_held;
        CancelHeld();
        const char* kind = KindCommand[held.kind];
        const bool fromEquip = held.slot < SlotCount;
        char text[96] = {};
        int target;
        const DWORD inventory = OwnInventory();
        if (inventory != 0 && MouseXf() >= OwnInventoryLeft)
        {
            // Al inventario propio: al casillero elegido, o al primero libre si se solto fuera de la grilla.
            const DWORD grid = *reinterpret_cast<DWORD*>(inventory + InventoryGrids);
            int column;
            int row;
            const bool cell = grid != 0 && DropCell(static_cast<float>(*reinterpret_cast<int*>(grid + GridX)),
                static_cast<float>(*reinterpret_cast<int*>(grid + GridY)), *reinterpret_cast<int*>(grid + GridColumnsOffset),
                *reinterpret_cast<int*>(grid + GridRowsOffset), held.width, held.height, column, row);
            const char* command = fromEquip ? "quitar" : "sacar";
            if (cell)
            {
                sprintf_s(text, "/espectro %s %s %d %d", command, kind, held.slot, SlotCount + row * 8 + column);
            }
            else
            {
                sprintf_s(text, "/espectro %s %s %d", command, kind, held.slot);
            }
        }
        else if (g_open && held.kind == g_tab && InventoryShown() && Inside(InventoryWindow(), MouseXf(), MouseYf()))
        {
            const int equip = HitEquipSlot();
            if (equip >= 0 && equip != held.slot)
            {
                sprintf_s(text, "/espectro mover %s %d %d", kind, held.slot, equip);
            }
            else if (equip < 0 && MouseOverBagGrid(held.width, held.height, target) && target != held.slot)
            {
                sprintf_s(text, "/espectro mover %s %d %d", kind, held.slot, target);
            }
        }

        if (text[0] != '\0')
        {
            QueueChat(text);
        }
    }

    // El item agarrado del inventario propio, soltado sobre las ventanas del espectro.
    void DropOwnItem(DWORD picked)
    {
        const DWORD inventory = OwnInventory();
        const DWORD source = *reinterpret_cast<DWORD*>(picked + PickedSource);
        const BYTE* item = *reinterpret_cast<BYTE**>(picked + PickedItem);
        if (inventory == 0 || item == nullptr || source == 0 || source != *reinterpret_cast<DWORD*>(inventory + InventoryGrids))
        {
            return; // solo items de la grilla del inventario (no los equipados del personaje)
        }

        const int inventorySlot = SlotCount + item[ItemCellY] * 8 + item[ItemCellX];
        const char* kind = KindCommand[g_tab];
        char text[96];
        int target;
        int width;
        int height;
        ItemSize(*reinterpret_cast<const short*>(item), width, height); // ITEM: +0 el tipo
        if (InventoryShown() && HitEquipSlot() >= 0)
        {
            sprintf_s(text, "/espectro equipar %s %d", kind, inventorySlot);
        }
        else if (MouseOverBagGrid(width, height, target))
        {
            sprintf_s(text, "/espectro guardar %s %d %d", kind, inventorySlot, target);
        }
        else
        {
            sprintf_s(text, "/espectro dar %s %d", kind, inventorySlot);
        }

        QueueChat(text);
        reinterpret_cast<void(__cdecl*)()>(BackupPickedItemFunction)();
    }

    // --- Chat ---
    void QueueChat(const char* text)
    {
        g_pendingChat.push_back(text);
        g_log("Espectros: %s", text);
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

    void ReleaseTooltipItem();

    void SetOpen(bool open)
    {
        g_open = open;
        g_mouseOver = MouseOverPanel();
        if (open)
        {
            QueueChat("/espectro panel");
        }
        else
        {
            CancelHeld();
            ReleaseTooltipItem();
            CloseRelease();
        }
    }

    // --- Paquetes ---
    int ReadInt(const BYTE* data)
    {
        return data[0] | (data[1] << 8) | (data[2] << 16) | (data[3] << 24);
    }

    void ReadEntry(const BYTE* entry)
    {
        const int kind = entry[0];
        if (kind < 0 || kind >= KindCount)
        {
            return;
        }

        Spectre& spectre = g_spectres[kind];
        spectre.summoned = entry[1] != 0;
        memcpy(spectre.name, entry + 2, NameLength);
        spectre.name[NameLength] = '\0';
        spectre.level = ReadShort(entry + 13);
        spectre.resets = ReadShort(entry + 15);
        spectre.points = ReadInt(entry + 17);
        for (int i = 0; i < StatCount; i++)
        {
            spectre.stats[i] = ReadInt(entry + StatsOffset + i * 4);
            spectre.percentages[i] = entry[PercentagesOffset + i];
        }

        spectre.victories = entry[VictoriesOffset];
        spectre.release = entry[VictoriesOffset + 1];

        for (int slot = 0; slot < SlotCount; slot++)
        {
            const BYTE* data = entry + EntryHeaderLength + slot * SlotLength;
            Item& item = spectre.items[slot];
            item.present = data[0] != 0;
            item.type = ReadShort(data + 1);
            memcpy(item.data, data + 6, ItemDataLength);
            memcpy(item.description, data + 6 + ItemDataLength, DescriptionLength);
            item.description[DescriptionLength] = '\0';
        }

        if (!g_editing[kind])
        {
            memcpy(g_edit[kind], spectre.percentages, sizeof(g_edit[kind]));
        }

        if (!spectre.summoned)
        {
            spectre.bagCount = 0;
            spectre.money = 0;
            spectre.helperReceived = false;
            spectre.skillCount = 0;
        }
    }

    // Tamano en casilleros de un tipo de item, de la tabla de items del juego.
    void ItemSize(int type, int& width, int& height)
    {
        width = 1;
        height = 1;
        const DWORD table = *ItemAttributes;
        if (table != 0 && type >= 0)
        {
            const BYTE* attribute = reinterpret_cast<const BYTE*>(table + type * 0x54);
            width = attribute[0x26] > 0 ? attribute[0x26] : 1;
            height = attribute[0x27] > 0 ? attribute[0x27] : 1;
        }
    }

    // C2 [largo] FD 06 [clase] [zen, 4 bytes] [cantidad] y por item [lugar] [datos, 12 bytes].
    void ReadBag(const BYTE* packet, int size)
    {
        if (size < BagHeaderLength || packet[5] >= KindCount)
        {
            return;
        }

        Spectre& spectre = g_spectres[packet[5]];
        spectre.money = ReadInt(packet + 6);
        spectre.bagCount = 0;
        const int count = packet[10];
        for (int i = 0; i < count && spectre.bagCount < BagCells; i++)
        {
            const BYTE* data = packet + BagHeaderLength + i * BagItemLength;
            if (data + BagItemLength > packet + size || data[0] < SlotCount || data[0] >= SlotCount + BagCells)
            {
                break;
            }

            BagItem& item = spectre.bag[spectre.bagCount++];
            item.slot = data[0];
            memcpy(item.data, data + 1, ItemDataLength);
            item.type = reinterpret_cast<int(__cdecl*)(const BYTE*)>(ItemTypeFunction)(item.data);
            ItemSize(item.type, item.width, item.height);
        }
    }

    // C2 [largo] FD 07 [espectro] [clase del cliente] [MU Helper, 257 bytes] [cantidad] y por skill [numero, 2 bytes].
    void ReadHelper(const BYTE* packet, int size)
    {
        if (size < HelperHeaderLength || packet[5] >= KindCount)
        {
            return;
        }

        Spectre& spectre = g_spectres[packet[5]];
        spectre.clientClass = packet[6];
        memcpy(spectre.helper, packet + 7, HelperDataLength);
        spectre.skillCount = 0;
        const int count = packet[HelperHeaderLength - 1];
        for (int i = 0; i < count && spectre.skillCount < MaxSkills && HelperHeaderLength + (i + 1) * 2 <= size; i++)
        {
            spectre.skills[spectre.skillCount++] = static_cast<WORD>(ReadShort(packet + HelperHeaderLength + i * 2));
        }

        spectre.helperReceived = true;
    }

    // Corta el texto en lineas de como mucho StoryLineChars caracteres, por palabras.
    void ReadStory(const BYTE* text, int length)
    {
        g_story.clear();
        std::string line;
        std::string word;
        auto flushWord = [&]()
        {
            if (word.empty())
            {
                return;
            }

            if (!line.empty() && line.size() + 1 + word.size() > StoryLineChars)
            {
                g_story.push_back(line);
                line.clear();
            }

            line += line.empty() ? word : " " + word;
            word.clear();
        };

        for (int i = 0; i < length && text[i] != 0; i++)
        {
            const char c = static_cast<char>(text[i]);
            if (c == '\n')
            {
                flushWord();
                g_story.push_back(line);
                g_story.push_back(std::string());
                line.clear();
            }
            else if (c == ' ')
            {
                flushWord();
            }
            else
            {
                word += c;
            }
        }

        flushWord();
        if (!line.empty())
        {
            g_story.push_back(line);
        }

        g_storyOpen = !g_story.empty();
    }

    void OnSpectresPacket(const BYTE* packet, int size)
    {
        if (packet[0] == 0xC1 && size >= 6 && packet[3] == SubCodeSpectre)
        {
            g_marked[((packet[4] << 8) | packet[5]) & IdMask] = GetTickCount();
            return;
        }

        if (packet[0] == 0xC1 && size >= 7 && packet[3] == SubCodeTitle)
        {
            Title& title = g_titles[((packet[4] << 8) | packet[5]) & IdMask];
            const size_t room = static_cast<size_t>(size - 6) < NameSize - 1 ? static_cast<size_t>(size - 6) : NameSize - 1;
            const size_t length = strnlen(reinterpret_cast<const char*>(packet + 6), room);
            memcpy(title.name, packet + 6, length);
            title.name[length] = 0;
            title.time = GetTickCount();
            return;
        }

        if (packet[0] == 0xC2 && size >= 5 && packet[4] == SubCodeStory)
        {
            ReadStory(packet + 5, size - 5);
            return;
        }

        if (packet[0] == 0xC2 && size >= 5 && packet[4] == SubCodeBag)
        {
            ReadBag(packet, size);
            return;
        }

        if (packet[0] == 0xC2 && size >= 5 && packet[4] == SubCodeHelper)
        {
            ReadHelper(packet, size);
            return;
        }

        if (packet[0] == 0xC2 && size >= 5 && packet[4] == SubCodeRelease)
        {
            ReadRelease(packet, size);
            return;
        }

        if (packet[0] == 0xC2 && size >= 5 && packet[4] == SubCodeSpots)
        {
            ReadSpots(packet, size);
            return;
        }

        if (packet[0] != 0xC2 || size < 5 || packet[4] != SubCodePanel)
        {
            return;
        }

        for (int offset = 5; offset + EntryLength <= size; offset += EntryLength)
        {
            ReadEntry(packet + offset);
        }

        g_received = true;
    }

    int __cdecl PacketHook(int code, BYTE* packet, int size, int encrypted)
    {
        if (code == CodeSpectres && packet != nullptr)
        {
            OnSpectresPacket(packet, size);
            return 1; // como el juego con los codigos que no conoce
        }

        return g_nextDispatch(code, packet, size, encrypted);
    }

    // --- Transparencia ---
    BYTE* Characters()
    {
        const DWORD manager = *CharacterManager;
        return manager != 0 ? *reinterpret_cast<BYTE**>(manager + 8) : nullptr;
    }

    void RestoreAlpha()
    {
        for (int i = 0; i < g_savedAlphaCount; i++)
        {
            *reinterpret_cast<float*>(g_savedAlpha[i].object + ObjAlpha) = g_savedAlpha[i].alpha;
        }

        g_savedAlphaCount = 0;
    }

    void ApplyAlpha()
    {
        RestoreAlpha();
        BYTE* characters = Characters();
        if (characters == nullptr)
        {
            return;
        }

        const DWORD now = GetTickCount();
        for (int i = 0; i < CharacterCount; i++)
        {
            BYTE* character = characters + i * CharacterSize;
            const WORD id = *reinterpret_cast<const WORD*>(character + CharKey) & IdMask;
            if (!character[CharLive] || g_marked[id] == 0 || now - g_marked[id] > MarkDuration)
            {
                continue;
            }

            BYTE* object = character + CharObject;
            float* alpha = reinterpret_cast<float*>(object + ObjAlpha);
            g_savedAlpha[g_savedAlphaCount++] = { object, *alpha };
            if (*alpha > g_alpha)
            {
                *alpha = g_alpha;
            }
        }
    }

    // Pone el nombre largo a los objetos que lo tienen; el cliente lo vuelve a poner corto cuando el objeto entra a la vista.
    void ApplyTitles()
    {
        BYTE* characters = Characters();
        if (characters == nullptr)
        {
            return;
        }

        const DWORD now = GetTickCount();
        for (int i = 0; i < CharacterCount; i++)
        {
            BYTE* character = characters + i * CharacterSize;
            const Title& title = g_titles[*reinterpret_cast<const WORD*>(character + CharKey) & IdMask];
            char* name = reinterpret_cast<char*>(character + CharName);
            if (character[CharLive] && title.time != 0 && now - title.time <= TitleDuration && title.name[0] != 0
                && strncmp(name, title.name, NameSize) != 0)
            {
                memcpy(name, title.name, NameSize);
            }
        }
    }

    // Sin objetos con destructor: puede usar __try.
    void __cdecl BeforeRender()
    {
        __try
        {
            ApplyAlpha();
            ApplyTitles();
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
            g_savedAlphaCount = 0;
        }
    }

    // --- La ventana del MU Helper del juego (Z), para el helper de un espectro ---
    // El boton Helper guarda la configuracion propia (0x00960320), pone la del espectro en el objeto del MU Helper
    // (0x0095D680 por defecto y 0x00960A90 con los datos, como al recibir C2 AE) y abre la ventana 0x4F. Mientras la
    // ventana trabaja (dibujo, paso, mouse y teclado: entradas 0-3 de su tabla virtual 0x00D45C20, y al abrirla) el
    // personaje tiene la clase (CHARACTER +0x13, atributos +0x0B) y la lista de skills (atributos +0x76 cantidad, +0x78)
    // del espectro: la ventana las usa para las paginas de la clase y para pasar skills a indices y al reves. Al
    // guardar, la ventana llama a 0x0095DA50 (0x007FA86F), que manda C2 AE con la marca de inicio 0: se reemplaza por
    // el mismo paquete con la marca 0x10 + espectro, que el servidor guarda en el espectro. Al cerrarse la ventana
    // vuelve la configuracion propia.
    constexpr DWORD HelperObjectPointer = 0x00E8CB7C;   // el objeto del MU Helper (0x004DB240 lo devuelve)
    constexpr DWORD HelperResetFunction = 0x0095D680;   // thiscall(): opciones por defecto
    constexpr DWORD HelperLoadFunction = 0x00960A90;    // thiscall(datos despues de la marca de inicio)
    constexpr DWORD HelperWriteFunction = 0x00960320;   // thiscall(256 bytes): los datos como se mandan
    constexpr DWORD HelperSendFunction = 0x0095DA50;    // thiscall(): guarda y manda C2 AE
    constexpr DWORD HelperSendCallSite = 0x007FA86F;    // CALL 0x0095DA50 de la ventana al guardar
    constexpr DWORD HelperWindowVtable = 0x00D45C20;    // dibujo, paso, mouse, teclado
    constexpr DWORD HelperWindowMethods[4] = { 0x007F63A0, 0x007F6370, 0x007F3DD0, 0x007F4980 };
    constexpr DWORD UiFunction = 0x00860FC0;            // el sistema de ventanas
    constexpr DWORD UiIsVisibleFunction = 0x0085EAD0;   // thiscall(ventana)
    constexpr DWORD UiShowFunction = 0x0085EB00;        // thiscall(ventana)
    constexpr DWORD UiHideFunction = 0x0085F850;        // thiscall(ventana)
    constexpr int HelperWindow = 0x4F;
    // La descripcion de una skill (lista de skills 0x00813AB0) se dibuja despues, en una llamada diferida a 0x00814EF0
    // que registra el dibujo de la lista de skills (PUSH en 0x00813A84) y que se borra en 0x008122B0: lee la skill de
    // la lista del personaje por indice, asi que tambien necesita las skills del espectro.
    // La ventana del MU Helper hace lo mismo con su propio dibujo diferido (0x007F4A10, PUSH en 0x007F7BD9), que es el
    // que dibuja la descripcion de las skills de su lista.
    constexpr DWORD SkillInfoCallback = 0x00814EF0;
    constexpr DWORD HelperDeferredCallback = 0x007F4A10;
    struct DeferredPush
    {
        DWORD site;
        DWORD callback;
    };
    constexpr DeferredPush DeferredPushSites[3] = {
        { 0x00813A84, SkillInfoCallback }, { 0x008122B0, SkillInfoCallback }, { 0x007F7BD9, HelperDeferredCallback } };
    constexpr DWORD HeroPointer = 0x07BC4F04;           // CHARACTER del personaje: +0x13 clase
    constexpr DWORD AttributesPointer = 0x08128AC8;     // atributos del personaje: +0x0B clase, +0x76 skills, +0x78 lista
    constexpr int HelperSendLength = 256;
    constexpr int AttributeSkillSlots = 150;            // la lista del MU Helper (0x007F8110) recorre las 150, no la cantidad
    constexpr BYTE SpectreHelperMarker = 0x10;          // + espectro
    // Paquete del juego (como 0x0095DA50): crear, cabecera, un byte, bytes, mandar, destruir.
    constexpr DWORD PacketCreateFunction = 0x00404B40, PacketHeaderFunction = 0x00404B90, PacketByteFunction = 0x004050D0;
    constexpr DWORD PacketBytesFunction = 0x00404C10, PacketSendFunction = 0x00404D70, PacketDestroyFunction = 0x00404B60;
    constexpr int PacketObjectSize = 0x900;

    using WindowMethod = bool(__thiscall*)(void*);
    WindowMethod g_helperMethods[4] = {};
    BYTE g_ownHelper[HelperSendLength];    // la configuracion propia mientras tanto

    // Los requisitos de las skills (nivel, fuerza, agilidad, vitalidad, energia y comando: atributos +0x0E, +0x18 a
    // +0x20; 0x00813C70 dibuja la skill roja y 0x004AD0E0 la descarta) son los del personaje: el espectro tiene sus
    // skills por evolucion, asi que mientras tanto valen lo suficiente para cualquier skill. 0x004AD0E0 lee los mismos
    // atributos desde 0x08128AC4. Se suman los bonus (+0x32 a +0x3E) como short: no pasar de 32767.
    constexpr DWORD AttributesPointer2 = 0x08128AC4;
    constexpr int RequirementOffsets[6] = { 0x0E, 0x18, 0x1A, 0x1C, 0x1E, 0x20 };
    constexpr WORD RequirementValue = 30000;

    struct HelperSwap
    {
        int depth;
        int count;
        BYTE attributeClass;
        BYTE heroClass;
        BYTE skillCount;
        WORD skills[AttributeSkillSlots];
        WORD requirements[2][6];
    };

    HelperSwap g_swap = {};

    // Ademas de los atributos, 0x00813C70 oscurece la skill por cosas del personaje propio que no son del espectro: el
    // arma de las manos (0x004EAC90: Force Wave y las skills de cetro del Dark Lord), el caballo (Earthshake), la party
    // (Summon), etc. Todo eso termina en un flag local ([EBP-0x31]) que elige la textura oscura en el switch de 0x00814A9F.
    // Mientras la ventana trabaja para un espectro, el flag se limpia justo antes del switch (en 0x00814A6D,
    // MOV dword ptr [EBP-0x8],0, 7 bytes): el servidor decide con el equipo del espectro. Ahi mismo se corrige el
    // icono de Force Wave, para todos.
    constexpr DWORD SkillIconFlagSite = 0x00814A6D;
    constexpr BYTE SkillIconFlagCode[7] = { 0xC7, 0x45, 0xF8, 0x00, 0x00, 0x00, 0x00 };
    DWORD g_skillIconFlagReturn = SkillIconFlagSite + sizeof(SkillIconFlagCode);
    bool g_spectreSkillsUsable = false;

    // Force Wave (skill 66, la del cetro del Dark Lord) no tiene icono en newui_skill2 (el lugar 9 de la hoja 3 esta
    // negro): se dibuja con el de Force (60, lugar 3), del que es la version con cetro. Variables de 0x00813C70:
    // [EBP-0x38] skill, [EBP-0x18] hoja, [EBP-0x28] y [EBP-0xC] la posicion en la hoja, [EBP+0x14] el ancho del icono
    // y 0x00D23AC8 (double) el tamano de la hoja.
    constexpr WORD ForceWaveSkill = 66;
    constexpr int ForceIconColumn = 3;
    constexpr int SkillSheetTwo = 3;
    constexpr DWORD SkillSheetSizeAddress = 0x00D23AC8;

    void __stdcall FixSkillIcon(BYTE* frame)
    {
        if (g_spectreSkillsUsable)
        {
            frame[-0x31] = 0;
        }

        if (*reinterpret_cast<WORD*>(frame - 0x38) == ForceWaveSkill && *reinterpret_cast<int*>(frame - 0x18) == SkillSheetTwo)
        {
            const float sheetSize = static_cast<float>(*reinterpret_cast<const double*>(SkillSheetSizeAddress));
            *reinterpret_cast<float*>(frame - 0x28) = ForceIconColumn * *reinterpret_cast<float*>(frame + 0x14) / sheetSize;
            *reinterpret_cast<float*>(frame - 0x0C) = 0.0f;
        }
    }

    __declspec(naked) void SkillIconFlagHook()
    {
        __asm
        {
            pushfd
            pushad
            push ebp
            call FixSkillIcon
            popad
            popfd
            mov dword ptr [ebp - 0x8], 0
            jmp dword ptr [g_skillIconFlagReturn]
        }
    }

    // Pone (o devuelve) los atributos de los requisitos en las dos copias de los atributos.
    void SwapRequirements(bool in)
    {
        BYTE* const sources[2] = { *reinterpret_cast<BYTE**>(AttributesPointer),
            *reinterpret_cast<BYTE**>(AttributesPointer2) };
        for (int s = 0; s < 2; s++)
        {
            if (sources[s] == nullptr || (s == 1 && sources[1] == sources[0]))
            {
                continue;
            }

            for (int i = 0; i < 6; i++)
            {
                WORD* const value = reinterpret_cast<WORD*>(sources[s] + RequirementOffsets[i]);
                if (in)
                {
                    g_swap.requirements[s][i] = *value;
                    *value = RequirementValue;
                }
                else
                {
                    *value = g_swap.requirements[s][i];
                }
            }
        }
    }

    DWORD Ui()
    {
        return reinterpret_cast<DWORD(__cdecl*)()>(UiFunction)();
    }

    bool IsWindowVisible(int window)
    {
        const DWORD ui = Ui();
        return ui != 0 && reinterpret_cast<bool(__thiscall*)(DWORD, int)>(UiIsVisibleFunction)(ui, window);
    }

    void SwapIn()
    {
        if (g_helperKind < 0 || g_swap.depth++ > 0)
        {
            return;
        }

        BYTE* const attributes = *reinterpret_cast<BYTE**>(AttributesPointer);
        BYTE* const hero = *reinterpret_cast<BYTE**>(HeroPointer);
        if (attributes == nullptr || hero == nullptr)
        {
            g_swap.count = -1;
            return;
        }

        const Spectre& spectre = g_spectres[g_helperKind];
        g_swap.count = 0;
        g_swap.attributeClass = attributes[0x0B];
        g_swap.heroClass = hero[0x13];
        g_swap.skillCount = attributes[0x76];
        memcpy(g_swap.skills, attributes + 0x78, sizeof(g_swap.skills));
        attributes[0x0B] = spectre.clientClass;
        hero[0x13] = spectre.clientClass;
        attributes[0x76] = static_cast<BYTE>(spectre.skillCount);
        memset(attributes + 0x78, 0, sizeof(g_swap.skills));
        memcpy(attributes + 0x78, spectre.skills, spectre.skillCount * sizeof(WORD));
        SwapRequirements(true);
        g_spectreSkillsUsable = true;
    }

    void SwapOut()
    {
        if (g_swap.depth == 0 || --g_swap.depth > 0 || g_swap.count < 0)
        {
            return;
        }

        g_spectreSkillsUsable = false;

        BYTE* const attributes = *reinterpret_cast<BYTE**>(AttributesPointer);
        BYTE* const hero = *reinterpret_cast<BYTE**>(HeroPointer);
        if (attributes == nullptr || hero == nullptr)
        {
            return;
        }

        attributes[0x0B] = g_swap.attributeClass;
        hero[0x13] = g_swap.heroClass;
        attributes[0x76] = g_swap.skillCount;
        memcpy(attributes + 0x78, g_swap.skills, sizeof(g_swap.skills));
        SwapRequirements(false);
    }

    // Llama a un metodo de la ventana del MU Helper con la clase y las skills del espectro.
    bool CallHelperMethod(int index, void* window)
    {
        SwapIn();
        bool result = false;
        __try
        {
            result = g_helperMethods[index](window);
        }
        __finally
        {
            SwapOut();
        }

        return result;
    }

    bool __fastcall HelperRenderHook(void* window, void*) { return CallHelperMethod(0, window); }
    bool __fastcall HelperUpdateHook(void* window, void*) { return CallHelperMethod(1, window); }
    bool __fastcall HelperMouseHook(void* window, void*) { return CallHelperMethod(2, window); }
    bool __fastcall HelperKeyHook(void* window, void*) { return CallHelperMethod(3, window); }

    void CallDeferred(DWORD callback, void* window)
    {
        if (g_helperKind < 0)
        {
            reinterpret_cast<void(__cdecl*)(void*)>(callback)(window);
            return;
        }

        SwapIn();
        __try
        {
            reinterpret_cast<void(__cdecl*)(void*)>(callback)(window);
        }
        __finally
        {
            SwapOut();
        }
    }

    void __cdecl SkillInfoHook(void* list) { CallDeferred(SkillInfoCallback, list); }
    void __cdecl HelperDeferredHook(void* window) { CallDeferred(HelperDeferredCallback, window); }

    // Pone una configuracion en el objeto del MU Helper, como al recibir C2 AE: marca de inicio 0 y los datos.
    void LoadHelper(DWORD helper, const BYTE* data, bool hasData)
    {
        reinterpret_cast<void(__thiscall*)(DWORD)>(HelperResetFunction)(helper);
        if (hasData)
        {
            reinterpret_cast<bool(__thiscall*)(DWORD, const BYTE*)>(HelperLoadFunction)(helper, data);
        }
    }

    // Vuelve la configuracion propia cuando se cierra la ventana.
    void RestoreOwnHelper()
    {
        if (g_helperKind < 0)
        {
            return;
        }

        g_helperKind = -1;
        const DWORD helper = *reinterpret_cast<DWORD*>(HelperObjectPointer);
        if (helper != 0)
        {
            LoadHelper(helper, g_ownHelper, true);
        }
    }

    void OpenGameHelper(int kind)
    {
        const Spectre& spectre = g_spectres[kind];
        const DWORD ui = Ui();
        const DWORD helper = *reinterpret_cast<DWORD*>(HelperObjectPointer);
        if (!g_gameHelperReady || !spectre.helperReceived || ui == 0 || helper == 0)
        {
            return;
        }

        if (IsWindowVisible(HelperWindow))
        {
            reinterpret_cast<void(__thiscall*)(DWORD, int)>(UiHideFunction)(ui, HelperWindow);
            RestoreOwnHelper();
        }

        if (!reinterpret_cast<bool(__thiscall*)(DWORD, BYTE*)>(HelperWriteFunction)(helper, g_ownHelper))
        {
            g_log("Espectros: no se pudo leer la configuracion del MU Helper.");
            return;
        }

        g_helperKind = kind;
        LoadHelper(helper, spectre.helper + 1, spectre.helper[0] == 0);
        SwapIn();
        __try
        {
            reinterpret_cast<void(__thiscall*)(DWORD, int)>(UiShowFunction)(ui, HelperWindow);
        }
        __finally
        {
            SwapOut();
        }
    }

    void SendSpectreHelper(int kind, const BYTE* data)
    {
        BYTE packet[PacketObjectSize];
        reinterpret_cast<void(__thiscall*)(void*)>(PacketCreateFunction)(packet);
        reinterpret_cast<void(__thiscall*)(void*, int, int)>(PacketHeaderFunction)(packet, 0xC2, 0xAE);
        reinterpret_cast<void*(__thiscall*)(void*, int)>(PacketByteFunction)(packet, SpectreHelperMarker + kind);
        reinterpret_cast<void(__thiscall*)(void*, const void*, int, int)>(PacketBytesFunction)(packet, data, HelperSendLength, 1);
        reinterpret_cast<void(__thiscall*)(void*, int, int)>(PacketSendFunction)(packet, 0, 0);
        reinterpret_cast<void(__thiscall*)(void*)>(PacketDestroyFunction)(packet);
    }

    // Reemplaza a la llamada de la ventana a 0x0095DA50 (guardar y mandar).
    void __fastcall HelperSendHook(DWORD helper, void*)
    {
        if (g_helperKind < 0)
        {
            reinterpret_cast<void(__thiscall*)(DWORD)>(HelperSendFunction)(helper);
            return;
        }

        BYTE data[HelperSendLength];
        if (reinterpret_cast<bool(__thiscall*)(DWORD, BYTE*)>(HelperWriteFunction)(helper, data))
        {
            Spectre& spectre = g_spectres[g_helperKind];
            spectre.helper[0] = 0;
            memcpy(spectre.helper + 1, data, HelperSendLength);
            SendSpectreHelper(g_helperKind, data);
        }
    }

    bool InstallGameHelper()
    {
        const DWORD* vtable = reinterpret_cast<const DWORD*>(HelperWindowVtable);
        for (int i = 0; i < 4; i++)
        {
            if (vtable[i] != HelperWindowMethods[i])
            {
                return false;
            }
        }

        const BYTE* call = reinterpret_cast<const BYTE*>(HelperSendCallSite);
        if (call[0] != 0xE8 || HelperSendCallSite + 5 + *reinterpret_cast<const DWORD*>(call + 1) != HelperSendFunction)
        {
            return false;
        }

        for (const DeferredPush& push : DeferredPushSites)
        {
            const BYTE* code = reinterpret_cast<const BYTE*>(push.site);
            if (code[0] != 0x68 || *reinterpret_cast<const DWORD*>(code + 1) != push.callback)
            {
                return false;
            }
        }

        if (memcmp(reinterpret_cast<const void*>(SkillIconFlagSite), SkillIconFlagCode, sizeof(SkillIconFlagCode)) != 0)
        {
            return false;
        }

        for (int i = 0; i < 4; i++)
        {
            g_helperMethods[i] = reinterpret_cast<WindowMethod>(vtable[i]);
        }

        BYTE flagJump[sizeof(SkillIconFlagCode)] = { 0xE9, 0, 0, 0, 0, 0x90, 0x90 };
        *reinterpret_cast<DWORD*>(flagJump + 1) = reinterpret_cast<DWORD>(&SkillIconFlagHook) - (SkillIconFlagSite + 5);
        if (!WriteCode(SkillIconFlagSite, flagJump, sizeof(flagJump)))
        {
            return false;
        }

        for (const DeferredPush& push : DeferredPushSites)
        {
            const DWORD hook = push.callback == SkillInfoCallback ? reinterpret_cast<DWORD>(&SkillInfoHook)
                                                                  : reinterpret_cast<DWORD>(&HelperDeferredHook);
            if (!WriteCode(push.site + 1, &hook, sizeof(hook)))
            {
                return false;
            }
        }

        const DWORD hooks[4] = { reinterpret_cast<DWORD>(&HelperRenderHook), reinterpret_cast<DWORD>(&HelperUpdateHook),
            reinterpret_cast<DWORD>(&HelperMouseHook), reinterpret_cast<DWORD>(&HelperKeyHook) };
        BYTE redirect[5] = { 0xE8 };
        *reinterpret_cast<DWORD*>(redirect + 1) = reinterpret_cast<DWORD>(&HelperSendHook) - (HelperSendCallSite + 5);
        return WriteCode(HelperWindowVtable, hooks, sizeof(hooks)) && WriteCode(HelperSendCallSite, redirect, sizeof(redirect));
    }

    // Cada cuadro: si la ventana del juego se cerro, vuelve la configuracion propia.
    void CheckGameHelper()
    {
        if (g_helperKind >= 0 && !IsWindowVisible(HelperWindow))
        {
            RestoreOwnHelper();
        }
    }

    // --- Mouse y teclado ---
    void Click(int id)
    {
        const Control* control = FindControl(id);
        if (control == nullptr || !control->enabled)
        {
            return;
        }

        char text[96];
        const char* kind = KindCommand[g_tab];
        if (id >= CtlMapRow)
        {
            ClickRelease(id);
        }
        else if (id >= CtlTab && id < CtlTab + KindCount)
        {
            g_tab = id - CtlTab;
            ReleaseTooltipItem();
            CloseRelease();
        }
        else if (id >= CtlEquip && id < CtlEquip + SlotCount)
        {
            sprintf_s(text, "/espectro quitar %s %d", kind, id - CtlEquip);
            QueueChat(text);
        }
        else if (id >= CtlMinus && id < CtlMinus + StatCount)
        {
            g_edit[g_tab][id - CtlMinus] -= PercentStep;
            g_editing[g_tab] = true;
        }
        else if (id >= CtlPlus && id < CtlPlus + StatCount)
        {
            g_edit[g_tab][id - CtlPlus] += PercentStep;
            g_editing[g_tab] = true;
        }
        else if (id == CtlSummon)
        {
            sprintf_s(text, "/espectro %s", kind);
            QueueChat(text);
        }
        else if (id == CtlReset)
        {
            sprintf_s(text, "/espectro reset %s", kind);
            QueueChat(text);
        }
        else if (id == CtlApply)
        {
            const int* edit = g_edit[g_tab];
            if (g_tab == LordKind)
            {
                sprintf_s(text, "/espectro puntos %s %d %d %d %d %d", kind, edit[0], edit[1], edit[2], edit[3], edit[4]);
            }
            else
            {
                sprintf_s(text, "/espectro puntos %s %d %d %d %d", kind, edit[0], edit[1], edit[2], edit[3]);
            }

            QueueChat(text);
            g_editing[g_tab] = false;
        }
        else if (id == CtlHelper)
        {
            CloseRelease();
            OpenGameHelper(g_tab);
        }
        else if (id == CtlRelease)
        {
            OpenRelease(g_tab);
        }
        else if (id == CtlTakeAll)
        {
            sprintf_s(text, "/espectro sacar %s todo", kind);
            QueueChat(text);
        }
        else if (id == CtlMoney)
        {
            sprintf_s(text, "/espectro zen %s", kind);
            QueueChat(text);
        }
        else if (id == CtlInfoClose || id == CtlInventoryClose || id == CtlInfoCloseTop || id == CtlInventoryCloseTop)
        {
            SetOpen(false);
        }
    }

    // Click sobre un item de la bolsa: el derecho se lo equipa al espectro (el izquierdo lo agarra, ver Held).
    void ClickBagItem(int index, bool right)
    {
        char text[64];
        sprintf_s(text, right ? "/espectro usar %s %d" : "/espectro sacar %s %d", KindCommand[g_tab], g_spectres[g_tab].bag[index].slot);
        QueueChat(text);
        ReleaseTooltipItem();
    }

    int __fastcall MouseHook(BYTE* manager, void* unused)
    {
        SendPendingChat();
        if (MouseOverStory())
        {
            // La historia esta arriba del panel.
            g_mouseOver = true;
            *reinterpret_cast<DWORD*>(manager + WindowManagerMouse) = 0;
            if (reinterpret_cast<KeyStateType>(IsReleaseFunction)(VK_LBUTTON))
            {
                const int button = HitStoryButton();
                if (button == StoryEnter)
                {
                    QueueChat("/espectro refugio");
                }

                if (button != StoryNone)
                {
                    g_storyOpen = false;
                }
            }

            return 1;
        }

        if (g_held.active && (!g_open || !g_spectres[g_held.kind].summoned))
        {
            CancelHeld();
        }

        // Con un item del espectro agarrado, el mouse es de estas ventanas en toda la pantalla (como con el item
        // agarrado del juego): el personaje no camina y las otras ventanas no reciben el click.
        g_mouseOver = g_held.active || MouseOverPanel();
        if (!g_mouseOver)
        {
            g_ignoreRelease = false;
            return g_nextMouse(manager, unused);
        }

        // El mouse es de estas ventanas: ninguna otra lo tiene.
        *reinterpret_cast<DWORD*>(manager + WindowManagerMouse) = 0;
        const bool press = IsLeftPressed();
        const bool left = reinterpret_cast<KeyStateType>(IsReleaseFunction)(VK_LBUTTON);
        const bool right = reinterpret_cast<KeyStateType>(IsReleaseFunction)(VK_RBUTTON);
        const DWORD picked = *reinterpret_cast<DWORD*>(PickedItemAddress);
        BuildControls();
        if (g_held.active)
        {
            if (right)
            {
                CancelHeld();
            }
            else if (press && g_held.clickMode)
            {
                DropSpectreItem();
                g_ignoreRelease = true;
            }
            else if (left)
            {
                // Soltar sobre el mismo item: se agarro con un click y se suelta con el proximo.
                const int bagItem = HitBagItem();
                const int equip = bagItem < 0 ? HitEquipSlot() : -1;
                const int under = bagItem >= 0 ? g_spectres[g_tab].bag[bagItem].slot : equip;
                if (under == g_held.slot && g_held.kind == g_tab)
                {
                    g_held.clickMode = true;
                }
                else
                {
                    DropSpectreItem();
                }
            }
        }
        else if (picked != 0)
        {
            if (left)
            {
                DropOwnItem(picked);
            }
        }
        else if (press && PickSpectreItem())
        {
            g_ignoreRelease = false;
        }
        else if (left && g_ignoreRelease)
        {
            g_ignoreRelease = false;
        }
        else if (right && HitBagItem() >= 0)
        {
            ClickBagItem(HitBagItem(), true);
        }
        else if (left)
        {
            const int id = HitControl();
            if (id < CtlEquip || id >= CtlEquip + SlotCount)
            {
                Click(id); // los casilleros de equipo se arrastran
            }
        }

        g_mouseOver = g_held.active || MouseOverPanel();
        return 1;
    }

    // Reemplaza a 0x00860910 (sistema de ventanas: +0 el administrador).
    char __fastcall MouseOnUiHook(BYTE** system, void* unused)
    {
        if (g_mouseOver)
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

    void __cdecl KeyTick(BYTE* keyStates)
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

        if (GetFocus() != *MainWindow)
        {
            return; // escribiendo en el chat (o el juego no tiene el foco)
        }

        if (keyStates['S'] == KeyPressed && IsDown(keyStates, VK_SHIFT))
        {
            g_suppressedKey = 'S';
            SetOpen(!g_open);
        }
        else if (g_storyOpen && keyStates[VK_ESCAPE] == KeyPressed)
        {
            g_suppressedKey = VK_ESCAPE;
            g_storyOpen = false;
        }
        else if (g_held.active && keyStates[VK_ESCAPE] == KeyPressed)
        {
            g_suppressedKey = VK_ESCAPE;
            CancelHeld();
        }
        else if (g_open && keyStates[VK_ESCAPE] == KeyPressed)
        {
            g_suppressedKey = VK_ESCAPE;
            SetOpen(false);
        }
        else
        {
            return;
        }

        keyStates[g_suppressedKey] = KeyUp;
    }

    // Click derecho sobre un item del inventario propio con la ventana abierta: se lo da al espectro de la pestana
    // (lo equipa si puede, si no lo guarda en su bolsa).
    bool RightClickHook(int inventorySlot)
    {
        if (!g_open)
        {
            return false;
        }

        if (!g_spectres[g_tab].summoned)
        {
            return true; // con la ventana abierta el click es para el espectro: no se equipa al personaje
        }

        char text[64];
        sprintf_s(text, "/espectro dar %s %d", KindCommand[g_tab], inventorySlot);
        QueueChat(text);
        return true;
    }

    // --- Dibujo ---
    float ToPixelsX(float x)
    {
        return (g_ox + x) * *WindowWidth / 640.0f;
    }

    // Proyeccion 2D del juego: pixeles con el origen abajo.
    float ToPixelsY(float y)
    {
        return *WindowHeight - (g_oy + y) * *WindowHeight / 480.0f;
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
        reinterpret_cast<RenderTextType>(RenderTextFunction)(RenderText, nullptr, static_cast<int>(g_ox + left),
            static_cast<int>(g_oy + top), text, static_cast<int>(width), 0, sort, nullptr);
    }

    // --- Imagenes del juego (en coordenadas absolutas de 640x480) ---
    void Image(int image, float x, float y, float width, float height)
    {
        reinterpret_cast<void(__cdecl*)(int, float, float, float, float)>(RenderImageFunction)(image, x, y, width, height);
    }

    // Tamano de una imagen cargada, o false si no esta.
    bool BitmapSize(int image, float& width, float& height)
    {
        const BYTE* bitmap = reinterpret_cast<const BYTE*(__thiscall*)(DWORD, int)>(GetBitmapFunction)(BitmapsObject, image);
        if (bitmap == nullptr)
        {
            return false;
        }

        width = *reinterpret_cast<const float*>(bitmap + 0x104);
        height = *reinterpret_cast<const float*>(bitmap + 0x108);
        return width > 0 && height > 0;
    }

    // Una parte de una imagen (en pixeles de la imagen), estirada al rectangulo.
    // Ancho del dibujo de un boton dentro de su textura, que el juego agranda a potencias de dos (newui_btn_empty
    // mide 108 en una textura de 128 y newui_btn_empty_very_small 54 en una de 64): con todo el ancho de la textura
    // el boton se dibujaba mas angosto que su rect, pegado a la izquierda.
    float SourceWidth(int image, float textureWidth)
    {
        switch (image)
        {
        case ImageButton:
            return 108.0f;
        case ImageButtonVerySmall:
            return 54.0f;
        default:
            return textureWidth;
        }
    }

    bool ImagePart(int image, const Rect& rect, float sourceTop, float sourceHeight)
    {
        float width;
        float height;
        if (!BitmapSize(image, width, height))
        {
            return false;
        }

        const float sourceWidth = SourceWidth(image, width);
        reinterpret_cast<void(__cdecl*)(int, float, float, float, float, float, float, float, float, int, int, float)>(
            RenderBitmapFunction)(image, rect.left, rect.top, rect.width, rect.height, 0.5f / width,
            (sourceTop + 0.5f) / height, (sourceWidth - 1.0f) / width, (sourceHeight - 1.0f) / height, 1, 1, 0.0f);
        return true;
    }

    void ColorRect(const Rect& rect, float r, float g, float b, float a)
    {
        glColor4f(r, g, b, a);
        reinterpret_cast<void(__cdecl*)(float, float, float, float, float, float)>(RenderColorFunction)(
            rect.left, rect.top, rect.width, rect.height, 0.0f, 0.0f);
        reinterpret_cast<void(__cdecl*)()>(EndRenderColorFunction)();
        glColor4f(1.0f, 1.0f, 1.0f, 1.0f);
    }

    // El marco de una ventana como el inventario (0x00836D70).
    void DrawFrame(const Rect& window, bool inventory)
    {
        Image(ImageWindowBack, window.left, window.top, FrameWidth, FrameHeight);
        Image(inventory ? ImageWindowTop : ImageWindowTopOther, window.left, window.top, FrameWidth, 64);
        Image(ImageWindowLeft, window.left, window.top + 64, 21, 320);
        Image(ImageWindowRight, window.left + FrameWidth - 21, window.top + 64, 21, 320);
        Image(ImageWindowBottom, window.left, window.top + 384, FrameWidth, 45);
    }

    // La grilla de 8x8 como la del inventario (CNewUIInventoryCtrl, 0x007DB0E0): el marco, las celdas y el tono de las
    // ocupadas.
    void DrawGrid(const Rect& window)
    {
        const Spectre& spectre = g_spectres[g_tab];
        const float x = window.left + GridLeft;
        const float y = window.top + GridTop;
        const float width = GridColumns * CellSize;
        const float height = GridRows * CellSize;
        bool used[BagCells] = {};
        for (int i = 0; spectre.summoned && i < spectre.bagCount; i++)
        {
            const BagItem& item = spectre.bag[i];
            const int column = (item.slot - SlotCount) % GridColumns;
            const int row = (item.slot - SlotCount) / GridColumns;
            for (int r = row; r < row + item.height && r < GridRows; r++)
            {
                for (int c = column; c < column + item.width && c < GridColumns; c++)
                {
                    used[r * GridColumns + c] = true;
                }
            }
        }

        for (int row = 0; row < GridRows; row++)
        {
            for (int column = 0; column < GridColumns; column++)
            {
                const float cellX = x + column * CellSize;
                const float cellY = y + row * CellSize;
                if (used[row * GridColumns + column])
                {
                    ColorRect({ cellX, cellY, CellSize, CellSize }, 0.3f, 0.5f, 0.5f, 0.6f);
                }

                Image(ImageCell, cellX, cellY, 21, 21);
            }
        }

        Image(ImageTableTopLeft, x - 4, y - 3, 14, 14);
        Image(ImageTableTopRight, x - 9 + width, y - 3, 14, 14);
        Image(ImageTableBottomLeft, x - 4, y - 8 + height, 14, 14);
        Image(ImageTableBottomRight, x - 9 + width, y - 8 + height, 14, 14);
        for (float i = x + 10; i < x - 9 + width; i++)
        {
            Image(ImageTableTop, i, y - 3, 1, 14);
            Image(ImageTableBottom, i, y - 8 + height, 1, 14);
        }

        for (float i = y + 11; i < y - 8 + height; i++)
        {
            Image(ImageTableLeft, x - 4, i, 14, 1);
            Image(ImageTableRight, x - 9 + width, i, 14, 1);
        }
    }

    // Estado de un boton: 0 normal, 1 con el mouse, 2 apretado.
    int ButtonState(const Control& control, int hover)
    {
        if (!control.enabled || control.id != hover)
        {
            return 0;
        }

        return (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0 ? 2 : 1;
    }

    void DrawControlImages(const Control& control, int hover)
    {
        const int state = ButtonState(control, hover);
        switch (control.kind)
        {
        case KindButton:
        case KindTabButton:
        {
            const int image = control.kind == KindTabButton ? ImageButtonVerySmall
                : control.rect.width >= 100 ? ImageButton : ImageButtonSmall;
            const float stateHeight = image == ImageButtonVerySmall ? 23.0f : 29.0f;
            const int shown = control.kind == KindTabButton && control.checked ? 2 : state;
            if (!ImagePart(image, control.rect, shown * stateHeight, stateHeight))
            {
                ColorRect(control.rect, 0.2f, 0.15f, 0.1f, 0.9f);
            }

            if (!control.enabled)
            {
                ColorRect(control.rect, 0.0f, 0.0f, 0.0f, 0.45f);
            }

            break;
        }
        case KindSmallButton:
            if (!ImagePart(ImageButtonVerySmall, control.rect, state * 23.0f, 23.0f))
            {
                ColorRect(control.rect, 0.2f, 0.15f, 0.1f, 0.9f);
            }

            if (!control.enabled)
            {
                ColorRect(control.rect, 0.0f, 0.0f, 0.0f, 0.45f);
            }

            break;
        case KindExit:
            ImagePart(ImageExit, control.rect, state == 2 ? 29.0f : 0.0f, 29.0f);
            break;
        case KindCheck:
            if (!ImagePart(ImageCheck, control.rect, control.checked ? 15.0f : 0.0f, 15.0f))
            {
                ColorRect(control.rect, 0.15f, 0.15f, 0.15f, 0.9f);
                if (control.checked)
                {
                    ColorRect({ control.rect.left + 3, control.rect.top + 3, 9, 9 }, 1.0f, 0.8f, 0.1f, 1.0f);
                }
            }

            if (!control.enabled)
            {
                ColorRect(control.rect, 0.0f, 0.0f, 0.0f, 0.5f);
            }

            break;
        case KindArea:
            break;
        }
    }

    void DrawInventoryImages(const Rect& window, int hover)
    {
        const Spectre& spectre = g_spectres[g_tab];
        DrawFrame(window, true);
        for (int slot = 0; slot < SlotCount; slot++)
        {
            const Rect& rect = SlotRect[slot];
            Image(SlotImage[slot], window.left + rect.left, window.top + rect.top, rect.width, rect.height);
        }

        DrawGrid(window);
        Image(ImageMoney, window.left + MoneyLeft, window.top + MoneyTop, MoneyWidth, MoneyHeight);

        // El item bajo el mouse, resaltado como en el inventario.
        if (hover >= CtlEquip && hover < CtlEquip + SlotCount && spectre.items[hover - CtlEquip].present)
        {
            const Rect& rect = SlotRect[hover - CtlEquip];
            ColorRect({ window.left + rect.left + 1, window.top + rect.top, rect.width - 4, rect.height - 4 }, 0.9f, 0.1f, 0.1f, 0.4f);
        }

        const int bagItem = HitBagItem();
        if (bagItem >= 0)
        {
            ColorRect(BagItemRect(spectre.bag[bagItem]), 0.9f, 0.1f, 0.1f, 0.4f);
        }
    }

    unsigned int g_iconTexture = 0;
    bool g_iconTried = false;

    // Los iconos de clase de las pestanas, los mismos de las solapas de los mercaderes de tokens: dorado claro la
    // abierta, dorado con el mouse encima, apagado las demas y gris las bloqueadas.
    void DrawTabIcons(int hover)
    {
        if (!g_iconTried)
        {
            g_iconTried = true;
            g_iconTexture = PeroniaUi::CreateMaskTexture(TokenShopIcons, TokenShopIconSize * TokenShopIconCount, TokenShopIconSize);
        }

        PeroniaUi::BeginShapes();
        for (int i = 0; i < g_controlCount; i++)
        {
            const Control& control = g_controls[i];
            if (control.kind != KindTabButton)
            {
                continue;
            }

            const int tab = control.id - CtlTab;
            const float push = ButtonState(control, hover) == 2 ? 1.0f : 0.0f;
            const float iconHeight = control.rect.height - 6.0f;
            const float iconWidth = PeroniaUi::SquareWidth(iconHeight);
            const PeroniaUi::Rect icon = { control.rect.left + (control.rect.width - iconWidth) / 2 + push,
                control.rect.top + (control.rect.height - iconHeight) / 2 + push, iconWidth, iconHeight };
            const PeroniaUi::Rect shadow = { icon.left + 1.0f, icon.top + 1.0f, icon.width, icon.height };
            const float u0 = static_cast<float>(KindIcon[tab]) / TokenShopIconCount;
            const float u1 = static_cast<float>(KindIcon[tab] + 1) / TokenShopIconCount;
            PeroniaUi::MaskIcon(g_iconTexture, shadow, u0, u1, 0.10f, 0.06f, 0.0f, 0.85f);
            if (control.checked)
            {
                PeroniaUi::MaskIcon(g_iconTexture, icon, u0, u1, 1.0f, 0.93f, 0.59f, 1.0f);
            }
            else if (control.id == hover)
            {
                PeroniaUi::MaskIcon(g_iconTexture, icon, u0, u1, 1.0f, 0.82f, 0.24f, 1.0f);
            }
            else if (IsLocked(tab))
            {
                PeroniaUi::MaskIcon(g_iconTexture, icon, u0, u1, 0.45f, 0.43f, 0.40f, 1.0f);
            }
            else
            {
                PeroniaUi::MaskIcon(g_iconTexture, icon, u0, u1, 0.62f, 0.52f, 0.26f, 1.0f);
            }
        }

        PeroniaUi::EndShapes();
    }

    void DrawImages(int hover)
    {
        reinterpret_cast<void(__cdecl*)(bool)>(EnableAlphaBlendFunction)(true);
        glColor4f(1.0f, 1.0f, 1.0f, 1.0f);
        DrawFrame(InfoWindow(), false);
        if (InventoryShown())
        {
            DrawInventoryImages(InventoryWindow(), hover);
        }

        DrawReleaseBack(hover);

        for (int i = 0; i < g_controlCount; i++)
        {
            DrawControlImages(g_controls[i], hover);
        }

        glColor4f(1.0f, 1.0f, 1.0f, 1.0f);
        reinterpret_cast<void(__cdecl*)()>(DisableAlphaBlendFunction)();
        DrawTabIcons(hover);
    }

    // Los items, en 3D, como el item agarrado con el mouse (0x004D5C60).
    void DrawItems()
    {
        const Spectre& spectre = g_spectres[g_tab];
        if (!spectre.summoned || !InventoryShown())
        {
            return;
        }

        GLfloat modelView[16];
        glGetFloatv(GL_MODELVIEW_MATRIX, modelView);
        glMatrixMode(GL_PROJECTION);
        glPushMatrix();
        glLoadIdentity();
        reinterpret_cast<void(__cdecl*)(int, int, int, int)>(ViewportFunction)(0, 0, *WindowWidth, *WindowHeight);
        reinterpret_cast<void(__cdecl*)(float, float, float, float)>(PerspectiveFunction)(
            1.0f, static_cast<float>(*WindowWidth) / static_cast<float>(*WindowHeight), *NearPlane, *FarPlane);
        glMatrixMode(GL_MODELVIEW);
        glPushMatrix();
        glLoadIdentity();
        reinterpret_cast<void(__cdecl*)(float*)>(CameraRotationFunction)(CameraAngles);
        reinterpret_cast<void(__cdecl*)()>(EnableDepthTestFunction)();
        reinterpret_cast<void(__cdecl*)()>(EnableDepthMaskFunction)();
        glClear(GL_DEPTH_BUFFER_BIT);
        const Rect window = InventoryWindow();
        for (int slot = 0; slot < SlotCount; slot++)
        {
            const Item& item = spectre.items[slot];
            if (!item.present || (g_held.active && g_held.kind == g_tab && g_held.slot == slot))
            {
                continue;
            }

            // Como el inventario (0x00835280): un pixel a la derecha y 4 mas chico.
            const Rect& rect = SlotRect[slot];
            reinterpret_cast<RenderItem3DType>(RenderItem3DFunction)(window.left + rect.left + 1, window.top + rect.top,
                rect.width - 4, rect.height - 4, item.type, item.data[1], item.data[3] & 0x3F, item.data[4], false);
        }

        for (int i = 0; i < spectre.bagCount; i++)
        {
            const BagItem& item = spectre.bag[i];
            if (g_held.active && g_held.kind == g_tab && g_held.slot == item.slot)
            {
                continue;
            }

            const Rect rect = BagItemRect(item);
            reinterpret_cast<RenderItem3DType>(RenderItem3DFunction)(rect.left, rect.top, rect.width, rect.height,
                item.type, item.data[1], item.data[3] & 0x3F, item.data[4], false);
        }

        // El item agarrado sigue al mouse, centrado, como el del juego.
        if (g_held.active)
        {
            const float width = g_held.width * CellSize;
            const float height = g_held.height * CellSize;
            reinterpret_cast<RenderItem3DType>(RenderItem3DFunction)(MouseXf() - width / 2, MouseYf() - height / 2,
                width, height, g_held.type, g_held.data[1], g_held.data[3] & 0x3F, g_held.data[4], true);
        }

        // El item agarrado del inventario propio: el juego lo dibuja antes, debajo de estas ventanas.
        const BYTE* picked = *reinterpret_cast<BYTE**>(PickedItemAddress);
        const BYTE* pickedItem = picked != nullptr ? *reinterpret_cast<BYTE* const*>(picked + PickedItem) : nullptr;
        if (pickedItem != nullptr && MouseOverPanel())
        {
            const int type = *reinterpret_cast<const short*>(pickedItem); // ITEM: +0 el tipo
            int columns;
            int rows;
            ItemSize(type, columns, rows);
            const float width = columns * CellSize;
            const float height = rows * CellSize;
            reinterpret_cast<RenderItem3DType>(RenderItem3DFunction)(MouseXf() - width / 2, MouseYf() - height / 2,
                width, height, type, 0, 0, 0, true);
        }

        glMatrixMode(GL_PROJECTION);
        glPopMatrix();
        glMatrixMode(GL_MODELVIEW);
        glPopMatrix();
        reinterpret_cast<void(__cdecl*)()>(CameraMatrixFunction)();
        glLoadMatrixf(modelView);
        reinterpret_cast<void(__cdecl*)()>(DisableDepthTestFunction)();
    }

    void FormatMoney(int money, char* text, size_t size)
    {
        char digits[16];
        sprintf_s(digits, "%d", money);
        const int length = static_cast<int>(strlen(digits));
        size_t out = 0;
        for (int i = 0; i < length && out + 2 < size; i++)
        {
            if (i > 0 && (length - i) % 3 == 0)
            {
                text[out++] = ',';
            }

            text[out++] = digits[i];
        }

        text[out] = 0;
    }

    // El color del zen, como el inventario (0x005C1130).
    DWORD MoneyColor(int money)
    {
        return money >= 10000000 ? Color(255, 0, 0)
            : money >= 1000000 ? Color(255, 150, 0)
            : money >= 100000 ? Color(0, 201, 24)
            : Color(255, 220, 150);
    }

    void DrawControlText(const Control& control, int hover)
    {
        if (control.text == nullptr)
        {
            return;
        }

        const DWORD color = !control.enabled ? Color(120, 110, 100)
            : control.kind == KindTabButton && control.checked ? Color(255, 204, 26)
            : control.id == hover ? Color(255, 255, 255)
            : Color(220, 220, 220);
        if (control.kind == KindCheck)
        {
            Text(control.text, control.rect.left + control.rect.width + 4, control.rect.top + 2, 120, SortLeft, color, false);
            return;
        }

        const float top = control.rect.top + (control.rect.height - 12.0f) / 2.0f + (ButtonState(control, hover) == 2 ? 1.0f : 0.0f);
        Text(control.text, control.rect.left, top, control.rect.width, SortCenter, color, control.kind == KindTabButton && control.checked);
    }

    void DrawInfoTexts(const Rect& window)
    {
        const Spectre& spectre = g_spectres[g_tab];
        const DWORD gold = Color(255, 204, 26);
        const DWORD white = Color(230, 230, 230);
        const DWORD gray = Color(150, 140, 130);
        char text[96];
        g_ox = window.left;
        g_oy = window.top;
        Text("Espectros", 0, 12, FrameWidth, SortCenter, white, true);
        constexpr float InfoTop = 90.0f;
        if (!g_received)
        {
            Text("Esperando al servidor...", 0, InfoTop, FrameWidth, SortCenter, gray, false);
        }
        else if (IsLocked(g_tab))
        {
            sprintf_s(text, "%s: bloqueado", KindName[g_tab]);
            Text(text, 0, InfoTop, FrameWidth, SortCenter, gray, true);
            Text("Vencelo en el refugio", 0, InfoTop + 14, FrameWidth, SortCenter, gray, false);
            Text("(Guardian en Lorencia)", 0, InfoTop + 26, FrameWidth, SortCenter, gray, false);
        }
        else if (spectre.summoned)
        {
            Text(spectre.name, 0, InfoTop, FrameWidth, SortCenter, gold, true);
            sprintf_s(text, "Nivel %d  Resets %d  E%d", spectre.level, spectre.resets, spectre.victories - 1);
            Text(text, 0, InfoTop + 14, FrameWidth, SortCenter, white, false);
            if ((spectre.release & ReleaseActive) != 0)
            {
                sprintf_s(text, "Liberado en %s", ReleasedMapName(g_tab));
                Text(text, 0, InfoTop + 26, FrameWidth, SortCenter, Color(200, 140, 255), false);
            }
        }
        else
        {
            sprintf_s(text, "%s: no invocado", KindName[g_tab]);
            Text(text, 0, InfoTop, FrameWidth, SortCenter, gray, true);
            sprintf_s(text, "Evolucion %d de %d", spectre.victories - 1, EvolutionCount);
            Text(text, 0, InfoTop + 14, FrameWidth, SortCenter, gray, false);
        }

        if (!spectre.summoned)
        {
            return;
        }

        for (int stat = 0; stat < StatsOf(g_tab); stat++)
        {
            const float top = 162.0f + stat * 20.0f;
            sprintf_s(text, "%s %d", StatName[stat], spectre.stats[stat]);
            Text(text, 24, top + 2, 80, SortLeft, white, false);
            sprintf_s(text, "%d%%", g_edit[g_tab][stat]);
            Text(text, 120, top + 2, 30, SortCenter, g_edit[g_tab][stat] != spectre.percentages[stat] ? gold : white, false);
        }

        const int total = EditTotal(g_tab);
        sprintf_s(text, "Total %d%%", total);
        Text(text, 24, 270, 70, SortLeft, total == 100 ? white : Color(255, 90, 90), false);
        if (spectre.points > 0)
        {
            sprintf_s(text, "Puntos: %d", spectre.points);
            Text(text, 24, 296, 75, SortLeft, gray, false);
        }

        Text("Click derecho en tu inventario:", 0, 358, FrameWidth, SortCenter, gray, false);
        Text("le das el item a tu espectro", 0, 370, FrameWidth, SortCenter, gray, false);
    }

    void DrawInventoryTexts(const Rect& window)
    {
        const Spectre& spectre = g_spectres[g_tab];
        char text[64];
        g_ox = window.left;
        g_oy = window.top;
        sprintf_s(text, "Inventario de %s", spectre.summoned ? spectre.name : KindName[g_tab]);
        Text(text, 0, 12, FrameWidth, SortCenter, Color(255, 255, 255), true);
        if (!spectre.summoned)
        {
            Text("Invoca al espectro para verlo", 0, GridTop + 74, FrameWidth, SortCenter, Color(200, 190, 180), false);
            return;
        }

        FormatMoney(spectre.money, text, sizeof(text));
        Text(text, MoneyTextLeft, MoneyTextTop, 0, SortLeft, MoneyColor(spectre.money), true);
    }

    // El nombre de la clase arriba de la pestana bajo el mouse: las pestanas ya no tienen texto.
    void DrawTabName(int hover)
    {
        if (hover < CtlTab || hover >= CtlTab + KindCount)
        {
            return;
        }

        for (int i = 0; i < g_controlCount; i++)
        {
            const Control& control = g_controls[i];
            if (control.id != hover)
            {
                continue;
            }

            const Rect name = { control.rect.left + control.rect.width / 2 - 36, control.rect.top - 15, 72, 14 };
            ColorRect(name, 0.0f, 0.0f, 0.0f, 0.8f);
            Text(KindName[hover - CtlTab], name.left, name.top + 1, name.width, SortCenter, Color(255, 238, 150), false);
            return;
        }
    }

    void DrawTexts(int hover)
    {
        BYTE* const renderer = *reinterpret_cast<BYTE**>(RenderText + 4);
        if (renderer == nullptr)
        {
            return;
        }

        reinterpret_cast<void(__cdecl*)(bool)>(EnableAlphaBlendFunction)(true);
        glColor4f(1.0f, 1.0f, 1.0f, 1.0f);
        const DWORD savedText = *reinterpret_cast<DWORD*>(renderer + 0x10);
        const DWORD savedBackground = *reinterpret_cast<DWORD*>(renderer + 0x14);
        DrawInfoTexts(InfoWindow());
        if (InventoryShown())
        {
            DrawInventoryTexts(InventoryWindow());
        }

        g_ox = 0;
        g_oy = 0;
        for (int i = 0; i < g_controlCount; i++)
        {
            DrawControlText(g_controls[i], hover);
        }

        DrawTabName(hover);
        DrawReleaseTexts(hover);

        *reinterpret_cast<DWORD*>(renderer + 0x10) = savedText;
        *reinterpret_cast<DWORD*>(renderer + 0x14) = savedBackground;
        reinterpret_cast<SetFontType>(SetFontFunction)(RenderText, nullptr, *NormalFont);
        reinterpret_cast<void(__cdecl*)()>(DisableAlphaBlendFunction)();
    }

    // --- Descripcion del item bajo el mouse, la del juego ---
    DWORD ItemManager()
    {
        return (*reinterpret_cast<DWORD*>(UiSystemReady) & 1) != 0 ? *reinterpret_cast<DWORD*>(UiSystem + 0x24) : 0;
    }

    void ReleaseTooltipItem()
    {
        if (g_tooltipItem != nullptr)
        {
            const DWORD manager = ItemManager();
            if (manager != 0)
            {
                reinterpret_cast<void(__thiscall*)(DWORD, BYTE*)>(DeleteItemFunction)(manager, g_tooltipItem);
            }

            g_tooltipItem = nullptr;
        }
    }

    void DrawTooltip(const BYTE* data, const Rect& rect)
    {
        const DWORD manager = ItemManager();
        const DWORD tooltip = manager != 0 ? *reinterpret_cast<DWORD*>(UiSystem + 0x134) : 0;
        if (tooltip == 0)
        {
            return;
        }

        if (g_tooltipItem == nullptr || memcmp(g_tooltipData, data, ItemDataLength) != 0)
        {
            ReleaseTooltipItem();
            g_tooltipItem = reinterpret_cast<BYTE*(__thiscall*)(DWORD, const BYTE*)>(CreateItemFunction)(manager, data);
            memcpy(g_tooltipData, data, ItemDataLength);
        }

        if (g_tooltipItem != nullptr)
        {
            reinterpret_cast<void(__thiscall*)(DWORD, int, int, BYTE*, int, int, int)>(ItemTooltipFunction)(tooltip,
                static_cast<int>(rect.left + rect.width / 2), static_cast<int>(rect.top + rect.height / 2), g_tooltipItem, 0, 0, 0);
        }
    }

    void DrawHoveredTooltip(int hover)
    {
        if (!InventoryShown() || g_held.active || *reinterpret_cast<DWORD*>(PickedItemAddress) != 0)
        {
            ReleaseTooltipItem();
            return;
        }

        const Spectre& spectre = g_spectres[g_tab];
        const Rect window = InventoryWindow();
        if (hover >= CtlEquip && hover < CtlEquip + SlotCount && spectre.summoned && spectre.items[hover - CtlEquip].present)
        {
            const Rect& slot = SlotRect[hover - CtlEquip];
            DrawTooltip(spectre.items[hover - CtlEquip].data, { window.left + slot.left, window.top + slot.top, slot.width, slot.height });
            return;
        }

        const int bagItem = HitBagItem();
        if (bagItem >= 0)
        {
            DrawTooltip(spectre.bag[bagItem].data, BagItemRect(spectre.bag[bagItem]));
            return;
        }

        ReleaseTooltipItem();
    }

    void DrawStoryShapes(int hover)
    {
        glPushAttrib(GL_ENABLE_BIT | GL_CURRENT_BIT | GL_COLOR_BUFFER_BIT | GL_LINE_BIT);
        glDisable(GL_TEXTURE_2D);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_ALPHA_TEST);
        glDisable(GL_CULL_FACE);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        glLineWidth(1.0f);
        const Rect window = { 0, 0, StoryWidth, StoryHeight() };
        Fill(window, 0.02f, 0.0f, 0.05f, 0.92f);
        Outline(window, 0.55f, 0.35f, 0.8f, 0.9f);
        for (int button : { StoryEnter, StoryClose })
        {
            const Rect rect = StoryButtonRect(button);
            Fill(rect, button == hover ? 0.4f : 0.12f, button == hover ? 0.25f : 0.08f, button == hover ? 0.55f : 0.18f, 0.95f);
            Outline(rect, 0.55f, 0.35f, 0.8f, 0.9f);
        }

        glPopAttrib();
    }

    void DrawStoryTexts(int hover)
    {
        BYTE* const renderer = *reinterpret_cast<BYTE**>(RenderText + 4);
        if (renderer == nullptr)
        {
            return;
        }

        reinterpret_cast<void(__cdecl*)(bool)>(EnableAlphaBlendFunction)(true);
        glColor4f(1.0f, 1.0f, 1.0f, 1.0f);
        const DWORD savedText = *reinterpret_cast<DWORD*>(renderer + 0x10);
        const DWORD savedBackground = *reinterpret_cast<DWORD*>(renderer + 0x14);
        Text("Guardian de los espectros", 0, 8, StoryWidth, SortCenter, Color(200, 160, 255), true);
        float top = 30.0f;
        for (const std::string& line : g_story)
        {
            // Una linea vacia separa los parrafos; el texto vacio dibuja basura del cliente.
            if (!line.empty())
            {
                Text(line.c_str(), 12, top, StoryWidth - 24, SortLeft, Color(225, 220, 235), false);
            }

            top += StoryLineHeight;
        }

        for (int button : { StoryEnter, StoryClose })
        {
            const Rect rect = StoryButtonRect(button);
            Text(button == StoryEnter ? "Entrar" : "Cerrar", rect.left, rect.top + 2, rect.width, SortCenter,
                button == hover ? Color(255, 240, 255) : Color(220, 200, 240), false);
        }

        *reinterpret_cast<DWORD*>(renderer + 0x10) = savedText;
        *reinterpret_cast<DWORD*>(renderer + 0x14) = savedBackground;
        reinterpret_cast<SetFontType>(SetFontFunction)(RenderText, nullptr, *NormalFont);
        reinterpret_cast<void(__cdecl*)()>(DisableAlphaBlendFunction)();
    }

    // Sin objetos con destructor: puede usar __try.
    void DrawStory()
    {
        __try
        {
            const int hover = HitStoryButton();
            g_ox = StoryLeft;
            g_oy = StoryTop;
            DrawStoryShapes(hover);
            DrawStoryTexts(hover);
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
        }
    }

    // Sin objetos con destructor: puede usar __try.
    void DrawPanel()
    {
        __try
        {
            BuildControls();
            const int hover = HitControl();
            DrawImages(hover);
            DrawItems();
            DrawTexts(hover);
            DrawHoveredTooltip(hover);
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
        }
    }

    void RestoreAlphaSafely()
    {
        __try
        {
            RestoreAlpha();
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
            g_savedAlphaCount = 0;
        }
    }

    void CheckGameHelperSafely()
    {
        __try
        {
            CheckGameHelper();
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
            g_helperKind = -1;
        }
    }

    void __cdecl DrawHook()
    {
        RestoreAlphaSafely();
        CheckGameHelperSafely();
        if (g_open)
        {
            DrawPanel();
        }

        if (g_storyOpen)
        {
            DrawStory();
        }

        g_nextDraw();
    }

    // Destino de un CALL rel32, o 0 si no es un CALL.
    DWORD CallTarget(DWORD callSite)
    {
        const BYTE* code = reinterpret_cast<const BYTE*>(callSite);
        return code[0] == 0xE8 ? callSite + 5 + *reinterpret_cast<const DWORD*>(code + 1) : 0;
    }

    // Destino de un JMP rel32, o 0 si no es un JMP.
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

#include "liberacion.inl"

    float ReadFloat(const char* iniPath, const char* key, float fallback)
    {
        char text[32];
        GetPrivateProfileStringA("Espectros", key, "", text, sizeof(text), iniPath);
        return text[0] != '\0' ? static_cast<float>(atof(text)) : fallback;
    }
}

// Para las otras DLL (resetbutton.dll): si alguna ventana de espectros abierta tapa el rectangulo (640x480). El boton
// RESET queda debajo de "Sacar todo" y se escondia el click: con la ventana encima, el boton no se dibuja ni toma el mouse.
extern "C" __declspec(dllexport) bool __cdecl EspectrosCovers(float left, float top, float width, float height)
{
    const Rect rect = { left, top, width, height };
    auto overlaps = [&](const Rect& window)
    {
        return rect.left < window.left + window.width && window.left < rect.left + rect.width
            && rect.top < window.top + window.height && window.top < rect.top + rect.height;
    };

    if (g_storyOpen && overlaps({ StoryLeft, StoryTop, StoryWidth, StoryHeight() }))
    {
        return true;
    }

    if (!g_open)
    {
        return false;
    }

    return overlaps(InfoWindow()) || (InventoryShown() && overlaps(InventoryWindow())) || (g_releaseOpen && overlaps(ReleaseWindow()));
}

extern "C" __declspec(dllexport) bool StartEspectros(const EspectrosHost* host)
{
    if (host == nullptr || host->version != EspectrosHostVersion)
    {
        return false;
    }

    g_log = host->log;
    PeroniaUi::Initialize(host->iniPath, host->log);
    g_alpha = ReadFloat(host->iniPath, "Alpha", g_alpha);
    g_infoLeft = ReadFloat(host->iniPath, "InfoLeft", g_infoLeft);
    g_inventoryLeft = ReadFloat(host->iniPath, "InventoryLeft", g_inventoryLeft);
    g_windowTop = ReadFloat(host->iniPath, "WindowTop", g_windowTop);
    g_releaseMapFlip = GetPrivateProfileIntA("Espectros", "ReleaseMapFlip", 0, host->iniPath) != 0;

    // El reparto de paquetes, el dibujo y el mouse pueden estar redirigidos por otras DLL: se encadena a lo que haya.
    const DWORD dispatch = CallTarget(DispatchCallSite);
    const DWORD draw = CallTarget(DrawCallSite);
    const DWORD mouse = CallTarget(MouseCallSite);
    const DWORD mouseOnUi = JumpTarget(MouseOnUiFunction);
    if (dispatch == 0 || draw == 0 || mouse == 0
        || (mouseOnUi == 0
            && memcmp(reinterpret_cast<const void*>(MouseOnUiFunction), MouseOnUiPrologue, sizeof(MouseOnUiPrologue)) != 0))
    {
        g_log("Espectros: el juego no coincide; desactivado.");
        return false;
    }

    g_nextDispatch = reinterpret_cast<DispatchType>(dispatch);
    g_nextDraw = reinterpret_cast<DrawType>(draw);
    g_nextMouse = reinterpret_cast<MouseType>(mouse);
    g_nextMouseOnUi = reinterpret_cast<MouseOnUiType>(mouseOnUi);
    BYTE jump[5] = { 0xE9 };
    *reinterpret_cast<DWORD*>(jump + 1) = reinterpret_cast<DWORD>(&MouseOnUiHook) - (MouseOnUiFunction + 5);
    if (!WriteCode(MouseOnUiFunction, jump, sizeof(jump)) || !RedirectCall(MouseCallSite, &MouseHook)
        || !RedirectCall(DrawCallSite, &DrawHook) || !RedirectCall(DispatchCallSite, &PacketHook))
    {
        g_log("Espectros: no se pudo instalar.");
        return false;
    }

    g_gameHelperReady = InstallGameHelper();
    if (!g_gameHelperReady)
    {
        g_log("Espectros: la ventana del MU Helper no coincide; el boton Helper no hace nada.");
    }

    host->setBeforeRender(&BeforeRender);
    host->setRightClickFilter(&RightClickHook);
    host->setKeyTick(&KeyTick);
    g_log("Espectros listos (Shift+S, alfa %.2f).", g_alpha);
    return true;
}

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        DisableThreadLibraryCalls(module);
    }

    return TRUE;
}
