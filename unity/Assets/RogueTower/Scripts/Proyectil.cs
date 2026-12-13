// Proyectil teledirigido con forma propia por tipo de torre (port de Projectile en juego3d.py).
using UnityEngine;

namespace RogueTower
{
    public class Proyectil
    {
        readonly Partida s;
        readonly Enemigo target;
        readonly int damage;
        readonly string tipo;
        readonly Color32 col;
        readonly Color32? estela;
        readonly float speed;
        readonly Transform tr, vis;
        float arco, dist0 = -1;   // altura extra de la parábola
        int tick;
        public bool activo = true;

        static Color32 ColorTipo(string tipo)
        {
            switch (tipo)
            {
                case "hielo": return Datos.C(140, 230, 255);
                case "veneno": return Datos.C(100, 255, 100);
                case "fuego": return Datos.C(255, 130, 0);
                case "magia": return Datos.C(255, 100, 255);
                case "canon": return Datos.C(255, 120, 90);
                default: return Datos.C(255, 255, 180);
            }
        }

        public Proyectil(Partida s, Vector3 pos, Enemigo target, int damage, string tipo)
        {
            this.s = s; this.target = target; this.damage = damage; this.tipo = tipo;
            col = ColorTipo(tipo);
            speed = Datos.VelocidadProyectil(tipo) * Datos.PX;
            tr = Piezas.Nueva(s.raizProyectiles, "Proyectil_" + tipo).transform;
            tr.position = pos;
            // Lo que se ve va en "vis": así las balas de cañón y las bolas tóxicas pueden ir en parábola
            vis = Piezas.Nueva(tr, "Vis").transform;
            switch (tipo)
            {
                case "arquera":
                    Piezas.P(vis, Mallas.Cubo, Vector3.zero, new Vector3(0.035f, 0.035f, 0.55f), Datos.C(120, 84, 48));
                    Piezas.P(vis, Mallas.Cono(4), new Vector3(0, 0, 0.3f), new Vector3(0.08f, 0.12f, 0.08f), Datos.C(205, 205, 215), rot: new Vector3(90, 0, 0));
                    for (int k = 0; k < 3; k++)
                        Piezas.P(vis, Mallas.Cubo, new Vector3(0, 0, -0.22f), new Vector3(0.13f, 0.012f, 0.12f), Datos.C(235, 60, 50), rot: new Vector3(0, 0, k * 60));
                    break;
                case "canon":
                    Piezas.P(vis, Mallas.Esfera, Vector3.zero, 0.26f, Datos.C(38, 38, 44));
                    Piezas.P(vis, Mallas.Esfera, new Vector3(0.05f, 0.06f, -0.05f), 0.08f, Datos.C(90, 90, 100));      // brillo
                    Piezas.P(vis, Mallas.Esfera, new Vector3(0, 0.13f, -0.02f), 0.07f, Datos.C(255, 190, 70), true);   // mecha
                    break;
                case "hielo":
                    Piezas.P(vis, Mallas.Diamante, Vector3.zero, new Vector3(0.13f, 0.46f, 0.13f), col, true, new Vector3(90, 0, 0));
                    Piezas.P(vis, Mallas.Diamante, Vector3.zero, new Vector3(0.24f, 0.2f, 0.24f), Datos.C(230, 250, 255, 150), true, new Vector3(90, 45, 0));
                    break;
                case "veneno":
                    Piezas.P(vis, Mallas.Esfera, Vector3.zero, 0.22f, Datos.C(80, 220, 70));
                    Piezas.P(vis, Mallas.Esfera, new Vector3(0.04f, 0.05f, 0.02f), 0.1f, Datos.C(190, 255, 170), true);
                    break;
                case "fuego":
                    Piezas.P(vis, Mallas.Esfera, Vector3.zero, 0.34f, Datos.C(255, 120, 30, 140), true);
                    Piezas.P(vis, Mallas.Esfera, Vector3.zero, 0.24f, Datos.C(255, 170, 50), true);
                    Piezas.P(vis, Mallas.Esfera, Vector3.zero, 0.14f, Datos.C(255, 245, 190), true);
                    break;
                case "magia":
                    Piezas.P(vis, Mallas.Diamante, Vector3.zero, new Vector3(0.2f, 0.42f, 0.2f), col, true, new Vector3(90, 0, 0));
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * Mathf.PI * 2 / 3;
                        Piezas.P(vis, Mallas.Esfera, new Vector3(Mathf.Cos(a) * 0.2f, Mathf.Sin(a) * 0.2f, 0), 0.07f, Datos.C(255, 210, 255), true);
                    }
                    break;
                default:
                    Piezas.P(vis, Mallas.Esfera, Vector3.zero, 0.16f, col, true);
                    break;
            }
            switch (tipo)
            {
                case "canon": estela = Datos.C(120, 118, 115); arco = 0.9f; break;
                case "fuego": estela = Datos.C(255, 120, 30); break;
                case "magia": estela = Datos.C(230, 130, 255); break;
                case "veneno": estela = Datos.C(120, 255, 110); arco = 0.6f; break;
                case "hielo": estela = Datos.C(200, 240, 255); break;
            }
        }

        public void Paso()
        {
            if (!activo || target.eliminado || target.Muerto) { activo = false; return; }
            var objetivo = target.Pos + new Vector3(0, target.r, 0);
            var delta = objetivo - tr.position;
            float dist = delta.magnitude;
            if (dist0 < 0) dist0 = Mathf.Max(dist, 0.01f);
            if (dist < speed || dist == 0) { Impacto(); activo = false; return; }
            tr.position += delta / dist * speed;
            tr.rotation = Quaternion.LookRotation(delta);
            // Parábola: sube y baja según lo recorrido (no cambia cuándo impacta)
            if (arco > 0)
            {
                float k = Mathf.Clamp01(1f - (dist - speed) / dist0);
                vis.localPosition = new Vector3(0, Mathf.Sin(k * Mathf.PI) * arco * Mathf.Min(1f, dist0 / 4f), 0);
            }
            if (tipo == "magia") vis.localRotation = Quaternion.Euler(0, 0, 25 * tick);
            else if (tipo == "fuego") vis.localScale = Vector3.one * (1f + Mathf.Sin(tick * 0.9f) * 0.12f);
            else if (tipo == "canon") vis.Rotate(9, 0, 0, Space.Self);
            tick++;
            var p = vis.position;
            if (estela.HasValue && tick % 3 == 0) s.efectos.AddEstela(p, estela.Value);
            if (tipo == "canon" && tick % 4 == 0) s.efectos.AddHumo(p, Datos.C(170, 165, 160), 0.09f, 16);
            if (tipo == "fuego" && tick % 3 == 0) s.efectos.AddHumo(p, Datos.C(255, 150, 50), 0.12f, 10);
        }

        void Impacto()
        {
            var t = target;
            var p = Perfil.Actual;
            t.health -= damage;
            t.Golpeado();
            bool heavy = tipo == "canon" || tipo == "magia";
            var centro = t.Pos + new Vector3(0, t.r, 0);
            if (t.VisibleEnNiebla)   // dentro de la niebla no se ven ni el número ni el impacto
            {
                s.efectos.AddTexto(t.Pos, damage.ToString(), col, heavy);
                s.efectos.AddImpacto(tipo, centro, col, t.Pos.y);
            }
            if (tipo == "hielo" && !t.data.EsInmune("hielo")) t.freezeTimer = Datos.DURACION_CONGELACION;
            else if (tipo == "veneno" && !t.data.EsInmune("veneno")) { t.poisonStacks++; t.poisonTimer = Datos.DuracionVeneno(p); }
            else if (tipo == "fuego" && !t.data.EsInmune("fuego")) t.fireTimer = Datos.DURACION_FUEGO;
            if (tipo == "magia" && Datos.TieneAreaArcana(p))
            {
                float rad = Datos.RADIO_AREA_ARCANA * Datos.PX;
                foreach (var e in s.enemigos)
                {
                    if (e == t) continue;
                    float dx = e.Pos.x - t.Pos.x, dz = e.Pos.z - t.Pos.z;
                    if (dx * dx + dz * dz < rad * rad)
                    {
                        int splash = Datos.DanoAreaArcana(damage);
                        e.health -= splash;
                        s.efectos.AddTexto(e.Pos, splash.ToString(), Datos.C(200, 50, 200));
                    }
                }
            }
            Sonidos.Play("hit");
        }

        public void Destruir() { if (tr) Object.Destroy(tr.gameObject); }
    }
}
