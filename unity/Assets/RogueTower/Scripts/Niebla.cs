// Niebla de guerra: al empezar solo se ven unas pocas zonas alrededor del castillo; el resto
// del mapa está a oscuras y se desbloquea zona a zona pagando oro de la partida.
// El camino siempre se ve (los enemigos lo recorren a la vista), pero en zona oscura no se construye.
using System.Collections.Generic;
using UnityEngine;

namespace RogueTower
{
    public class Niebla
    {
        // --- Balance (valores a ojo, por probar) ---
        public const int TAM_ZONA = 6;            // lado de cada zona en celdas (6x6 = 2x2 casillas del mapa original)
        public const int ZONAS_INICIALES = 18;    // zonas visibles al empezar (el usuario pidió "16 o 20")
        public const int COSTO_BASE = 40;         // precio de la primera zona comprada
        public const int COSTO_SUBIDA = 10;       // cada zona comprada encarece la siguiente
        const float ALTO = 3.0f;                  // techo de la niebla: tapa terreno (máx 1.5) y árboles

        public static readonly int ZW = (Datos.GRID_W + TAM_ZONA - 1) / TAM_ZONA;
        public static readonly int ZH = (Datos.GRID_H + TAM_ZONA - 1) / TAM_ZONA;

        readonly Mapa mapa;
        readonly bool[,] visible = new bool[ZW, ZH];
        readonly GameObject[,] bloques = new GameObject[ZW, ZH];
        readonly Transform raiz;
        public int compradas;

        // Resaltado de la zona bajo el ratón
        readonly Transform marca;
        readonly MeshRenderer marcaQuad;
        readonly TextMesh marcaTxt;

        public int CostoSiguiente => COSTO_BASE + COSTO_SUBIDA * compradas;
        public Vector3 CentroInicial { get; }

        public static Vector2Int ZonaDe(Vector2Int c) => new Vector2Int(c.x / TAM_ZONA, c.y / TAM_ZONA);
        static bool DentroZ(int zx, int zy) => zx >= 0 && zx < ZW && zy >= 0 && zy < ZH;

        public Niebla(Transform padre, Mapa mapa)
        {
            this.mapa = mapa;
            raiz = Piezas.Nueva(padre, "Niebla").transform;

            // Zonas iniciales: las más cercanas a algún castillo (final de cada camino)
            var metas = new List<Vector2Int>();
            foreach (var c in mapa.caminos) if (!metas.Contains(c[c.Count - 1])) metas.Add(c[c.Count - 1]);
            var orden = new List<(float d, int x, int y)>();
            for (int zx = 0; zx < ZW; zx++)
                for (int zy = 0; zy < ZH; zy++)
                {
                    var centro = new Vector2((zx + 0.5f) * TAM_ZONA, (zy + 0.5f) * TAM_ZONA);
                    float d = float.MaxValue;
                    foreach (var m in metas) d = Mathf.Min(d, Vector2.Distance(centro, new Vector2(m.x + 0.5f, m.y + 0.5f)));
                    orden.Add((d, zx, zy));
                }
            orden.Sort((a, b) => a.d.CompareTo(b.d));
            var suma = Vector3.zero;
            int n = Mathf.Min(ZONAS_INICIALES, orden.Count);
            for (int i = 0; i < n; i++)
            {
                visible[orden[i].x, orden[i].y] = true;
                suma += new Vector3((orden[i].x + 0.5f) * TAM_ZONA, 0, (orden[i].y + 0.5f) * TAM_ZONA);
            }
            CentroInicial = suma / Mathf.Max(1, n);

            for (int zx = 0; zx < ZW; zx++)
                for (int zy = 0; zy < ZH; zy++)
                    if (!visible[zx, zy]) bloques[zx, zy] = ConstruirBloque(zx, zy);

            marca = Piezas.Nueva(raiz, "MarcaZona").transform;
            marcaQuad = Piezas.P(marca, Mallas.Cubo, Vector3.zero, new Vector3(TAM_ZONA, 0.04f, TAM_ZONA), Datos.C(255, 215, 80, 90), true);
            marcaQuad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var txt = Piezas.Nueva(marca, new Vector3(0, 1.2f, 0));
            marcaTxt = txt.AddComponent<TextMesh>();
            marcaTxt.font = Materiales.Fuente;
            if (marcaTxt.font != null) txt.GetComponent<MeshRenderer>().sharedMaterial = marcaTxt.font.material;
            marcaTxt.fontSize = 64; marcaTxt.characterSize = 0.07f; marcaTxt.anchor = TextAnchor.MiddleCenter;
            marcaTxt.fontStyle = FontStyle.Bold;
            marca.gameObject.SetActive(false);
        }

        // Un bloque oscuro por zona, partido en tiras por filas para dejar el camino al descubierto
        GameObject ConstruirBloque(int zx, int zy)
        {
            var ens = new Ensamblador();
            bool par = ((zx + zy) & 1) == 0;
            Color32 cuerpo = par ? Datos.C(26, 28, 40) : Datos.C(32, 34, 48);
            Color32 tapa = par ? Datos.C(40, 42, 60) : Datos.C(48, 50, 70);
            int x0 = zx * TAM_ZONA, y0 = zy * TAM_ZONA;
            int x1 = Mathf.Min(x0 + TAM_ZONA, Datos.GRID_W), y1 = Mathf.Min(y0 + TAM_ZONA, Datos.GRID_H);
            for (int gy = y0; gy < y1; gy++)
            {
                int gx = x0;
                while (gx < x1)
                {
                    while (gx < x1 && mapa.celdasCamino.Contains(new Vector2Int(gx, gy))) gx++;
                    int ini = gx;
                    while (gx < x1 && !mapa.celdasCamino.Contains(new Vector2Int(gx, gy))) gx++;
                    if (gx == ini) continue;
                    float ancho = gx - ini;
                    ens.Add(Mallas.Cubo, new Vector3(ini + ancho / 2, ALTO / 2 - 0.2f, gy + 0.5f), new Vector3(ancho, ALTO + 0.4f, 1f), cuerpo);
                    ens.Add(Mallas.Cubo, new Vector3(ini + ancho / 2, ALTO + 0.01f, gy + 0.5f), new Vector3(ancho, 0.02f, 1f), tapa, true);
                }
            }
            return ens.Construir(raiz, "Zona" + zx + "_" + zy, sombras: false);
        }

        public bool Visible(Vector2Int celda)
        {
            var z = ZonaDe(celda);
            return DentroZ(z.x, z.y) && visible[z.x, z.y];
        }

        /// <summary>Se puede comprar si está oscura y toca (no en diagonal) una zona ya visible.</summary>
        public bool Comprable(Vector2Int z)
        {
            if (!DentroZ(z.x, z.y) || visible[z.x, z.y]) return false;
            return (DentroZ(z.x + 1, z.y) && visible[z.x + 1, z.y]) || (DentroZ(z.x - 1, z.y) && visible[z.x - 1, z.y])
                || (DentroZ(z.x, z.y + 1) && visible[z.x, z.y + 1]) || (DentroZ(z.x, z.y - 1) && visible[z.x, z.y - 1]);
        }

        /// <summary>Zona oscura bajo el ratón (se mira contra el techo de la niebla).</summary>
        public Vector2Int? ZonaOscuraBajoRaton(Camera cam)
        {
            if (UI.RatonSobreUI) return null;
            var ray = cam.ScreenPointToRay(Entrada.PosRaton);
            if (Mathf.Abs(ray.direction.y) < 1e-5f) return null;
            float t = (ALTO - ray.origin.y) / ray.direction.y;
            if (t < 0) return null;
            var q = ray.origin + ray.direction * t;
            int gx = Mathf.FloorToInt(q.x), gy = Mathf.FloorToInt(q.z);
            if (!mapa.Dentro(gx, gy)) return null;
            var c = new Vector2Int(gx, gy);
            if (Visible(c) || mapa.celdasCamino.Contains(c)) return null;
            return ZonaDe(c);
        }

        public void ActualizarMarca(Vector2Int? zona, int oro)
        {
            if (!zona.HasValue) { marca.gameObject.SetActive(false); return; }
            var z = zona.Value;
            marca.gameObject.SetActive(true);
            marca.position = new Vector3((z.x + 0.5f) * TAM_ZONA, ALTO + 0.05f, (z.y + 0.5f) * TAM_ZONA);
            bool comprable = Comprable(z);
            bool alcanza = oro >= CostoSiguiente;
            Piezas.Color(marcaQuad, comprable && alcanza ? Datos.C(255, 215, 80, 90) : Datos.C(255, 90, 90, 70), true);
            marcaTxt.text = comprable ? "$" + CostoSiguiente : "Lejos";
            marcaTxt.color = comprable && alcanza ? (Color)UI.ORO : Datos.C(255, 140, 120);
        }

        public void OrientarTexto(Quaternion rot) { if (marcaTxt) marcaTxt.transform.rotation = rot; }

        public void Desbloquear(Vector2Int z)
        {
            visible[z.x, z.y] = true;
            compradas++;
            if (bloques[z.x, z.y] != null) Object.Destroy(bloques[z.x, z.y]);
            bloques[z.x, z.y] = null;
            marca.gameObject.SetActive(false);
        }

        public Vector3 CentroZona(Vector2Int z) => new Vector3((z.x + 0.5f) * TAM_ZONA, 0, (z.y + 0.5f) * TAM_ZONA);
    }
}
