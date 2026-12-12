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
        readonly Transform tr;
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
            switch (tipo)
            {
                case "arquera":
                    Piezas.P(tr, Mallas.Cubo, Vector3.zero, new Vector3(0.04f, 0.04f, 0.5f), Datos.C(120, 84, 48));
                    Piezas.P(tr, Mallas.Cono(4), new Vector3(0, 0, 0.27f), new Vector3(0.09f, 0.1f, 0.09f), Datos.C(200, 200, 210), rot: new Vector3(90, 0, 0));
                    Piezas.P(tr, Mallas.Cubo, new Vector3(0, 0, -0.21f), new Vector3(0.14f, 0.016f, 0.1f), Datos.C(240, 240, 240));
                    break;
                case "canon":
                    Piezas.P(tr, Mallas.Esfera, Vector3.zero, 0.24f, Datos.C(40, 40, 46));
                    break;
                case "hielo":
                    Piezas.P(tr, Mallas.Diamante, Vector3.zero, new Vector3(0.12f, 0.42f, 0.12f), col, true, new Vector3(90, 0, 0));
                    break;
                case "veneno":
                    Piezas.P(tr, Mallas.Esfera, Vector3.zero, 0.2f, col, true);
                    break;
                case "fuego":
                    Piezas.P(tr, Mallas.Esfera, Vector3.zero, 0.26f, Datos.C(255, 160, 40), true);
                    Piezas.P(tr, Mallas.Esfera, Vector3.zero, 0.16f, Datos.C(255, 240, 160), true);
                    break;
                case "magia":
                    Piezas.P(tr, Mallas.Diamante, Vector3.zero, new Vector3(0.2f, 0.4f, 0.2f), col, true, new Vector3(90, 0, 0));
                    break;
                default:
                    Piezas.P(tr, Mallas.Esfera, Vector3.zero, 0.16f, col, true);
                    break;
            }
            switch (tipo)
            {
                case "canon": estela = Datos.C(120, 118, 115); break;
                case "fuego": estela = Datos.C(255, 120, 30); break;
                case "magia": estela = Datos.C(230, 130, 255); break;
                case "veneno": estela = Datos.C(120, 255, 110); break;
                case "hielo": estela = Datos.C(200, 240, 255); break;
            }
        }

        public void Paso()
        {
            if (!activo || target.eliminado || target.Muerto) { activo = false; return; }
            var objetivo = target.Pos + new Vector3(0, target.r, 0);
            var delta = objetivo - tr.position;
            float dist = delta.magnitude;
            if (dist < speed || dist == 0) { Impacto(); activo = false; return; }
            tr.position += delta / dist * speed;
            tr.rotation = Quaternion.LookRotation(delta);
            if (tipo == "magia") tr.Rotate(0, 0, 25 * tick, Space.Self);
            tick++;
            if (estela.HasValue && tick % 3 == 0) s.efectos.AddEstela(tr.position, estela.Value);
        }

        void Impacto()
        {
            var t = target;
            var p = Perfil.Actual;
            t.health -= damage;
            t.destello = 4;
            bool heavy = tipo == "canon" || tipo == "magia";
            s.efectos.AddTexto(t.Pos, damage.ToString(), col, heavy);
            var centro = t.Pos + new Vector3(0, t.r, 0);
            s.efectos.AddBurst(centro, col, heavy ? 5 : 2);
            if (tipo == "canon")
            {
                s.efectos.AddBurst(centro, Datos.C(255, 200, 80), 4);
                s.efectos.AddBurst(centro, Datos.C(110, 105, 100), 4);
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
