using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Temporizador
{
    /// <summary>Icono junto a la hora de Windows, con su menú de clic derecho.</summary>
    sealed class IconoBandeja : IDisposable
    {
        // Windows abre al iniciar sesión los programas apuntados en esta clave.
        const string ClaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string NombreInicio = "Temporizador";

        public event Action NuevoTemporizador, Salir;
        public event Action<bool> UsarTecla;

        readonly NotifyIcon icono;

        public IconoBandeja()
        {
            var usarTecla = new ToolStripMenuItem("Usar el Intro del teclado numérico") { Checked = true, CheckOnClick = true };
            usarTecla.CheckedChanged += (s, e) => { if (UsarTecla != null) UsarTecla(usarTecla.Checked); };

            var iniciar = new ToolStripMenuItem("Iniciar con Windows") { Checked = IniciaConWindows() };
            iniciar.Click += (s, e) =>
            {
                PonerInicioConWindows(!iniciar.Checked);
                iniciar.Checked = IniciaConWindows(); // se vuelve a leer para enseñar lo que hay de verdad
            };

            var menu = new ContextMenuStrip();
            menu.Items.Add("Nuevo temporizador", null, (s, e) => { if (NuevoTemporizador != null) NuevoTemporizador(); });
            menu.Items.Add(usarTecla);
            menu.Items.Add(iniciar);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Salir", null, (s, e) => { if (Salir != null) Salir(); });

            icono = new NotifyIcon { Icon = DibujarIcono(), Text = "Temporizador", ContextMenuStrip = menu, Visible = true };
        }

        static bool IniciaConWindows()
        {
            using (var clave = Registry.CurrentUser.OpenSubKey(ClaveInicio))
                return clave != null && clave.GetValue(NombreInicio) != null;
        }

        static void PonerInicioConWindows(bool activar)
        {
            using (var clave = Registry.CurrentUser.CreateSubKey(ClaveInicio))
            {
                if (activar) clave.SetValue(NombreInicio, "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                else clave.DeleteValue(NombreInicio, false);
            }
        }

        /// <summary>Ocho puntos en círculo, como el reloj.</summary>
        static Icon DibujarIcono()
        {
            const int lado = 32, puntos = 8;
            const double centro = 16, radioCirculo = 11.5, radioPunto = 3.5;

            using (var imagen = new Bitmap(lado, lado))
            {
                using (var lienzo = Graphics.FromImage(imagen))
                using (var pincel = new SolidBrush(Color.FromArgb(Ajustes.PuntoGrande.R, Ajustes.PuntoGrande.G, Ajustes.PuntoGrande.B)))
                {
                    lienzo.SmoothingMode = SmoothingMode.AntiAlias;
                    for (int i = 0; i < puntos; i++)
                    {
                        double angulo = i * 2 * Math.PI / puntos;
                        float x = (float)(centro + radioCirculo * Math.Sin(angulo) - radioPunto);
                        float y = (float)(centro - radioCirculo * Math.Cos(angulo) - radioPunto);
                        lienzo.FillEllipse(pincel, x, y, (float)(radioPunto * 2), (float)(radioPunto * 2));
                    }
                }
                return Icon.FromHandle(imagen.GetHicon());
            }
        }

        public void Dispose()
        {
            icono.Visible = false; // si no, el icono se queda pintado hasta pasar el ratón por encima
            icono.Dispose();
        }
    }
}
