# =====================================================================
# Nas-Configuration.ps1 - Panneau de configuration central & Launcher
# pour la suite autonome de gestion du NAS.
#
# Enregistrer en "UTF-8 avec BOM", avec des apostrophes droites ' uniquement.
# =====================================================================

# ---------- PARAMETRES PAR DEFAUT -------------------------------------
$NasServerDefault      = '192.168.0.247'
$NasHomeShareDefault   = 'home'
$NasHomeDriveDefault   = 'H:'
$NasPublicShareDefault = 'Public'
$NasPublicDriveDefault = 'P:'
$NasRegistryPath       = 'HKCU:\Software\NAS-Server-Connector'
$NasConfigJsonPath     = Join-Path $env:LOCALAPPDATA 'NAS-Connecteur\config.json'
# ----------------------------------------------------------------------

# ---------- Journal + fenêtre d'erreur --------------------------------
$script:NasScriptName = 'Nas-Configuration'
$script:NasVersion = '1.0.0'
$script:NasLogFile = Join-Path $env:LOCALAPPDATA 'NAS-Connecteur\nas.log'

function Write-NasLog {
    param([string]$Message)
    try {
        if ([string]::IsNullOrEmpty($Message)) { return }

        # Sécurisation : filtrage strict des données sensibles (mots de passe, tokens)
        $clean = $Message -replace '(?i)(password|motdepasse|pass|pwd|secret)\s*[:=]\s*[^\s,;]+', '$1: [MASQUÉ]'
        $clean = $clean -replace '(?i)(/delete:[^\s]+)', '/delete:[CIBLE]'

        $dir = Split-Path -Parent $script:NasLogFile
        if (-not (Test-Path -LiteralPath $dir)) {
            New-Item -ItemType Directory -Path $dir -Force | Out-Null

            # Sécurité : restriction NTFS stricte au seul utilisateur courant et SYSTEM
            try {
                $acl = Get-Acl -LiteralPath $dir
                $acl.SetAccessRuleProtection($true, $false)
                $currentUser = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
                $ruleUser = New-Object System.Security.AccessControl.FileSystemAccessRule($currentUser, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow')
                $ruleSys  = New-Object System.Security.AccessControl.FileSystemAccessRule('SYSTEM', 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow')
                $acl.AddAccessRule($ruleUser)
                $acl.AddAccessRule($ruleSys)
                Set-Acl -LiteralPath $dir -AclObject $acl
            }
            catch { }
        }

        # Rotation stricte : archivage automatique si le fichier dépasse 300 Ko
        if (Test-Path -LiteralPath $script:NasLogFile) {
            $logItem = Get-Item -LiteralPath $script:NasLogFile -ErrorAction SilentlyContinue
            if ($logItem -and $logItem.Length -gt 300KB) {
                $backupFile = $script:NasLogFile + '.bak'
                if (Test-Path -LiteralPath $backupFile) {
                    Remove-Item -LiteralPath $backupFile -Force -ErrorAction SilentlyContinue
                }
                Move-Item -LiteralPath $script:NasLogFile -Destination $backupFile -Force -ErrorAction SilentlyContinue
            }
        }

        $line = '{0:yyyy-MM-dd HH:mm:ss} [{1}] {2}' -f (Get-Date), $script:NasScriptName, $clean
        Add-Content -LiteralPath $script:NasLogFile -Value $line -Encoding UTF8
    }
    catch { }
}

function Show-NasFatal {
    param($ErrorRecord)

    $info = $ErrorRecord.InvocationInfo
    $where = ''
    if ($info) { $where = "Ligne {0} : {1}" -f $info.ScriptLineNumber, ("$($info.Line)".Trim()) }
    $detail = "{0}`n{1}" -f $ErrorRecord.Exception.Message, $where

    Write-NasLog ("ERREUR : " + $detail + "`n" + $ErrorRecord.ScriptStackTrace)

    $text = "Une erreur est survenue dans $($script:NasScriptName).ps1 :`n`n$detail`n`nDétails enregistrés dans :`n$($script:NasLogFile)"
    try {
        Add-Type -AssemblyName PresentationFramework
        [System.Windows.MessageBox]::Show($text, 'Erreur - Configuration NAS', 'OK', 'Error') | Out-Null
    }
    catch {
        try {
            Add-Type -AssemblyName System.Windows.Forms
            [System.Windows.Forms.MessageBox]::Show($text, 'Erreur - Configuration NAS') | Out-Null
        }
        catch { }
    }
}

Write-NasLog ('Démarrage v{0} - PowerShell {1} - STA={2}' -f $script:NasVersion, $PSVersionTable.PSVersion, [Threading.Thread]::CurrentThread.GetApartmentState())

# WPF exige un thread STA : si ce n'est pas le cas, on se relance proprement.
if ([Threading.Thread]::CurrentThread.GetApartmentState() -ne [Threading.ApartmentState]::STA) {
    Write-NasLog 'Thread non STA : relance en STA'
    try {
        $ps51 = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
        Start-Process -FilePath $ps51 -WindowStyle Hidden -ArgumentList @('-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', ('"{0}"' -f $PSCommandPath))
    }
    catch { Write-NasLog ("Relance impossible : " + $_.Exception.Message) }
    exit
}

try {

Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase

if (-not ('NasWindowNative' -as [type])) {
    Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class NasWindowNative
{
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
"@
}

# ---------- Fonctions utilitaires -------------------------------------
function Normalize-NasServerName {
    param([AllowNull()][string]$Name)

    if ([string]::IsNullOrWhiteSpace($Name)) { return '' }
    $value = $Name.Trim()
    $value = $value -replace '^\\\\', ''
    return $value.TrimEnd('\')
}

function Test-NasPort {
    param([Parameter(Mandatory)][string]$Server, [int]$Port = 445, [int]$TimeoutMs = 1500)

    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $task = $client.ConnectAsync($Server, $Port)
        return ($task.Wait($TimeoutMs) -and $client.Connected)
    }
    catch { return $false }
    finally { $client.Dispose() }
}

function Test-NasDriveLetterInUse {
    param([Parameter(Mandatory)][string]$Drive)

    $letter = $Drive.TrimEnd(':')
    if (Get-PSDrive -Name $letter -PSProvider FileSystem -ErrorAction SilentlyContinue) { return $true }
    try {
        if (Get-CimInstance -ClassName Win32_LogicalDisk -Filter "DeviceID='${letter}:'" -ErrorAction SilentlyContinue) { return $true }
    }
    catch { }
    return $false
}

function Get-NasDriveRemotePath {
    param([Parameter(Mandatory)][string]$Drive)

    $letter = $Drive.TrimEnd(':')
    try {
        $mapping = Get-SmbMapping -ErrorAction SilentlyContinue |
            Where-Object { $_.LocalPath -ieq "${letter}:" } |
            Select-Object -First 1
        if ($mapping -and $mapping.RemotePath) { return [string]$mapping.RemotePath }
    }
    catch { }

    try {
        $disk = Get-CimInstance -ClassName Win32_LogicalDisk -Filter "DeviceID='${letter}:'" -ErrorAction SilentlyContinue
        if ($disk -and $disk.ProviderName) { return [string]$disk.ProviderName }
    }
    catch { }

    $psDrive = Get-PSDrive -Name $letter -PSProvider FileSystem -ErrorAction SilentlyContinue
    if ($psDrive -and $psDrive.DisplayRoot) { return [string]$psDrive.DisplayRoot }

    return $null
}

function Set-NasWindowForeground {
    param([Parameter(Mandatory)]$Window)

    try {
        $Window.Topmost = $true
        $Window.Activate() | Out-Null
        $helper = New-Object System.Windows.Interop.WindowInteropHelper($Window)
        if ($helper.Handle -ne [IntPtr]::Zero) {
            [NasWindowNative]::ShowWindow($helper.Handle, 5) | Out-Null
            [NasWindowNative]::SetForegroundWindow($helper.Handle) | Out-Null
        }
    }
    catch { }
}

# ---------- Gestion de la Configuration ------------------------------
function Get-NasSuiteConfig {
    $jsonPath = Join-Path $env:LOCALAPPDATA 'NAS-Connecteur\config.json'
    $default = [PSCustomObject]@{ Name='NAS École'; Server='192.168.0.247'; HomeShare='home'; HomeDrive='H:'; PublicShare='Public'; PublicDrive='P:' }
    $profiles=@($default); $active='NAS École'; $security=[PSCustomObject]@{RequirePin=$false;PinHash='';PinSalt=''}; $theme='Auto'
    if (Test-Path -LiteralPath $jsonPath) { try { $j=Get-Content -LiteralPath $jsonPath -Raw -Encoding UTF8 | ConvertFrom-Json; if ($j.Profiles) { $profiles=@($j.Profiles) }; if ($j.ActiveProfile) {$active=[string]$j.ActiveProfile}; if ($j.Security) {$security=$j.Security}; if ($j.Theme) {$theme=[string]$j.Theme} } catch {} }
    $p=$profiles | Where-Object { $_.Name -eq $active } | Select-Object -First 1; if (!$p) {$p=$profiles[0]}; if (!$p) {$p=$default}
    foreach($x in $profiles) { foreach($n in @('Name','Server','HomeShare','HomeDrive','PublicShare','PublicDrive')) { if (!$x.$n) { if($x -eq $p) { $x | Add-Member -NotePropertyName $n -NotePropertyValue $default.$n -Force } } } }
    [PSCustomObject]@{ ActiveProfile=[string]$p.Name; Server=[string]$p.Server; HomeShare=[string]$p.HomeShare; HomeDrive=(([string]$p.HomeDrive).TrimEnd(':').ToUpper()+':'); PublicShare=[string]$p.PublicShare; PublicDrive=(([string]$p.PublicDrive).TrimEnd(':').ToUpper()+':'); Profiles=[System.Collections.ArrayList]@($profiles); Security=$security; Theme=$theme }
}

function Get-NasConfiguration {
    $sc = Get-NasSuiteConfig
    return [PSCustomObject]@{ Name=$sc.ActiveProfile; Server=$sc.Server; HomeShare=$sc.HomeShare; HomeDrive=$sc.HomeDrive; PublicShare=$sc.PublicShare; PublicDrive=$sc.PublicDrive; Profiles=$sc.Profiles; Security=$sc.Security; Theme=$sc.Theme }
}
function Save-NasConfiguration {
    param([string]$Server,[string]$HomeShare,[string]$HomeDrive,[string]$PublicShare,[string]$PublicDrive,[string]$ProfileName='NAS École')
    $server=Normalize-NasServerName $Server; $hd=$HomeDrive.TrimEnd(':').ToUpper()+':'; $pd=$PublicDrive.TrimEnd(':').ToUpper()+':'
    if (!$server -or !$HomeShare.Trim() -or !$PublicShare.Trim()) { throw 'Le serveur et les noms de partages sont obligatoires.' }
    if ($hd -notmatch '^[A-Z]:$' -or $pd -notmatch '^[A-Z]:$' -or $hd -eq $pd) { throw 'Les lettres doivent être valides et différentes (ex. H: et P:).' }
    $dir=Split-Path -Parent $NasConfigJsonPath; if(!(Test-Path $dir)){New-Item -ItemType Directory -Path $dir -Force|Out-Null}
    $old=$null; if(Test-Path $NasConfigJsonPath){try{$old=Get-Content $NasConfigJsonPath -Raw -Encoding UTF8|ConvertFrom-Json}catch{}}
    $profiles=@(); if($old.Profiles){$profiles=@($old.Profiles)}
    $name=if($ProfileName.Trim()){$ProfileName.Trim()}else{'NAS École'}
    $prof=[PSCustomObject]@{Name=$name;Server=$server;HomeShare=$HomeShare.Trim();HomeDrive=$hd;PublicShare=$PublicShare.Trim();PublicDrive=$pd}
    $profiles=@($profiles|Where-Object {$_.Name -ne $name}) + @($prof)
    $data=[PSCustomObject]@{SchemaVersion=1;ActiveProfile=$name;Profiles=$profiles;Security=$(if($old.Security){$old.Security}else{[PSCustomObject]@{RequirePin=$false;PinHash='';PinSalt=''}});Theme=$(if($old.Theme){$old.Theme}else{'Auto'});LastUpdated=(Get-Date -Format 'yyyy-MM-ddTHH:mm:ssK')}
    [IO.File]::WriteAllText($NasConfigJsonPath,($data|ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
    # Compatibilité registre pour les anciennes versions/outils
    try {New-Item -Path $NasRegistryPath -Force|Out-Null; foreach($pair in @{Server=$server;LastServer=$server;HomeShare=$HomeShare.Trim();HomeDrive=$hd;PublicShare=$PublicShare.Trim();PublicDrive=$pd}.GetEnumerator()){New-ItemProperty -Path $NasRegistryPath -Name $pair.Key -Value $pair.Value -PropertyType String -Force|Out-Null}}catch{}
    Write-NasLog "Profil '$name' enregistré dans config.json."
}
function Get-NasTheme {
    try { $v=(Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' -Name AppsUseLightTheme -ErrorAction Stop).AppsUseLightTheme; if($v -eq 0){return 'Dark'} } catch {}; return 'Light'
}
function Export-NasProfile {
    param($Profile)
    Add-Type -AssemblyName System.Windows.Forms
    $d=New-Object System.Windows.Forms.SaveFileDialog; $d.Filter='Profil NAS (*.nasprofile)|*.nasprofile'; $d.FileName=($Profile.Name -replace '[\\/:*?"<>|]','_')+'.nasprofile'
    if($d.ShowDialog() -eq 'OK'){[IO.File]::WriteAllText($d.FileName,($Profile|ConvertTo-Json -Depth 5),[Text.UTF8Encoding]::new($false)); return $d.FileName}; return $null
}
function Import-NasProfile {
    Add-Type -AssemblyName System.Windows.Forms
    $d=New-Object System.Windows.Forms.OpenFileDialog; $d.Filter='Profil NAS (*.nasprofile;*.json)|*.nasprofile;*.json|Tous les fichiers (*.*)|*.*'
    if($d.ShowDialog() -ne 'OK'){return $null}; $p=Get-Content -LiteralPath $d.FileName -Raw -Encoding UTF8|ConvertFrom-Json
    foreach($n in @('Name','Server','HomeShare','HomeDrive','PublicShare','PublicDrive')){if([string]::IsNullOrWhiteSpace([string]$p.$n)){throw "Profil invalide : champ '$n' absent."}}
    return $p
}

# ---------- Raccourcis Bureau -----------------------------------------
function Create-DesktopShortcuts {
    $wsh = New-Object -ComObject WScript.Shell
    $desktop = [Environment]::GetFolderPath('Desktop')
    $psExe = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'

    $created = @()

    $items = @(
        @{
            Name = 'Connexion au NAS.lnk'
            Script = 'Connexion-NAS.ps1'
            Icon = "$env:SystemRoot\System32\shell32.dll,9"
            Desc = 'Se connecter aux disques du serveur NAS'
        },
        @{
            Name = 'Déconnexion du NAS.lnk'
            Script = 'Deconnexion-NAS.ps1'
            Icon = "$env:SystemRoot\System32\shell32.dll,27"
            Desc = 'Déconnecter les lecteurs et fermer la session'
        },
        @{
            Name = 'Mon Espace Personnel.lnk'
            Script = 'Ouvrir-Espace-Personnel.ps1'
            Icon = "$env:SystemRoot\System32\shell32.dll,235"
            Desc = 'Ouvrir mon lecteur personnel dans l''Explorateur'
        },
        @{
            Name = 'Configuration du NAS.lnk'
            Script = 'Nas-Configuration.ps1'
            Icon = "$env:SystemRoot\System32\shell32.dll,19"
            Desc = 'Panneau de configuration et maintenance du connecteur NAS'
        }
    )

    foreach ($it in $items) {
        $scriptPath = Join-Path $PSScriptRoot $it.Script
        $lnkPath    = Join-Path $desktop $it.Name

        $shortcut = $wsh.CreateShortcut($lnkPath)
        $shortcut.TargetPath = $psExe
        $shortcut.Arguments  = "-NoProfile -STA -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$scriptPath`""
        $shortcut.WorkingDirectory = $PSScriptRoot
        $shortcut.IconLocation = $it.Icon
        $shortcut.Description  = $it.Desc
        $shortcut.Save()

        $created += $it.Name
        Write-NasLog "Raccourci créé sur le Bureau : $($it.Name)"
    }

    return $created
}

function Remove-DesktopShortcuts {
    $desktop = [Environment]::GetFolderPath('Desktop')
    $targets = @('Connexion au NAS.lnk', 'Déconnexion du NAS.lnk', 'Mon Espace Personnel.lnk', 'Configuration du NAS.lnk')
    $removed = 0

    foreach ($t in $targets) {
        $p = Join-Path $desktop $t
        if (Test-Path -LiteralPath $p) {
            Remove-Item -LiteralPath $p -Force -ErrorAction SilentlyContinue
            $removed++
            Write-NasLog "Raccourci supprimé du Bureau : $t"
        }
    }

    return $removed
}

# ---------- Diagnostic Rapide -----------------------------------------
function Invoke-ConfigurationDiagnostics {
    param([string]$Server, [string]$HomeDrive, [string]$PublicDrive)

    $res = @()
    $srv = Normalize-NasServerName $Server

    # 1. Connectivité globale
    $clientNet = New-Object System.Net.Sockets.TcpClient
    $netOk = $false
    try {
        $task = $clientNet.ConnectAsync('8.8.8.8', 53)
        $netOk = ($task.Wait(1200) -and $clientNet.Connected)
    }
    catch { }
    finally { $clientNet.Dispose() }
    $res += if ($netOk) { '[OK] Réseau / Internet : Connecté' } else { '[ATTENTION] Réseau : Connexion Internet/DNS injoignable' }

    # 2. Port SMB 445
    $nasOk = Test-NasPort -Server $srv -Port 445 -TimeoutMs 2000
    $res += if ($nasOk) { "[OK] Serveur NAS ($srv:445) : Joignable (SMB actif)" } else { "[ERREUR] Serveur NAS ($srv:445) : Injoignable (éteint ou hors réseau)" }

    # 3. Lecteurs H: et P:
    foreach ($d in @($HomeDrive, $PublicDrive)) {
        $cleanD = $d.TrimEnd(':') + ':'
        $inUse = Test-NasDriveLetterInUse $cleanD
        $remote = Get-NasDriveRemotePath $cleanD
        if ($remote) {
            $res += "[INFO] Lecteur $cleanD : Connecté à $remote"
        }
        elseif ($inUse) {
            $res += "[CONFLIT] Lecteur $cleanD : Utilisé par un disque local"
        }
        else {
            $res += "[DISPO] Lecteur $cleanD : Libre et disponible"
        }
    }

    return $res
}

# ---------- Interface WPF Moderne -------------------------------------
$cfg = Get-NasConfiguration

[xml]$xaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Configuration NAS"
        Width="820" Height="570"
        WindowStartupLocation="CenterScreen"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        ResizeMode="NoResize" ShowInTaskbar="True" Topmost="False"
        FontFamily="Segoe UI" UseLayoutRounding="True">
    <Window.Resources>
        <DropShadowEffect x:Key="WindowShadow" BlurRadius="28" ShadowDepth="6" Direction="270" Color="#000000" Opacity="0.22"/>
        <Style TargetType="TextBox">
            <Setter Property="Background" Value="#FFFFFF"/>
            <Setter Property="BorderBrush" Value="#CBD5E1"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Padding" Value="10,7"/>
            <Setter Property="FontSize" Value="13"/>
            <Setter Property="Foreground" Value="#0F172A"/>
            <Setter Property="VerticalContentAlignment" Value="Center"/>
        </Style>
    </Window.Resources>

    <Border Margin="14" Background="#FFFFFF" CornerRadius="12" Effect="{StaticResource WindowShadow}" BorderBrush="#E2E8F0" BorderThickness="1">
        <Grid>
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="230"/>
                <ColumnDefinition Width="*"/>
            </Grid.ColumnDefinitions>

            <!-- BARRE LATERALE (SIDEBAR) -->
            <Border Grid.Column="0" Background="#F8FAFC" CornerRadius="12,0,0,12" BorderBrush="#E2E8F0" BorderThickness="0,0,1,0">
                <Grid Margin="16,20,16,16">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto"/>
                        <RowDefinition Height="*"/>
                        <RowDefinition Height="Auto"/>
                    </Grid.RowDefinitions>

                    <!-- Titre App -->
                    <StackPanel Grid.Row="0" Margin="4,0,0,24">
                        <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
                            <Border Width="32" Height="32" CornerRadius="8" Background="#2563EB" Margin="0,0,10,0">
                                <TextBlock Text="&#xEC05;" FontFamily="Segoe MDL2 Assets" FontSize="16" Foreground="#FFFFFF" HorizontalAlignment="Center" VerticalAlignment="Center"/>
                            </Border>
                            <StackPanel VerticalAlignment="Center">
                                <TextBlock Text="Connecteur NAS" FontSize="15" FontWeight="SemiBold" Foreground="#0F172A"/>
                                <TextBlock Text="Panneau de contrôle" FontSize="11" Foreground="#64748B"/>
                            </StackPanel>
                        </StackPanel>
                    </StackPanel>

                    <!-- Boutons de navigation -->
                    <StackPanel Grid.Row="1">
                        <Button x:Name="NavBtnSettings" Height="40" Margin="0,0,0,6" Cursor="Hand" Background="#EFF6FF" BorderThickness="0" HorizontalContentAlignment="Left" Padding="12,0">
                            <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="8"/></Style></Button.Resources>
                            <StackPanel Orientation="Horizontal">
                                <TextBlock Text="&#xE713;" FontFamily="Segoe MDL2 Assets" FontSize="14" Foreground="#2563EB" Margin="0,0,10,0" VerticalAlignment="Center"/>
                                <TextBlock Text="Paramètres Serveur" FontSize="13" FontWeight="SemiBold" Foreground="#1E40AF" VerticalAlignment="Center"/>
                            </StackPanel>
                        </Button>

                        <Button x:Name="NavBtnActions" Height="40" Margin="0,0,0,6" Cursor="Hand" Background="Transparent" BorderThickness="0" HorizontalContentAlignment="Left" Padding="12,0">
                            <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="8"/></Style></Button.Resources>
                            <StackPanel Orientation="Horizontal">
                                <TextBlock Text="&#xE768;" FontFamily="Segoe MDL2 Assets" FontSize="14" Foreground="#64748B" Margin="0,0,10,0" VerticalAlignment="Center"/>
                                <TextBlock Text="Actions &amp; Outils" FontSize="13" Foreground="#334155" VerticalAlignment="Center"/>
                            </StackPanel>
                        </Button>

                        <Button x:Name="NavBtnShortcuts" Height="40" Margin="0,0,0,6" Cursor="Hand" Background="Transparent" BorderThickness="0" HorizontalContentAlignment="Left" Padding="12,0">
                            <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="8"/></Style></Button.Resources>
                            <StackPanel Orientation="Horizontal">
                                <TextBlock Text="&#xE8B9;" FontFamily="Segoe MDL2 Assets" FontSize="14" Foreground="#64748B" Margin="0,0,10,0" VerticalAlignment="Center"/>
                                <TextBlock Text="Raccourcis Bureau" FontSize="13" Foreground="#334155" VerticalAlignment="Center"/>
                            </StackPanel>
                        </Button>

                        <Button x:Name="NavBtnAbout" Height="40" Margin="0,0,0,6" Cursor="Hand" Background="Transparent" BorderThickness="0" HorizontalContentAlignment="Left" Padding="12,0">
                            <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="8"/></Style></Button.Resources>
                            <StackPanel Orientation="Horizontal">
                                <TextBlock Text="&#xE946;" FontFamily="Segoe MDL2 Assets" FontSize="14" Foreground="#64748B" Margin="0,0,10,0" VerticalAlignment="Center"/>
                                <TextBlock Text="À propos &amp; MAJ" FontSize="13" Foreground="#334155" VerticalAlignment="Center"/>
                            </StackPanel>
                        </Button>
                    </StackPanel>

                    <!-- Statut Rapide en bas de Sidebar -->
                    <Border Grid.Row="2" Background="#FFFFFF" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="10,8">
                        <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
                            <Ellipse x:Name="StatusDot" Width="8" Height="8" Fill="#94A3B8" Margin="0,0,8,0"/>
                            <TextBlock x:Name="StatusQuickLabel" Text="Vérification réseau..." FontSize="11" Foreground="#64748B" VerticalAlignment="Center"/>
                        </StackPanel>
                    </Border>
                </Grid>
            </Border>

            <!-- ZONE DE CONTENU PRINCIPALE -->
            <Grid Grid.Column="1" Margin="24,18,24,18">
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="*"/>
                </Grid.RowDefinitions>

                <!-- Barre d'en-tête (Titre section + Bouton Fermer) -->
                <Grid Grid.Row="0" Margin="0,0,0,12">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="*"/>
                        <ColumnDefinition Width="Auto"/>
                    </Grid.ColumnDefinitions>

                    <StackPanel Grid.Column="0">
                        <TextBlock x:Name="SectionTitle" Text="Paramètres du Serveur NAS" FontSize="18" FontWeight="SemiBold" Foreground="#0F172A"/>
                        <TextBlock x:Name="SectionSubtitle" Text="Configurez l'adresse IP et les lettres de lecteurs partagés." FontSize="12" Foreground="#64748B" Margin="0,2,0,0"/>
                    </StackPanel>

                    <StackPanel Grid.Column="1" Orientation="Horizontal" VerticalAlignment="Top">
                        <Button x:Name="CloseButton" Width="28" Height="28" Background="Transparent" BorderThickness="0" Cursor="Hand"
                                ToolTip="Fermer la fenêtre">
                            <TextBlock Text="&#xE8BB;" FontFamily="Segoe MDL2 Assets" FontSize="12" Foreground="#64748B" HorizontalAlignment="Center" VerticalAlignment="Center"/>
                        </Button>
                    </StackPanel>
                </Grid>

                <!-- Bandeau de Notification / Alerte -->
                <Border x:Name="NoticeBar" Grid.Row="1" Background="#ECFDF5" BorderBrush="#A7F3D0" BorderThickness="1" CornerRadius="6"
                        Padding="12,8" Margin="0,0,0,14" Visibility="Collapsed">
                    <StackPanel Orientation="Horizontal">
                        <TextBlock x:Name="NoticeIcon" Text="&#xE73E;" FontFamily="Segoe MDL2 Assets" FontSize="14" Foreground="#059669" Margin="0,0,8,0" VerticalAlignment="Center"/>
                        <TextBlock x:Name="NoticeText" Text="Paramètres enregistrés avec succès." FontSize="12" Foreground="#065F46" VerticalAlignment="Center"/>
                    </StackPanel>
                </Border>

                <!-- CONTENEUR DES ONGLETS -->
                <Grid Grid.Row="2">

                    <!-- SECTION 1 : PARAMETRES DU SERVEUR -->
                    <ScrollViewer x:Name="ViewSettings" VerticalScrollBarVisibility="Auto" Visibility="Visible">
                        <StackPanel Margin="0,0,4,0">
                            <!-- Bloc Adresse Serveur -->
                            <TextBlock Text="Adresse du Serveur NAS (IP ou nom d'hôte)" FontSize="12" FontWeight="SemiBold" Foreground="#334155" Margin="0,0,0,4"/>
                            <Border CornerRadius="6" Margin="0,0,0,14">
                                <TextBox x:Name="TxtServer" Text="$($cfg.Server)"/>
                            </Border>

                            <!-- Bloc Espace Personnel -->
                            <Border Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="14,12" Margin="0,0,0,14">
                                <StackPanel>
                                    <TextBlock Text="Espace Personnel (Lecteur privé)" FontSize="13" FontWeight="SemiBold" Foreground="#0F172A" Margin="0,0,0,8"/>
                                    <Grid>
                                        <Grid.ColumnDefinitions>
                                            <ColumnDefinition Width="2*"/>
                                            <ColumnDefinition Width="14"/>
                                            <ColumnDefinition Width="1*"/>
                                        </Grid.ColumnDefinitions>
                                        <StackPanel Grid.Column="0">
                                            <TextBlock Text="Nom du partage (ex: home)" FontSize="11" Foreground="#64748B" Margin="0,0,0,4"/>
                                            <TextBox x:Name="TxtHomeShare" Text="$($cfg.HomeShare)"/>
                                        </StackPanel>
                                        <StackPanel Grid.Column="2">
                                            <TextBlock Text="Lettre de lecteur" FontSize="11" Foreground="#64748B" Margin="0,0,0,4"/>
                                            <TextBox x:Name="TxtHomeDrive" Text="$($cfg.HomeDrive)"/>
                                        </StackPanel>
                                    </Grid>
                                </StackPanel>
                            </Border>

                            <!-- Bloc Espace Public -->
                            <Border Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="14,12" Margin="0,0,0,18">
                                <StackPanel>
                                    <TextBlock Text="Espace Public (Documents partagés)" FontSize="13" FontWeight="SemiBold" Foreground="#0F172A" Margin="0,0,0,8"/>
                                    <Grid>
                                        <Grid.ColumnDefinitions>
                                            <ColumnDefinition Width="2*"/>
                                            <ColumnDefinition Width="14"/>
                                            <ColumnDefinition Width="1*"/>
                                        </Grid.ColumnDefinitions>
                                        <StackPanel Grid.Column="0">
                                            <TextBlock Text="Nom du partage (ex: Public)" FontSize="11" Foreground="#64748B" Margin="0,0,0,4"/>
                                            <TextBox x:Name="TxtPublicShare" Text="$($cfg.PublicShare)"/>
                                        </StackPanel>
                                        <StackPanel Grid.Column="2">
                                            <TextBlock Text="Lettre de lecteur" FontSize="11" Foreground="#64748B" Margin="0,0,0,4"/>
                                            <TextBox x:Name="TxtPublicDrive" Text="$($cfg.PublicDrive)"/>
                                        </StackPanel>
                                    </Grid>
                                </StackPanel>
                            </Border>

                            <TextBlock Text="Nom du profil" FontSize="12" FontWeight="SemiBold" Foreground="#334155" Margin="0,0,0,4"/>
                            <TextBox x:Name="TxtProfileName" Text="$($cfg.Name)" Margin="0,0,0,10"/>
                            <StackPanel Orientation="Horizontal" HorizontalAlignment="Left" Margin="0,0,0,12">
                                <Button x:Name="BtnExportProfile" Content="Exporter .nasprofile" Padding="12,7" Margin="0,0,8,0"/>
                                <Button x:Name="BtnImportProfile" Content="Importer un profil" Padding="12,7"/>
                            </StackPanel>

                            <Button x:Name="BtnSaveConfig" Height="38" Background="#2563EB" Foreground="#FFFFFF" FontWeight="SemiBold" FontSize="13" Cursor="Hand" BorderThickness="0" HorizontalAlignment="Right" Padding="20,0">
                                <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="6"/></Style></Button.Resources>
                                <StackPanel Orientation="Horizontal">
                                    <TextBlock Text="&#xE74E;" FontFamily="Segoe MDL2 Assets" FontSize="13" Margin="0,0,8,0" VerticalAlignment="Center"/>
                                    <TextBlock Text="Enregistrer les paramètres" VerticalAlignment="Center"/>
                                </StackPanel>
                            </Button>
                        </StackPanel>
                    </ScrollViewer>

                    <!-- SECTION 2 : ACTIONS RAPIDES & MAINTENANCE -->
                    <ScrollViewer x:Name="ViewActions" VerticalScrollBarVisibility="Auto" Visibility="Collapsed">
                        <StackPanel Margin="0,0,4,0">
                            <TextBlock Text="Lanceurs rapides pour les scripts de gestion du NAS :" FontSize="12" Foreground="#64748B" Margin="0,0,0,12"/>

                            <!-- Carte 1 : Connexion -->
                            <Border Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="14,12" Margin="0,0,0,10">
                                <Grid>
                                    <Grid.ColumnDefinitions>
                                        <ColumnDefinition Width="*"/>
                                        <ColumnDefinition Width="Auto"/>
                                    </Grid.ColumnDefinitions>
                                    <StackPanel Grid.Column="0">
                                        <TextBlock Text="Connexion au NAS" FontSize="13" FontWeight="SemiBold" Foreground="#0F172A"/>
                                        <TextBlock Text="Affiche le formulaire d'authentification et monte les disques." FontSize="11" Foreground="#64748B" Margin="0,2,0,0"/>
                                    </StackPanel>
                                    <Button x:Name="BtnRunConnect" Grid.Column="1" Content="Lancer" Height="32" Padding="16,0" Background="#2563EB" Foreground="#FFFFFF" FontSize="12" FontWeight="SemiBold" BorderThickness="0" Cursor="Hand">
                                        <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="5"/></Style></Button.Resources>
                                    </Button>
                                </Grid>
                            </Border>

                            <!-- Carte 2 : Déconnexion -->
                            <Border Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="14,12" Margin="0,0,0,10">
                                <Grid>
                                    <Grid.ColumnDefinitions>
                                        <ColumnDefinition Width="*"/>
                                        <ColumnDefinition Width="Auto"/>
                                    </Grid.ColumnDefinitions>
                                    <StackPanel Grid.Column="0">
                                        <TextBlock Text="Déconnexion des Lecteurs" FontSize="13" FontWeight="SemiBold" Foreground="#0F172A"/>
                                        <TextBlock Text="Démonte H: et P: puis purge le cache d'identification Windows." FontSize="11" Foreground="#64748B" Margin="0,2,0,0"/>
                                    </StackPanel>
                                    <Button x:Name="BtnRunDisconnect" Grid.Column="1" Content="Déconnecter" Height="32" Padding="16,0" Background="#F1F5F9" Foreground="#0F172A" BorderBrush="#CBD5E1" BorderThickness="1" FontSize="12" FontWeight="SemiBold" Cursor="Hand">
                                        <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="5"/></Style></Button.Resources>
                                    </Button>
                                </Grid>
                            </Border>

                            <!-- Carte 3 : Espace Personnel -->
                            <Border Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="14,12" Margin="0,0,0,10">
                                <Grid>
                                    <Grid.ColumnDefinitions>
                                        <ColumnDefinition Width="*"/>
                                        <ColumnDefinition Width="Auto"/>
                                    </Grid.ColumnDefinitions>
                                    <StackPanel Grid.Column="0">
                                        <TextBlock Text="Ouvrir l'Espace Personnel" FontSize="13" FontWeight="SemiBold" Foreground="#0F172A"/>
                                        <TextBlock Text="Vérifie la connexion et ouvre le lecteur privé dans l'Explorateur." FontSize="11" Foreground="#64748B" Margin="0,2,0,0"/>
                                    </StackPanel>
                                    <Button x:Name="BtnRunOpen" Grid.Column="1" Content="Ouvrir" Height="32" Padding="16,0" Background="#F1F5F9" Foreground="#0F172A" BorderBrush="#CBD5E1" BorderThickness="1" FontSize="12" FontWeight="SemiBold" Cursor="Hand">
                                        <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="5"/></Style></Button.Resources>
                                    </Button>
                                </Grid>
                            </Border>

                            <!-- Carte 4 : Diagnostic Réseau -->
                            <Border Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="14,12" Margin="0,0,0,14">
                                <Grid>
                                    <Grid.ColumnDefinitions>
                                        <ColumnDefinition Width="*"/>
                                        <ColumnDefinition Width="Auto"/>
                                    </Grid.ColumnDefinitions>
                                    <StackPanel Grid.Column="0">
                                        <TextBlock Text="Diagnostic Réseau &amp; Ports" FontSize="13" FontWeight="SemiBold" Foreground="#0F172A"/>
                                        <TextBlock Text="Teste le port SMB 445, la connexion Internet et l'état des lettres." FontSize="11" Foreground="#64748B" Margin="0,2,0,0"/>
                                    </StackPanel>
                                    <Button x:Name="BtnRunDiag" Grid.Column="1" Content="Diagnostiquer" Height="32" Padding="16,0" Background="#0F172A" Foreground="#FFFFFF" BorderThickness="0" FontSize="12" FontWeight="SemiBold" Cursor="Hand">
                                        <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="5"/></Style></Button.Resources>
                                    </Button>
                                </Grid>
                            </Border>

                            <!-- Boîte de Résultat Diagnostic -->
                            <Border x:Name="DiagResultBox" Background="#FFFFFF" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="12,10" Visibility="Collapsed">
                                <StackPanel>
                                    <TextBlock Text="Résultats du diagnostic :" FontSize="11" FontWeight="SemiBold" Foreground="#64748B" Margin="0,0,0,6"/>
                                    <TextBlock x:Name="DiagResultText" FontSize="12" FontFamily="Consolas" Foreground="#0F172A" TextWrapping="Wrap"/>
                                </StackPanel>
                            </Border>
                        </StackPanel>
                    </ScrollViewer>

                    <!-- SECTION 3 : GESTION DES RACCOURCIS BUREAU -->
                    <ScrollViewer x:Name="ViewShortcuts" VerticalScrollBarVisibility="Auto" Visibility="Collapsed">
                        <StackPanel Margin="0,0,4,0">
                            <Border Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="16,14" Margin="0,0,0,16">
                                <StackPanel>
                                    <TextBlock Text="Raccourcis Utilisateur sur le Bureau" FontSize="14" FontWeight="SemiBold" Foreground="#0F172A" Margin="0,0,0,4"/>
                                    <TextBlock Text="Déployez ou mettez à jour en un clic les 4 raccourcis du connecteur sur le Bureau Windows de cette session." FontSize="12" Foreground="#64748B" TextWrapping="Wrap"/>

                                    <StackPanel Margin="0,14,0,4">
                                        <TextBlock Text="• Connexion au NAS (Connexion-NAS.ps1)" FontSize="12" Foreground="#334155" Margin="0,2,0,0"/>
                                        <TextBlock Text="• Déconnexion du NAS (Deconnexion-NAS.ps1)" FontSize="12" Foreground="#334155" Margin="0,2,0,0"/>
                                        <TextBlock Text="• Mon Espace Personnel (Ouvrir-Espace-Personnel.ps1)" FontSize="12" Foreground="#334155" Margin="0,2,0,0"/>
                                        <TextBlock Text="• Configuration du NAS (Nas-Configuration.ps1)" FontSize="12" Foreground="#334155" Margin="0,2,0,0"/>
                                    </StackPanel>
                                </StackPanel>
                            </Border>

                            <Grid>
                                <Grid.ColumnDefinitions>
                                    <ColumnDefinition Width="*"/>
                                    <ColumnDefinition Width="12"/>
                                    <ColumnDefinition Width="*"/>
                                </Grid.ColumnDefinitions>

                                <Button x:Name="BtnCreateShortcuts" Grid.Column="0" Height="40" Background="#2563EB" Foreground="#FFFFFF" FontWeight="SemiBold" FontSize="13" Cursor="Hand" BorderThickness="0">
                                    <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="6"/></Style></Button.Resources>
                                    <StackPanel Orientation="Horizontal">
                                        <TextBlock Text="&#xE710;" FontFamily="Segoe MDL2 Assets" FontSize="13" Margin="0,0,8,0" VerticalAlignment="Center"/>
                                        <TextBlock Text="Créer / Mettre à jour" VerticalAlignment="Center"/>
                                    </StackPanel>
                                </Button>

                                <Button x:Name="BtnDeleteShortcuts" Grid.Column="2" Height="40" Background="#FEE2E2" Foreground="#DC2626" FontWeight="SemiBold" FontSize="13" Cursor="Hand" BorderThickness="0">
                                    <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="6"/></Style></Button.Resources>
                                    <StackPanel Orientation="Horizontal">
                                        <TextBlock Text="&#xE74D;" FontFamily="Segoe MDL2 Assets" FontSize="13" Margin="0,0,8,0" VerticalAlignment="Center"/>
                                        <TextBlock Text="Supprimer du Bureau" VerticalAlignment="Center"/>
                                    </StackPanel>
                                </Button>
                            </Grid>
                        </StackPanel>
                    </ScrollViewer>

                    <!-- SECTION 4 : A PROPOS & MISES A JOUR -->
                    <ScrollViewer x:Name="ViewAbout" VerticalScrollBarVisibility="Auto" Visibility="Collapsed">
                        <StackPanel Margin="0,0,4,0">
                            <Border Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="16,14" Margin="0,0,0,16">
                                <StackPanel>
                                    <TextBlock Text="Connecteur NAS - Suite Autonome" FontSize="14" FontWeight="SemiBold" Foreground="#0F172A"/>
                                    <TextBlock Text="Version installée : $script:NasVersion" FontSize="12" FontWeight="SemiBold" Foreground="#2563EB" Margin="0,4,0,10"/>
                                    <TextBlock Text="Architecture : PowerShell $($PSVersionTable.PSVersion) (STA) - Windows" FontSize="12" Foreground="#64748B" Margin="0,1,0,0"/>
                                    <TextBlock Text="© 2026 — Suite NAS, projet académique BTS SIO / École. Architecture co-conçue avec assistance IA ; conception, validation et déploiement restent sous responsabilité humaine." TextWrapping="Wrap" FontSize="11" Foreground="#64748B" Margin="0,10,0,0"/>
                                    <TextBlock Text="Utilisateur actuel : $([System.Security.Principal.WindowsIdentity]::GetCurrent().Name)" FontSize="12" Foreground="#64748B" Margin="0,1,0,0"/>
                                    <TextBlock Text="Emplacement : $PSScriptRoot" FontSize="12" Foreground="#64748B" Margin="0,1,0,0"/>
                                </StackPanel>
                            </Border>

                            <Border Background="#FFFFFF" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Padding="16,14" Margin="0,0,0,16">
                                <Grid>
                                    <Grid.ColumnDefinitions>
                                        <ColumnDefinition Width="*"/>
                                        <ColumnDefinition Width="Auto"/>
                                    </Grid.ColumnDefinitions>
                                    <StackPanel Grid.Column="0">
                                        <TextBlock Text="Mises à jour automatiques" FontSize="13" FontWeight="SemiBold" Foreground="#0F172A"/>
                                        <TextBlock Text="Rechercher une nouvelle version publiée sur le dossier de maintenance du NAS." FontSize="11" Foreground="#64748B" Margin="0,2,0,0"/>
                                    </StackPanel>
                                    <Button x:Name="BtnCheckUpdates" Grid.Column="1" Content="Vérifier maintenant" Height="32" Padding="16,0" Background="#0F172A" Foreground="#FFFFFF" BorderThickness="0" FontSize="12" FontWeight="SemiBold" Cursor="Hand">
                                        <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="5"/></Style></Button.Resources>
                                    </Button>
                                </Grid>
                            </Border>

                            <Button x:Name="BtnOpenLog" Height="36" Background="#F1F5F9" Foreground="#334155" FontWeight="SemiBold" FontSize="12" Cursor="Hand" BorderBrush="#CBD5E1" BorderThickness="1" HorizontalAlignment="Left" Padding="16,0">
                                <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="6"/></Style></Button.Resources>
                                <StackPanel Orientation="Horizontal">
                                    <TextBlock Text="&#xE81C;" FontFamily="Segoe MDL2 Assets" FontSize="12" Margin="0,0,8,0" VerticalAlignment="Center"/>
                                    <TextBlock Text="Ouvrir le fichier de journalisation (nas.log)" VerticalAlignment="Center"/>
                                </StackPanel>
                            </Button>
                        </StackPanel>
                    </ScrollViewer>

                </Grid>
            </Grid>
        </Grid>
    </Border>
</Window>
"@

$reader = New-Object System.Xml.XmlNodeReader $xaml
$window = [Windows.Markup.XamlReader]::Load($reader)
$script:NasTheme = Get-NasTheme
if ($script:NasTheme -eq 'Dark') { try { $window.Background = [Windows.Media.BrushConverter]::new().ConvertFromString('#111827'); $window.Foreground = [Windows.Media.BrushConverter]::new().ConvertFromString('#F9FAFB') } catch {} }
$txtProfileName = $window.FindName('TxtProfileName')
$btnExportProfile = $window.FindName('BtnExportProfile')
$btnImportProfile = $window.FindName('BtnImportProfile')

# ---------- Récupération des contrôles --------------------------------
$closeBtn        = $window.FindName('CloseButton')
$sectionTitle    = $window.FindName('SectionTitle')
$sectionSubtitle = $window.FindName('SectionSubtitle')
$noticeBar       = $window.FindName('NoticeBar')
$noticeText      = $window.FindName('NoticeText')
$noticeIcon      = $window.FindName('NoticeIcon')

# Navigation
$navBtnSettings  = $window.FindName('NavBtnSettings')
$navBtnActions   = $window.FindName('NavBtnActions')
$navBtnShortcuts = $window.FindName('NavBtnShortcuts')
$navBtnAbout     = $window.FindName('NavBtnAbout')

$viewSettings    = $window.FindName('ViewSettings')
$viewActions     = $window.FindName('ViewActions')
$viewShortcuts   = $window.FindName('ViewShortcuts')
$viewAbout       = $window.FindName('ViewAbout')

# Champs Paramètres
$txtServer       = $window.FindName('TxtServer')
$txtHomeShare    = $window.FindName('TxtHomeShare')
$txtHomeDrive    = $window.FindName('TxtHomeDrive')
$txtPublicShare  = $window.FindName('TxtPublicShare')
$txtPublicDrive  = $window.FindName('TxtPublicDrive')
$btnSaveConfig   = $window.FindName('BtnSaveConfig')

# Actions rapides
$btnRunConnect    = $window.FindName('BtnRunConnect')
$btnRunDisconnect = $window.FindName('BtnRunDisconnect')
$btnRunOpen       = $window.FindName('BtnRunOpen')
$btnRunDiag       = $window.FindName('BtnRunDiag')
$diagResultBox    = $window.FindName('DiagResultBox')
$diagResultText   = $window.FindName('DiagResultText')

# Raccourcis
$btnCreateShortcuts = $window.FindName('BtnCreateShortcuts')
$btnDeleteShortcuts = $window.FindName('BtnDeleteShortcuts')

# À propos
$btnCheckUpdates  = $window.FindName('BtnCheckUpdates')
$btnOpenLog       = $window.FindName('BtnOpenLog')
$statusDot        = $window.FindName('StatusDot')
$statusQuickLabel = $window.FindName('StatusQuickLabel')

# ---------- Fonctions d'interface ------------------------------------
function Show-Notification {
    param([string]$Message, [ValidateSet('Success', 'Info', 'Error')][string]$Type = 'Success')

    $noticeBar.Visibility = 'Visible'
    $noticeText.Text = $Message

    $conv = [System.Windows.Media.BrushConverter]::new()
    if ($Type -eq 'Success') {
        $noticeBar.Background   = $conv.ConvertFromString('#ECFDF5')
        $noticeBar.BorderBrush  = $conv.ConvertFromString('#A7F3D0')
        $noticeIcon.Text        = [string][char]0xE73E
        $noticeIcon.Foreground  = $conv.ConvertFromString('#059669')
        $noticeText.Foreground  = $conv.ConvertFromString('#065F46')
    }
    elseif ($Type -eq 'Error') {
        $noticeBar.Background   = $conv.ConvertFromString('#FEF2F2')
        $noticeBar.BorderBrush  = $conv.ConvertFromString('#FECACA')
        $noticeIcon.Text        = [string][char]0xEA39
        $noticeIcon.Foreground  = $conv.ConvertFromString('#DC2626')
        $noticeText.Foreground  = $conv.ConvertFromString('#991B1B')
    }
    else {
        $noticeBar.Background   = $conv.ConvertFromString('#EFF6FF')
        $noticeBar.BorderBrush  = $conv.ConvertFromString('#BFDBFE')
        $noticeIcon.Text        = [string][char]0xE946
        $noticeIcon.Foreground  = $conv.ConvertFromString('#2563EB')
        $noticeText.Foreground  = $conv.ConvertFromString('#1E40AF')
    }
}

function Switch-Tab {
    param([string]$TabName)

    $noticeBar.Visibility = 'Collapsed'
    $conv = [System.Windows.Media.BrushConverter]::new()

    # Reset tous les boutons sidebar
    foreach ($btn in @($navBtnSettings, $navBtnActions, $navBtnShortcuts, $navBtnAbout)) {
        $btn.Background = [System.Windows.Media.Brushes]::Transparent
        $sp = $btn.Content -as [System.Windows.Controls.StackPanel]
        if ($sp) {
            ($sp.Children[0] -as [System.Windows.Controls.TextBlock]).Foreground = $conv.ConvertFromString('#64748B')
            ($sp.Children[1] -as [System.Windows.Controls.TextBlock]).Foreground = $conv.ConvertFromString('#334155')
            ($sp.Children[1] -as [System.Windows.Controls.TextBlock]).FontWeight = [System.Windows.FontWeights]::Normal
        }
    }

    # Cacher toutes les vues
    $viewSettings.Visibility  = 'Collapsed'
    $viewActions.Visibility   = 'Collapsed'
    $viewShortcuts.Visibility = 'Collapsed'
    $viewAbout.Visibility     = 'Collapsed'

    # Activer la sélection
    $activeBtn = $null
    switch ($TabName) {
        'Settings' {
            $viewSettings.Visibility = 'Visible'
            $activeBtn = $navBtnSettings
            $sectionTitle.Text = 'Paramètres du Serveur NAS'
            $sectionSubtitle.Text = 'Configurez l''adresse IP et les lettres de lecteurs partagés.'
        }
        'Actions' {
            $viewActions.Visibility = 'Visible'
            $activeBtn = $navBtnActions
            $sectionTitle.Text = 'Actions Rapides & Maintenance'
            $sectionSubtitle.Text = 'Lancez directement les outils de connexion, déconnexion et diagnostic.'
        }
        'Shortcuts' {
            $viewShortcuts.Visibility = 'Visible'
            $activeBtn = $navBtnShortcuts
            $sectionTitle.Text = 'Gestion des Raccourcis Bureau'
            $sectionSubtitle.Text = 'Installez ou retirez les raccourcis d''accès direct sur votre Bureau.'
        }
        'About' {
            $viewAbout.Visibility = 'Visible'
            $activeBtn = $navBtnAbout
            $sectionTitle.Text = 'À propos & Mises à jour'
            $sectionSubtitle.Text = 'Informations de version, maintenance et journal des événements.'
        }
    }

    if ($activeBtn) {
        $activeBtn.Background = $conv.ConvertFromString('#EFF6FF')
        $sp = $activeBtn.Content -as [System.Windows.Controls.StackPanel]
        if ($sp) {
            ($sp.Children[0] -as [System.Windows.Controls.TextBlock]).Foreground = $conv.ConvertFromString('#2563EB')
            ($sp.Children[1] -as [System.Windows.Controls.TextBlock]).Foreground = $conv.ConvertFromString('#1E40AF')
            ($sp.Children[1] -as [System.Windows.Controls.TextBlock]).FontWeight = [System.Windows.FontWeights]::SemiBold
        }
    }
}

# Navigation Clics
$navBtnSettings.Add_Click({ Switch-Tab 'Settings' })
$navBtnActions.Add_Click({ Switch-Tab 'Actions' })
$navBtnShortcuts.Add_Click({ Switch-Tab 'Shortcuts' })
$navBtnAbout.Add_Click({ Switch-Tab 'About' })

# Fermeture / Déplacement
$closeBtn.Add_Click({ $window.Close() })
$window.Add_MouseLeftButtonDown({ try { $window.DragMove() } catch { } })
$window.Add_KeyDown({ if ($_.Key -eq [Windows.Input.Key]::Escape) { $window.Close() } })

# ---------- Evénements Métier -----------------------------------------

# 1. Enregistrement des Paramètres
$btnSaveConfig.Add_Click({
    try {
        Save-NasConfiguration -Server $txtServer.Text `
                              -HomeShare $txtHomeShare.Text `
                              -HomeDrive $txtHomeDrive.Text `
                              -PublicShare $txtPublicShare.Text `
                              -PublicDrive $txtPublicDrive.Text `
                              -ProfileName $txtProfileName.Text

        Show-Notification 'Paramètres enregistrés avec succès dans le Registre et config.json.' 'Success'
        Test-QuickNasStatus
    }
    catch {
        Show-Notification $_.Exception.Message 'Error'
    }
})

# Import/export de profils .nasprofile
$btnExportProfile.Add_Click({
    try { $p=[PSCustomObject]@{Name=$txtProfileName.Text.Trim();Server=(Normalize-NasServerName $txtServer.Text);HomeShare=$txtHomeShare.Text.Trim();HomeDrive=($txtHomeDrive.Text.TrimEnd(':').ToUpper()+':');PublicShare=$txtPublicShare.Text.Trim();PublicDrive=($txtPublicDrive.Text.TrimEnd(':').ToUpper()+':')}; $saved=Export-NasProfile $p; if($saved){Show-Notification "Profil exporté : $saved" 'Success'} }
    catch { Show-Notification ("Export impossible : "+$_.Exception.Message) 'Error' }
})
$btnImportProfile.Add_Click({
    try { $p=Import-NasProfile; if($p){$txtProfileName.Text=[string]$p.Name;$txtServer.Text=[string]$p.Server;$txtHomeShare.Text=[string]$p.HomeShare;$txtHomeDrive.Text=[string]$p.HomeDrive;$txtPublicShare.Text=[string]$p.PublicShare;$txtPublicDrive.Text=[string]$p.PublicDrive;Show-Notification 'Profil importé dans le formulaire. Cliquez sur Enregistrer pour l''activer.' 'Success'} }
    catch { Show-Notification ("Import impossible : "+$_.Exception.Message) 'Error' }
})

# 2. Actions Rapides
$ps51 = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'

$btnRunConnect.Add_Click({
    $scriptPath = Join-Path $PSScriptRoot 'Connexion-NAS.ps1'
    if (Test-Path -LiteralPath $scriptPath) {
        Start-Process -FilePath $ps51 -WindowStyle Hidden -ArgumentList @('-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', ('"{0}"' -f $scriptPath))
        Show-Notification 'Script Connexion-NAS.ps1 lancé.' 'Info'
    }
    else {
        Show-Notification "Fichier Connexion-NAS.ps1 introuvable dans $PSScriptRoot." 'Error'
    }
})

$btnRunDisconnect.Add_Click({
    $scriptPath = Join-Path $PSScriptRoot 'Deconnexion-NAS.ps1'
    if (Test-Path -LiteralPath $scriptPath) {
        Start-Process -FilePath $ps51 -WindowStyle Hidden -ArgumentList @('-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', ('"{0}"' -f $scriptPath))
        Show-Notification 'Script Deconnexion-NAS.ps1 lancé.' 'Info'
    }
    else {
        Show-Notification "Fichier Deconnexion-NAS.ps1 introuvable dans $PSScriptRoot." 'Error'
    }
})

$btnRunOpen.Add_Click({
    $scriptPath = Join-Path $PSScriptRoot 'Ouvrir-Espace-Personnel.ps1'
    if (Test-Path -LiteralPath $scriptPath) {
        Start-Process -FilePath $ps51 -WindowStyle Hidden -ArgumentList @('-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', ('"{0}"' -f $scriptPath))
        Show-Notification 'Script Ouvrir-Espace-Personnel.ps1 lancé.' 'Info'
    }
    else {
        Show-Notification "Fichier Ouvrir-Espace-Personnel.ps1 introuvable dans $PSScriptRoot." 'Error'
    }
})

$btnRunDiag.Add_Click({
    $diagResultBox.Visibility = 'Collapsed'
    $btnRunDiag.IsEnabled = $false
    $window.Dispatcher.Invoke([Action]{}, [Windows.Threading.DispatcherPriority]::Render)

    try {
        $diagLines = Invoke-ConfigurationDiagnostics -Server $txtServer.Text -HomeDrive $txtHomeDrive.Text -PublicDrive $txtPublicDrive.Text
        $diagResultText.Text = ($diagLines -join "`n")
        $diagResultBox.Visibility = 'Visible'
        Show-Notification 'Diagnostic réseau terminé avec succès.' 'Success'
    }
    catch {
        Show-Notification ("Erreur diagnostic : " + $_.Exception.Message) 'Error'
    }
    finally {
        $btnRunDiag.IsEnabled = $true
    }
})

# 3. Raccourcis Bureau
$btnCreateShortcuts.Add_Click({
    try {
        $createdList = Create-DesktopShortcuts
        Show-Notification "4 raccourcis ont été créés sur le Bureau avec succès." 'Success'
    }
    catch {
        Show-Notification ("Erreur création raccourcis : " + $_.Exception.Message) 'Error'
    }
})

$btnDeleteShortcuts.Add_Click({
    try {
        $count = Remove-DesktopShortcuts
        Show-Notification "$count raccourci(s) supprimé(s) du Bureau." 'Info'
    }
    catch {
        Show-Notification ("Erreur suppression raccourcis : " + $_.Exception.Message) 'Error'
    }
})

# 4. À propos & Log
$btnCheckUpdates.Add_Click({
    $btnCheckUpdates.IsEnabled = $false
    $window.Dispatcher.Invoke([Action]{}, [Windows.Threading.DispatcherPriority]::Render)

    try {
        $srv = Normalize-NasServerName $txtServer.Text
        $updateDir = "\\$srv\$($txtPublicShare.Text)\MAJ"
        $versionFile = Join-Path $updateDir 'version.txt'

        if (-not (Test-NasPort -Server $srv -Port 445 -TimeoutMs 1500)) {
            Show-Notification "Serveur NAS injoignable sur le réseau local (port SMB 445)." 'Error'
            return
        }

        if (Test-Path -LiteralPath $versionFile) {
            $remoteVer = (Get-Content -LiteralPath $versionFile -TotalCount 1).Trim()
            if ([version]$remoteVer -gt [version]$script:NasVersion) {
                Show-Notification "Une mise à jour est disponible : v$remoteVer (actuelle : v$($script:NasVersion)). Lancez Connexion-NAS.ps1 pour appliquer." 'Info'
            }
            else {
                Show-Notification "Votre connecteur est à jour (version $script:NasVersion)." 'Success'
            }
        }
        else {
            Show-Notification "Aucun fichier de mise à jour distant trouvé dans $updateDir." 'Info'
        }
    }
    catch {
        Show-Notification ("Erreur vérification mise à jour : " + $_.Exception.Message) 'Error'
    }
    finally {
        $btnCheckUpdates.IsEnabled = $true
    }
})

$btnOpenLog.Add_Click({
    if (Test-Path -LiteralPath $script:NasLogFile) {
        Start-Process notepad.exe "`"$script:NasLogFile`""
    }
    else {
        Show-Notification "Le fichier journal n'existe pas encore." 'Info'
    }
})

# ---------- Test ping rapide du NAS au lancement --------------------
function Test-QuickNasStatus {
    $srv = Normalize-NasServerName $txtServer.Text
    $conv = [System.Windows.Media.BrushConverter]::new()
    if ([string]::IsNullOrWhiteSpace($srv)) {
        $statusDot.Fill = $conv.ConvertFromString('#94A3B8')
        $statusQuickLabel.Text = 'Serveur non défini'
        return
    }

    $online = Test-NasPort -Server $srv -Port 445 -TimeoutMs 1000
    if ($online) {
        $statusDot.Fill = $conv.ConvertFromString('#10B981')
        $statusQuickLabel.Text = 'NAS en ligne'
        $statusQuickLabel.Foreground = $conv.ConvertFromString('#047857')
    }
    else {
        $statusDot.Fill = $conv.ConvertFromString('#EF4444')
        $statusQuickLabel.Text = 'NAS hors ligne'
        $statusQuickLabel.Foreground = $conv.ConvertFromString('#B91C1C')
    }
}

$window.Add_ContentRendered({
    Set-NasWindowForeground $window
    # Test asynchrone pour ne pas ralentir le rendu initial
    [Windows.Threading.Dispatcher]::CurrentDispatcher.BeginInvoke([Action]{
        Test-QuickNasStatus
    }, [Windows.Threading.DispatcherPriority]::Background) | Out-Null
})

$window.ShowDialog() | Out-Null
Write-NasLog 'Panneau de configuration fermé'

}
catch {
    Show-NasFatal $_
    exit 1
}
finally {
    try {
        foreach ($e in @($Error | Select-Object -First 8)) {
            if ($e.Exception.Message -notmatch 'Could not find|introuvable') {
                Write-NasLog ('(info) ' + $e.Exception.Message)
            }
        }
    } catch { }
}
