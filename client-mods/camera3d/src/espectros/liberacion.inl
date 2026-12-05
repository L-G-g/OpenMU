// liberacion.inl - La liberacion de espectros en espectros.dll (se incluye dentro del espacio de nombres de espectros.cpp).
//
// Un espectro con 300 resets (opcion "Resets to release a spectre" del plugin Spectres) se puede liberar: deja la party,
// va a un spot de un mapa de caza y caza ahi solo con su helper (skills, que junta). Lo que mata le da la experiencia a el
// y lo que tira va a su bolsa. El boton Invocar (que dice Traer) lo trae de vuelta.
//
// En la ventana del espectro, el boton Liberar (o Mover, si ya esta liberado) abre a la derecha, en el lugar del
// inventario del espectro, una ventana con la lista de mapas a los que puede ir y el mapa elegido con sus spots (como el
// mapa del TAB: un punto por spot, violeta los hotspots). Con el mouse sobre un spot se ve su monstruo; un click lo elige
// y Enviar manda al espectro.
//
// Paquetes:
//   - Pide los mapas con /espectro mapas <clase>. Llega C2 [largo] FD 08 [clase] [liberado] [mapa] [x] [y]
//     [nombre del mapa, 20] [con mapas] [cantidad] y por mapa [numero] [nombre, 20]. Sin mapas llega tambien al liberar
//     o traer al espectro y al abrir la ventana: dice donde esta.
//   - Pide los spots con /espectro spots <mapa>. Llega C2 [largo] FD 09 [mapa] [cantidad] y por spot [x] [y] [hotspot]
//     [monstruo, 20].
//   - Enviar manda /espectro liberar <clase> <mapa> <x> <y>.
//
// La imagen del mapa es la del mapa del TAB del juego, Data\World<mapa + 1>\mini_map.OZT (4 bytes y un TGA de
// 1024x1024): se lee con esta DLL, porque el juego solo carga la del mapa en el que esta el personaje. Como en el mapa
// del TAB, la x de la baldosa va hacia abajo y la y hacia la derecha. Los mapas sin esa imagen se ven oscuros, con sus
// spots. [Espectros] ReleaseMapFlip=1 da vuelta la imagen si se viera al reves.

constexpr int ReleaseNameLength = 20;
constexpr int ReleaseHeaderLength = 5 + 5 + ReleaseNameLength + 2; // C2, largo, FD, 08, clase... cantidad
constexpr int ReleaseMapLength = 1 + ReleaseNameLength;
constexpr int SpotsHeaderLength = 7;
constexpr int SpotLength = 3 + ReleaseNameLength;
constexpr int MaxReleaseMaps = 64;
constexpr int MaxSpots = 255;
constexpr int MapRows = 19;
constexpr float ReleaseWidth = 372.0f, ReleaseHeight = 336.0f;
constexpr float ListLeft = 8.0f, ListTop = 30.0f, ListWidth = 104.0f, RowHeight = 13.0f;
constexpr float MapLeft = 120.0f, MapTop = 30.0f, MapSide = 244.0f;
constexpr float SpotRadius = 3.0f, SpotPickDistance = 9.0f;

struct ReleaseMapEntry
{
    int number;
    char name[ReleaseNameLength + 1];
};

struct ReleaseSpotEntry
{
    int x;
    int y;
    bool hot;
    char name[ReleaseNameLength + 1];
};

struct ReleaseState
{
    bool released;
    int map;
    int x;
    int y;
    char mapName[ReleaseNameLength + 1];
};

ReleaseState g_releaseState[KindCount] = {};
int g_releaseKind = 0;
bool g_releaseMapsReceived = false;
ReleaseMapEntry g_releaseMaps[MaxReleaseMaps] = {};
int g_releaseMapCount = 0;
int g_releaseScroll = 0;
int g_releaseMap = -1;          // mapa elegido (numero) o -1
ReleaseSpotEntry g_spots[MaxSpots] = {};
int g_spotCount = 0;
int g_spotsMap = -1;            // mapa de los spots recibidos
int g_requestedSpotsMap = -1;   // ultimo mapa pedido
int g_selectedSpot = -1;
bool g_releaseMapFlip = false;  // [Espectros] ReleaseMapFlip

GLuint g_mapTexture = 0;
int g_mapTextureNumber = -1;    // mapa de g_mapTexture, o -1
int g_mapTextureTried = -1;     // ultimo mapa que se intento cargar

Rect ReleaseWindow()
{
    float left = g_infoLeft + FrameWidth;
    if (left + ReleaseWidth > 640.0f)
    {
        left = 640.0f - ReleaseWidth;
    }

    return { left, g_windowTop + 30.0f, ReleaseWidth, ReleaseHeight };
}

bool MouseOverRelease()
{
    return g_open && g_releaseOpen && Inside(ReleaseWindow(), MouseXf(), MouseYf());
}

void CopyName(char* target, const BYTE* source)
{
    memcpy(target, source, ReleaseNameLength);
    target[ReleaseNameLength] = '\0';
}

const char* ReleasedMapName(int kind)
{
    return g_releaseState[kind].released && g_releaseState[kind].mapName[0] != '\0' ? g_releaseState[kind].mapName : "otro mapa";
}

const ReleaseMapEntry* FindReleaseMap(int number)
{
    for (int i = 0; i < g_releaseMapCount; i++)
    {
        if (g_releaseMaps[i].number == number)
        {
            return &g_releaseMaps[i];
        }
    }

    return nullptr;
}

void RequestSpots(int map)
{
    if (map < 0 || map == g_requestedSpotsMap)
    {
        return;
    }

    char text[48];
    sprintf_s(text, "/espectro spots %d", map);
    QueueChat(text);
    g_requestedSpotsMap = map;
}

void SelectReleaseMap(int map)
{
    if (map == g_releaseMap)
    {
        return;
    }

    g_releaseMap = map;
    g_selectedSpot = -1;
    RequestSpots(map);
}

void OpenRelease(int kind)
{
    g_releaseOpen = true;
    g_releaseKind = kind;
    g_releaseMapsReceived = false;
    g_selectedSpot = -1;
    g_requestedSpotsMap = -1;
    ReleaseTooltipItem();
    char text[48];
    sprintf_s(text, "/espectro mapas %s", KindCommand[kind]);
    QueueChat(text);
}

void CloseRelease()
{
    g_releaseOpen = false;
    g_selectedSpot = -1;
}

// C2 [largo] FD 08 [clase] [liberado] [mapa] [x] [y] [nombre, 20] [con mapas] [cantidad] y por mapa [numero] [nombre, 20].
void ReadRelease(const BYTE* packet, int size)
{
    if (size < ReleaseHeaderLength || packet[5] >= KindCount)
    {
        return;
    }

    const int kind = packet[5];
    ReleaseState& state = g_releaseState[kind];
    state.released = packet[6] != 0;
    state.map = packet[7];
    state.x = packet[8];
    state.y = packet[9];
    CopyName(state.mapName, packet + 10);
    if (packet[10 + ReleaseNameLength] == 0)
    {
        return;
    }

    const int count = packet[11 + ReleaseNameLength];
    g_releaseMapCount = 0;
    for (int i = 0; i < count && g_releaseMapCount < MaxReleaseMaps; i++)
    {
        const BYTE* data = packet + ReleaseHeaderLength + i * ReleaseMapLength;
        if (data + ReleaseMapLength > packet + size)
        {
            break;
        }

        ReleaseMapEntry& map = g_releaseMaps[g_releaseMapCount++];
        map.number = data[0];
        CopyName(map.name, data + 1);
    }

    g_releaseMapsReceived = true;
    g_releaseScroll = 0;
    if (kind != g_releaseKind)
    {
        return;
    }

    // Abre en el mapa donde esta el espectro, o en el ultimo elegido, o en el primero.
    int map = state.released && FindReleaseMap(state.map) != nullptr ? state.map
        : FindReleaseMap(g_releaseMap) != nullptr ? g_releaseMap
        : g_releaseMapCount > 0 ? g_releaseMaps[0].number : -1;
    g_releaseMap = -1;
    SelectReleaseMap(map);
    for (int i = 0; i < g_releaseMapCount; i++)
    {
        if (g_releaseMaps[i].number == map)
        {
            g_releaseScroll = i >= MapRows ? i - MapRows + 1 : 0;
        }
    }
}

// C2 [largo] FD 09 [mapa] [cantidad] y por spot [x] [y] [hotspot] [monstruo, 20].
void ReadSpots(const BYTE* packet, int size)
{
    if (size < SpotsHeaderLength)
    {
        return;
    }

    g_spotsMap = packet[5];
    g_spotCount = 0;
    g_selectedSpot = -1;
    const int count = packet[6];
    for (int i = 0; i < count && g_spotCount < MaxSpots; i++)
    {
        const BYTE* data = packet + SpotsHeaderLength + i * SpotLength;
        if (data + SpotLength > packet + size)
        {
            break;
        }

        ReleaseSpotEntry& spot = g_spots[g_spotCount++];
        spot.x = data[0];
        spot.y = data[1];
        spot.hot = data[2] != 0;
        CopyName(spot.name, data + 3);
    }

    // Si el espectro ya esta en un spot de este mapa, queda elegido.
    const ReleaseState& state = g_releaseState[g_releaseKind];
    if (state.released && state.map == g_spotsMap)
    {
        float best = 1e9f;
        for (int i = 0; i < g_spotCount; i++)
        {
            const float dx = static_cast<float>(g_spots[i].x - state.x);
            const float dy = static_cast<float>(g_spots[i].y - state.y);
            if (dx * dx + dy * dy < best)
            {
                best = dx * dx + dy * dy;
                g_selectedSpot = i;
            }
        }
    }
}

// Baldosa a coordenadas de 640x480, como el mapa del TAB: la y hacia la derecha y la x hacia abajo.
void TileToRelease(const Rect& window, float x, float y, float& sx, float& sy)
{
    sx = window.left + MapLeft + (y + 0.5f) / 256.0f * MapSide;
    sy = window.top + MapTop + (x + 0.5f) / 256.0f * MapSide;
}

bool ShowsSpots()
{
    return g_releaseMap >= 0 && g_spotsMap == g_releaseMap;
}

// Spot bajo el mouse, o -1.
int HitSpot()
{
    if (!MouseOverRelease() || !ShowsSpots())
    {
        return -1;
    }

    const Rect window = ReleaseWindow();
    int best = -1;
    float bestDistance = SpotPickDistance * SpotPickDistance;
    for (int i = 0; i < g_spotCount; i++)
    {
        float sx;
        float sy;
        TileToRelease(window, static_cast<float>(g_spots[i].x), static_cast<float>(g_spots[i].y), sx, sy);
        const float dx = sx - MouseXf();
        const float dy = sy - MouseYf();
        if (dx * dx + dy * dy <= bestDistance)
        {
            bestDistance = dx * dx + dy * dy;
            best = i;
        }
    }

    return best;
}

void BuildReleaseControls()
{
    if (!g_releaseOpen)
    {
        return;
    }

    const Rect window = ReleaseWindow();
    const int rows = g_releaseMapCount - g_releaseScroll < MapRows ? g_releaseMapCount - g_releaseScroll : MapRows;
    for (int row = 0; row < rows; row++)
    {
        const int index = g_releaseScroll + row;
        AddControl(CtlMapRow + row, KindArea, window, { ListLeft, ListTop + row * RowHeight, ListWidth, RowHeight }, nullptr, true,
            g_releaseMaps[index].number == g_releaseMap);
    }

    const float arrowTop = ListTop + MapRows * RowHeight + 4;
    if (g_releaseMapCount > MapRows)
    {
        AddControl(CtlMapUp, KindSmallButton, window, { ListLeft + 20, arrowTop, 24, 16 }, "<", g_releaseScroll > 0);
        AddControl(CtlMapDown, KindSmallButton, window, { ListLeft + 60, arrowTop, 24, 16 }, ">", g_releaseScroll + MapRows < g_releaseMapCount);
    }

    AddControl(CtlMinimap, KindArea, window, { MapLeft, MapTop, MapSide, MapSide }, nullptr);
    AddControl(CtlReleaseSend, KindButton, window, { 214, ReleaseHeight - 32, 64, 24 }, "Enviar", ShowsSpots() && g_selectedSpot >= 0);
    AddControl(CtlReleaseClose, KindButton, window, { 290, ReleaseHeight - 32, 64, 24 }, "Cerrar");
}

void ClickRelease(int id)
{
    if (id >= CtlMapRow && id < CtlMapRow + MapRows)
    {
        const int index = g_releaseScroll + id - CtlMapRow;
        if (index < g_releaseMapCount)
        {
            SelectReleaseMap(g_releaseMaps[index].number);
        }
    }
    else if (id == CtlMapUp && g_releaseScroll > 0)
    {
        g_releaseScroll--;
    }
    else if (id == CtlMapDown && g_releaseScroll + MapRows < g_releaseMapCount)
    {
        g_releaseScroll++;
    }
    else if (id == CtlMinimap)
    {
        const int spot = HitSpot();
        if (spot >= 0)
        {
            g_selectedSpot = spot;
        }
    }
    else if (id == CtlReleaseSend && ShowsSpots() && g_selectedSpot >= 0 && g_selectedSpot < g_spotCount)
    {
        char text[64];
        sprintf_s(text, "/espectro liberar %s %d %d %d", KindCommand[g_releaseKind], g_releaseMap, g_spots[g_selectedSpot].x,
            g_spots[g_selectedSpot].y);
        QueueChat(text);
        CloseRelease();
    }
    else if (id == CtlReleaseClose)
    {
        CloseRelease();
    }
}

// --- Imagen del mapa ---
// Lee Data\World<mapa + 1>\mini_map.OZT: 4 bytes, la cabecera de un TGA sin comprimir de 24 o 32 bits y los pixeles
// (BGR o BGRA, de abajo hacia arriba salvo que la cabecera diga lo contrario).
bool ReadMapImage(int map, std::vector<BYTE>& rgba, int& width, int& height)
{
    char path[MAX_PATH];
    sprintf_s(path, "Data\\World%d\\mini_map.OZT", map + 1);
    FILE* file = nullptr;
    if (fopen_s(&file, path, "rb") != 0 || file == nullptr)
    {
        return false;
    }

    std::vector<BYTE> data;
    BYTE buffer[65536];
    size_t read;
    while ((read = fread(buffer, 1, sizeof(buffer), file)) > 0)
    {
        data.insert(data.end(), buffer, buffer + read);
    }

    fclose(file);
    constexpr size_t Skip = 4;
    if (data.size() < Skip + 18)
    {
        return false;
    }

    const BYTE* header = data.data() + Skip;
    const int idLength = header[0];
    const int type = header[2];
    width = header[12] | (header[13] << 8);
    height = header[14] | (header[15] << 8);
    const int bits = header[16];
    const bool topDown = (header[17] & 0x20) != 0;
    const int bytes = bits / 8;
    const size_t start = Skip + 18 + idLength;
    if (type != 2 || (bytes != 3 && bytes != 4) || width <= 0 || height <= 0 || width > 2048 || height > 2048
        || data.size() < start + static_cast<size_t>(width) * height * bytes)
    {
        return false;
    }

    rgba.resize(static_cast<size_t>(width) * height * 4);
    for (int row = 0; row < height; row++)
    {
        // La fila 0 de la textura es la de arriba de la imagen.
        const int sourceRow = (topDown != g_releaseMapFlip) ? row : height - 1 - row;
        const BYTE* source = data.data() + start + static_cast<size_t>(sourceRow) * width * bytes;
        BYTE* target = rgba.data() + static_cast<size_t>(row) * width * 4;
        for (int x = 0; x < width; x++)
        {
            target[x * 4 + 0] = source[x * bytes + 2];
            target[x * 4 + 1] = source[x * bytes + 1];
            target[x * 4 + 2] = source[x * bytes + 0];
            target[x * 4 + 3] = 255;
        }
    }

    return true;
}

// Carga la imagen del mapa como textura (desde el dibujo). Se guarda solo la del mapa elegido.
void LoadMapTexture(int map)
{
    if (map == g_mapTextureNumber || map == g_mapTextureTried)
    {
        return;
    }

    g_mapTextureTried = map;
    std::vector<BYTE> rgba;
    int width = 0;
    int height = 0;
    if (!ReadMapImage(map, rgba, width, height))
    {
        g_log("Espectros: el mapa %d no tiene imagen (Data\\World%d\\mini_map.OZT).", map, map + 1);
        return;
    }

    GLint previous = 0;
    glGetIntegerv(GL_TEXTURE_BINDING_2D, &previous);
    if (g_mapTexture == 0)
    {
        glGenTextures(1, &g_mapTexture);
    }

    glBindTexture(GL_TEXTURE_2D, g_mapTexture);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, GL_CLAMP);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, GL_CLAMP);
    glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA, width, height, 0, GL_RGBA, GL_UNSIGNED_BYTE, rgba.data());
    glBindTexture(GL_TEXTURE_2D, static_cast<GLuint>(previous));
    g_mapTextureNumber = map;
}

void Disc(float cx, float cy, float radius, float r, float g, float b, float a)
{
    // El radio en coordenadas de 480 que mide en pantalla lo mismo que "radius" en coordenadas de 640: un circulo.
    const float radiusY = radius * *WindowWidth / 640.0f * 480.0f / *WindowHeight;
    glColor4f(r, g, b, a);
    glBegin(GL_TRIANGLE_FAN);
    glVertex2f(ToPixelsX(cx), ToPixelsY(cy));
    for (int i = 0; i <= 16; i++)
    {
        const float angle = i * 6.2831853f / 16;
        glVertex2f(ToPixelsX(cx + cosf(angle) * radius), ToPixelsY(cy + sinf(angle) * radiusY));
    }

    glEnd();
}

void DrawMapImage(const Rect& map)
{
    if (g_releaseMap >= 0)
    {
        LoadMapTexture(g_releaseMap);
    }

    if (g_mapTexture == 0 || g_mapTextureNumber != g_releaseMap)
    {
        return;
    }

    GLint previous = 0;
    glGetIntegerv(GL_TEXTURE_BINDING_2D, &previous);
    glEnable(GL_TEXTURE_2D);
    glBindTexture(GL_TEXTURE_2D, g_mapTexture);
    glColor4f(1.0f, 1.0f, 1.0f, 0.95f);
    glBegin(GL_QUADS);
    glTexCoord2f(0, 0);
    glVertex2f(ToPixelsX(map.left), ToPixelsY(map.top));
    glTexCoord2f(1, 0);
    glVertex2f(ToPixelsX(map.left + map.width), ToPixelsY(map.top));
    glTexCoord2f(1, 1);
    glVertex2f(ToPixelsX(map.left + map.width), ToPixelsY(map.top + map.height));
    glTexCoord2f(0, 1);
    glVertex2f(ToPixelsX(map.left), ToPixelsY(map.top + map.height));
    glEnd();
    glBindTexture(GL_TEXTURE_2D, static_cast<GLuint>(previous));
    glDisable(GL_TEXTURE_2D);
}

// El fondo de la ventana, la lista de mapas (la fila elegida y la del mouse), la imagen del mapa y los spots.
void DrawReleaseBack(int hover)
{
    if (!g_releaseOpen)
    {
        return;
    }

    const Rect window = ReleaseWindow();
    PeroniaUi::BeginShapes();
    PeroniaUi::Panel({ window.left, window.top, window.width, window.height }, 0.92f);
    g_ox = 0;
    g_oy = 0;
    for (int i = 0; i < g_controlCount; i++)
    {
        const Control& control = g_controls[i];
        if (control.id < CtlMapRow || control.id >= CtlMapRow + MapRows)
        {
            continue;
        }

        if (control.checked)
        {
            Fill(control.rect, 0.55f, 0.42f, 0.12f, 0.6f);
        }
        else if (control.id == hover)
        {
            Fill(control.rect, 0.35f, 0.3f, 0.2f, 0.45f);
        }
    }

    const Rect map = { window.left + MapLeft, window.top + MapTop, MapSide, MapSide };
    Fill(map, 0.03f, 0.03f, 0.04f, 0.95f);
    DrawMapImage(map);
    Outline(map, 0.7f, 0.55f, 0.2f, 0.9f);
    if (ShowsSpots())
    {
        const int hot = HitSpot();
        const ReleaseState& state = g_releaseState[g_releaseKind];
        for (int i = 0; i < g_spotCount; i++)
        {
            float sx;
            float sy;
            TileToRelease(window, static_cast<float>(g_spots[i].x), static_cast<float>(g_spots[i].y), sx, sy);
            const bool lit = i == hot || i == g_selectedSpot;
            const float radius = SpotRadius + (lit ? 1.5f : 0.0f);
            Disc(sx, sy, radius + 1.0f, 0.0f, 0.0f, 0.0f, 0.8f);
            if (g_spots[i].hot)
            {
                Disc(sx, sy, radius, 0.75f, 0.35f, 1.0f, 1.0f);
            }
            else
            {
                Disc(sx, sy, radius, 1.0f, 0.75f, 0.15f, 1.0f);
            }

            if (i == g_selectedSpot)
            {
                Outline({ sx - 6, sy - 6, 12, 12 }, 1.0f, 1.0f, 1.0f, 1.0f);
            }
        }

        // Donde esta ahora el espectro, si esta liberado en este mapa.
        if (state.released && state.map == g_releaseMap)
        {
            float sx;
            float sy;
            TileToRelease(window, static_cast<float>(state.x), static_cast<float>(state.y), sx, sy);
            Disc(sx, sy, 2.5f, 0.3f, 1.0f, 0.4f, 1.0f);
        }
    }

    PeroniaUi::EndShapes();
}

void DrawReleaseTexts(int hover)
{
    if (!g_releaseOpen)
    {
        return;
    }

    const Rect window = ReleaseWindow();
    const Spectre& spectre = g_spectres[g_releaseKind];
    const DWORD gold = Color(255, 204, 26);
    const DWORD white = Color(230, 230, 230);
    const DWORD gray = Color(150, 140, 130);
    char text[96];
    g_ox = window.left;
    g_oy = window.top;
    sprintf_s(text, "Liberar a %s", spectre.name[0] != '\0' ? spectre.name : KindName[g_releaseKind]);
    Text(text, 0, 9, window.width, SortCenter, white, true);
    if (!g_releaseMapsReceived)
    {
        Text("Esperando al servidor...", ListLeft, ListTop, ListWidth, SortLeft, gray, false);
    }
    else if (g_releaseMapCount == 0)
    {
        Text("No hay mapas", ListLeft, ListTop, ListWidth, SortLeft, gray, false);
    }

    const int rows = g_releaseMapCount - g_releaseScroll < MapRows ? g_releaseMapCount - g_releaseScroll : MapRows;
    for (int row = 0; row < rows; row++)
    {
        const ReleaseMapEntry& map = g_releaseMaps[g_releaseScroll + row];
        const bool selected = map.number == g_releaseMap;
        Text(map.name, ListLeft + 4, ListTop + row * RowHeight + 1, ListWidth - 4, SortLeft,
            selected ? gold : CtlMapRow + row == hover ? Color(255, 255, 255) : white, selected);
    }

    // Abajo: el spot elegido, o que hacer.
    const float bottom = ReleaseHeight - 30;
    if (g_releaseMap >= 0 && !ShowsSpots())
    {
        Text("Cargando los spots...", MapLeft, MapTop + MapSide / 2 - 6, MapSide, SortCenter, gray, false);
    }
    else if (ShowsSpots() && g_spotCount == 0)
    {
        Text("Este mapa no tiene spots", MapLeft, MapTop + MapSide / 2 - 6, MapSide, SortCenter, gray, false);
    }

    if (ShowsSpots() && g_selectedSpot >= 0 && g_selectedSpot < g_spotCount)
    {
        const ReleaseSpotEntry& spot = g_spots[g_selectedSpot];
        sprintf_s(text, "%s%s (%d, %d)", spot.name, spot.hot ? " - Hotspot" : "", spot.x, spot.y);
        Text(text, 10, bottom + 2, 200, SortLeft, gold, false);
    }
    else
    {
        Text("Elegi un spot en el mapa", 10, bottom + 2, 200, SortLeft, gray, false);
    }

    if (g_releaseState[g_releaseKind].released)
    {
        sprintf_s(text, "Ahora esta en %s", ReleasedMapName(g_releaseKind));
        Text(text, 10, bottom - 12, 200, SortLeft, Color(200, 140, 255), false);
    }

    // El monstruo del spot bajo el mouse, arriba del punto.
    const int hot = HitSpot();
    if (hot >= 0)
    {
        float sx;
        float sy;
        TileToRelease(window, static_cast<float>(g_spots[hot].x), static_cast<float>(g_spots[hot].y), sx, sy);
        sprintf_s(text, "%s%s", g_spots[hot].name, g_spots[hot].hot ? " (Hotspot)" : "");
        g_ox = 0;
        g_oy = 0;
        const Rect label = { sx - 60, sy - 20, 120, 14 };
        ColorRect(label, 0.0f, 0.0f, 0.0f, 0.75f);
        Text(text, label.left, label.top + 1, label.width, SortCenter, g_spots[hot].hot ? Color(220, 170, 255) : Color(255, 238, 150), false);
    }

    g_ox = 0;
    g_oy = 0;
}
