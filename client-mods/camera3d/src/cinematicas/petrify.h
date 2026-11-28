// Petrificacion y cadenas de los actores en los recuerdos de la historia (parte de cinematicas.dll).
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

    // C1 0B BF 02 [resultado] [skill, 2 bytes big endian] [lanzador, 2 bytes little endian] [objetivo, 2 bytes little
    // endian]: el resultado de una skill de Illusion Temple. Con la 211 (restriccion), se dibuja una cadena del
    // lanzador al objetivo mientras se repita (el cliente solo la dibuja dentro del templo).
    void OnChainPacket(const BYTE* packet);

    // C1 08 FF 35 [objeto, 2 bytes big endian] [x] [y]: una cadena desde el punto del piso x * 100, y * 100 (la esquina
    // entre cuatro casillas) hasta ese personaje, mientras se repita.
    void OnPointChainPacket(const BYTE* packet);

    // Todos vuelven a la normal (fin del recuerdo).
    void Clear();

    // En cada cuadro, despues de la interfaz: posiciones de los petrificados y su pose congelada.
    void Frame();
}
