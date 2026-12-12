// Texturas del escenario generadas por código: suelo del mapa (con el camino pintado con bordes suaves),
// roca de los desniveles, arena de la playa y agua. La generación es C# puro (Pintar*), y
// Crear* las convierte en Texture2D.
using UnityEngine;

namespace RogueTower
{
    public enum Bioma { Bosque, Claro, Otono, Sombrio, Desierto }

    public static class TexturasEntorno
    {
        public const int PIXELES_CELDA = 16;

        // ---------- Utilidades de color (float 0..1) ----------
        struct C3
        {
            public float r, g, b;
            public C3(float r, float g, float b) { this.r = r; this.g = g; this.b = b; }
            public C3(Color32 c) { r = c.r / 255f; g = c.g / 255f; b = c.b / 255f; }
            public static C3 operator *(C3 a, float k) => new C3(a.r * k, a.g * k, a.b * k);
            public static C3 operator +(C3 a, float k) => new C3(a.r + k, a.g + k, a.b + k);
            public static C3 Lerp(C3 a, C3 b, float t) => new C3(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t);
            public Color32 A32() => new Color32(B(r), B(g), B(b), 255);
            static byte B(float v) => (byte)(Ruido2D.Clamp01(v) * 255f + 0.5f);
        }

        static float Cl(float v) => Ruido2D.Clamp01(v);
        static float Fbm(float x, float y, int s, int oct = 3, int per = 0) => Ruido2D.Fbm(x, y, s, oct, per);
        static float Hash(int x, int y, int s) => Ruido2D.Hash(x, y, s);

        // ---------- Suelo del mapa ----------
        /// <summary>Pinta el suelo de todo el mapa: un píxel = 1/PIXELES_CELDA de celda. Devuelve ancho W*ppc y alto H*ppc.</summary>
        public static Color32[] PintarSuelo(int W, int H, int[,] alturas, bool[,] camino, Color32 claro, Color32 oscuro,
                                            Color32 colCamino, Bioma bioma, int semilla, int ppc = PIXELES_CELDA)
        {
            int tw = W * ppc, th = H * ppc;
            var px = new Color32[tw * th];
            var cClaro = new C3(claro); var cOscuro = new C3(oscuro); var cCamino = new C3(colCamino);
            bool desierto = bioma == Bioma.Desierto;
            var cBordeCamino = cCamino * 0.84f;
            var cPisado = C3.Lerp(cOscuro, cCamino, 0.35f) * 0.92f;
            var hojas = new[] { new C3(0.85f, 0.35f, 0.12f), new C3(0.93f, 0.62f, 0.15f), new C3(0.70f, 0.22f, 0.12f) };
            var flores = new[] { new C3(0.95f, 0.95f, 0.98f), new C3(0.98f, 0.85f, 0.3f), new C3(0.75f, 0.55f, 0.95f) };

            // Celdas con camino a 2 o menos: solo en ellas hace falta calcular la máscara del camino
            var cercaCamino = new bool[W, H];
            for (int gx = 0; gx < W; gx++)
                for (int gy = 0; gy < H; gy++)
                    if (camino[gx, gy])
                        for (int ox = -2; ox <= 2; ox++)
                            for (int oz = -2; oz <= 2; oz++)
                            {
                                int nx = gx + ox, nz = gy + oz;
                                if (nx >= 0 && nx < W && nz >= 0 && nz < H) cercaCamino[nx, nz] = true;
                            }

            for (int py = 0; py < th; py++)
            {
                float z = (py + 0.5f) / ppc;
                int gy = py / ppc;
                for (int pxi = 0; pxi < tw; pxi++)
                {
                    float x = (pxi + 0.5f) / ppc;
                    int gx = pxi / ppc;
                    int h = alturas[gx, gy];

                    // Máscara del camino: interpolación de la rejilla con un poco de ondulación -> bordes redondeados
                    float m = 0;
                    if (cercaCamino[gx, gy])
                    {
                        float wx = (Fbm(x * 0.9f, z * 0.9f, semilla + 11, 2) - 0.5f) * 0.45f;
                        float wz = (Fbm(x * 0.9f + 40, z * 0.9f, semilla + 12, 2) - 0.5f) * 0.45f;
                        m = MuestraCamino(camino, W, H, x + wx - 0.5f, z + wz - 0.5f);
                    }
                    // Solo hay camino a altura 0
                    if (h > 0) m = 0;
                    float enCamino = Ruido2D.SmoothStep(0.42f, 0.58f, m);

                    // --- Suelo (hierba o arena) ---
                    float n1 = Fbm(x * 0.07f, z * 0.07f, semilla, 3);
                    float n2 = Fbm(x * 0.55f, z * 0.55f, semilla + 3, 2);
                    float grano = Hash(pxi, py, semilla + 7);
                    C3 suelo;
                    if (desierto)
                    {
                        float ola = Mathf.Sin((x * 0.9f + z * 0.4f) * 4.2f + Fbm(x * 0.3f, z * 0.3f, semilla + 5, 2) * 9f);
                        suelo = C3.Lerp(cOscuro, cClaro, Cl(n1 * 1.3f - 0.15f + ola * 0.12f + (n2 - 0.5f) * 0.3f));
                        suelo = suelo + (grano - 0.5f) * 0.05f;
                        if (Hash(pxi / 2, py / 2, semilla + 21) > 0.985f) suelo = suelo * 0.8f;
                    }
                    else
                    {
                        float t = Cl(n1 * 1.4f - 0.2f + (n2 - 0.5f) * 0.5f);
                        suelo = C3.Lerp(cOscuro, cClaro, t);
                        // Briznas: píxeles sueltos más claros u oscuros
                        if (grano > 0.9f) suelo = suelo + 0.07f;
                        else if (grano < 0.08f) suelo = suelo * 0.86f;
                        // Manchas de tierra/musgo
                        float mancha = Fbm(x * 0.22f + 100, z * 0.22f, semilla + 9, 3);
                        if (mancha > 0.68f) suelo = C3.Lerp(suelo, bioma == Bioma.Sombrio ? new C3(0.16f, 0.22f, 0.14f) : cCamino * 0.75f, (mancha - 0.68f) * 2.2f);
                        if (bioma == Bioma.Otono && Hash(pxi / 2, py / 2, semilla + 30) > 0.965f)
                            suelo = hojas[(int)(Hash(pxi / 2, py / 2, semilla + 31) * 2.99f)];
                        if ((bioma == Bioma.Claro || bioma == Bioma.Bosque) && Hash(pxi / 2, py / 2, semilla + 32) > 0.993f)
                            suelo = flores[(int)(Hash(pxi / 2, py / 2, semilla + 33) * 2.99f)];
                    }
                    // Las mesetas altas un poco más claras
                    suelo = suelo + h * 0.022f;

                    // Hierba pisada alrededor del camino
                    float cerca = Ruido2D.SmoothStep(0.12f, 0.45f, m) * (1 - enCamino);
                    if (!desierto) suelo = C3.Lerp(suelo, cPisado, cerca * 0.55f);

                    // --- Camino ---
                    C3 col = suelo;
                    if (enCamino > 0)
                    {
                        float nc = Fbm(x * 1.3f, z * 1.3f, semilla + 41, 3);
                        C3 tierra = cCamino * (0.88f + nc * 0.22f);
                        // Piedrecitas
                        float sx = x * 4.5f, sz = z * 4.5f;
                        int cx = Ruido2D.FloorToInt(sx), cz = Ruido2D.FloorToInt(sz);
                        float hp = Hash(cx, cz, semilla + 50);
                        if (hp > 0.55f)
                        {
                            float ox = 0.25f + Hash(cx, cz, semilla + 51) * 0.5f, oz = 0.25f + Hash(cx, cz, semilla + 52) * 0.5f;
                            float dx = sx - cx - ox, dz = sz - cz - oz;
                            float r = 0.1f + (hp - 0.55f) * 0.35f;
                            float d2 = dx * dx + dz * dz;
                            if (d2 < r * r) tierra = (tierra * (hp > 0.8f ? 1.12f : 0.86f)) + (d2 < r * r * 0.3f ? 0.04f : 0);
                        }
                        // Roderas y grano
                        tierra = tierra * (0.97f + (grano - 0.5f) * 0.08f);
                        // Borde más oscuro
                        float borde = 1 - Ruido2D.SmoothStep(0.5f, 0.75f, m);
                        tierra = C3.Lerp(tierra, cBordeCamino, borde * 0.6f);
                        col = C3.Lerp(suelo, tierra, enCamino);
                    }

                    // --- Sombra de contacto al pie de los desniveles y brillo en los bordes altos ---
                    float fx = x - gx, fz = z - gy;
                    float oclusion = 0, brillo = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = gx + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = gy + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        int hv = (nx >= 0 && nx < W && ny >= 0 && ny < H) ? alturas[nx, ny] : 0;
                        float dist = k == 0 ? 1 - fx : k == 1 ? fx : k == 2 ? 1 - fz : fz;
                        if (hv > h) oclusion = Mathf.Max(oclusion, (1 - Ruido2D.SmoothStep(0f, 0.45f, dist)) * Mathf.Min(1f, (hv - h) * 0.6f));
                        else if (hv < h) brillo = Mathf.Max(brillo, 1 - Ruido2D.SmoothStep(0f, 0.12f, dist));
                    }
                    // Esquinas diagonales (rincones)
                    for (int ox = -1; ox <= 1; ox += 2)
                        for (int oz = -1; oz <= 1; oz += 2)
                        {
                            int nx = gx + ox, ny = gy + oz;
                            int hv = (nx >= 0 && nx < W && ny >= 0 && ny < H) ? alturas[nx, ny] : 0;
                            if (hv <= h) continue;
                            float ddx = ox > 0 ? 1 - fx : fx, ddz = oz > 0 ? 1 - fz : fz;
                            float dd = Mathf.Sqrt(ddx * ddx + ddz * ddz);
                            oclusion = Mathf.Max(oclusion, (1 - Ruido2D.SmoothStep(0f, 0.45f, dd)) * 0.7f);
                        }
                    col = col * (1 - oclusion * 0.38f) + brillo * 0.06f;

                    px[py * tw + pxi] = col.A32();
                }
            }
            return px;
        }

        static float MuestraCamino(bool[,] camino, int W, int H, float x, float z)
        {
            int x0 = Ruido2D.FloorToInt(x), z0 = Ruido2D.FloorToInt(z);
            float tx = x - x0, tz = z - z0;
            float a = Celda(camino, W, H, x0, z0), b = Celda(camino, W, H, x0 + 1, z0);
            float c = Celda(camino, W, H, x0, z0 + 1), d = Celda(camino, W, H, x0 + 1, z0 + 1);
            return (a + (b - a) * tx) * (1 - tz) + (c + (d - c) * tx) * tz;
        }

        static float Celda(bool[,] camino, int W, int H, int x, int z)
        {
            if (x < 0) x = 0; if (x >= W) x = W - 1; if (z < 0) z = 0; if (z >= H) z = H - 1;
            return camino[x, z] ? 1 : 0;
        }

        // ---------- Roca de los desniveles (se repite) ----------
        public static Color32[] PintarRoca(int n, Color32 baseCol, int semilla)
        {
            var px = new Color32[n * n];
            var b = new C3(baseCol);
            const int PER = 4;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n * PER, v = (float)y / n * PER;
                    // Estratos horizontales: dos por repetición vertical
                    float estrato = Fbm(u * 0.5f, v * 2f, semilla + 3, 2, PER / 2 > 0 ? PER / 2 : 1);
                    float banda = Mathf.Sin((v / PER) * Mathf.PI * 8f + estrato * 2.5f);
                    float n1 = Fbm(u * 2, v * 2, semilla, 3, PER * 2);
                    C3 c = b * (0.8f + n1 * 0.28f + banda * 0.13f);
                    if (banda > 0.92f) c = c * 0.8f; // juntas entre estratos
                    // Grietas
                    float g = Fbm(u * 3, v * 1.5f, semilla + 9, 2, PER * 3);
                    if (Mathf.Abs(g - 0.5f) < 0.008f) c = c * 0.75f;
                    c = c * (0.96f + Hash(x, y, semilla + 1) * 0.08f);
                    px[y * n + x] = c.A32();
                }
            return px;
        }

        // ---------- Arena de la playa (se repite) ----------
        public static Color32[] PintarArena(int n, Color32 baseCol, int semilla)
        {
            var px = new Color32[n * n];
            var b = new C3(baseCol);
            const int PER = 4;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n * PER, v = (float)y / n * PER;
                    float n1 = Fbm(u, v, semilla, 3, PER);
                    float ola = Mathf.Sin((v / PER) * Mathf.PI * 2 * 6 + n1 * 6);
                    C3 c = b * (0.9f + n1 * 0.15f + ola * 0.025f);
                    float g = Hash(x, y, semilla + 4);
                    if (g > 0.97f) c = c * 0.82f; else if (g < 0.03f) c = c + 0.06f;
                    px[y * n + x] = c.A32();
                }
            return px;
        }

        // ---------- Agua (se repite): canal alfa = opacidad ----------
        public static Color32[] PintarAgua(int n, Color32 profunda, Color32 clara, int semilla)
        {
            var px = new Color32[n * n];
            var p = new C3(profunda); var c = new C3(clara);
            const int PER = 4;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n * PER, v = (float)y / n * PER;
                    float w = Fbm(u + Fbm(u, v, semilla + 2, 2, PER) * 1.5f, v, semilla, 3, PER);
                    float cresta = 1 - Mathf.Abs(Fbm(u * 2, v * 2, semilla + 6, 2, PER * 2) - 0.5f) * 2;
                    C3 col = C3.Lerp(p, c, Cl(w * 1.2f - 0.1f));
                    if (cresta > 0.93f) col = col + (cresta - 0.93f) * 3.5f;
                    var a = col.A32();
                    a.a = 215;
                    px[y * n + x] = a;
                }
            return px;
        }

        // ---------- Unity ----------
        public static Texture2D Crear(Color32[] px, int w, int h, bool repetir, string nombre)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = nombre };
            t.SetPixels32(px);
            t.wrapMode = repetir ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            t.Apply(true, true); // sin copia en memoria del procesador
            return t;
        }
    }
}
