// Textos flotantes (daño, oro), partículas (estelas, chispas, humo, ondas), destellos de luz
// y cuerpos de enemigos muertos mientras hacen su animación de muerte.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueTower
{
    public class Efectos
    {
        class Texto { public Transform t; public TextMesh tm; public float vida; public Color col; }

        /// <summary>Partícula genérica. Las transparentes se desvanecen con la vida.</summary>
        class Particula
        {
            public Transform t; public Renderer r;
            public Vector3 vel; public float gravedad, roce = 1f;
            public float vida, vidaMax;
            public float crece;          // >0 crece, <0 encoge (factor por tick)
            public bool encoge, plana, gira;
            public Color col; public bool transp;
        }

        class Cadaver
        {
            public Transform tr, pivot; public ModeloEnemigo modelo; public float alto; public int tick; public int hundir = -1;
        }

        class Destello { public Light luz; public float vida, intensidad; }

        const int MAX_PARTS = 220;

        readonly Transform raiz;
        readonly List<Texto> textos = new List<Texto>();
        readonly List<Particula> parts = new List<Particula>();
        readonly List<Cadaver> cadaveres = new List<Cadaver>();
        readonly List<Destello> luces = new List<Destello>();
        static MaterialPropertyBlock mpb;

        public Efectos(Transform padre) { raiz = Piezas.Nueva(padre, "Efectos").transform; }

        // ---------------- Textos ----------------
        public void AddTexto(Vector3 pos, string texto, Color32 col, bool crit = false)
        {
            if (textos.Count > 14) return;
            var go = Piezas.Nueva(raiz, "Texto");
            go.transform.position = pos + new Vector3(Rnd.Uniforme(-0.15f, 0.15f), 0.4f, 0);
            var tm = go.AddComponent<TextMesh>();
            tm.text = texto;
            tm.font = Materiales.Fuente;
            tm.fontSize = 64;
            tm.characterSize = crit ? 0.05f : 0.033f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = col;
            var r = go.GetComponent<MeshRenderer>();
            if (tm.font != null) r.sharedMaterial = tm.font.material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            // Los críticos aparecen un poco más grandes y se encogen ("pop")
            if (crit) go.transform.localScale = Vector3.one * 1.5f;
            textos.Add(new Texto { t = go.transform, tm = tm, vida = 55, col = col });
        }

        // ---------------- Partículas ----------------
        Particula Nueva(Mesh malla, Vector3 pos, float escala, Color32 col, bool transp, Vector3 rot = default)
        {
            if (parts.Count >= MAX_PARTS) return null;
            // Las transparentes usan alfa < 255 para que Materiales devuelva el material transparente
            var c = transp ? new Color32(col.r, col.g, col.b, (byte)Mathf.Min(col.a, (byte)250)) : col;
            var r = Piezas.P(raiz, malla, pos, escala, c, true, rot);
            var p = new Particula { t = r.transform, r = r, col = (Color)c, transp = transp };
            parts.Add(p);
            return p;
        }

        /// <summary>Partícula de estela: casi quieta, sube un poco y se encoge.</summary>
        public void AddEstela(Vector3 pos, Color32 col)
        {
            var p = Nueva(Mallas.Diamante, pos + new Vector3(Rnd.Uniforme(-0.05f, 0.05f), 0, Rnd.Uniforme(-0.05f, 0.05f)),
                          Rnd.Uniforme(0.07f, 0.12f), col, false);
            if (p == null) return;
            p.vel = new Vector3(0, 0.012f, 0); p.vida = p.vidaMax = 14; p.encoge = true;
        }

        /// <summary>Bocanada de humo: esfera transparente que crece y se desvanece.</summary>
        public void AddHumo(Vector3 pos, Color32 col, float tam = 0.18f, int vida = 30)
        {
            var p = Nueva(Mallas.Icosfera, pos, tam, new Color32(col.r, col.g, col.b, 170), true);
            if (p == null) return;
            p.vel = new Vector3(Rnd.Uniforme(-0.006f, 0.006f), Rnd.Uniforme(0.008f, 0.018f), Rnd.Uniforme(-0.006f, 0.006f));
            p.vida = p.vidaMax = vida * Rnd.Uniforme(0.8f, 1.2f); p.crece = 0.035f; p.roce = 0.97f;
        }

        public void AddBurst(Vector3 pos, Color32 col, int n = 6)
        {
            for (int i = 0; i < n; i++)
            {
                var p = Nueva(Mallas.Cubo, pos, Rnd.Uniforme(0.06f, 0.16f), col, false);
                if (p == null) return;
                p.vel = new Vector3(Rnd.Uniforme(-1, 1), Rnd.Uniforme(0.5f, 2.2f), Rnd.Uniforme(-1, 1)) * 0.05f;
                p.gravedad = 0.004f; p.gira = true;
                p.vida = p.vidaMax = Rnd.Uniforme(18, 30);
            }
        }

        /// <summary>Chispas rápidas y brillantes que salen en todas direcciones.</summary>
        public void AddChispas(Vector3 pos, Color32 col, int n, float fuerza = 1f)
        {
            for (int i = 0; i < n; i++)
            {
                var p = Nueva(Mallas.Diamante, pos, Rnd.Uniforme(0.04f, 0.08f), col, false);
                if (p == null) return;
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + 0.2f;
                p.vel = d * Rnd.Uniforme(0.05f, 0.11f) * fuerza;
                p.gravedad = 0.003f; p.roce = 0.92f; p.encoge = true;
                p.vida = p.vidaMax = Rnd.Uniforme(12, 22);
                p.t.rotation = Quaternion.LookRotation(p.vel) * Quaternion.Euler(90, 0, 0);
            }
        }

        /// <summary>Onda en el suelo (o vertical) que se expande y se desvanece.</summary>
        public void AddOnda(Vector3 pos, Color32 col, float radio, int vida = 18, bool aro = true)
        {
            var p = Nueva(aro ? Mallas.Aro : Mallas.Disco, pos + new Vector3(0, 0.04f, 0), 0.2f, new Color32(col.r, col.g, col.b, 200), true);
            if (p == null) return;
            p.plana = true; p.t.localScale = new Vector3(0.2f, 1, 0.2f);
            p.vida = p.vidaMax = vida;
            p.crece = (radio * 2 - 0.2f) / vida; // crecimiento lineal en el plano
        }

        /// <summary>Bola de luz que se expande rápido (explosión, destello mágico).</summary>
        public void AddFlash(Vector3 pos, Color32 col, float tam, int vida = 8)
        {
            var p = Nueva(Mallas.Esfera, pos, tam * 0.4f, new Color32(col.r, col.g, col.b, 220), true);
            if (p == null) return;
            p.vida = p.vidaMax = vida; p.crece = 0.16f;
        }

        /// <summary>Luz puntual breve (máximo 6 a la vez).</summary>
        public void AddLuz(Vector3 pos, Color32 col, float intensidad, float rango, int vida = 10)
        {
            if (luces.Count >= 6) return;
            var go = Piezas.Nueva(raiz, "Luz");
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = col; l.range = rango; l.intensity = intensidad; l.shadows = LightShadows.None;
            luces.Add(new Destello { luz = l, vida = vida, intensidad = intensidad });
        }

        // ---------------- Efectos compuestos ----------------
        /// <summary>Impacto de un proyectil según el tipo de torre.</summary>
        public void AddImpacto(string tipo, Vector3 pos, Color32 col, float alturaSuelo)
        {
            var suelo = new Vector3(pos.x, alturaSuelo, pos.z);
            switch (tipo)
            {
                case "canon":
                    AddFlash(pos, Datos.C(255, 210, 120), 0.9f, 7);
                    AddChispas(pos, Datos.C(255, 190, 80), 8, 1.3f);
                    for (int i = 0; i < 4; i++) AddHumo(pos + Random.insideUnitSphere * 0.2f, Datos.C(95, 90, 85), 0.22f, 34);
                    AddBurst(pos, Datos.C(90, 80, 70), 3);
                    AddOnda(suelo, Datos.C(255, 220, 160), 1.1f, 14);
                    AddLuz(pos, Datos.C(255, 170, 80), 4f, 4f, 9);
                    break;
                case "hielo":
                    AddChispas(pos, Datos.C(210, 245, 255), 7, 0.8f);
                    AddFlash(pos, Datos.C(170, 230, 255), 0.45f, 6);
                    AddOnda(suelo, Datos.C(170, 230, 255), 0.6f, 16);
                    break;
                case "veneno":
                    for (int i = 0; i < 5; i++)
                    {
                        var p = Nueva(Mallas.Esfera, pos, Rnd.Uniforme(0.06f, 0.11f), col, false);
                        if (p == null) break;
                        p.vel = new Vector3(Rnd.Uniforme(-1, 1), Rnd.Uniforme(0.4f, 1.5f), Rnd.Uniforme(-1, 1)) * 0.04f;
                        p.gravedad = 0.005f; p.vida = p.vidaMax = 26; p.encoge = true;
                    }
                    AddHumo(pos, Datos.C(110, 200, 90), 0.2f, 26);
                    AddOnda(suelo, Datos.C(90, 200, 70), 0.45f, 30, false);
                    break;
                case "fuego":
                    AddFlash(pos, Datos.C(255, 170, 60), 0.6f, 7);
                    for (int i = 0; i < 6; i++)
                    {
                        var p = Nueva(Mallas.Icosfera, pos + Random.insideUnitSphere * 0.15f, Rnd.Uniforme(0.1f, 0.18f),
                                      i % 2 == 0 ? Datos.C(255, 140, 30) : Datos.C(255, 220, 90), true);
                        if (p == null) break;
                        p.vel = new Vector3(Rnd.Uniforme(-0.01f, 0.01f), Rnd.Uniforme(0.02f, 0.04f), Rnd.Uniforme(-0.01f, 0.01f));
                        p.vida = p.vidaMax = Rnd.Uniforme(14, 22); p.crece = -0.03f;
                    }
                    AddHumo(pos + Vector3.up * 0.2f, Datos.C(70, 60, 55), 0.15f, 28);
                    AddLuz(pos, Datos.C(255, 140, 50), 2.5f, 3f, 10);
                    break;
                case "magia":
                    AddFlash(pos, Datos.C(230, 140, 255), 0.7f, 8);
                    AddChispas(pos, Datos.C(240, 170, 255), 9, 1.1f);
                    AddOnda(pos, Datos.C(220, 120, 255), 0.9f, 14);
                    AddLuz(pos, Datos.C(200, 100, 255), 3f, 3.5f, 9);
                    break;
                default: // flecha
                    AddChispas(pos, Datos.C(255, 245, 210), 3, 0.6f);
                    AddBurst(pos, col, 1);
                    break;
            }
        }

        /// <summary>Al morir un enemigo: polvo en el suelo, alma que sube y chispas de oro.</summary>
        public void AddMuerte(Vector3 centro, float alto, bool grande)
        {
            float k = Mathf.Clamp(alto, 0.8f, 3f);
            var suelo = new Vector3(centro.x, centro.y - alto * 0.45f, centro.z);
            for (int i = 0; i < (grande ? 8 : 4); i++)
                AddHumo(suelo + new Vector3(Rnd.Uniforme(-0.3f, 0.3f) * k, 0.1f, Rnd.Uniforme(-0.3f, 0.3f) * k), Datos.C(150, 135, 115), 0.2f * k, 36);
            AddOnda(suelo, Datos.C(230, 220, 200), 0.7f * k, 16);
            // Alma: esfera pálida que sube despacio y se desvanece
            var alma = Nueva(Mallas.Esfera, centro, 0.22f * k, Datos.C(210, 235, 255, 200), true);
            if (alma != null) { alma.vel = new Vector3(0, 0.03f, 0); alma.vida = alma.vidaMax = 40; alma.crece = -0.01f; }
            AddChispas(centro, UI.ORO, grande ? 14 : 6, 0.9f);
            if (grande) { AddFlash(centro, Datos.C(255, 230, 160), 1.4f * k, 10); AddLuz(centro, Datos.C(255, 210, 140), 5f, 6f, 14); }
        }

        /// <summary>El cuerpo del enemigo se queda haciendo la animación de muerte y luego se hunde.</summary>
        public void AddCadaver(Transform tr, Transform pivot, ModeloEnemigo modelo, float alto)
        {
            if (cadaveres.Count > 40) { Object.Destroy(tr.gameObject); return; }
            tr.SetParent(raiz, true);
            cadaveres.Add(new Cadaver { tr = tr, pivot = pivot, modelo = modelo, alto = alto });
        }

        // ---------------- Simulación ----------------
        /// <summary>Un tick de simulación (60 por segundo a velocidad x1).</summary>
        public void Paso()
        {
            for (int i = textos.Count - 1; i >= 0; i--)
            {
                var x = textos[i];
                x.vida -= 1;
                x.t.position += new Vector3(0, 0.025f, 0);
                if (x.t.localScale.x > 1f) x.t.localScale = Vector3.one * Mathf.Max(1f, x.t.localScale.x * 0.93f);
                if (x.vida < 20) { var c = x.col; c.a = Mathf.Max(0, x.vida / 20f); x.tm.color = c; }
                if (x.vida <= 0) { Object.Destroy(x.t.gameObject); textos.RemoveAt(i); }
            }
            if (mpb == null) mpb = new MaterialPropertyBlock();
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                p.vida -= 1;
                if (p.plana) { var s = p.t.localScale; p.t.localScale = new Vector3(s.x + p.crece, 1, s.z + p.crece); }
                else if (p.crece != 0) p.t.localScale *= 1f + p.crece;
                if (p.encoge) p.t.localScale *= 0.9f;
                if (p.gira) p.t.Rotate(0, 12, 0);
                p.vel = p.vel * p.roce + new Vector3(0, -p.gravedad, 0);
                p.t.position += p.vel;
                if (p.transp && p.vidaMax > 0)
                {
                    var c = p.col; c.a = p.col.a * Mathf.Clamp01(p.vida / p.vidaMax);
                    mpb.Clear(); mpb.SetColor("_Color", c); mpb.SetColor("_BaseColor", c);
                    p.r.SetPropertyBlock(mpb);
                }
                if (p.vida <= 0 || (p.gravedad > 0 && p.t.position.y < 0)) { Object.Destroy(p.t.gameObject); parts.RemoveAt(i); }
            }
            for (int i = luces.Count - 1; i >= 0; i--)
            {
                var l = luces[i];
                l.vida -= 1;
                if (l.luz) l.luz.intensity = l.intensidad * Mathf.Clamp01(l.vida / 8f);
                if (l.vida <= 0) { if (l.luz) Object.Destroy(l.luz.gameObject); luces.RemoveAt(i); }
            }
            for (int i = cadaveres.Count - 1; i >= 0; i--)
            {
                var c = cadaveres[i];
                if (!c.tr) { cadaveres.RemoveAt(i); continue; }
                c.tick++;
                bool listo;
                if (c.modelo != null)
                {
                    c.modelo.PasoMuerte();
                    listo = c.modelo.MuerteTerminada && c.tick > 20;
                }
                else
                {
                    // Modelo por código: cae de lado
                    float t = Mathf.Clamp01(c.tick / 18f);
                    if (c.pivot) c.pivot.localRotation = Quaternion.Euler(0, 0, 90 * t * t);
                    listo = c.tick > 24;
                }
                if (listo && c.hundir < 0) c.hundir = 0;
                if (c.hundir >= 0)
                {
                    c.hundir++;
                    c.tr.position += new Vector3(0, -c.alto * 0.012f, 0);
                    if (c.hundir > 24) c.tr.localScale *= 0.9f;
                }
                if (c.hundir > 50 || c.tick > 400) { Object.Destroy(c.tr.gameObject); cadaveres.RemoveAt(i); }
            }
        }

        /// <summary>Orienta los textos hacia la cámara (cada frame).</summary>
        public void Billboard(Quaternion rotCamara)
        {
            foreach (var x in textos) x.t.rotation = rotCamara;
        }
    }
}
