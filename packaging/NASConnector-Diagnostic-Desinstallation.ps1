#Requires -Version 5.1
$ErrorActionPreference = "Continue"

$reportPath = Join-Path $env:TEMP "NASConnector_Diagnostic_$(Get-Date -Format 'yyyyMMdd_HHmmss').txt"
$lines = New-Object System.Collections.Generic.List[string]

function Log {
    param([string]$Text = "")
    Write-Host $Text
    $lines.Add($Text) | Out-Null
}

Log "========================================"
Log " NAS Connector - Diagnostic et desinstallation"
Log " Date : $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
Log "========================================"
Log ""

# 1. Informations systeme
Log "--- Informations systeme ---"
try {
    $os = Get-CimInstance Win32_OperatingSystem -ErrorAction Stop
    Log "OS : $($os.Caption) (build $($os.BuildNumber))"
} catch {
    Log "OS : impossible a determiner ($($_.Exception.Message))"
}
Log "Utilisateur : $env:USERNAME"
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltinRole]::Administrator)
Log "Session administrateur : $isAdmin"
Log ""

# 2. Processus en cours
Log "--- Processus NASConnector.exe ---"
$procs = Get-Process -Name "NASConnector" -ErrorAction SilentlyContinue
if ($procs) {
    foreach ($p in $procs) { Log "En cours : PID $($p.Id), demarre le $($p.StartTime)" }
    Log "Fermeture des processus en cours avant desinstallation..."
    $procs | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
} else {
    Log "Aucun processus NASConnector.exe en cours."
}
Log ""

# 3. Recherche des installations enregistrees (machine et utilisateur)
Log "--- Recherche des installations enregistrees ---"
$uninstallPaths = @(
    "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*",
    "HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*",
    "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*"
)
$found = @()
foreach ($path in $uninstallPaths) {
    $entries = Get-ItemProperty $path -ErrorAction SilentlyContinue |
        Where-Object { $_.DisplayName -like "*NAS*Connector*" -or $_.DisplayName -like "*NAS Gestionnaire*" }
    foreach ($e in $entries) {
        $found += $e
        Log "Trouve : $($e.DisplayName) - version $($e.DisplayVersion) - code produit $($e.PSChildName)"
        Log "   Cle registre      : $($e.PSPath -replace 'Microsoft\.PowerShell\.Core\\Registry::', '')"
        Log "   Emplacement       : $($e.InstallLocation)"
        Log "   Ligne desinstall. : $($e.UninstallString)"
    }
}
if ($found.Count -eq 0) {
    Log "Aucune installation trouvee dans le registre Windows."
}
Log ""

# 4. Cle de marquage propre a l'application (utilisee pour detecter le scope existant)
Log "--- Cle de marquage NAS Connector ---"
foreach ($hive in @("HKLM:\Software\NAS Connector", "HKCU:\Software\NAS Connector")) {
    if (Test-Path $hive) {
        Log "Presente : $hive"
        (Get-ItemProperty $hive -ErrorAction SilentlyContinue | Format-List | Out-String).Trim() -split "`n" | ForEach-Object { Log "   $_" }
    } else {
        Log "Absente  : $hive"
    }
}
Log ""

# 5. Desinstallation via msiexec pour chaque installation trouvee
if ($found.Count -gt 0) {
    Log "--- Desinstallation ---"
    foreach ($e in $found) {
        $productCode = $e.PSChildName
        $uninstallLog = Join-Path $env:TEMP "NASConnector_uninstall_$($productCode -replace '[{}]','').log"
        Log "Desinstallation de $productCode ..."
        $proc = Start-Process "msiexec.exe" -ArgumentList @("/x", $productCode, "/qn", "/L*V", "`"$uninstallLog`"") -Wait -PassThru -ErrorAction SilentlyContinue
        if ($proc) {
            Log "   Code de sortie msiexec : $($proc.ExitCode)"
        } else {
            Log "   Impossible de lancer msiexec."
        }
        Log "   Journal detaille : $uninstallLog"
        if (Test-Path $uninstallLog) {
            Log "   --- 40 dernieres lignes du journal msiexec ---"
            Get-Content $uninstallLog -Tail 40 -ErrorAction SilentlyContinue | ForEach-Object { Log "   $_" }
        }
        Log ""
    }
} else {
    Log "Rien a desinstaller via msiexec (aucune entree trouvee)."
    Log ""
}

# 6. Verification apres desinstallation
Log "--- Verification apres desinstallation ---"
foreach ($hive in @("HKLM:\Software\NAS Connector", "HKCU:\Software\NAS Connector")) {
    $state = if (Test-Path $hive) { "TOUJOURS PRESENTE" } else { "absente (OK)" }
    Log "$hive : $state"
}
$installFolders = @(
    (Join-Path $env:LocalAppData "Programs\NAS Connector"),
    (Join-Path ${env:ProgramFiles} "NAS Connector")
)
foreach ($folder in $installFolders) {
    $state = if (Test-Path $folder) { "TOUJOURS PRESENT" } else { "absent (OK)" }
    Log "$folder : $state"
}
Log ""

# 7. Residus : proposer un nettoyage force
$residu = (Test-Path "HKLM:\Software\NAS Connector") -or (Test-Path "HKCU:\Software\NAS Connector") -or ($installFolders | Where-Object { Test-Path $_ })
if ($residu) {
    Log "--- Residus detectes apres desinstallation ---"
    $reponse = Read-Host "Des residus subsistent. Forcer leur suppression maintenant (registre + dossiers) ? (O/N)"
    if ($reponse -match '^[Oo]') {
        Remove-Item "HKLM:\Software\NAS Connector" -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item "HKCU:\Software\NAS Connector" -Recurse -Force -ErrorAction SilentlyContinue
        foreach ($folder in $installFolders) {
            Remove-Item $folder -Recurse -Force -ErrorAction SilentlyContinue
        }
        Log "Nettoyage force effectue."
    } else {
        Log "Nettoyage force ignore (choix de l'utilisateur)."
    }
    Log ""
}

# 8. Journal applicatif NAS Connector, si present
Log "--- Journal applicatif NAS Connector (50 dernieres lignes) ---"
$appLog = Join-Path $env:LocalAppData "NASConnector\nasconnector.log"
if (Test-Path $appLog) {
    Get-Content $appLog -Tail 50 -ErrorAction SilentlyContinue | ForEach-Object { Log $_ }
} else {
    Log "Aucun journal applicatif trouve a cet emplacement : $appLog"
}
Log ""

Log "========================================"
Log " Termine. Rapport complet enregistre ici :"
Log " $reportPath"
Log "========================================"

$lines | Out-File -FilePath $reportPath -Encoding UTF8
Write-Host ""
Write-Host "Ouverture du rapport..."
Start-Process notepad.exe -ArgumentList "`"$reportPath`""
