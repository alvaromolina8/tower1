// Progreso del jugador (port de guardado.py).
// Los nombres de los campos son las claves del JSON de la versión Python, así que las dos
// versiones comparten el mismo archivo de guardado:
//   Windows: %APPDATA%\RogueTower\partida_3d.json
//   macOS:   ~/Library/Application Support/RogueTower/partida_3d.json
//   Linux:   ~/.local/share/RogueTower/partida_3d.json
using System;
using System.IO;
using UnityEngine;

namespace RogueTower
{
    [Serializable]
    public class Mejoras
    {
        public int dano, oro, torres, economia, upg_veneno, upg_fuego, upg_arcana;

        public int Get(string rama)
        {
            switch (rama)
            {
                case "dano": return dano;
                case "oro": return oro;
                case "torres": return torres;
                case "economia": return economia;
                case "upg_veneno": return upg_veneno;
                case "upg_fuego": return upg_fuego;
                case "upg_arcana": return upg_arcana;
            }
            return 0;
        }

        public void Subir(string rama)
        {
            switch (rama)
            {
                case "dano": dano++; break;
                case "oro": oro++; break;
                case "torres": torres++; break;
                case "economia": economia++; break;
                case "upg_veneno": upg_veneno++; break;
                case "upg_fuego": upg_fuego++; break;
                case "upg_arcana": upg_arcana++; break;
            }
        }

        public void Sanear()
        {
            dano = Mathf.Clamp(dano, 0, Datos.Arboles["dano"].Length);
            oro = Mathf.Clamp(oro, 0, Datos.Arboles["oro"].Length);
            torres = Mathf.Clamp(torres, 0, Datos.Arboles["torres"].Length);
            economia = Mathf.Clamp(economia, 0, Datos.Arboles["economia"].Length);
            upg_veneno = Mathf.Clamp(upg_veneno, 0, 3);
            upg_fuego = Mathf.Clamp(upg_fuego, 0, 3);
            upg_arcana = Mathf.Clamp(upg_arcana, 0, 3);
        }
    }

    [Serializable]
    public class Perfil
    {
        public int niveles_desbloqueados = 1;
        public int oro_global = 0;
        public Mejoras mejoras = new Mejoras();

        public static Perfil Actual { get; private set; }

        const string ARCHIVO = "partida_3d";

        static string Carpeta()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RogueTower");
                case RuntimePlatform.OSXPlayer:
                case RuntimePlatform.OSXEditor:
                    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal),
                                        "Library/Application Support/RogueTower");
                case RuntimePlatform.LinuxPlayer:
                case RuntimePlatform.LinuxEditor:
                    var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
                    if (string.IsNullOrEmpty(xdg))
                        xdg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), ".local/share");
                    return Path.Combine(xdg, "RogueTower");
                default:
                    return Path.Combine(Application.persistentDataPath, "RogueTower");
            }
        }

        static string Ruta() => Path.Combine(Carpeta(), ARCHIVO + ".json");

        public static Perfil Cargar()
        {
            var p = new Perfil();
            try
            {
                var ruta = Ruta();
                if (File.Exists(ruta))
                {
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(ruta), p);
                    if (p.mejoras == null) p.mejoras = new Mejoras();
                    p.niveles_desbloqueados = Mathf.Clamp(p.niveles_desbloqueados, 1, 6);
                    p.oro_global = Mathf.Max(0, p.oro_global);
                    p.mejoras.Sanear();
                }
            }
            catch (Exception e)
            {
                // Sin guardado o archivo dañado: se empieza de cero (como en Python)
                Debug.LogWarning("[guardado] No se pudo leer el progreso: " + e.Message);
                p = new Perfil();
            }
            Actual = p;
            return p;
        }

        /// <summary>Escritura atómica: primero a .tmp y luego se reemplaza.</summary>
        public void Guardar()
        {
            try
            {
                var ruta = Ruta();
                Directory.CreateDirectory(Path.GetDirectoryName(ruta));
                var tmp = ruta + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(this, true));
                if (File.Exists(ruta)) File.Replace(tmp, ruta, null);
                else File.Move(tmp, ruta);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[guardado] No se pudo guardar el progreso: " + e.Message);
            }
        }
    }
}
