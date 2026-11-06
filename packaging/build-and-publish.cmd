@echo off
setlocal EnableExtensions
rem Publication de NAS Connector. N'utilise aucun script PowerShell.
rem -Confirm est obligatoire : le dossier publish\win-x64 est remplace.

if /I not "%~1"=="-Confirm" (
    echo Publication non lancee. Relancez avec -Confirm pour produire publish\win-x64.
    exit /b 1
)

set "ROOT=%~dp0.."
set "PROJECT=%ROOT%\src\NasConnector.App\NasConnector.App.csproj"
set "OUT=%ROOT%\publish\win-x64"
if exist "%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" set "PATH=%LOCALAPPDATA%\Microsoft\dotnet;%PATH%"

if exist "%OUT%" (
    echo Contenu actuel de "%OUT%" :
    dir /s /b "%OUT%"
    if not exist "%OUT%\NASConnector.exe" (
        echo Suppression annulee : le dossier ne contient pas une publication NAS Connector.
        exit /b 1
    )
    rmdir /s /q "%OUT%"
)

dotnet publish "%PROJECT%" -c Release -r win-x64 -o "%OUT%" --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
if errorlevel 1 exit /b 1

set "SETUP=%ROOT%\packaging\NasConnector.Setup\NasConnector.Setup.csproj"
set "DIST=%ROOT%\packaging\output"

dotnet publish "%SETUP%" -c Release -r win-x64 --self-contained true -p:IncludePayload=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "%DIST%"
if errorlevel 1 exit /b 1

if exist "%DIST%\NASConnector-Update.exe" del /f /q "%DIST%\NASConnector-Update.exe"
if exist "%DIST%\NASConnector-Uninstall.exe" del /f /q "%DIST%\NASConnector-Uninstall.exe"
if exist "%DIST%\uninstall-stage" rmdir /s /q "%DIST%\uninstall-stage"
echo Installateur cree : %DIST%\NASConnector-Setup.exe
exit /b 0
