// Ruido de valor determinista (sin Mathf.PerlinNoise) para generar texturas y variaciones del entorno.
// Es C# puro: no depende de llamadas nativas de Unity.
namespace RogueTower
{
    public static class Ruido2D
    {
        public static float Hash(int x, int y, int semilla)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + semilla * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float Suave(float t) => t * t * (3 - 2 * t);

        static int Envolver(int v, int periodo) => periodo <= 0 ? v : ((v % periodo) + periodo) % periodo;

        /// <summary>Ruido de valor en [0,1]. Con periodo &gt; 0 se repite cada `periodo` unidades (para texturas que se repiten).</summary>
        public static float Valor(float x, float y, int semilla, int periodo = 0)
        {
            int x0 = FloorToInt(x), y0 = FloorToInt(y);
            float tx = Suave(x - x0), ty = Suave(y - y0);
            int xa = Envolver(x0, periodo), xb = Envolver(x0 + 1, periodo);
            int ya = Envolver(y0, periodo), yb = Envolver(y0 + 1, periodo);
            float a = Hash(xa, ya, semilla), b = Hash(xb, ya, semilla);
            float c = Hash(xa, yb, semilla), d = Hash(xb, yb, semilla);
            return (a + (b - a) * tx) * (1 - ty) + (c + (d - c) * tx) * ty;
        }

        /// <summary>Suma de octavas en [0,1].</summary>
        public static float Fbm(float x, float y, int semilla, int octavas = 3, int periodo = 0)
        {
            float suma = 0, amp = 0.5f, total = 0;
            for (int o = 0; o < octavas; o++)
            {
                suma += Valor(x, y, semilla + o * 31, periodo) * amp;
                total += amp;
                x *= 2; y *= 2; amp *= 0.5f;
                if (periodo > 0) periodo *= 2;
            }
            return suma / total;
        }

        public static int FloorToInt(float v) { int i = (int)v; return v < i ? i - 1 : i; }
        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static float SmoothStep(float a, float b, float v) { float t = Clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); }
    }
}
