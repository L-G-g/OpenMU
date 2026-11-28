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

#include "petrify.h"

#include "../shared.h"
#include "../ui/peroniaui.h"

#include <GL/gl.h>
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

    LogFunction g_log = nullptr;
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
        const Stone* stone = !g_stones.empty() && model != nullptr ? StoneAt(model) : nullptr;
        if (stone == nullptr)
        {
            original(model, flags, alpha, blendMesh, blendLight, u, v, hiddenMesh, texture);
            return;
        }

        if (!g_textureTried)
        {
            g_textureTried = true;
            g_texture = PeroniaUi::LoadTexture(g_texturePath, g_gray);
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

        Stone stone{};
        stone.id = id;
        stone.start = GetTickCount();
        stone.duration = tenths * 100;
        g_stones.push_back(stone);
        g_map = *CurrentMap;
        Frame();
        if (g_log) g_log("Cinematicas: %u se vuelve piedra en %u ms.", id, stone.duration);
    }

    void Clear()
    {
        g_stones.clear();
        g_binding = false;
    }

    void Frame()
    {
        if (g_stones.empty())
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
        }
    }
}
