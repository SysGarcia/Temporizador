@echo off
rem Crea Instalar-Temporizador.exe en la carpeta "publicar", con el programa dentro.

chcp 65001 >nul
cd /d "%~dp0.."
set "NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist publicar mkdir publicar

call "%~dp0..\compilar.cmd" publicar\Temporizador.exe || exit /b 1

"%NET%\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 ^
  /win32manifest:instalador\instalador.manifest /win32icon:icono.ico ^
  /resource:publicar\Temporizador.exe,Temporizador.exe ^
  /out:publicar\Instalar-Temporizador.exe ^
  /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  instalador\Instalador.cs || exit /b 1

echo Listo: publicar\Instalar-Temporizador.exe
