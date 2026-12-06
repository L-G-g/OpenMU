// rebuildui - Estilo de las ventanas y botones nuevos de RebuildMu (cliente MU 1.04d con camera3d.dll).
//
// Las DLL de las funciones nuevas (resetbutton.dll, y despues loot.dll, espectros.dll, etc.) dibujan sus
// botones con estas piezas para que se vean como la interfaz del juego: marco de metal oscuro con bisel,
// como los botones de las ventanas de entrada a Devil Square o Blood Castle, letras doradas con borde oscuro y,
// para lo importante, un resplandor dorado detras.
//
// Se compila dentro de cada DLL (src\ui\rebuildui.cpp en la linea de cl). Todo se dibuja con OpenGL en la
// proyeccion 2D que deja el juego despues de dibujar su interfaz (pixeles, origen abajo a la izquierda); las
// medidas se dan en coordenadas de 640x480, como las del mouse del juego.
#pragma once

#include <windows.h>

using LogFunction = void (*)(const char* format, ...);

namespace RebuildUi
{
    // Una vez, al arrancar la DLL: lee [RebuildUi] de camera3d.ini (StoneTexture: textura de piedra de la cara de
    // los botones, un .OZJ del cliente; por defecto Data\Interface\newui_msgbox_back.OZJ).
    void Initialize(const char* iniPath, LogFunction log);

    struct Rect
    {
        float left;
        float top;
        float width;
        float height;

        float Right() const { return left + width; }
        float Bottom() const { return top + height; }
    };

    enum class ButtonState
    {
        Normal,
        Hover,
        Pressed,
        Disabled,
    };

    // Colores de texto (formato del texto del juego: rojo en el byte bajo, alfa en el alto).
    constexpr DWORD Rgb(BYTE red, BYTE green, BYTE blue)
    {
        return red | (green << 8) | (blue << 16) | 0xFF000000u;
    }

    constexpr DWORD GoldText = Rgb(255, 210, 60);
    constexpr DWORD GoldTextHover = Rgb(255, 238, 150);
    constexpr DWORD GoldTextDisabled = Rgb(120, 105, 70);
    constexpr DWORD TextOutline = Rgb(35, 20, 0);

    // Mouse del juego en 640x480.
    float MouseX();
    float MouseY();
    bool MouseInside(const Rect& rect);

    // Boton izquierdo apretado ahora (solo para el dibujo del boton apretado).
    bool LeftButtonDown();

    // Estado de un boton segun el mouse.
    ButtonState StateOf(const Rect& rect, bool enabled);

    // Formas: entre BeginShapes y EndShapes (guardan y reponen el estado de OpenGL).
    void BeginShapes();
    void EndShapes();

    // Resplandor dorado detras de un boton: halo suave que late, rayos que giran despacio y un borde de luz.
    // strength: 0 a 1 (por ejemplo, mas fuerte con el mouse encima).
    void Glow(const Rect& rect, float strength);

    // Boton con el marco original del juego ([RebuildUi] ButtonTexture, por defecto newui_btn_empty_big.OZT, el de
    // Devil Square, con ButtonStates estados uno debajo del otro). Sin ese archivo: marco de metal oscuro con bisel
    // y cara de piedra.
    void MetalButton(const Rect& rect, ButtonState state);

    // Reflejo de luz que cruza la cara del boton cada tanto (encima del marco, debajo del texto).
    void Shine(const Rect& rect);

    // Recuadro oscuro con un filo gris, para un texto corto sobre el juego (por ejemplo, un saldo o un precio).
    void Panel(const Rect& rect, float opacity);

    // Boton chico cuadrado (para minimizar o un icono con una letra): recuadro oscuro con filo dorado, mas claro con el
    // mouse encima. MinimizeButton le agrega la raya dorada de "minimizar" en el medio.
    void SmallButton(const Rect& rect, ButtonState state);
    void MinimizeButton(const Rect& rect, ButtonState state);

    // Ancho, en coordenadas de 640, que en pantalla mide lo mismo que "height" de alto en coordenadas de 480
    // (las dos escalas difieren en las ventanas que no son 4:3).
    float SquareWidth(float height);

    // Iconos de un solo color: una mascara de opacidad (un byte por pixel, por filas) se sube una vez como textura
    // (0 si no se pudo; llamar desde el dibujo) y MaskIcon dibuja la parte entre u0 y u1 de su ancho en el rect,
    // con el color dado.
    unsigned int CreateMaskTexture(const unsigned char* opacity, int width, int height);
    void MaskIcon(unsigned int texture, const Rect& rect, float u0, float u1, float red, float green, float blue, float alpha);

    // Texto centrado en el rect, con borde oscuro (despues de EndShapes). size 0: fuente del juego (normal o negrita);
    // si no, Arial negrita de ese alto en coordenadas de 480.
    void ButtonText(const Rect& rect, const char* text, DWORD color, bool bold, bool pressed, float size = 0);

    // Textura de OpenGL de un .OZJ del cliente (gray: en escala de grises); 0 si no se pudo. Llamar desde el dibujo.
    unsigned int LoadTexture(const char* path, bool gray);
}
