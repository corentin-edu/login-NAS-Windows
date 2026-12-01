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

echo Deblocage du fichier telecharge (retrait du marquage Internet)...
powershell -NoProfile -Command "Unblock-File -LiteralPath '%MSI%'" >nul 2>&1

echo Installation de NAS Connector...
echo Journal detaille : %LOG%
echo.
echo Si rien ne se passe pendant plusieurs minutes, regardez derriere les
echo autres fenetres : l'invite d'autorisation administrateur de Windows
echo peut s'ouvrir hors du premier plan.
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