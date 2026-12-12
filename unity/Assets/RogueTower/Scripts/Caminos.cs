// Caminos y niveles: port de PathBuilder/create_predefined_paths (nucleo.py) y de niveles.py.
using System.Collections.Generic;
using UnityEngine;

namespace RogueTower
{
    public static class Rnd
    {
        /// <summary>Entero en [a, b] incluidos (como random.randint de Python).</summary>
        public static int Entre(int a, int b) => Random.Range(a, b + 1);
        public static float Uniforme(float a, float b) => Random.Range(a, b);
        public static float Valor => Random.value;
        public static T Elegir<T>(IList<T> l) => l[Random.Range(0, l.Count)];
    }

    public class Nivel
    {
        public string nombre;
        public Vector2Int[][] caminos; // puntos clave en la rejilla original 40x22
        public int oleadas;
        public float enemigosX;
        public int adelanto;
        public int oroInicial;
        public Color32 sueloClaro, sueloOscuro, camino;
    }

    public static class Caminos
    {
        static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        public static readonly Dictionary<int, Nivel> NIVELES = new Dictionary<int, Nivel>
        {
            // Un solo camino largo en S: nivel de aprendizaje.
            {1, new Nivel { nombre = "Claro del Bosque", oleadas = 10, enemigosX = 0.9f, adelanto = -2, oroInicial = 450,
                caminos = new[] { new[] { V(0, 11), V(9, 11), V(9, 4), V(21, 4), V(21, 17), V(31, 17), V(31, 11), V(38, 11) } },
                sueloClaro = Datos.C(70, 175, 75), sueloOscuro = Datos.C(55, 148, 62), camino = Datos.C(204, 186, 132) }},
            // Serpiente de tres pasadas.
            {2, new Nivel { nombre = "Sendero Serpiente", oleadas = 15, enemigosX = 1.0f, adelanto = 0, oroInicial = 450,
                caminos = new[] { new[] { V(0, 3), V(33, 3), V(33, 9), V(6, 9), V(6, 15), V(38, 15) } },
                sueloClaro = Datos.C(52, 150, 80), sueloOscuro = Datos.C(40, 124, 66), camino = Datos.C(176, 160, 118) }},
            // Dos entradas que se juntan en el centro.
            {3, new Nivel { nombre = "Encrucijada Otoñal", oleadas = 20, enemigosX = 1.1f, adelanto = 1, oroInicial = 500,
                caminos = new[] {
                    new[] { V(0, 2), V(10, 2), V(10, 7), V(20, 7), V(20, 11), V(30, 11), V(30, 5), V(38, 5) },
                    new[] { V(0, 17), V(10, 17), V(10, 14), V(20, 14), V(20, 11), V(30, 11), V(30, 5), V(38, 5) } },
                sueloClaro = Datos.C(178, 128, 56), sueloOscuro = Datos.C(156, 106, 44), camino = Datos.C(206, 182, 136) }},
            // Tres entradas que confluyen cerca del castillo.
            {4, new Nivel { nombre = "Corazón Sombrío", oleadas = 20, enemigosX = 1.2f, adelanto = 3, oroInicial = 550,
                caminos = new[] {
                    new[] { V(0, 3), V(18, 3), V(18, 8), V(30, 8), V(30, 11), V(38, 11) },
                    new[] { V(0, 16), V(18, 16), V(18, 14), V(30, 14), V(30, 11), V(38, 11) },
                    new[] { V(0, 11), V(30, 11), V(38, 11) } },
                sueloClaro = Datos.C(40, 110, 58), sueloOscuro = Datos.C(30, 90, 48), camino = Datos.C(150, 136, 104) }},
        };

        public const string NOMBRE_DESIERTO = "DESIERTO (Final)";
        public const int OLEADAS_DESIERTO = 20;

        public static string NombreNivel(int n) => NIVELES.ContainsKey(n) ? NIVELES[n].nombre : NOMBRE_DESIERTO;
        public static int OleadasNivel(int n) => NIVELES.ContainsKey(n) ? NIVELES[n].oleadas : OLEADAS_DESIERTO;

        // --- Generación ---
        public static List<Vector2Int> ConectarRejilla(Vector2Int a, Vector2Int b)
        {
            var path = new List<Vector2Int>();
            int x = a.x, y = a.y;
            while (x != b.x) { path.Add(V(x, y)); x += b.x > x ? 1 : -1; }
            while (y != b.y) { path.Add(V(x, y)); y += b.y > y ? 1 : -1; }
            path.Add(b);
            var res = new List<Vector2Int>();
            for (int i = 0; i < path.Count; i++)
                if (i == 0 || path[i] != path[i - 1]) res.Add(path[i]);
            return res;
        }

        public static List<Vector2Int> Unir(IList<Vector2Int> claves)
        {
            var camino = new List<Vector2Int>();
            for (int i = 0; i < claves.Count - 1; i++)
            {
                var tramo = ConectarRejilla(claves[i], claves[i + 1]);
                tramo.RemoveAt(tramo.Count - 1);
                camino.AddRange(tramo);
            }
            camino.Add(claves[claves.Count - 1]);
            return camino;
        }

        public static List<List<Vector2Int>> CaminosNivel(int nivel, int escala = 3)
        {
            var res = new List<List<Vector2Int>>();
            foreach (var kps in NIVELES[nivel].caminos)
            {
                var esc = new List<Vector2Int>();
                foreach (var p in kps) esc.Add(p * escala);
                res.Add(Unir(esc));
            }
            return res;
        }

        /// <summary>Las tres rutas del desierto (nivel 5), que se juntan antes del castillo.</summary>
        public static List<List<Vector2Int>> CaminosDesierto(int escala = 3)
        {
            Vector2Int mid = V(25, 11), fin = V(38, 11);
            var rutas = new[]
            {
                new[] { V(0, 4), V(10, 4), V(15, 8), mid, fin },
                new[] { V(0, 11), V(10, 11), mid, fin },
                new[] { V(0, 17), V(10, 17), V(15, 14), mid, fin },
            };
            var res = new List<List<Vector2Int>>();
            foreach (var r in rutas)
            {
                var esc = new List<Vector2Int>();
                foreach (var p in r) esc.Add(p * escala);
                res.Add(Unir(esc));
            }
            return res;
        }

        // Parámetros del mapa 3D (x3: 120x66), como en juego3d.py
        const int DESVIO = 15, PUNTOS_PRINCIPAL = 5, PUNTOS_RAMA = 3, MARGEN_META = 4;

        static List<Vector2Int> SegmentoAleatorio(Vector2Int ini, Vector2Int fin, int n)
        {
            int gw = Datos.GRID_W, gh = Datos.GRID_H;
            var claves = new List<Vector2Int> { ini };
            for (int i = 0; i < n; i++)
            {
                float prog = (i + 1f) / (n + 1f);
                int kx = Mathf.Clamp((int)(ini.x + (fin.x - ini.x) * prog + Rnd.Entre(-DESVIO, DESVIO)), 1, gw - 2);
                int ky = Mathf.Clamp((int)(ini.y + (fin.y - ini.y) * prog + Rnd.Entre(-DESVIO, DESVIO)), 1, gh - 2);
                claves.Add(V(kx, ky));
            }
            claves.Add(fin);
            var full = new List<Vector2Int>();
            for (int i = 0; i < claves.Count - 1; i++)
            {
                var tramo = ConectarRejilla(claves[i], claves[i + 1]);
                if (i > 0) tramo.RemoveAt(0);
                full.AddRange(tramo);
            }
            return full;
        }

        static List<Vector2Int> Desde(List<Vector2Int> l, int idx) => l.GetRange(idx, l.Count - idx);

        public static List<List<Vector2Int>> CaminosInfinitos(string dificultad)
        {
            int gw = Datos.GRID_W, gh = Datos.GRID_H;
            var destino = V(gw - MARGEN_META, gh / 2);
            var p1 = SegmentoAleatorio(V(0, Rnd.Entre(gh / 4, gh * 3 / 4)), destino, PUNTOS_PRINCIPAL);
            var caminos = new List<List<Vector2Int>> { p1 };
            if (dificultad == "medio")
            {
                int m = Rnd.Entre(p1.Count / 2, p1.Count - 2);
                var tramo = SegmentoAleatorio(V(0, Rnd.Entre(1, gh - 2)), p1[m], PUNTOS_RAMA);
                tramo.AddRange(Desde(p1, m + 1));
                caminos.Add(tramo);
            }
            if (dificultad == "dificil")
            {
                int lo = p1.Count / 4, hi = p1.Count - 2; // random.sample(range(lo, hi), 2)
                int a = Random.Range(lo, hi);
                int b;
                do { b = Random.Range(lo, hi); } while (b == a && hi - lo > 1);
                var ca = SegmentoAleatorio(V(0, Rnd.Entre(1, gh / 3)), p1[a], PUNTOS_RAMA);
                ca.AddRange(Desde(p1, a + 1));
                var cb = SegmentoAleatorio(V(0, Rnd.Entre(gh * 2 / 3, gh - 2)), p1[b], PUNTOS_RAMA);
                cb.AddRange(Desde(p1, b + 1));
                caminos.Add(ca);
                caminos.Add(cb);
            }
            return caminos;
        }
    }
}
