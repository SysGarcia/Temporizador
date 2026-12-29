using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalador de Temporizador")]
[assembly: AssemblyProduct("Temporizador")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace InstaladorTemporizador
{
    /// <summary>
    /// Un solo .exe que instala y desinstala. Lleva Temporizador.exe dentro (lo mete instalador\compilar.cmd).
    ///
    /// Sin opciones:          abre la ventana de instalar.
    /// /desinstalar           lo que ejecuta Windows desde "Aplicaciones instaladas".
    /// /silencioso            no enseña ventanas ni abre el programa; sirve también con /desinstalar.
    /// </summary>
    static class Programa
    {
        [STAThread]
        static int Main(string[] opciones)
        {
            bool desinstalar = opciones.Contains("/desinstalar");
            bool silencioso = opciones.Contains("/silencioso");
            Application.EnableVisualStyles();

            try
            {
                if (desinstalar) Desinstalar(silencioso);
                else if (silencioso) Instalacion.Instalar(Instalacion.IniciaConWindows());
                else Application.Run(new VentanaInstalar());
                return 0;
            }
            catch (Exception error)
            {
                if (!silencioso) MessageBox.Show(error.Message, "Temporizador", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        static void Desinstalar(bool silencioso)
        {
            if (!silencioso)
            {
                var respuesta = MessageBox.Show("¿Quieres quitar Temporizador de este equipo?", "Temporizador", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (respuesta != DialogResult.Yes) return;
            }

            Instalacion.Desinstalar();
            if (!silencioso) MessageBox.Show("Temporizador se ha quitado.", "Temporizador");
        }
    }

    /// <summary>
    /// Lo que se copia y se apunta en Windows. Todo va en la cuenta del usuario
    /// (su carpeta y HKEY_CURRENT_USER), así que no hacen falta permisos de administrador.
    /// </summary>
    static class Instalacion
    {
        const string Nombre = "Temporizador";
        const string ClaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ClaveDesinstalar = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Temporizador";
        const string ClaveAjustes = @"Software\Temporizador";

        static readonly string carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Nombre);
        static readonly string programa = Path.Combine(carpeta, "Temporizador.exe");
        static readonly string desinstalador = Path.Combine(carpeta, "Desinstalar.exe");
        static readonly string diario = Path.Combine(carpeta, "Temporizador.log");
        static readonly string accesoDirecto = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Temporizador.lnk");

        // ---------- Instalar ----------

        public static void Instalar(bool iniciarConWindows)
        {
            CerrarCopiaInstalada();
            Directory.CreateDirectory(carpeta);

            using (var origen = Assembly.GetExecutingAssembly().GetManifestResourceStream("Temporizador.exe"))
            using (var destino = File.Create(programa))
                origen.CopyTo(destino);

            // El desinstalador es una copia de este mismo archivo.
            string esteArchivo = Assembly.GetExecutingAssembly().Location;
            if (!EsLaMismaRuta(esteArchivo, desinstalador)) File.Copy(esteArchivo, desinstalador, true);

            CrearAccesoDirecto();
            ApuntarEnAplicacionesInstaladas();
            PonerInicioConWindows(iniciarConWindows);
        }

        static void CrearAccesoDirecto()
        {
            // .NET no sabe crear accesos directos: se le pide a un componente de Windows.
            var tipo = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(tipo);
            object acceso = tipo.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { accesoDirecto });
            Poner(acceso, "TargetPath", programa);
            Poner(acceso, "WorkingDirectory", carpeta);
            Poner(acceso, "Description", "Temporizador con el Intro del teclado numérico");
            acceso.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, acceso, null);
        }

        static void Poner(object objeto, string propiedad, string valor)
        {
            objeto.GetType().InvokeMember(propiedad, BindingFlags.SetProperty, null, objeto, new object[] { valor });
        }

        /// <summary>Hace que salga en Configuración > Aplicaciones, con su botón de desinstalar.</summary>
        static void ApuntarEnAplicacionesInstaladas()
        {
            using (var clave = Registry.CurrentUser.CreateSubKey(ClaveDesinstalar))
            {
                clave.SetValue("DisplayName", Nombre);
                clave.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
                clave.SetValue("DisplayIcon", programa);
                clave.SetValue("Publisher", "SysGarcia");
                clave.SetValue("InstallLocation", carpeta);
                clave.SetValue("UninstallString", "\"" + desinstalador + "\" /desinstalar");
                clave.SetValue("QuietUninstallString", "\"" + desinstalador + "\" /desinstalar /silencioso");
                clave.SetValue("NoModify", 1);
                clave.SetValue("NoRepair", 1);
            }
        }

        public static void Abrir() { Process.Start(programa); }

        // ---------- Iniciar con Windows ----------

        /// <summary>Si alguna copia del programa, instalada o no, se abre al iniciar sesión.</summary>
        public static bool IniciaConWindows() { return LeerInicio() != null; }

        static string LeerInicio()
        {
            using (var clave = Registry.CurrentUser.OpenSubKey(ClaveInicio))
                return clave == null ? null : clave.GetValue(Nombre) as string;
        }

        static void PonerInicioConWindows(bool activar)
        {
            using (var clave = Registry.CurrentUser.CreateSubKey(ClaveInicio))
            {
                if (activar) clave.SetValue(Nombre, "\"" + programa + "\"");
                else clave.DeleteValue(Nombre, false);
            }
        }

        // ---------- Copias abiertas ----------

        /// <summary>Si está abierta una copia que no es la instalada, por ejemplo una compilada a mano.</summary>
        public static bool HayOtraCopiaAbierta()
        {
            return Process.GetProcessesByName(Nombre).Any(p => !EsLaMismaRuta(RutaDe(p), programa));
        }

        /// <summary>Windows no deja cambiar ni borrar un .exe mientras está abierto.</summary>
        static void CerrarCopiaInstalada()
        {
            foreach (var proceso in Process.GetProcessesByName(Nombre))
            {
                if (!EsLaMismaRuta(RutaDe(proceso), programa)) continue;
                proceso.Kill();
                proceso.WaitForExit(5000);
            }
        }

        static string RutaDe(Process proceso)
        {
            try { return proceso.MainModule.FileName; }
            catch { return ""; } // se acaba de cerrar, o es de otro usuario
        }

        static bool EsLaMismaRuta(string una, string otra)
        {
            return string.Equals(una, otra, StringComparison.OrdinalIgnoreCase);
        }

        // ---------- Desinstalar ----------

        public static void Desinstalar()
        {
            CerrarCopiaInstalada();

            // El inicio con Windows solo se quita si apunta a la copia instalada, no a otra.
            string inicio = LeerInicio();
            if (inicio != null && EsLaMismaRuta(inicio.Trim('"'), programa)) PonerInicioConWindows(false);

            Registry.CurrentUser.DeleteSubKeyTree(ClaveDesinstalar, false);
            Registry.CurrentUser.DeleteSubKeyTree(ClaveAjustes, false);
            File.Delete(accesoDirecto);
            BorrarArchivo(programa);
            BorrarArchivo(diario);
            BorrarDesinstaladorAlSalir();
        }

        static void BorrarArchivo(string ruta)
        {
            // Tras cerrar el programa, Windows puede tardar un momento en soltar el archivo.
            for (int intento = 1; File.Exists(ruta); intento++)
            {
                try { File.Delete(ruta); }
                catch (Exception)
                {
                    if (intento == 10) throw;
                    Thread.Sleep(300);
                }
            }
        }

        /// <summary>
        /// Un .exe no puede borrarse a sí mismo mientras está abierto, así que se deja encargado a la
        /// consola de Windows: espera un par de segundos, lo borra y quita la carpeta.
        /// CRÍTICO: rmdir va sin /s a propósito. Si alguien guardó algo suyo en la carpeta, no se borra.
        /// </summary>
        static void BorrarDesinstaladorAlSalir()
        {
            string orden = "/c ping 127.0.0.1 -n 3 >nul & del \"" + desinstalador + "\" & rmdir \"" + carpeta + "\"";
            Process.Start(new ProcessStartInfo("cmd.exe", orden)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetTempPath() // no se puede borrar la carpeta en la que se está
            });
        }
    }

    sealed class VentanaInstalar : Form
    {
        readonly CheckBox iniciarConWindows;
        readonly Button instalar;

        public VentanaInstalar()
        {
            Text = "Instalar Temporizador";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 10);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi; // que no se vea borroso ni cortado en pantallas con escala
            ClientSize = new Size(420, 200);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            var texto = new Label
            {
                Text = "Pulsa el Intro del teclado numérico, escribe los minutos y vuelve a pulsar Intro.\n\nSe instala solo para tu usuario.",
                Location = new Point(24, 20),
                Size = new Size(372, 88)
            };
            iniciarConWindows = new CheckBox
            {
                Text = "Abrir al iniciar Windows",
                Checked = Instalacion.IniciaConWindows(),
                Location = new Point(27, 112),
                AutoSize = true
            };
            instalar = new Button { Text = "Instalar", Location = new Point(286, 150), Size = new Size(110, 32) };
            instalar.Click += (s, e) => Instalar();

            Controls.Add(texto);
            Controls.Add(iniciarConWindows);
            Controls.Add(instalar);
            AcceptButton = instalar;
        }

        void Instalar()
        {
            // Solo puede haber un Temporizador abierto: si queda otro, el recién instalado no se abriría.
            if (Instalacion.HayOtraCopiaAbierta())
            {
                MessageBox.Show(this, "Hay otra copia de Temporizador abierta. Ciérrala (clic derecho en su icono junto a la hora, Salir) y vuelve a pulsar Instalar.", Text);
                return;
            }

            instalar.Enabled = false;
            try
            {
                Instalacion.Instalar(iniciarConWindows.Checked);
                Instalacion.Abrir();
                MessageBox.Show(this, "Listo. Temporizador ya está abierto: su icono está junto a la hora (quizá dentro de la flecha ^).", Text);
                Close();
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "No se ha podido instalar.\n\n" + error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                instalar.Enabled = true;
            }
        }
    }
}
