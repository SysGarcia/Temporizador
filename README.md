# Temporizador

Un temporizador para Windows que se pone sin soltar el teclado: pulsas el **Intro del teclado numérico**, escribes los minutos y vuelves a pulsar Intro.

<img src="docs/reloj.png" alt="Tarjeta blanca con 17:42 dentro de un círculo de puntos morados" width="300">

## Descargar

**[Descargar el instalador](https://github.com/SysGarcia/Temporizador/releases/latest/download/Instalar-Temporizador.exe)** (Windows 10 u 11 de 64 bits)

Ábrelo y pulsa **Instalar**. No pide permisos de administrador.

El instalador no está firmado, así que Windows puede avisar de que no conoce al autor. Para seguir, pulsa **Más información** y luego **Ejecutar de todas formas**. Si prefieres no fiarte, puedes [compilarlo tú](#compilarlo).

## Cómo se usa

1. Pulsa el Intro del teclado numérico. La pantalla se difumina.
2. Escribe los minutos, hasta 999.
3. Pulsa Intro para empezar, o Esc para cancelar.

<img src="docs/minutos.png" alt="Pantalla difuminada con el número 25 y la palabra minutos" width="600">

El reloj sale abajo a la derecha. Los puntos se van apagando según pasa el tiempo.

| Para | Haz esto |
|---|---|
| Moverlo | Arrástralo |
| Dejarlo pequeño junto a la hora | Pasa el ratón por encima y pulsa **-** |
| Volver a verlo grande | Haz clic en el pequeño |
| Quitarlo | Pasa el ratón por encima y pulsa **x** |
| Parar la alarma | Pulsa el Intro numérico o haz clic en el reloj |

La alarma se calla sola al cabo de un minuto. Solo hay un temporizador a la vez: si pones otro, sustituye al anterior.

**¿Tu teclado no tiene parte numérica?** Haz clic derecho en el icono de Temporizador, junto a la hora, y elige **Nuevo temporizador**. En ese menú también puedes hacer que se abra con Windows o que deje de usar la tecla Intro.

## Privacidad

Para reconocer el Intro numérico, el programa escucha el teclado de Windows. Algún antivirus puede avisar por eso.

- No guarda ni envía lo que escribes, y no se conecta a internet.
- Solo se queda con el Intro numérico. Mientras eliges los minutos se queda también con las demás teclas, para que no lleguen al programa que tengas debajo.
- El fondo difuminado es una captura de la pantalla que no sale de la memoria.
- Apunta cuándo se abre, cuándo se cierra cada ventana, los minutos que pones y los errores en `Temporizador.log`, junto al programa.

Lo puedes comprobar en [`src/Teclado.cs`](src/Teclado.cs) y [`src/Diario.cs`](src/Diario.cs).

## Desinstalar

En Windows, ve a **Configuración > Aplicaciones > Aplicaciones instaladas**, busca Temporizador y pulsa **Desinstalar**.

## Compilarlo

No hay que instalar nada: usa el compilador de C# que ya trae Windows. Descarga el código y ejecuta uno de estos archivos:

- `compilar.cmd` crea `Temporizador.exe`.
- `instalador\compilar.cmd` crea el instalador en la carpeta `publicar`.

Ese compilador solo entiende C# 5, así que el código no usa cosas más modernas como `$"texto {variable}"` o `?.`.

### Dónde está cada cosa

| Archivo de `src` | Qué hace |
|---|---|
| `Programa.cs` | Arranca el programa |
| `Controlador.cs` | Une todas las piezas; es el mejor sitio para empezar a leer |
| `Ajustes.cs` | Colores, tamaños y preferencias |
| `Teclado.cs` | Escucha el teclado |
| `VentanaMinutos.cs`, `CapturaPantalla.cs` | Pantalla difuminada para elegir los minutos |
| `VentanaReloj.cs`, `VentanaMini.cs` | El reloj, en grande y en pequeño |
| `CirculoPuntos.cs`, `Cifras.cs` | El dibujo de los puntos y de los números |
| `Campana.cs` | El sonido de la alarma |
| `IconoBandeja.cs` | El icono junto a la hora y su menú |
| `Diario.cs` | Escribe `Temporizador.log` |
| `Nativo.cs` | Llamadas directas a Windows |

### Publicar una versión

Cambia el número en `src/Programa.cs` y en `instalador/Instalador.cs`, y sube una etiqueta con ese número, como `v1.0.1`. GitHub compila el instalador y lo pone en la página de descargas.
