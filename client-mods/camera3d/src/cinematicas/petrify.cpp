// Petrificacion de actores en los recuerdos de la historia (parte de cinematicas.dll).
//
// En el recuerdo "El primer sello", Mephis queda convertido en piedra. El servidor manda C1 08 FF 34 [objeto] [decimas
// de segundo] y desde ahi ese personaje se dibuja con una textura de roca gris ([Cinematicas] PetrifyTexture, un .OZJ
// del cliente; por defecto Data\Skill\stone01.OZJ pasado a gris) y se queda quieto en la pose que tenia.
//
// Como funciona:
//   - BMD::RenderBody (0x005494C0) dibuja cada pieza de cada modelo. Las piezas de un personaje (armadura, armas) se
//     dibujan con el origen del modelo (BMD +0x6C) en la posicion del personaje (OBJECT +0xFC): si el origen esta a
//     menos de PetrifyRadius de un petrificado, la pieza es suya.
//   - En esas piezas se saltean los pasos de brillo, cromo y efectos de nivel (solo quedan color, textura, luz y
//     sombra), la luz del modelo (BMD +0x48) pasa a gris y BindTexture (0x00635CF0, reescrita aca con el mismo
//     comportamiento) enlaza la piedra en vez de la textura de la pieza.
//   - Mientras se convierte, la pieza se dibuja normal y encima la piedra con alfa creciente.
//   - La pose: el cuadro de la animacion (OBJECT +0x8C) se fija en cada cuadro al que tenia al empezar.
//   - Termina al salir del recuerdo (Clear) o al cambiar de mapa.
//
// Las cadenas: el servidor repite cada 2,5 s el resultado de la skill de Illusion Temple 211 (C1 0B BF 02), pero el
// cliente solo crea su efecto dentro del templo (sus modelos se cargan con ese mapa). Mientras llegue, esta DLL dibuja
// en el mundo una cadena de eslabones de metal con un brillo violeta, de las manos del lanzador al pecho del objetivo,
// un poco caida en el medio. Se dibuja con OpenGL dentro de la primera pieza con textura de cada cuadro (RenderBody):
// ahi la matriz del juego es la de la camara y los vertices estan en coordenadas del mundo.

#include "petrify.h"

#include "../shared.h"
#include "../ui/rebuildui.h"

#include <GL/gl.h>
#include <math.h>
#include <stdio.h>
#include <string.h>

#include <vector>

namespace
{
    // --- Direcciones del main.exe 1.04d ---
    constexpr DWORD RenderBodyFunction = 0x005494C0;  // void __thiscall BMD::RenderBody(flags, alfa, ... , textura)
    constexpr DWORD RenderBodyResume = 0x005494C6;    // despues del comienzo copiado en el trampolin
    const BYTE RenderBodyPrologue[] = { 0x55, 0x8B, 0xEC, 0x83, 0xEC, 0x14 }; // push ebp; mov ebp,esp; sub esp,14
    constexpr DWORD BindTextureFunction = 0x00635CF0; // void __cdecl BindTexture(int): negativo = textura GL
    const BYTE BindTexturePrologue[] = { 0x55, 0x8B, 0xEC, 0x51, 0xA1 };
    constexpr DWORD GetBitmapFunction = 0x0042CFE0;   // BITMAP* __thiscall (indice), sobre el administrador
    constexpr DWORD BitmapManager = 0x09816AA0;
    constexpr DWORD BitmapGlTexture = 0x115;          // BITMAP: textura de OpenGL
    int* const BoundTexture = reinterpret_cast<int*>(0x00E61E60); // ultima textura enlazada
    int* const CurrentMap = reinterpret_cast<int*>(0x00E61E18);
    DWORD* const CharacterManager = reinterpret_cast<DWORD*>(0x00E7C224); // personajes: [+8], 400 de 0x598 bytes

    constexpr int CharacterCount = 400;
    constexpr DWORD CharacterSize = 0x598;
    constexpr DWORD CharKey = 0x7E, CharObject = 0x308, CharLive = 0x30C;
    constexpr DWORD ObjFrame = 0x8C, ObjPosition = 0xFC;
    constexpr DWORD BmdLight = 0x48, BmdOrigin = 0x6C;
    constexpr WORD IdMask = 0x7FFF;

    // Pasos de RenderBody que quedan en piedra: color, textura, luz y sombra, sin profundidad.
    constexpr int StoneFlags = 0x01 | 0x02 | 0x10 | 0x20 | 0x2000;
    constexpr int RenderTextureFlag = 0x02;
    constexpr float PetrifyRadius = 80.0f;            // 100 = una casilla
    constexpr float StoneLight = 0.85f;

    using RenderBodyType = void(__thiscall*)(BYTE*, int, float, int, float, float, float, int, int);
    using GetBitmapType = BYTE*(__thiscall*)(DWORD manager, int index);

    struct Stone
    {
        WORD id;
        DWORD start;
        DWORD duration;
        bool placed;     // ya se sabe donde esta
        float position[3];
        float frame;
    };

    constexpr WORD RestrictionSkill = 211;
    constexpr int FirstTempleMap = 45, LastTempleMap = 50; // Illusion Temple: ahi la dibuja el juego
    constexpr DWORD ChainTimeout = 3500;    // sin repeticion en este tiempo, la cadena se va
    constexpr float CasterHeight = 130.0f, TargetHeight = 110.0f, ChainSag = 45.0f;
    constexpr float LinkLength = 24.0f, LinkWidth = 11.0f;
    constexpr float PointHeight = 0.0f;     // las cadenas desde el piso salen de la lava, sin prueba de profundidad:
                                            // se ven a traves del borde de las fosas
    constexpr WORD NoCaster = 0xFFFF;

    struct Chain
    {
        WORD caster;
        WORD target;
        DWORD seen;
        bool placed;
        bool fromPoint;  // desde un punto del piso (C1 08 FF 35) y no desde un personaje
        float point[2];
        float from[3];
        float to[3];
    };

    LogFunction g_log = nullptr;
    std::vector<Chain> g_chains;
    DWORD g_frame = 0;
    DWORD g_chainFrame = 0;
    char g_texturePath[MAX_PATH] = "Data\\Skill\\stone01.OZJ";
    bool g_gray = true;
    GLuint g_texture = 0;
    bool g_textureTried = false;
    bool g_installed = false;
    bool g_binding = false;       // dentro de una pieza de piedra: BindTexture enlaza la piedra
    int g_map = -1;
    std::vector<Stone> g_stones;

    BYTE* FindCharacter(WORD id)
    {
        const DWORD manager = *CharacterManager;
        BYTE* characters = manager != 0 ? *reinterpret_cast<BYTE**>(manager + 8) : nullptr;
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

    // Avance de la piedra (0 a 1).
    float Progress(const Stone& stone)
    {
        if (stone.duration == 0)
        {
            return 1.0f;
        }

        const float t = static_cast<float>(GetTickCount() - stone.start) / stone.duration;
        return t < 0.0f ? 0.0f : (t > 1.0f ? 1.0f : t);
    }

    const Stone* StoneAt(const BYTE* model)
    {
        const float* origin = reinterpret_cast<const float*>(model + BmdOrigin);
        for (const Stone& stone : g_stones)
        {
            if (!stone.placed)
            {
                continue;
            }

            const float dx = origin[0] - stone.position[0];
            const float dy = origin[1] - stone.position[1];
            if (dx * dx + dy * dy < PetrifyRadius * PetrifyRadius)
            {
                return &stone;
            }
        }

        return nullptr;
    }

    bool PositionOf(WORD id, float* position)
    {
        BYTE* character = FindCharacter(id);
        if (character == nullptr)
        {
            return false;
        }

        memcpy(position, character + CharObject + ObjPosition, sizeof(float) * 3);
        return true;
    }

    void Normalize(float* v)
    {
        const float length = sqrtf(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
        if (length > 0.0001f)
        {
            v[0] /= length;
            v[1] /= length;
            v[2] /= length;
        }
    }

    void ChainPoint(const Chain& chain, float t, float* point)
    {
        for (int i = 0; i < 3; i++)
        {
            point[i] = chain.from[i] + (chain.to[i] - chain.from[i]) * t;
        }

        const float start = chain.fromPoint ? PointHeight : CasterHeight;
        point[2] += start + (TargetHeight - start) * t - (chain.fromPoint ? 0.0f : ChainSag * 4.0f * t * (1.0f - t));
    }

    // Las cadenas desde el piso salen de la lava sin prueba de profundidad (se ven a traves del borde de la fosa) y la
    // recuperan en el ultimo tramo, para clavarse en el actor en vez de pasar por delante.
    constexpr int DepthStep = 15;                     // de 24: desde el 62 % del largo
    constexpr float DepthFrom = DepthStep / 24.0f;

    void DepthFor(const Chain& chain, float t)
    {
        if (!chain.fromPoint || t >= DepthFrom)
        {
            glEnable(GL_DEPTH_TEST);
        }
        else
        {
            glDisable(GL_DEPTH_TEST);
        }
    }

    void DrawChain(const Chain& chain, float pulse)
    {
        float a[3], b[3];
        ChainPoint(chain, 0.0f, a);
        ChainPoint(chain, 1.0f, b);
        const float dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2];
        const float length = sqrtf(dx * dx + dy * dy + dz * dz);
        const int links = length > LinkLength ? static_cast<int>(length / (LinkLength * 0.75f)) : 1;

        // Brillo: dos lineas sumadas a la imagen, una ancha y tenue y otra fina.
        glBlendFunc(GL_SRC_ALPHA, GL_ONE);
        const float widths[2] = { 9.0f, 3.0f };
        const float alphas[2] = { 0.25f + 0.15f * pulse, 0.55f + 0.25f * pulse };
        for (int pass = 0; pass < 2; pass++)
        {
            glLineWidth(widths[pass]);
            glColor4f(0.6f, 0.4f, 1.0f, alphas[pass]);
            DepthFor(chain, 0.0f);
            glBegin(GL_LINE_STRIP);
            for (int i = 0; i <= 24; i++)
            {
                float point[3];
                ChainPoint(chain, i / 24.0f, point);
                glVertex3fv(point);
                if (chain.fromPoint && i == DepthStep)
                {
                    glEnd();
                    DepthFor(chain, 1.0f);
                    glBegin(GL_LINE_STRIP);
                    glVertex3fv(point);
                }
            }

            glEnd();
        }

        // Eslabones: ovalos que se alternan de plano, en metal claro.
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        glLineWidth(2.5f);
        for (int k = 0; k < links; k++)
        {
            const float t0 = static_cast<float>(k) / links, t1 = static_cast<float>(k + 1) / links;
            float p0[3], p1[3], center[3], axis[3];
            DepthFor(chain, t0);
            ChainPoint(chain, t0, p0);
            ChainPoint(chain, t1, p1);
            for (int i = 0; i < 3; i++)
            {
                center[i] = (p0[i] + p1[i]) * 0.5f;
                axis[i] = p1[i] - p0[i];
            }

            Normalize(axis);
            float side[3] = { axis[1], -axis[0], 0.0f }; // horizontal, perpendicular a la cadena
            Normalize(side);
            float up[3] = { axis[1] * side[2] - axis[2] * side[1], axis[2] * side[0] - axis[0] * side[2],
                axis[0] * side[1] - axis[1] * side[0] };
            const float* across = (k % 2) == 0 ? side : up;
            const float shade = 0.65f + 0.2f * ((k % 2) == 0 ? 1.0f : 0.0f);
            glColor4f(shade, shade * 0.95f, shade * 1.1f, 1.0f);
            glBegin(GL_LINE_LOOP);
            for (int i = 0; i < 12; i++)
            {
                const float angle = i * 6.2831853f / 12.0f;
                const float c = cosf(angle) * LinkLength * 0.5f, s = sinf(angle) * LinkWidth * 0.5f;
                glVertex3f(center[0] + axis[0] * c + across[0] * s, center[1] + axis[1] * c + across[1] * s,
                    center[2] + axis[2] * c + across[2] * s);
            }

            glEnd();
        }
    }

    void DrawChains()
    {
        const DWORD now = GetTickCount();
        const float pulse = 0.5f + 0.5f * sinf(now * 0.006f);
        glPushAttrib(GL_ENABLE_BIT | GL_CURRENT_BIT | GL_DEPTH_BUFFER_BIT | GL_COLOR_BUFFER_BIT | GL_LINE_BIT);
        glDisable(GL_TEXTURE_2D);
        glDisable(GL_CULL_FACE);
        glDisable(GL_ALPHA_TEST);
        glDisable(GL_FOG);
        glEnable(GL_DEPTH_TEST);
        glDepthMask(GL_FALSE);
        glEnable(GL_BLEND);
        glEnable(GL_LINE_SMOOTH);
        for (const Chain& chain : g_chains)
        {
            if (chain.placed && now - chain.seen <= ChainTimeout)
            {
                DrawChain(chain, pulse);
                glEnable(GL_DEPTH_TEST);
            }
        }

        glPopAttrib();
    }

    // Comienzo original de RenderBody y salto al resto.
    __declspec(naked) void RenderBodyTrampoline()
    {
        __asm
        {
            push ebp
            mov ebp, esp
            sub esp, 0x14
            mov eax, RenderBodyResume
            jmp eax
        }
    }

    void RenderStone(BYTE* model, int flags, float alpha, int blendMesh, float blendLight, float u, float v,
        int hiddenMesh, int texture)
    {
        float* light = reinterpret_cast<float*>(model + BmdLight);
        const float saved[3] = { light[0], light[1], light[2] };
        light[0] = light[1] = light[2] = StoneLight;
        g_binding = (flags & RenderTextureFlag) != 0;
        reinterpret_cast<RenderBodyType>(&RenderBodyTrampoline)(model, flags, alpha, blendMesh, blendLight, u, v,
            hiddenMesh, texture);
        g_binding = false;
        light[0] = saved[0];
        light[1] = saved[1];
        light[2] = saved[2];
    }

    void __fastcall RenderBodyHook(BYTE* model, void*, int flags, float alpha, int blendMesh, float blendLight, float u,
        float v, int hiddenMesh, int texture)
    {
        const auto original = reinterpret_cast<RenderBodyType>(&RenderBodyTrampoline);
        if (!g_chains.empty() && g_chainFrame != g_frame && flags == RenderTextureFlag)
        {
            g_chainFrame = g_frame;
            DrawChains();
        }

        const Stone* stone = !g_stones.empty() && model != nullptr ? StoneAt(model) : nullptr;
        if (stone == nullptr)
        {
            original(model, flags, alpha, blendMesh, blendLight, u, v, hiddenMesh, texture);
            return;
        }

        if (!g_textureTried)
        {
            g_textureTried = true;
            g_texture = RebuildUi::LoadTexture(g_texturePath, g_gray);
            if (g_log)
            {
                g_log(g_texture != 0 ? "Cinematicas: piedra con %s." : "Cinematicas: no se pudo leer %s; piedra sin textura.",
                    g_texturePath);
            }
        }

        const float progress = Progress(*stone);
        const bool stonePass = (flags & ~StoneFlags) == 0;
        if (progress < 1.0f)
        {
            original(model, flags, alpha, blendMesh, blendLight, u, v, hiddenMesh, texture);
            if (stonePass && progress > 0.0f)
            {
                RenderStone(model, flags, alpha * progress, blendMesh, blendLight, u, v, hiddenMesh, texture);
            }

            return;
        }

        if (stonePass)
        {
            RenderStone(model, flags, alpha, blendMesh, blendLight, u, v, hiddenMesh, texture);
        }
    }

    // Igual que la original, pero dentro de una pieza de piedra enlaza la piedra.
    void __cdecl BindTextureHook(int texture)
    {
        if (g_binding && g_texture != 0)
        {
            texture = -static_cast<int>(g_texture);
        }

        if (*BoundTexture == texture)
        {
            return;
        }

        *BoundTexture = texture;
        if (texture >= 0)
        {
            const BYTE* bitmap = reinterpret_cast<GetBitmapType>(GetBitmapFunction)(BitmapManager, texture);
            glBindTexture(GL_TEXTURE_2D, *reinterpret_cast<const GLuint*>(bitmap + BitmapGlTexture));
        }
        else
        {
            glBindTexture(GL_TEXTURE_2D, static_cast<GLuint>(-texture));
        }
    }

    bool Jump(DWORD from, const void* to, size_t length)
    {
        BYTE code[8] = { 0xE9, 0, 0, 0, 0, 0x90, 0x90, 0x90 };
        *reinterpret_cast<DWORD*>(code + 1) = reinterpret_cast<DWORD>(to) - (from + 5);
        return WriteCode(from, code, length);
    }
}

namespace Petrify
{
    bool Install(const char* iniPath, LogFunction log)
    {
        g_log = log;
        GetPrivateProfileStringA("Cinematicas", "PetrifyTexture", g_texturePath, g_texturePath, sizeof(g_texturePath),
            iniPath);
        g_gray = GetPrivateProfileIntA("Cinematicas", "PetrifyGray", 1, iniPath) != 0;
        if (memcmp(reinterpret_cast<const void*>(RenderBodyFunction), RenderBodyPrologue, sizeof(RenderBodyPrologue)) != 0
            || memcmp(reinterpret_cast<const void*>(BindTextureFunction), BindTexturePrologue, sizeof(BindTexturePrologue))
                != 0)
        {
            if (g_log) g_log("Cinematicas: el dibujo de modelos no coincide; sin petrificacion.");
            return false;
        }

        if (!Jump(BindTextureFunction, &BindTextureHook, 5)
            || !Jump(RenderBodyFunction, &RenderBodyHook, sizeof(RenderBodyPrologue)))
        {
            if (g_log) g_log("Cinematicas: no se pudo instalar la petrificacion.");
            return false;
        }

        g_installed = true;
        return true;
    }

    void OnPacket(const BYTE* packet)
    {
        if (!g_installed)
        {
            return;
        }

        const WORD id = static_cast<WORD>((packet[4] << 8 | packet[5]) & IdMask);
        const DWORD tenths = static_cast<DWORD>(packet[6] << 8 | packet[7]);
        for (const Stone& stone : g_stones)
        {
            if (stone.id == id)
            {
                return; // ya es piedra (el servidor lo repite si el actor vuelve a aparecer)
            }
        }

        for (size_t i = g_chains.size(); i-- > 0;)
        {
            if (g_chains[i].target == id)
            {
                g_chains.erase(g_chains.begin() + i);
            }
        }

        Stone stone{};
        stone.id = id;
        stone.start = GetTickCount();
        stone.duration = tenths * 100;
        g_stones.push_back(stone);
        g_map = *CurrentMap;
        Frame();
        if (g_log) g_log("Cinematicas: %u se vuelve piedra en %u ms.", id, stone.duration);
    }

    void OnChainPacket(const BYTE* packet)
    {
        const WORD skill = static_cast<WORD>(packet[5] << 8 | packet[6]);
        if (!g_installed || skill != RestrictionSkill || (*CurrentMap >= FirstTempleMap && *CurrentMap <= LastTempleMap))
        {
            return;
        }

        const WORD caster = static_cast<WORD>((packet[7] | packet[8] << 8) & IdMask);
        const WORD target = static_cast<WORD>((packet[9] | packet[10] << 8) & IdMask);
        g_map = *CurrentMap;
        for (Chain& chain : g_chains)
        {
            if (chain.caster == caster && chain.target == target)
            {
                chain.seen = GetTickCount();
                return;
            }
        }

        Chain chain{};
        chain.caster = caster;
        chain.target = target;
        chain.seen = GetTickCount();
        g_chains.push_back(chain);
        if (g_log) g_log("Cinematicas: cadena de %u a %u.", caster, target);
    }

    void OnPointChainPacket(const BYTE* packet)
    {
        if (!g_installed)
        {
            return;
        }

        const WORD target = static_cast<WORD>((packet[4] << 8 | packet[5]) & IdMask);
        const float x = packet[6] * 100.0f, y = packet[7] * 100.0f;
        g_map = *CurrentMap;
        for (Chain& chain : g_chains)
        {
            if (chain.fromPoint && chain.target == target && chain.point[0] == x && chain.point[1] == y)
            {
                chain.seen = GetTickCount();
                return;
            }
        }

        Chain chain{};
        chain.caster = NoCaster;
        chain.target = target;
        chain.fromPoint = true;
        chain.point[0] = x;
        chain.point[1] = y;
        chain.seen = GetTickCount();
        g_chains.push_back(chain);
        if (g_log) g_log("Cinematicas: cadena de (%u, %u) a %u.", packet[6], packet[7], target);
    }

    void Clear()
    {
        g_chains.clear();
        g_stones.clear();
        g_binding = false;
    }

    void Frame()
    {
        g_frame++;
        if (g_stones.empty() && g_chains.empty())
        {
            return;
        }

        if (*CurrentMap != g_map)
        {
            Clear();
            return;
        }

        __try
        {
            const DWORD now = GetTickCount();
            for (size_t i = g_chains.size(); i-- > 0;)
            {
                Chain& chain = g_chains[i];
                if (now - chain.seen > ChainTimeout)
                {
                    g_chains.erase(g_chains.begin() + i);
                    continue;
                }

                if (chain.fromPoint)
                {
                    chain.placed = PositionOf(chain.target, chain.to);
                    chain.from[0] = chain.point[0];
                    chain.from[1] = chain.point[1];
                    chain.from[2] = chain.to[2];
                }
                else
                {
                    chain.placed = PositionOf(chain.caster, chain.from) && PositionOf(chain.target, chain.to);
                }
            }

            for (Stone& stone : g_stones)
            {
                BYTE* character = FindCharacter(stone.id);
                if (character == nullptr)
                {
                    stone.placed = false;
                    continue;
                }

                BYTE* object = character + CharObject;
                float* frame = reinterpret_cast<float*>(object + ObjFrame);
                if (!stone.placed)
                {
                    stone.frame = *frame;
                }

                memcpy(stone.position, object + ObjPosition, sizeof(stone.position));
                stone.placed = true;
                *frame = stone.frame;
            }
        }
        __except (EXCEPTION_EXECUTE_HANDLER)
        {
            g_stones.clear();
            g_chains.clear();
        }
    }
}
