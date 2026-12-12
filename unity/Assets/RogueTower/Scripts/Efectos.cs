// Textos flotantes (daño, oro) y partículas (estelas y explosiones).
using System.Collections.Generic;
using UnityEngine;

namespace RogueTower
{
    public class Efectos
    {
        class Texto { public Transform t; public TextMesh tm; public float vida; public Color col; }
        class Particula { public Transform t; public Vector3 vel; public float vida; public bool encoge; }

        readonly Transform raiz;
        readonly List<Texto> textos = new List<Texto>();
        readonly List<Particula> parts = new List<Particula>();

        public Efectos(Transform padre) { raiz = Piezas.Nueva(padre, "Efectos").transform; }

        public void AddTexto(Vector3 pos, string texto, Color32 col, bool crit = false)
        {
            if (textos.Count > 14) return;
            var go = Piezas.Nueva(raiz, "Texto");
            go.transform.position = pos + new Vector3(0, 0.4f, 0);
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
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            textos.Add(new Texto { t = go.transform, tm = tm, vida = 55, col = col });
        }

        /// <summary>Partícula de estela: casi quieta, sube un poco y se encoge.</summary>
        public void AddEstela(Vector3 pos, Color32 col)
        {
            if (parts.Count > 90) return;
            var r = Piezas.P(raiz, Mallas.Diamante, pos + new Vector3(Rnd.Uniforme(-0.05f, 0.05f), 0, Rnd.Uniforme(-0.05f, 0.05f)),
                             Rnd.Uniforme(0.07f, 0.12f), col, true);
            parts.Add(new Particula { t = r.transform, vel = new Vector3(0, 0.012f, 0), vida = 14, encoge = true });
        }

        public void AddBurst(Vector3 pos, Color32 col, int n = 6)
        {
            if (parts.Count > 90) return;
            for (int i = 0; i < n; i++)
            {
                var r = Piezas.P(raiz, Mallas.Cubo, pos, Rnd.Uniforme(0.06f, 0.16f), col, true);
                var vel = new Vector3(Rnd.Uniforme(-1, 1), Rnd.Uniforme(0.5f, 2.2f), Rnd.Uniforme(-1, 1)) * 0.05f;
                parts.Add(new Particula { t = r.transform, vel = vel, vida = Rnd.Uniforme(18, 30) });
            }
        }

        /// <summary>Un tick de simulación (60 por segundo a velocidad x1).</summary>
        public void Paso()
        {
            for (int i = textos.Count - 1; i >= 0; i--)
            {
                var x = textos[i];
                x.vida -= 1;
                x.t.position += new Vector3(0, 0.025f, 0);
                if (x.vida < 20) { var c = x.col; c.a = Mathf.Max(0, x.vida / 20f); x.tm.color = c; }
                if (x.vida <= 0) { Object.Destroy(x.t.gameObject); textos.RemoveAt(i); }
            }
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                p.vida -= 1;
                if (p.encoge) p.t.localScale *= 0.9f;
                else
                {
                    p.vel += new Vector3(0, -0.004f, 0);
                    p.t.Rotate(0, 12, 0);
                }
                p.t.position += p.vel;
                if (p.vida <= 0 || p.t.position.y < 0) { Object.Destroy(p.t.gameObject); parts.RemoveAt(i); }
            }
        }

        /// <summary>Orienta los textos hacia la cámara (cada frame).</summary>
        public void Billboard(Quaternion rotCamara)
        {
            foreach (var x in textos) x.t.rotation = rotCamara;
        }
    }
}
