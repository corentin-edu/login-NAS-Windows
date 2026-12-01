@echo off
setlocal
set "SCRIPT_DIR=%~dp0"
set "MSI=%SCRIPT_DIR%NASConnector-Setup.msi"
set "LOG=%TEMP%\NASConnector_install_%RANDOM%.log"

if not exist "%MSI%" (
    echo Le fichier NASConnector-Setup.msi doit se trouver dans le meme dossier que ce script.
    pause
    exit /b 1
)

echo Installation de NAS Connector...
echo Journal detaille : %LOG%
echo.

msiexec /i "%MSI%" /L*V "%LOG%"
set EXITCODE=%ERRORLEVEL%

echo.
if %EXITCODE% NEQ 0 (
    echo ============================================
    echo   L'installation a echoue (code %EXITCODE%^).
    echo   Journal : %LOG%
    echo   Envoyez ce fichier pour obtenir de l'aide.
    echo ============================================
    notepad "%LOG%"
) else (
    echo Installation terminee avec succes.
    echo Journal conserve ici si besoin : %LOG%
)

pause
endlocal
