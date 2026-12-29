using System.Windows.Media;
using Microsoft.Win32;

namespace Temporizador
{
    /// <summary>Medidas, colores y preferencias. Es el primer sitio donde mirar para cambiar el aspecto.</summary>
    static class Ajustes
    {
        // Tarjeta grande del reloj, y su separación del borde de la pantalla.
        public const double AnchoTarjeta = 300;
        public const double AltoTarjeta = 200;
        public const double MargenTarjeta = 16;

        // La alarma se calla sola pasado este tiempo.
        public const int SegundosDeSonido = 60;

        public static readonly Color Fondo = Color.FromRgb(255, 255, 255);
        public static readonly Color Texto = Color.FromRgb(28, 28, 28);
        public static readonly Color PuntoGrande = Color.FromRgb(0x9C, 0x48, 0x96);
        public static readonly Color PuntoPequeno = Color.FromRgb(0xBF, 0x63, 0xB9);
        public static readonly Color PuntoGastado = Color.FromRgb(0xEB, 0xDC, 0xEA);

        // Si el equipo no tiene la primera letra, Windows usa la segunda.
        public static readonly FontFamily Letra = new FontFamily("Tw Cen MT, Segoe UI");

        const string ClavePrograma = @"Software\Temporizador";
        const string ClaveTema = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        /// <summary>Si el último reloj se dejó en pequeño, para que el siguiente empiece igual.</summary>
        public static bool EnPequeno
        {
            get { return LeerSiONo(ClavePrograma, "EnPequeno"); }
            set
            {
                using (var clave = Registry.CurrentUser.CreateSubKey(ClavePrograma))
                    clave.SetValue("EnPequeno", value ? 1 : 0);
            }
        }

        /// <summary>Si la barra de tareas de Windows está en modo claro.</summary>
        public static bool BarraClara
        {
            get { return LeerSiONo(ClaveTema, "SystemUsesLightTheme"); }
        }

        static bool LeerSiONo(string ruta, string nombre)
        {
            using (var clave = Registry.CurrentUser.OpenSubKey(ruta))
                return clave != null && Equals(clave.GetValue(nombre), 1);
        }
    }
}
