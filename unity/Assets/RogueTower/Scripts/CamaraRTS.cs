// Cámara RTS/orbital: WASD mueve, clic derecho rota e inclina, rueda zoom, Q/E rotan, R/F zoom.
using UnityEngine;

namespace RogueTower
{
    public class CamaraRTS : MonoBehaviour
    {
        public Camera cam;
        Transform tilt;
        public float dist = 45, distObjetivo = 45;
        public bool activa;

        public static CamaraRTS Crear()
        {
            var rig = new GameObject("CamaraRTS").AddComponent<CamaraRTS>();
            rig.tilt = new GameObject("Tilt").transform;
            rig.tilt.SetParent(rig.transform, false);
            rig.tilt.localEulerAngles = new Vector3(55, 0, 0);
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.transform.SetParent(rig.tilt, false);
            cam.transform.localRotation = Quaternion.identity;
            cam.fieldOfView = 60;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            rig.cam = cam;
            rig.Colocar(new Vector3(Datos.GRID_W / 2f, 0, Datos.GRID_H * 0.3f), 0, 55, 45);
            return rig;
        }

        public void Colocar(Vector3 pos, float giro, float inclinacion, float distancia)
        {
            transform.position = pos;
            transform.eulerAngles = new Vector3(0, giro, 0);
            tilt.localEulerAngles = new Vector3(inclinacion, 0, 0);
            dist = distObjetivo = distancia;
            cam.transform.localPosition = new Vector3(0, 0, -dist);
        }

        void Update()
        {
            if (!activa) return;
            float dt = Time.unscaledDeltaTime;
            // Movimiento WASD (y flechas) relativo al giro de la cámara
            float adelante = B(Tecla.W) + B(Tecla.Arriba) - B(Tecla.S) - B(Tecla.Abajo);
            float lado = B(Tecla.D) + B(Tecla.Derecha) - B(Tecla.A) - B(Tecla.Izquierda);
            var mov = transform.forward * adelante + transform.right * lado;
            if (mov.sqrMagnitude > 0)
            {
                float vel = dist * 0.8f * (Entrada.Pulsada(Tecla.Shift) ? 2 : 1);
                var p = transform.position + mov.normalized * vel * dt;
                p.x = Mathf.Clamp(p.x, -5, Datos.GRID_W + 5);
                p.z = Mathf.Clamp(p.z, -5, Datos.GRID_H + 5);
                transform.position = p;
            }
            // Rotación con clic derecho (la velocidad del ratón va en "alturas de pantalla", como en Ursina)
            if (Entrada.BotonDer)
            {
                var d = Entrada.DeltaRaton / Mathf.Max(1, Screen.height);
                transform.Rotate(0, d.x * 250, 0, Space.World);
                float incl = Mathf.Clamp(tilt.localEulerAngles.x - d.y * 180, 8, 89);
                tilt.localEulerAngles = new Vector3(incl, 0, 0);
            }
            transform.Rotate(0, (B(Tecla.E) - B(Tecla.Q)) * 70 * dt, 0, Space.World);
            // Zoom suave
            float rueda = Entrada.Rueda;
            if (rueda < 0) distObjetivo = Mathf.Clamp(distObjetivo * 1.12f, 8, 90);
            else if (rueda > 0) distObjetivo = Mathf.Clamp(distObjetivo * 0.89f, 8, 90);
            distObjetivo = Mathf.Clamp(distObjetivo + (B(Tecla.F) - B(Tecla.R)) * 40 * dt, 8, 90);
            dist += (distObjetivo - dist) * Mathf.Min(1, dt * 8);
            cam.transform.localPosition = new Vector3(0, 0, -dist);
        }

        static float B(Tecla t) => Entrada.Pulsada(t) ? 1 : 0;
    }
}
