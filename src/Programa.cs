using System;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Temporizador")]
[assembly: AssemblyProduct("Temporizador")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Temporizador
{
    /// <summary>Punto de entrada: arranca el programa y se asegura de que solo haya uno abierto.</summary>
    static class Programa
    {
        [STAThread]
        static void Main()
        {
            bool esElPrimero;
            using (new Mutex(true, "TemporizadorIntroNumerico", out esElPrimero))
            {
                // Con dos copias abiertas, las dos responderían a la misma tecla.
                if (!esElPrimero) return;

                // No hay ventana principal: el programa sigue vivo hasta que se pulsa "Salir".
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var controlador = new Controlador(app);

                app.DispatcherUnhandledException += (s, e) =>
                {
                    // CRÍTICO: mientras se eligen los minutos el programa se queda con las teclas.
                    // Si algo falla hay que soltarlas, o el usuario se quedaría sin teclado.
                    Diario.Apuntar("ERROR " + e.Exception);
                    controlador.CerrarVentanaMinutosDeGolpe();
                    e.Handled = true;
                };

                app.Startup += (s, e) => controlador.Arrancar();
                app.Run();
                controlador.Dispose();
            }
        }
    }
}
