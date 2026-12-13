// Sonidos sintetizados (port de nucleo.SONIDOS / crear_onda). No hace falta ningún archivo de audio.
using System.Collections.Generic;
using UnityEngine;

namespace RogueTower
{
    public class Sonidos : MonoBehaviour
    {
        static Sonidos inst;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> ultimo = new Dictionary<string, float>();
        AudioSource[] fuentes;
        int siguiente;
        public static float Volumen = 0.8f;

        // nombre, frecuencia inicial, final, duración, volumen, tipo
        static readonly (string, float, float, float, float, string)[] DEF =
        {
            ("shoot", 800, 400, 0.08f, 0.22f, "sine"),
            ("canon", 220, 70, 0.22f, 0.38f, "square"),
            ("hit", 180, 120, 0.05f, 0.28f, "sine"),
            ("build", 320, 580, 0.18f, 0.3f, "sine"),
            ("click", 1000, 1000, 0.05f, 0.12f, "sine"),
            ("hover", 1500, 1700, 0.03f, 0.05f, "sine"),
            ("poison", 620, 820, 0.16f, 0.3f, "sine"),
            ("fire", 0, 0, 0.4f, 0.28f, "noise"),
            ("magia", 1500, 2100, 0.22f, 0.2f, "sine"),
            ("boss_spawn", 100, 50, 1.0f, 0.8f, "sine"),
            ("gold", 1180, 1480, 0.1f, 0.15f, "sine"),
            ("buy_upgrade", 420, 780, 0.28f, 0.4f, "sine"),
        };

        public static void Crear(GameObject host)
        {
            if (inst != null) return;
            inst = host.AddComponent<Sonidos>();
        }

        void Awake()
        {
            fuentes = new AudioSource[10];
            for (int i = 0; i < fuentes.Length; i++)
            {
                fuentes[i] = gameObject.AddComponent<AudioSource>();
                fuentes[i].playOnAwake = false;
                fuentes[i].spatialBlend = 0f;
            }
            foreach (var d in DEF) clips[d.Item1] = CrearOnda(d.Item1, d.Item2, d.Item3, d.Item4, d.Item5, d.Item6);
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
        }

        static AudioClip CrearOnda(string nombre, float f0, float f1, float dur, float vol, string tipo)
        {
            const int SR = 44100;
            int n = (int)(SR * dur);
            var datos = new float[n];
            var rng = new System.Random(nombre.GetHashCode());
            double fase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float f = f0 + (f1 - f0) * t;
                float v;
                if (tipo == "noise") v = (float)(rng.NextDouble() * 2 - 1) * vol;
                else
                {
                    // Fase acumulada: evita el "chirrido" del barrido de frecuencia del original
                    fase += 2 * System.Math.PI * f / SR;
                    float s = (float)System.Math.Sin(fase);
                    v = tipo == "square" ? (s >= 0 ? vol : -vol) : s * vol;
                }
                v *= 1 - t;                 // caída lineal como en Python
                if (i < 64) v *= i / 64f;   // mini fundido de entrada: sin "clic"
                datos[i] = Mathf.Clamp(v, -1f, 1f);
            }
            var clip = AudioClip.Create(nombre, n, 1, SR, false);
            clip.SetData(datos, 0);
            return clip;
        }

        public static void Play(string nombre)
        {
            if (inst == null || !inst.clips.TryGetValue(nombre, out var clip)) return;
            // Evita que 20 disparos en el mismo frame saturen el audio
            float ahora = Time.unscaledTime;
            if (inst.ultimo.TryGetValue(nombre, out var t) && ahora - t < 0.035f) return;
            inst.ultimo[nombre] = ahora;
            var f = inst.fuentes[inst.siguiente];
            inst.siguiente = (inst.siguiente + 1) % inst.fuentes.Length;
            f.pitch = nombre == "click" || nombre == "hover" || nombre == "gold" ? 1f : Random.Range(0.94f, 1.06f);
            f.PlayOneShot(clip, Volumen);
        }
    }
}
