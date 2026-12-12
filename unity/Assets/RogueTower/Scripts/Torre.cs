// Torre: disparo, producción de recursos, mejoras y modelo procedural de cada tipo
// (port de la clase Tower de juego3d.py).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueTower
{
    public class Torre
    {
        public readonly Partida s;
        public readonly TorreDatos stats;
        public readonly string tipo;
        public readonly int gx, gy, alt;
        public readonly Transform tr;
        public int level = 1;
        public int damage, cooldown, produccion;
        public float range, rangeSq;
        int timer;
        float h, boca, retroceso;
        Transform modelo, cabeza, canon, pips;
        GameObject aro;
        readonly List<Action<float>> anims = new List<Action<float>>();
        // Modelo de Blender/KayKit (null = modelo por código)
        InstanciaArte arte;
        Transform bocaArte;
        float disparo, tAnterior = -1;

        public Vector3 Pos => tr.position;

        public Torre(Partida s, int gx, int gy, string tipo)
        {
            this.s = s; this.gx = gx; this.gy = gy; this.tipo = tipo;
            stats = Datos.Torres[tipo];
            alt = s.mapa.Altura(gx, gy);
            tr = Piezas.Nueva(s.raizTorres, "Torre_" + tipo).transform;
            tr.position = Mapa.PosCelda(gx, gy, alt * Datos.ALTURA_PASO);
            produccion = stats.produceCantidad;
            if (stats.almacenaRecurso == "oro") s.capOro += stats.almacenaCantidad;
            else if (stats.almacenaRecurso == "mana") s.capMana += stats.almacenaCantidad;
            AplicarMejorasGlobales();
            ConstruirModelo();
            var col = tr.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.7f, 0);
            col.size = new Vector3(0.9f, 1.6f, 0.9f);
            tr.gameObject.AddComponent<RefTorre>().torre = this;
            Sonidos.Play("build");
        }

        void AplicarMejorasGlobales()
        {
            Datos.StatsTorre(stats, Perfil.Actual, out damage, out int rangoPx, out cooldown);
            // Bonus de altura: +1 de rango por cada nivel de altura de la celda
            range = rangoPx * Datos.PX + (stats.rango > 0 ? alt : 0);
            rangeSq = range * range;
        }

        public int CostoMejora => Datos.CostoMejora(stats.costo, level);

        public void Mejorar()
        {
            level++;
            if (stats.produceRecurso != null)
            {
                produccion = (int)(produccion * 1.5f + 0.5f);
                cooldown = Mathf.Max(30, (int)(cooldown * 0.92f));
            }
            else if (stats.almacenaRecurso != null)
            {
                if (stats.almacenaRecurso == "oro") s.capOro += stats.almacenaCantidad / 2;
                else s.capMana += stats.almacenaCantidad / 2;
            }
            else
            {
                Datos.MejorarCombate(ref damage, ref cooldown);
                range *= Datos.FACTOR_RANGO_MEJORA;
                rangeSq = range * range;
                aro.transform.localScale = new Vector3(range * 2, 1, range * 2);
            }
            DecorarNivel();
            float ang = (level - 2) * 0.8f;
            P(pips, Mallas.Diamante, new Vector3(Mathf.Cos(ang) * 0.3f, 0, Mathf.Sin(ang) * 0.3f), new Vector3(0.1f, 0.16f, 0.1f), Datos.C(255, 215, 0), true);
            Sonidos.Play("build");
            s.efectos.AddBurst(Pos + new Vector3(0, h * 0.6f, 0), Datos.C(255, 215, 0), 8);
        }

        public void Seleccionar(bool si) { if (aro) aro.SetActive(si); }

        public bool PuedeAtacar(Enemigo e)
        {
            float dx = e.Pos.x - Pos.x, dz = e.Pos.z - Pos.z;
            return dx * dx + dz * dz <= rangeSq;
        }

        void Producir(string recurso)
        {
            var arriba = new Vector3(0, h + 0.4f, 0);
            if (recurso == "oro")
            {
                int gan = Mathf.Max(0, Mathf.Min(produccion, s.capOro - s.money));
                if (gan > 0) { s.money += gan; s.efectos.AddTexto(Pos + arriba, "+$" + gan, Datos.C(255, 215, 0)); }
            }
            else
            {
                int gan = Mathf.Max(0, Mathf.Min(produccion, s.capMana - s.mana));
                if (gan > 0) { s.mana += gan; s.efectos.AddTexto(Pos + arriba, "+" + gan, Datos.C(120, 200, 255)); }
            }
        }

        /// <summary>Un tick de simulación.</summary>
        public void Paso()
        {
            if (stats.almacenaRecurso != null) return;
            if (timer > 0) { timer--; return; }
            if (stats.produceRecurso != null)
            {
                Producir(stats.produceRecurso);
                timer = cooldown;
                return;
            }
            Enemigo target = null;
            foreach (var e in s.enemigos)
                if (PuedeAtacar(e) && (target == null || e.progress > target.progress)) target = e;
            if (target == null) { timer = 8; return; }
            if (cabeza != null && tipo != "hielo")
                cabeza.rotation = Quaternion.Euler(0, Mathf.Atan2(target.Pos.x - Pos.x, target.Pos.z - Pos.z) * Mathf.Rad2Deg, 0);
            if (tipo == "canon") retroceso = 1f;
            disparo = 1f;
            var origen = bocaArte != null ? bocaArte.position : Pos + new Vector3(0, boca * modelo.localScale.y, 0);
            if (arte != null && tipo == "canon") s.efectos.AddBurst(origen, Datos.C(255, 200, 120), 5);
            s.proyectiles.Add(new Proyectil(s, origen, target, damage, tipo));
            timer = cooldown;
            Sonidos.Play(Datos.SonidoDisparo(tipo));
        }

        /// <summary>Animaciones decorativas (cada frame, no afectan a la lógica).</summary>
        public void Animar(float t)
        {
            float dt = tAnterior < 0 ? 0 : Mathf.Clamp(t - tAnterior, 0, 0.1f);
            tAnterior = t;
            disparo = Mathf.Max(0, disparo - dt * 4f);
            t += gx * 0.37f;
            foreach (var a in anims) a(t);
        }

        public void Destruir() { if (tr) UnityEngine.Object.Destroy(tr.gameObject); }

        // ---------------- Modelos ----------------
        static MeshRenderer P(Transform padre, Mesh m, Vector3 pos, Vector3 esc, Color32 c, bool sinLuz = false, Vector3 rot = default)
            => Piezas.P(padre, m, pos, esc, c, sinLuz, rot);
        static MeshRenderer P(Transform padre, Mesh m, Vector3 pos, float esc, Color32 c, bool sinLuz = false, Vector3 rot = default)
            => Piezas.P(padre, m, pos, Vector3.one * esc, c, sinLuz, rot);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Color32 T(Color32 c, float t) => Materiales.Tinte(c, t);

        void ConstruirModelo()
        {
            modelo = Piezas.Nueva(tr, "Modelo").transform;
            if (!ConstruirArte())
            switch (tipo)
            {
                case "arquera": TorreArquera(modelo); break;
                case "canon": TorreCanon(modelo); break;
                case "hielo": TorreHielo(modelo); break;
                case "veneno": TorreVeneno(modelo); break;
                case "fuego": TorreFuego(modelo); break;
                case "magia": TorreMagia(modelo); break;
                case "mina": TorreMina(modelo); break;
                case "pozo": TorrePozo(modelo); break;
                case "alm_oro": TorreAlmOro(modelo); break;
                case "alm_mana": TorreAlmMana(modelo); break;
            }
            P(tr, Mallas.Disco, V(0, 0.02f, 0), V(1.25f, 1, 1.25f), Datos.C(0, 0, 0, 85), true);
            pips = Piezas.Nueva(tr, V(0, h + 0.22f, 0)).transform;
            aro = Piezas.Nueva(tr, "Aro");
            aro.transform.localPosition = V(0, 0.06f, 0);
            aro.transform.localScale = V(Mathf.Max(range * 2, 1.2f), 1, Mathf.Max(range * 2, 1.2f));
            P(aro.transform, Mallas.Disco, Vector3.zero, Vector3.one, Datos.C(255, 235, 130, 45), true);
            P(aro.transform, Mallas.Aro, V(0, 0.01f, 0), Vector3.one, Datos.C(255, 235, 130, 170), true);
            aro.SetActive(false);
        }

        /// <summary>Modelo de Blender/KayKit (Resources/ArteTorres). false si no está: se usa el de código.</summary>
        bool ConstruirArte()
        {
            var m = ModeloArte.Cargar(tipo);
            if (m == null) return false;
            arte = m.Instanciar(modelo);
            arte.MostrarNivel(level);
            h = arte.alto;
            cabeza = arte.Uno("Cabeza");
            canon = arte.Uno("Canon");
            bocaArte = arte.Uno("Boca");
            boca = bocaArte != null ? bocaArte.position.y - tr.position.y : h * 0.8f;
            var animar = arte.Animaciones(tipo == "magia" ? 120f : 30f);
            anims.Add(t => animar(t, disparo));
            if (canon != null && bocaArte != null)
            {
                // Retroceso a lo largo del cañón (de la boca hacia atrás)
                var c = canon;
                var p0 = c.localPosition;
                var dir = (c.parent.InverseTransformPoint(bocaArte.position) - p0).normalized;
                anims.Add(t =>
                {
                    float r = retroceso * retroceso;
                    c.localPosition = p0 - dir * 0.12f * r;
                });
            }
            if (cabeza != null && tipo == "arquera")
            {
                var c = cabeza;
                var p0 = c.localPosition;
                anims.Add(t => c.localPosition = p0 + new Vector3(0, Mathf.Sin(t * 2f) * 0.005f, 0));
            }
            anims.Add(t => { if (retroceso > 0) retroceso = Mathf.Max(0, retroceso - 0.06f); });
            if (tipo == "fuego" || tipo == "magia" || tipo == "hielo")
            {
                var luz = Piezas.Nueva(modelo, new Vector3(0, boca, 0)).AddComponent<Light>();
                luz.type = LightType.Point;
                luz.color = tipo == "fuego" ? new Color(1f, 0.5f, 0.15f) : tipo == "magia" ? new Color(0.8f, 0.45f, 1f) : new Color(0.5f, 0.85f, 1f);
                luz.range = 3f;
                luz.intensity = tipo == "hielo" ? 0.8f : 1.4f;
            }
            return true;
        }

        void Plinto(Transform m, Color32 piedra, float r = 0.42f)
        {
            P(m, Mallas.Cilindro(8), Vector3.zero, V(r * 2 + 0.14f, 0.1f, r * 2 + 0.14f), T(piedra, -0.18f));
            P(m, Mallas.Cilindro(8), V(0, 0.1f, 0), V(r * 2, 0.1f, r * 2), T(piedra, -0.06f));
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.3f + 0.4f;
                P(m, Mallas.Icosfera, V(Mathf.Cos(a) * (r + 0.1f), 0.04f, Mathf.Sin(a) * (r + 0.1f)), V(0.07f, 0.045f, 0.06f), T(piedra, -0.1f + 0.04f * (k % 3)));
            }
        }

        void Almenas(Transform m, float y, float r, Color32 col, int n = 8, float tam = 0.12f)
        {
            for (int k = 0; k < n; k++)
            {
                float a = k * 2 * Mathf.PI / n;
                P(m, Mallas.Cubo, V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), V(tam, tam * 1.2f, tam), col, rot: V(0, -a * Mathf.Rad2Deg, 0));
            }
        }

        void Bandas(Transform m, float[] ys, float r, Color32 col, int lados = 8)
        {
            foreach (var y in ys) P(m, Mallas.Cilindro(lados), V(0, y, 0), V(r * 2 + 0.04f, 0.05f, r * 2 + 0.04f), col);
        }

        void TorreArquera(Transform m)
        {
            Color32 madera = Datos.C(122, 84, 48), maderaC = Datos.C(160, 116, 70);
            Plinto(m, Datos.C(140, 134, 124));
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    P(m, Mallas.Cilindro(6), V(0.29f * sx, 0.18f, 0.29f * sz), V(0.1f, 1.32f, 0.1f), madera, rot: V(-4 * sz, 0, 4 * sx));
            foreach (var (ry, ox, oz) in new[] { (0f, 0f, 0.29f), (0f, 0f, -0.29f), (90f, 0.29f, 0f), (90f, -0.29f, 0f) })
                foreach (float giro in new[] { 40f, -40f })
                {
                    var e = Piezas.Nueva(m, V(ox, 0.78f, oz), V(0, ry, 0)).transform;
                    P(e, Mallas.Cubo, Vector3.zero, V(0.75f, 0.05f, 0.04f), T(madera, -0.05f), rot: V(0, 0, giro));
                }
            P(m, Mallas.Cubo, V(0, 1.47f, 0), V(0.86f, 0.09f, 0.86f), maderaC);
            foreach (var (x, z, sx, sz) in new[] { (0f, 0.41f, 0.86f, 0.04f), (0f, -0.41f, 0.86f, 0.04f), (0.41f, 0f, 0.04f, 0.86f), (-0.41f, 0f, 0.04f, 0.86f) })
                P(m, Mallas.Cubo, V(x, 1.66f, z), V(sx, 0.05f, sz), madera);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    P(m, Mallas.Cubo, V(0.4f * sx, 1.85f, 0.4f * sz), V(0.06f, 0.8f, 0.06f), madera);
            P(m, Mallas.Cono(4), V(0, 2.42f, 0), V(1.25f, 0.6f, 1.25f), Datos.C(165, 58, 42), rot: V(0, 45, 0));
            P(m, Mallas.Cubo, V(0, 2.85f, 0), V(0.03f, 0.4f, 0.03f), madera);
            var bandera = Piezas.Nueva(m, V(0, 2.95f, 0)).transform;
            P(bandera, Mallas.Quad, V(0.13f, 0, 0), V(0.24f, 0.14f, 1), Datos.C(60, 110, 200), true);
            anims.Add(t => bandera.localEulerAngles = V(0, Mathf.Sin(t * 3) * 25, 0));
            cabeza = Piezas.Nueva(m, V(0, 1.52f, 0)).transform;
            P(cabeza, Mallas.Cilindro(6), Vector3.zero, V(0.2f, 0.28f, 0.2f), Datos.C(60, 110, 55));
            P(cabeza, Mallas.Esfera, V(0, 0.36f, 0), 0.15f, Datos.C(236, 196, 160));
            P(cabeza, Mallas.Cono(6), V(0, 0.47f, -0.01f), V(0.19f, 0.17f, 0.19f), Datos.C(45, 90, 45));
            for (int k = 0; k < 5; k++)
            {
                float a = (k - 2) * 0.45f;
                P(cabeza, Mallas.Cubo, V(0, 0.22f + Mathf.Sin(a) * 0.16f, 0.17f + Mathf.Cos(a) * 0.05f), V(0.025f, 0.07f, 0.025f), T(madera, -0.1f), rot: V(a * Mathf.Rad2Deg, 0, 0));
            }
            h = 3.0f; boca = 1.85f;
        }

        void TorreCanon(Transform m)
        {
            Color32 piedra = Datos.C(108, 108, 118), piedraC = Datos.C(140, 140, 150), metal = Datos.C(48, 48, 56);
            Plinto(m, piedra);
            P(m, Mallas.Cilindro(12), V(0, 0.2f, 0), V(0.86f, 0.55f, 0.86f), piedra);
            Bandas(m, new[] { 0.36f, 0.62f }, 0.43f, piedraC, 12);
            P(m, Mallas.Cilindro(12), V(0, 0.75f, 0), V(0.98f, 0.1f, 0.98f), piedraC);
            Almenas(m, 0.92f, 0.42f, piedraC, 10, 0.13f);
            P(m, Mallas.Cubo, V(0, 0.45f, 0.43f), V(0.2f, 0.24f, 0.04f), Datos.C(30, 26, 24));
            cabeza = Piezas.Nueva(m, V(0, 0.85f, 0)).transform;
            P(cabeza, Mallas.Cubo, V(0, 0.09f, -0.03f), V(0.4f, 0.14f, 0.5f), Datos.C(112, 76, 44));
            for (int sx = -1; sx <= 1; sx += 2)
                P(cabeza, Mallas.Cilindro(10), V(0.2f * sx, 0.08f, 0.08f), V(0.26f, 0.06f, 0.26f), Datos.C(90, 60, 34), rot: V(0, 0, 90));
            canon = Piezas.Nueva(cabeza, V(0, 0.24f, 0), V(-12, 0, 0)).transform;
            P(canon, Mallas.Cilindro(12), V(0, 0, -0.25f), V(0.22f, 0.78f, 0.22f), metal, rot: V(90, 0, 0));
            P(canon, Mallas.Cilindro(12), V(0, 0, 0.45f), V(0.27f, 0.1f, 0.27f), T(metal, 0.08f), rot: V(90, 0, 0));
            P(canon, Mallas.Cilindro(12), V(0, 0, -0.05f), V(0.25f, 0.06f, 0.25f), Datos.C(150, 120, 60), rot: V(90, 0, 0));
            P(canon, Mallas.Esfera, V(0, 0, -0.27f), 0.16f, metal);
            foreach (var (x, z, k) in new[] { (0.28f, -0.3f, 0), (0.34f, -0.2f, 1), (0.31f, -0.25f, 2) })
                P(m, Mallas.Esfera, V(x, 0.86f + (k == 2 ? 0.08f : 0), z), 0.1f, metal);
            anims.Add(t =>
            {
                if (retroceso > 0) retroceso = Mathf.Max(0, retroceso - 0.08f);
                canon.localPosition = V(0, 0.24f, -0.14f * retroceso);
            });
            h = 1.35f; boca = 1.1f;
        }

        void TorreHielo(Transform m)
        {
            Color32 piedra = Datos.C(150, 170, 190), nieve = Datos.C(236, 246, 255);
            Plinto(m, T(piedra, -0.1f));
            P(m, Mallas.Cilindro(6), V(0, 0.2f, 0), V(0.66f, 0.95f, 0.66f), piedra);
            P(m, Mallas.Cilindro(6), V(0, 0.2f, 0), V(0.72f, 0.22f, 0.72f), T(piedra, -0.12f));
            Bandas(m, new[] { 0.62f }, 0.33f, T(piedra, 0.12f), 6);
            P(m, Mallas.Cilindro(6), V(0, 1.12f, 0), V(0.86f, 0.12f, 0.86f), nieve);
            for (int k = 0; k < 9; k++)
            {
                float a = k * 2 * Mathf.PI / 9;
                P(m, Mallas.Cono(4), V(Mathf.Cos(a) * 0.38f, 1.03f, Mathf.Sin(a) * 0.38f), V(0.06f, 0.16f + 0.06f * (k % 3), 0.06f), Datos.C(200, 235, 255), rot: V(180, 0, 0));
            }
            foreach (var (x, z) in new[] { (0.18f, 0.31f), (-0.3f, -0.1f) })
                P(m, Mallas.Icosfera, V(x, 0.5f, z), V(0.08f, 0.05f, 0.05f), nieve);
            cabeza = Piezas.Nueva(m, V(0, 1.25f, 0)).transform;
            P(cabeza, Mallas.Diamante, V(0, 0.42f, 0), V(0.28f, 0.8f, 0.28f), Datos.C(150, 225, 255), true);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2 + 0.4f;
                P(cabeza, Mallas.Diamante, V(Mathf.Cos(a) * 0.18f, 0.2f, Mathf.Sin(a) * 0.18f), V(0.13f, 0.42f, 0.13f), Datos.C(200, 240, 255), true,
                  V(Mathf.Sin(a) * 28, 0, -Mathf.Cos(a) * 28));
            }
            var cab = cabeza;
            anims.Add(t => cab.localEulerAngles = V(0, t * 25, 0));
            h = 2.15f; boca = 1.7f;
        }

        void TorreVeneno(Transform m)
        {
            Color32 piedra = Datos.C(84, 98, 80), musgo = Datos.C(70, 130, 60), hierro = Datos.C(52, 50, 56), verde = Datos.C(110, 255, 90);
            Plinto(m, piedra);
            P(m, Mallas.Cilindro(8), V(0, 0.2f, 0), V(0.64f, 0.78f, 0.64f), piedra);
            Bandas(m, new[] { 0.35f, 0.8f }, 0.32f, Datos.C(90, 64, 40), 8);
            for (int k = 0; k < 7; k++)
            {
                float a = k * 0.9f;
                P(m, Mallas.Icosfera, V(Mathf.Cos(a) * 0.31f, 0.3f + (k % 3) * 0.2f, Mathf.Sin(a) * 0.31f), V(0.08f, 0.06f, 0.08f), T(musgo, 0.05f * (k % 2)));
            }
            P(m, Mallas.Cilindro(10), V(0, 0.98f, 0), V(0.62f, 0.3f, 0.62f), hierro);
            P(m, Mallas.Cilindro(10), V(0, 1.25f, 0), V(0.7f, 0.06f, 0.7f), T(hierro, 0.1f));
            P(m, Mallas.Cilindro(10), V(0, 1.27f, 0), V(0.56f, 0.02f, 0.56f), verde, true);
            for (int sx = -1; sx <= 1; sx += 2) P(m, Mallas.Cubo, V(0.36f * sx, 1.15f, 0), V(0.04f, 0.12f, 0.12f), hierro);
            P(m, Mallas.Cilindro(6), V(0.3f, 0.55f, 0.12f), V(0.07f, 0.6f, 0.07f), Datos.C(120, 110, 70));
            P(m, Mallas.Esfera, V(0.3f, 0.5f, 0.12f), 0.08f, verde, true);
            var burbujas = new Transform[3];
            for (int k = 0; k < 3; k++) burbujas[k] = P(m, Mallas.Esfera, V(0, 1.3f, 0), 0.07f, Datos.C(160, 255, 130), true).transform;
            anims.Add(t =>
            {
                for (int k = 0; k < 3; k++)
                {
                    float f = Mathf.Repeat(t * 0.7f + k / 3f, 1f);
                    burbujas[k].localPosition = V(Mathf.Cos(k * 2.1f) * 0.12f, 1.28f + f * 0.4f, Mathf.Sin(k * 2.1f) * 0.12f);
                    burbujas[k].localScale = Vector3.one * (0.08f * (1 - f) + 0.02f);
                }
            });
            h = 1.7f; boca = 1.45f;
        }

        void TorreFuego(Transform m)
        {
            Color32 basalto = Datos.C(58, 46, 48), lava = Datos.C(255, 110, 30);
            Plinto(m, T(basalto, 0.1f));
            P(m, Mallas.Cilindro(6), V(0, 0.2f, 0), V(0.7f, 1.05f, 0.7f), basalto);
            P(m, Mallas.Cilindro(6), V(0, 0.2f, 0), V(0.78f, 0.25f, 0.78f), T(basalto, -0.1f));
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3 + Mathf.PI / 6;
                P(m, Mallas.Cubo, V(Mathf.Cos(a) * 0.31f, 0.62f + (k % 2) * 0.12f, Mathf.Sin(a) * 0.31f), V(0.05f, 0.38f, 0.03f), lava, true,
                  V(0, -a * Mathf.Rad2Deg + 90, 8 * (k % 2 == 1 ? 1 : -1)));
            }
            Bandas(m, new[] { 1.0f }, 0.36f, T(lava, -0.25f), 6);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2 + Mathf.PI / 4;
                P(m, Mallas.Cono(5), V(Mathf.Cos(a) * 0.36f, 1.38f, Mathf.Sin(a) * 0.36f), V(0.09f, 0.32f, 0.09f), Datos.C(40, 34, 36), rot: V(Mathf.Sin(a) * 25, 0, -Mathf.Cos(a) * 25));
            }
            P(m, Mallas.Cono(8), V(0, 1.38f, 0), V(0.78f, 0.36f, 0.78f), Datos.C(40, 36, 40), rot: V(180, 0, 0));
            P(m, Mallas.Cilindro(8), V(0, 1.54f, 0), V(0.7f, 0.04f, 0.7f), Datos.C(255, 80, 20), true);
            var llamas = new List<(Transform, float, float)>();
            foreach (var (x, z, r, hh, col, off) in new[] {
                (0f, 0f, 0.3f, 0.62f, Datos.C(255, 90, 20), 0f), (0.12f, 0.08f, 0.2f, 0.42f, Datos.C(255, 120, 30), 0.7f),
                (-0.12f, -0.06f, 0.2f, 0.46f, Datos.C(255, 120, 30), 1.9f), (0.02f, -0.02f, 0.18f, 0.44f, Datos.C(255, 190, 60), 1.3f),
                (0f, 0.02f, 0.1f, 0.3f, Datos.C(255, 245, 170), 2.1f) })
                llamas.Add((P(m, Mallas.Cono(5), V(x, 1.56f + hh / 2, z), V(r, hh, r), col, true).transform, hh, off));
            for (int k = 0; k < 3; k++)
                P(m, Mallas.Diamante, V(Mathf.Cos(k * 2.1f) * 0.22f, 1.6f, Mathf.Sin(k * 2.1f) * 0.22f), 0.06f, Datos.C(255, 200, 80), true);
            anims.Add(t =>
            {
                foreach (var (e, hh, off) in llamas)
                {
                    float f = 1 + Mathf.Sin(t * 13 + off) * 0.14f + Mathf.Sin(t * 7.3f + off * 2) * 0.1f;
                    var sc = e.localScale; sc.y = hh * f; e.localScale = sc;
                    var p = e.localPosition; p.y = 1.56f + hh * f / 2; e.localPosition = p;
                    e.localEulerAngles = V(0, t * 60 + off * 40, 0);
                }
            });
            // Mejora: luz de las llamas
            var luz = Piezas.Nueva(m, V(0, 1.9f, 0)).AddComponent<Light>();
            luz.type = LightType.Point; luz.color = new Color(1f, 0.5f, 0.15f); luz.range = 3f; luz.intensity = 1.5f;
            h = 2.3f; boca = 1.85f;
        }

        void TorreMagia(Transform m)
        {
            Color32 piedra = Datos.C(96, 72, 130), oro = Datos.C(230, 190, 80);
            Plinto(m, Datos.C(110, 100, 125));
            P(m, Mallas.Cilindro(8), V(0, 0.2f, 0), V(0.56f, 1.3f, 0.56f), piedra);
            P(m, Mallas.Cilindro(8), V(0, 0.2f, 0), V(0.64f, 0.2f, 0.64f), T(piedra, -0.12f));
            Bandas(m, new[] { 0.62f, 1.05f, 1.45f }, 0.28f, oro, 8);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2;
                P(m, Mallas.Cubo, V(Mathf.Cos(a) * 0.285f, 0.85f, Mathf.Sin(a) * 0.285f), V(0.08f, 0.12f, 0.02f), Datos.C(230, 150, 255), true, V(0, -a * Mathf.Rad2Deg + 90, 0));
            }
            P(m, Mallas.Cono(8), V(0, 1.72f, 0), V(0.62f, 0.5f, 0.62f), Datos.C(70, 50, 110));
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2 + Mathf.PI / 4;
                P(m, Mallas.Cono(4), V(Mathf.Cos(a) * 0.16f, 2.0f, Mathf.Sin(a) * 0.16f), V(0.05f, 0.3f, 0.05f), oro, rot: V(Mathf.Sin(a) * 30, 0, -Mathf.Cos(a) * 30));
            }
            var orbe = Piezas.Nueva(m, V(0, 2.35f, 0)).transform;
            P(orbe, Mallas.Diamante, Vector3.zero, V(0.3f, 0.52f, 0.3f), Datos.C(225, 130, 255), true);
            var anillo = Piezas.Nueva(orbe, "Anillo").transform;
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3;
                P(anillo, Mallas.Esfera, V(Mathf.Cos(a) * 0.36f, 0, Mathf.Sin(a) * 0.36f), 0.06f, Datos.C(255, 200, 255), true);
            }
            anims.Add(t =>
            {
                orbe.localPosition = V(0, 2.35f + Mathf.Sin(t * 2.5f) * 0.08f, 0);
                orbe.localEulerAngles = V(0, t * 70, 0);
                anillo.localEulerAngles = V(25 + Mathf.Sin(t) * 10, -t * 160 - t * 70, 0);
            });
            var luz = Piezas.Nueva(m, V(0, 2.35f, 0)).AddComponent<Light>();
            luz.type = LightType.Point; luz.color = new Color(0.8f, 0.45f, 1f); luz.range = 3f; luz.intensity = 1.2f;
            h = 2.7f; boca = 2.35f;
        }

        void TorreMina(Transform m)
        {
            Color32 roca = Datos.C(126, 112, 98), madera = Datos.C(120, 82, 46), oro = Datos.C(255, 205, 70);
            foreach (var (x, y, z, r) in new[] { (0f, 0.25f, -0.1f, 0.38f), (-0.25f, 0.18f, 0.05f, 0.28f), (0.26f, 0.17f, 0.02f, 0.27f), (0.05f, 0.5f, -0.15f, 0.26f) })
                P(m, Mallas.Icosfera, V(x, y, z), V(r, r * 0.85f, r), T(roca, Rnd.Uniforme(-0.05f, 0.05f)));
            foreach (var (x, z) in new[] { (0.18f, -0.05f), (-0.2f, 0.15f) }) P(m, Mallas.Diamante, V(x, 0.45f, z), 0.09f, oro, true);
            P(m, Mallas.Cubo, V(0, 0.22f, 0.2f), V(0.3f, 0.38f, 0.1f), Datos.C(20, 16, 14));
            for (int sx = -1; sx <= 1; sx += 2) P(m, Mallas.Cubo, V(0.18f * sx, 0.22f, 0.26f), V(0.06f, 0.46f, 0.06f), madera);
            P(m, Mallas.Cubo, V(0, 0.46f, 0.26f), V(0.46f, 0.06f, 0.08f), madera);
            for (int sx = -1; sx <= 1; sx += 2) P(m, Mallas.Cubo, V(0.08f * sx, 0.02f, 0.42f), V(0.02f, 0.02f, 0.36f), Datos.C(90, 90, 96));
            P(m, Mallas.Cubo, V(0, 0.13f, 0.46f), V(0.24f, 0.13f, 0.2f), Datos.C(96, 70, 46));
            for (int k = 0; k < 4; k++) P(m, Mallas.Diamante, V(-0.06f + (k % 2) * 0.12f, 0.22f, 0.42f + (k / 2) * 0.08f), 0.07f, oro, true);
            P(m, Mallas.Cubo, V(-0.3f, 0.2f, 0.32f), V(0.03f, 0.34f, 0.03f), madera, rot: V(0, 0, 25));
            P(m, Mallas.Cubo, V(-0.36f, 0.35f, 0.32f), V(0.2f, 0.03f, 0.03f), Datos.C(110, 110, 120), rot: V(0, 0, 25));
            h = 1.0f; boca = 0.8f;
        }

        void TorrePozo(Transform m)
        {
            Color32 piedra = Datos.C(130, 130, 140), madera = Datos.C(112, 78, 46);
            P(m, Mallas.Cilindro(12), Vector3.zero, V(0.76f, 0.4f, 0.76f), piedra);
            P(m, Mallas.Cilindro(12), V(0, 0.38f, 0), V(0.82f, 0.06f, 0.82f), T(piedra, 0.08f));
            P(m, Mallas.Cilindro(12), V(0, 0.33f, 0), V(0.6f, 0.06f, 0.6f), Datos.C(90, 200, 255), true);
            for (int sx = -1; sx <= 1; sx += 2) P(m, Mallas.Cubo, V(0.36f * sx, 0.7f, 0), V(0.07f, 0.7f, 0.07f), madera);
            P(m, Mallas.Cilindro(8), V(0.36f, 0.86f, 0), V(0.08f, 0.72f, 0.08f), T(madera, -0.1f), rot: V(0, 0, 90));
            P(m, Mallas.Cono(4), V(0, 1.22f, 0), V(1.0f, 0.42f, 0.7f), Datos.C(60, 90, 160), rot: V(0, 45, 0));
            P(m, Mallas.Cubo, V(0.03f, 0.62f, 0), V(0.02f, 0.45f, 0.02f), Datos.C(90, 70, 50));
            P(m, Mallas.Cilindro(8), V(0.03f, 0.36f, 0), V(0.1f, 0.1f, 0.1f), madera);
            var orbe = P(m, Mallas.Esfera, V(0, 0.65f, 0), 0.2f, Datos.C(120, 220, 255), true).transform;
            anims.Add(t => orbe.localPosition = V(0, 0.62f + Mathf.Sin(t * 3) * 0.07f, 0));
            h = 1.45f; boca = 1.0f;
        }

        void TorreAlmOro(Transform m)
        {
            Color32 madera = Datos.C(120, 84, 48), yeso = Datos.C(226, 210, 180), oro = Datos.C(255, 210, 80);
            P(m, Mallas.Cubo, V(0, 0.06f, 0), V(0.86f, 0.12f, 0.72f), Datos.C(120, 116, 110));
            P(m, Mallas.Cubo, V(0, 0.4f, 0), V(0.76f, 0.56f, 0.62f), yeso);
            for (int sx = -1; sx <= 1; sx += 2) P(m, Mallas.Cubo, V(0.37f * sx, 0.4f, 0.31f), V(0.05f, 0.56f, 0.03f), madera);
            P(m, Mallas.Cubo, V(0, 0.66f, 0.31f), V(0.78f, 0.05f, 0.03f), madera);
            P(m, Mallas.Cubo, V(0, 0.3f, 0.32f), V(0.22f, 0.36f, 0.02f), T(madera, -0.1f));
            for (int sg = -1; sg <= 1; sg += 2) P(m, Mallas.Cubo, V(0.19f * sg, 0.82f, 0), V(0.48f, 0.06f, 0.74f), Datos.C(170, 60, 44), rot: V(0, 0, 32 * sg));
            for (int k = 0; k < 3; k++) P(m, Mallas.Cilindro(10), V(-0.25f + k * 0.08f, 0.12f, 0.44f), V(0.09f, 0.05f + 0.05f * k, 0.09f), oro);
            P(m, Mallas.Icosfera, V(0.3f, 0.2f, 0.42f), V(0.12f, 0.12f, 0.1f), Datos.C(200, 180, 130));
            P(m, Mallas.Diamante, V(0.3f, 0.33f, 0.42f), 0.06f, oro, true);
            h = 1.1f; boca = 0.9f;
        }

        void TorreAlmMana(Transform m)
        {
            Color32 piedra = Datos.C(78, 64, 120), brillo = Datos.C(140, 200, 255);
            Plinto(m, Datos.C(100, 96, 120));
            P(m, Mallas.Cilindro(6), V(0, 0.2f, 0), V(0.62f, 0.95f, 0.62f), piedra);
            foreach (float y in new[] { 0.45f, 0.85f }) P(m, Mallas.Cilindro(6), V(0, y, 0), V(0.66f, 0.05f, 0.66f), brillo, true);
            P(m, Mallas.Cono(6), V(0, 1.27f, 0), V(0.7f, 0.24f, 0.7f), T(piedra, -0.1f));
            var orbe = Piezas.Nueva(m, V(0, 1.62f, 0)).transform;
            P(orbe, Mallas.Diamante, Vector3.zero, V(0.24f, 0.42f, 0.24f), brillo, true);
            anims.Add(t =>
            {
                orbe.localEulerAngles = V(0, t * 40, 0);
                orbe.localPosition = V(0, 1.62f + Mathf.Sin(t * 2) * 0.05f, 0);
            });
            h = 1.95f; boca = 1.4f;
        }

        /// <summary>Lo que se añade al subir de nivel: crece un poco, remaches dorados y estandartes.</summary>
        void DecorarNivel()
        {
            float esc = 1 + (level - 1) * 0.045f;
            modelo.localScale = Vector3.one * esc;
            pips.localPosition = V(0, h * esc + 0.22f, 0);
            if (arte != null) { arte.MostrarNivel(level); return; }
            if (level == 2)
            {
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4 + Mathf.PI / 8;
                    P(modelo, Mallas.Diamante, V(Mathf.Cos(a) * 0.45f, 0.2f, Mathf.Sin(a) * 0.45f), V(0.07f, 0.09f, 0.07f), Datos.C(255, 215, 0), true);
                }
            }
            else if (level == 3)
            {
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    P(modelo, Mallas.Cubo, V(0.46f * sx, 0.55f, 0), V(0.03f, 0.7f, 0.03f), Datos.C(90, 64, 40));
                    P(modelo, Mallas.Quad, V(0.46f * sx, 0.68f, 0.02f), V(0.16f, 0.34f, 1), stats.colorTop, true, V(0, 90, 0));
                }
            }
        }
    }

    /// <summary>Permite saber qué torre hay bajo el ratón con un raycast.</summary>
    public class RefTorre : MonoBehaviour { public Torre torre; }
}
