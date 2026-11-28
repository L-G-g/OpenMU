// Petrificacion de actores en los recuerdos de la historia (parte de cinematicas.dll).
#pragma once

#include <windows.h>

using LogFunction = void (*)(const char* format, ...);

namespace Petrify
{
    // Una vez, al arrancar: lee [Cinematicas] PetrifyTexture e instala el dibujo de piedra.
    bool Install(const char* iniPath, LogFunction log);

    // C1 08 FF 34 [objeto, 2 bytes big endian] [decimas de segundo, 2 bytes big endian]: ese personaje se vuelve
    // piedra en ese tiempo y se queda quieto.
    void OnPacket(const BYTE* packet);

    // Todos vuelven a la normal (fin del recuerdo).
    void Clear();

    // En cada cuadro, despues de la interfaz: posiciones de los petrificados y su pose congelada.
    void Frame();
}
