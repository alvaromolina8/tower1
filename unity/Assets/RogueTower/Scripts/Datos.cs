// Datos y reglas del juego: port directo de nucleo.py y de los datos propios de juego3d.py.
// Las distancias y velocidades siguen en "píxeles" (1 celda = 32 px) como en el original;
// el juego las pasa a unidades de mundo con Datos.PX (1 celda = 1 unidad).
using System.Collections.Generic;
using UnityEngine;

namespace RogueTower
{
    public class TorreDatos
    {
        public string id, nombre;
        public int costo, costoMana, rango, dano, cooldown;
        public Color32 colorTop, colorSide;
        public string produceRecurso; public int produceCantidad;   // minas y pozos
        public string almacenaRecurso; public int almacenaCantidad; // almacenes
        public bool EsRecurso => produceRecurso != null || almacenaRecurso != null;
    }

    public class EnemigoDatos
    {
        public string id, nombre;
        public int hp, reward, radio;
        public float vel;
        public bool blindado;
        public int cura;                 // chamán: vida que cura a los cercanos
        public string spawnTipo; public int spawnCantidad; // al morir libera a otros
        public int vidas = -1;           // vidas que quita al llegar (-1 = regla por defecto)
        public string[] inmune = new string[0];
        public bool EsInmune(string t) => System.Array.IndexOf(inmune, t) >= 0;
    }

    public class NodoMejora
    {
        public string nombre, desc; public int costo;
        public NodoMejora(string n, int c, string d) { nombre = n; costo = c; desc = d; }
    }

    public static class Datos
    {
        public const int GRID_W = 120, GRID_H = 66;   // mapa x3 respecto al original (40x22)
        public const float PX = 1f / 32f;
        public const float ALTURA_PASO = 0.3f;        // unidades por nivel de altura del terreno (0..5)

        // --- Reglas de combate ---
        public const int TICK_ESTADOS = 60;
        public const float FACTOR_CONGELADO = 0.45f;
        public const int DURACION_CONGELACION = 90;
        public const int DURACION_FUEGO = 180;
        public const int DANO_FUEGO = 5;
        public const float RADIO_AREA_ARCANA = 80;    // px
        public const float FACTOR_RANGO_MEJORA = 1.05f;

        public static Color32 C(byte r, byte g, byte b, byte a = 255) => new Color32(r, g, b, a);

        // --- Torres ---
        public static readonly string[] ORDEN_COMBATE = { "arquera", "canon", "hielo", "veneno", "fuego", "magia" };
        public static readonly Dictionary<string, TorreDatos> Torres = new Dictionary<string, TorreDatos>();

        static void T(string id, int costo, int rango, int dano, int cd, string nombre, Color32 top, Color32 side,
                      int mana = 0, string prod = null, int prodN = 0, string alm = null, int almN = 0)
        {
            Torres[id] = new TorreDatos
            {
                id = id, costo = costo, rango = rango, dano = dano, cooldown = cd, nombre = nombre,
                colorTop = top, colorSide = side, costoMana = mana,
                produceRecurso = prod, produceCantidad = prodN, almacenaRecurso = alm, almacenaCantidad = almN
            };
        }

        // --- Enemigos ---
        public static readonly Dictionary<string, EnemigoDatos> Enemigos = new Dictionary<string, EnemigoDatos>();

        static EnemigoDatos E(string id, int hp, float vel, int reward, int radio, string nombre, bool blindado)
        {
            var e = new EnemigoDatos { id = id, hp = hp, vel = vel, reward = reward, radio = radio, nombre = nombre, blindado = blindado };
            Enemigos[id] = e;
            return e;
        }

        // Oleada en la que debuta cada enemigo nuevo
        public static readonly Dictionary<int, string> DEBUTS = new Dictionary<int, string>
        {
            {10, "Lobo Veloz"}, {15, "Chamán Goblin"}, {20, "Caja de Ogros"}, {25, "Coloso de Piedra"},
            {30, "Espectro"}, {35, "Jinete Lobo"}, {40, "Nigromante"}, {45, "Dragoncillo"}, {50, "Titán"},
        };

        public static readonly Dictionary<string, Color32> COLORES_ENEMIGOS = new Dictionary<string, Color32>
        {
            {"goblin", C(62, 174, 72)}, {"orco", C(120, 130, 55)}, {"golem", C(115, 115, 130)},
            {"boss", C(160, 60, 50)}, {"lobo", C(130, 115, 95)}, {"chaman", C(95, 65, 140)},
            {"caja", C(155, 115, 62)}, {"ogro", C(165, 105, 70)}, {"coloso", C(82, 88, 105)},
            {"espectro", C(185, 205, 235)}, {"jinete", C(125, 95, 55)}, {"nigromante", C(55, 48, 70)},
            {"dragoncillo", C(185, 60, 60)}, {"titan", C(95, 52, 45)},
        };

        // --- Árbol de mejoras ---
        public static readonly string[] RAMAS = { "dano", "oro", "torres", "economia", "upg_veneno", "upg_fuego", "upg_arcana" };
        public static readonly Dictionary<string, string> TITULOS = new Dictionary<string, string>
        {
            {"dano", "Poder Global"}, {"oro", "Riqueza Global"}, {"torres", "Ingeniería"}, {"economia", "Economía"},
            {"upg_veneno", "Maestría Tóxica"}, {"upg_fuego", "Maestría Infernal"}, {"upg_arcana", "Maestría Arcana"},
        };
        public static readonly Dictionary<string, NodoMejora[]> Arboles = new Dictionary<string, NodoMejora[]>
        {
            {"dano", new[] { new NodoMejora("Afilado I", 200, "Daño Global +10%"), new NodoMejora("Afilado II", 500, "Daño Global +20%"),
                             new NodoMejora("Afilado III", 1000, "Daño Global +40%") }},
            {"oro", new[] { new NodoMejora("Codicia I", 200, "Oro x Kill +20%"), new NodoMejora("Codicia II", 600, "Oro x Kill +40%"),
                            new NodoMejora("Codicia III", 1200, "Oro x Kill +70%") }},
            {"torres", new[] { new NodoMejora("Cañón", 150, "Habilita el Cañón"), new NodoMejora("Frío", 250, "Habilita la Torre de Frío"),
                               new NodoMejora("Tóxica", 400, "Habilita la Torre Tóxica"), new NodoMejora("Infernal", 800, "Habilita la Torre Infernal"),
                               new NodoMejora("Arcana", 1500, "Habilita la Torre Arcana") }},
            {"economia", new[] { new NodoMejora("Mina de Oro", 250, "Desbloquea la Mina de Oro"),
                                 new NodoMejora("Pozo de Maná", 500, "Desbloquea el Pozo de Maná"),
                                 new NodoMejora("Almacenes", 900, "Desbloquea los Almacenes de Oro y Maná") }},
            {"upg_veneno", new[] { new NodoMejora("Toxina I", 300, "Daño base veneno +2"), new NodoMejora("Toxina II", 600, "Duración de veneno +2 seg"),
                                   new NodoMejora("Toxina III", 1200, "Daño base veneno +4") }},
            {"upg_fuego", new[] { new NodoMejora("Llama I", 400, "Daño de fuego +10"), new NodoMejora("Llama II", 800, "Rango de ataque +20"),
                                  new NodoMejora("Llama III", 1500, "Daño de fuego +20") }},
            {"upg_arcana", new[] { new NodoMejora("Runa I", 500, "Daño arcano +15"), new NodoMejora("Runa II", 1000, "Vel. Ataque -10%"),
                                   new NodoMejora("Runa III", 2500, "Daño en área (AoE)") }},
        };

        static Datos()
        {
            T("arquera", 50, 120, 12, 35, "Vigía", C(200, 180, 100), C(150, 130, 50));
            T("canon", 120, 100, 60, 90, "Cañón", C(80, 80, 90), C(50, 50, 60));
            T("hielo", 80, 110, 5, 25, "Frío", C(100, 240, 255), C(50, 150, 200));
            T("veneno", 150, 130, 4, 20, "Tóxica", C(100, 255, 100), C(40, 100, 40), mana: 20);
            T("fuego", 200, 110, 25, 60, "Infernal", C(255, 100, 50), C(150, 50, 20), mana: 30);
            T("magia", 250, 150, 45, 45, "Arcana", C(180, 80, 255), C(100, 40, 150), mana: 50);
            T("mina", 100, 0, 0, 300, "Mina Oro", C(255, 215, 80), C(140, 110, 40), prod: "oro", prodN: 8);
            T("pozo", 120, 0, 0, 180, "Pozo Maná", C(100, 220, 255), C(40, 110, 160), prod: "mana", prodN: 5);
            T("alm_oro", 150, 0, 0, 0, "Alm. Oro", C(210, 170, 60), C(120, 90, 30), alm: "oro", almN: 1000);
            T("alm_mana", 150, 0, 0, 0, "Alm. Maná", C(150, 120, 255), C(70, 50, 140), alm: "mana", almN: 100);

            E("goblin", 20, 2.8f, 5, 8, "Goblin", false);
            E("goblin_armor", 40, 2.5f, 8, 9, "Goblin Blindado", true);
            E("orco", 60, 1.5f, 15, 12, "Orco", false);
            E("orco_armor", 120, 1.3f, 25, 13, "Orco Blindado", true);
            E("golem", 150, 0.8f, 30, 16, "Troll", false);
            E("golem_armor", 300, 0.7f, 50, 17, "Troll Blindado", true);
            E("boss", 1000, 0.5f, 300, 35, "REY OGRO", true);
            E("lobo", 35, 4.2f, 12, 10, "Lobo Veloz", false);
            E("chaman", 80, 1.6f, 25, 11, "Chamán Goblin", false).cura = 20;
            var caja = E("caja_ogros", 260, 0.55f, 20, 15, "Caja de Ogros", false);
            caja.spawnTipo = "ogro_grande"; caja.spawnCantidad = 2; caja.vidas = 2;
            E("ogro_grande", 200, 1.1f, 30, 14, "Ogro", false);
            E("coloso", 550, 0.55f, 60, 18, "Coloso de Piedra", false);
            E("espectro", 160, 2.4f, 40, 11, "Espectro", false).inmune = new[] { "hielo", "veneno" };
            E("jinete", 220, 3.2f, 50, 12, "Jinete Lobo", true);
            var nig = E("nigromante", 300, 1.2f, 70, 12, "Nigromante", false);
            nig.spawnTipo = "goblin"; nig.spawnCantidad = 3;
            var dra = E("dragoncillo", 350, 2.6f, 90, 13, "Dragoncillo", false);
            dra.inmune = new[] { "fuego" }; dra.vidas = 3;
            E("titan", 1500, 0.5f, 200, 22, "Titán", true).vidas = 5;
        }

        // --- Fórmulas (idénticas a nucleo.py) ---
        public static bool EsJefe(string tipo) => tipo.Contains("boss");

        public static int VidaMaxima(string tipo, EnemigoDatos d, int oleada)
        {
            float mult = 1f + oleada * (EsJefe(tipo) ? 0.35f : 0.25f);
            return (int)(d.hp * mult);
        }

        public static int VidasQueQuita(string tipo, EnemigoDatos d) => d.vidas >= 0 ? d.vidas : (EsJefe(tipo) ? 5 : 1);

        public static int DanoVeneno(int stacks, Perfil p)
        {
            int dano = 2 * stacks;
            if (p.mejoras.upg_veneno >= 1) dano += 2;
            if (p.mejoras.upg_veneno >= 3) dano += 2;
            return dano;
        }

        public static int DuracionVeneno(Perfil p) => 300 + (p.mejoras.upg_veneno >= 2 ? 120 : 0);
        public static bool TieneAreaArcana(Perfil p) => p.mejoras.upg_arcana >= 3;
        public static int DanoAreaArcana(int dano) => (int)(dano * 0.5f);
        public static float VelocidadProyectil(string tipo) => tipo == "magia" ? 16 : 12;

        public static string SonidoDisparo(string tipo)
        {
            switch (tipo)
            {
                case "canon": return "canon";
                case "veneno": return "poison";
                case "fuego": return "fire";
                case "magia": return "magia";
                default: return "shoot";
            }
        }

        /// <summary>(daño, rango en px, cooldown) de una torre nueva con las mejoras globales.</summary>
        public static void StatsTorre(TorreDatos d, Perfil p, out int dano, out int rango, out int cooldown)
        {
            var m = p.mejoras;
            float boost = 1f + 0.10f * m.dano;
            if (m.dano == 3) boost = 1.40f;
            dano = (int)(d.dano * boost);
            rango = d.rango;
            cooldown = d.cooldown;
            if (d.id == "fuego")
            {
                if (m.upg_fuego >= 1) dano += 10;
                if (m.upg_fuego >= 2) rango += 20;
                if (m.upg_fuego >= 3) dano += 20;
            }
            else if (d.id == "magia")
            {
                if (m.upg_arcana >= 1) dano += 15;
                if (m.upg_arcana >= 2) cooldown = Mathf.Max(5, (int)(cooldown * 0.9f));
            }
        }

        public static int CostoMejora(int costoBase, int nivel) => (int)(costoBase * (0.8f * nivel));

        public static void MejorarCombate(ref int dano, ref int cooldown)
        {
            dano = (int)(dano * 1.25f);
            cooldown = Mathf.Max(5, (int)(cooldown * 0.95f));
        }

        public static float MultiplicadorOro(Perfil p)
        {
            int n = p.mejoras.oro;
            return 1f + (n < 3 ? 0.2f * n : 0.7f);
        }

        public static int Recompensa(EnemigoDatos d, Perfil p) => (int)(d.reward * MultiplicadorOro(p));
        public static bool EsOleadaJefe(int oleada) => oleada % 5 == 0;

        public static int EnemigosEnOleada(int oleada, float factor)
        {
            // Python round() redondea al par; para estos valores no cambia nada salvo x.5 exactos
            return EsOleadaJefe(oleada) ? 1 : (int)System.Math.Round((5 + oleada * 2) * factor, System.MidpointRounding.ToEven);
        }

        /// <summary>Torres de la barra de compra según el árbol (solo la Vigía de inicio).</summary>
        public static List<string> TorresCombateDesbloqueadas(Perfil p)
        {
            var l = new List<string> { "arquera" };
            for (int n = 1; n < ORDEN_COMBATE.Length; n++)
                if (p.mejoras.torres >= n) l.Add(ORDEN_COMBATE[n]);
            return l;
        }

        public static List<string> TorresEconomiaDesbloqueadas(Perfil p)
        {
            var l = new List<string>();
            int e = p.mejoras.economia;
            if (e >= 1) l.Add("mina");
            if (e >= 2) l.Add("pozo");
            if (e >= 3) { l.Add("alm_oro"); l.Add("alm_mana"); }
            return l;
        }
    }
}
