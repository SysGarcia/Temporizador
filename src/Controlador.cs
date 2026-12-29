using System;
using System.Windows;
using WF = System.Windows.Forms;

namespace Temporizador
{
    /// <summary>
    /// Une todas las piezas: teclado, ventana de los minutos, reloj, alarma e icono de la bandeja.
    /// Recorrido normal: Intro numérico -> VentanaMinutos -> VentanaReloj -> Campana.
    /// </summary>
    sealed class Controlador : IDisposable
    {
        readonly Application app;
        readonly Teclado teclado;
        readonly Campana campana = new Campana();
        IconoBandeja bandeja;

        // Valen null cuando no hay ninguna ventana de ese tipo abierta.
        VentanaMinutos ventanaMinutos;
        VentanaReloj reloj;

        public Controlador(Application app)
        {
            this.app = app;

            teclado = new Teclado(app.Dispatcher);
            teclado.Abrir += AbrirVentanaMinutos;
            teclado.Digito += digito => { if (ventanaMinutos != null) ventanaMinutos.AnadirDigito(digito); };
            teclado.Borrar += () => { if (ventanaMinutos != null) ventanaMinutos.BorrarDigito(); };
            teclado.Confirmar += ConfirmarMinutos;
            teclado.Cancelar += () =>
            {
                Diario.Apuntar("overlay cancelado con Esc");
                CerrarVentanaMinutos();
            };
            teclado.PararAlarma += () =>
            {
                Diario.Apuntar("alarma parada con Intro");
                CerrarReloj();
            };
        }

        public void Arrancar()
        {
            if (!teclado.Instalar())
            {
                MessageBox.Show("No he podido escuchar el teclado, así que el temporizador no puede funcionar.", "Temporizador");
                app.Shutdown();
                return;
            }

            bandeja = new IconoBandeja();
            bandeja.NuevoTemporizador += () =>
            {
                teclado.EligiendoMinutos = true;
                app.Dispatcher.BeginInvoke(new Action(AbrirVentanaMinutos));
            };
            bandeja.UsarTecla += usar => teclado.Pausado = !usar;
            bandeja.Salir += () => app.Shutdown();

            Diario.Apuntar("programa abierto");
        }

        // ---------- Elegir los minutos ----------

        void AbrirVentanaMinutos()
        {
            if (ventanaMinutos != null) return;
            try
            {
                // Se abre en la pantalla donde está el ratón.
                var nueva = new VentanaMinutos(WF.Screen.FromPoint(WF.Cursor.Position));
                nueva.PideCerrar += () =>
                {
                    Diario.Apuntar("overlay cerrado por clic o por espera");
                    CerrarVentanaMinutos();
                };
                ventanaMinutos = nueva;
                nueva.Show();
                Diario.Apuntar("overlay abierto");
            }
            catch (Exception error)
            {
                Diario.Apuntar("ERROR al abrir overlay " + error);
                CerrarVentanaMinutosDeGolpe();
            }
        }

        void ConfirmarMinutos()
        {
            if (ventanaMinutos == null)
            {
                teclado.EligiendoMinutos = false;
                return;
            }

            int minutos = ventanaMinutos.Minutos;
            var pantalla = ventanaMinutos.Pantalla;
            Diario.Apuntar("confirmado: " + minutos + " min");
            CerrarVentanaMinutos();
            if (minutos > 0) EmpezarReloj(minutos, pantalla);
        }

        void CerrarVentanaMinutos()
        {
            // CRÍTICO: lo primero es devolver el teclado a los demás programas.
            teclado.EligiendoMinutos = false;
            if (ventanaMinutos == null) return;

            var ventana = ventanaMinutos;
            ventanaMinutos = null;
            ventana.Desvanecer();
        }

        /// <summary>Cierre de emergencia, sin animación, para cuando ha fallado algo.</summary>
        public void CerrarVentanaMinutosDeGolpe()
        {
            teclado.EligiendoMinutos = false;
            var ventana = ventanaMinutos;
            ventanaMinutos = null;
            if (ventana == null) return;

            try { ventana.Close(); }
            catch { /* Ya estábamos arreglando un fallo: no hay más que hacer. */ }
        }

        // ---------- Reloj y alarma ----------

        void EmpezarReloj(int minutos, WF.Screen pantalla)
        {
            CerrarReloj(); // solo hay un temporizador a la vez: el nuevo sustituye al anterior

            reloj = new VentanaReloj(TimeSpan.FromMinutes(minutos), pantalla);
            reloj.Terminado += () =>
            {
                Diario.Apuntar("tiempo acabado");
                teclado.AlarmaSonando = true; // a partir de aquí, el Intro numérico para la alarma
                campana.Sonar();
            };
            reloj.PideCerrar += () =>
            {
                Diario.Apuntar("reloj quitado con clic");
                CerrarReloj();
            };
            reloj.Empezar();
            Diario.Apuntar("reloj empezado, en pequeno: " + Ajustes.EnPequeno);
        }

        void CerrarReloj()
        {
            teclado.AlarmaSonando = false;
            campana.Parar();
            if (reloj == null) return;

            var ventana = reloj;
            reloj = null;
            ventana.Quitar();
        }

        public void Dispose()
        {
            teclado.Dispose();
            campana.Parar();
            if (bandeja != null) bandeja.Dispose();
        }
    }
}
