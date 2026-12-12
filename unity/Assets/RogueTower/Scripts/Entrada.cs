// Entrada de teclado y ratón. Funciona con el Input System nuevo y con el Input Manager clásico,
// según lo que tenga activado el proyecto (Edit > Project Settings > Player > Active Input Handling).
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RogueTower
{
    public enum Tecla { W, A, S, D, Q, E, R, F, Arriba, Abajo, Izquierda, Derecha, Shift, Espacio, Escape }

    public static class Entrada
    {
#if ENABLE_INPUT_SYSTEM
        static Key K(Tecla t)
        {
            switch (t)
            {
                case Tecla.W: return Key.W;
                case Tecla.A: return Key.A;
                case Tecla.S: return Key.S;
                case Tecla.D: return Key.D;
                case Tecla.Q: return Key.Q;
                case Tecla.E: return Key.E;
                case Tecla.R: return Key.R;
                case Tecla.F: return Key.F;
                case Tecla.Arriba: return Key.UpArrow;
                case Tecla.Abajo: return Key.DownArrow;
                case Tecla.Izquierda: return Key.LeftArrow;
                case Tecla.Derecha: return Key.RightArrow;
                case Tecla.Shift: return Key.LeftShift;
                case Tecla.Espacio: return Key.Space;
                default: return Key.Escape;
            }
        }

        public static bool Pulsada(Tecla t)
        {
            var k = Keyboard.current;
            if (k == null) return false;
            if (t == Tecla.Shift) return k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
            return k[K(t)].isPressed;
        }

        public static bool Bajada(Tecla t)
        {
            var k = Keyboard.current;
            return k != null && k[K(t)].wasPressedThisFrame;
        }

        public static Vector2 PosRaton => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        public static Vector2 DeltaRaton => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        public static bool ClicIzq => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool BotonDer => Mouse.current != null && Mouse.current.rightButton.isPressed;
        /// <summary>+1 rueda arriba, -1 rueda abajo, 0 nada.</summary>
        public static float Rueda
        {
            get
            {
                if (Mouse.current == null) return 0f;
                float y = Mouse.current.scroll.ReadValue().y;
                return y > 0 ? 1 : y < 0 ? -1 : 0;
            }
        }
#else
        static KeyCode K(Tecla t)
        {
            switch (t)
            {
                case Tecla.W: return KeyCode.W;
                case Tecla.A: return KeyCode.A;
                case Tecla.S: return KeyCode.S;
                case Tecla.D: return KeyCode.D;
                case Tecla.Q: return KeyCode.Q;
                case Tecla.E: return KeyCode.E;
                case Tecla.R: return KeyCode.R;
                case Tecla.F: return KeyCode.F;
                case Tecla.Arriba: return KeyCode.UpArrow;
                case Tecla.Abajo: return KeyCode.DownArrow;
                case Tecla.Izquierda: return KeyCode.LeftArrow;
                case Tecla.Derecha: return KeyCode.RightArrow;
                case Tecla.Shift: return KeyCode.LeftShift;
                case Tecla.Espacio: return KeyCode.Space;
                default: return KeyCode.Escape;
            }
        }

        public static bool Pulsada(Tecla t)
        {
            if (t == Tecla.Shift) return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            return Input.GetKey(K(t));
        }

        public static bool Bajada(Tecla t) => Input.GetKeyDown(K(t));

        static Vector2 ultimaPos;
        static int ultimoFrame = -1;
        static Vector2 delta;

        public static Vector2 PosRaton => Input.mousePosition;

        public static Vector2 DeltaRaton
        {
            get
            {
                if (ultimoFrame != Time.frameCount)
                {
                    Vector2 p = Input.mousePosition;
                    delta = ultimoFrame < 0 ? Vector2.zero : p - ultimaPos;
                    ultimaPos = p;
                    ultimoFrame = Time.frameCount;
                }
                return delta;
            }
        }

        public static bool ClicIzq => Input.GetMouseButtonDown(0);
        public static bool BotonDer => Input.GetMouseButton(1);
        public static float Rueda => Input.mouseScrollDelta.y > 0 ? 1 : Input.mouseScrollDelta.y < 0 ? -1 : 0;
#endif
    }
}
