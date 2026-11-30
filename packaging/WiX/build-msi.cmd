@echo off
setlocal EnableExtensions
rem Construit le paquet MSI. Ne supprime aucun installateur deja present.
if exist "%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" set "PATH=%LOCALAPPDATA%\Microsoft\dotnet;%PATH%"
dotnet build "%~dp0NasConnector.Installer.wixproj" -c Release
exit /b %ERRORLEVEL%
