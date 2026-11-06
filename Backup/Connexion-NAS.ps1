# =====================================================================
# Connexion-NAS - fichier AUTONOME (aucun autre fichier requis, sauf les
# deux autres raccourcis pour le bouton "Me connecter au NAS").
# Enregistrer en "UTF-8 avec BOM", avec des apostrophes droites ' uniquement.
#
# En cas de problème : une fenêtre d'erreur s'affiche et le détail est
# écrit dans  %LOCALAPPDATA%\NAS-Connecteur\nas.log
# =====================================================================
  
# ---------- GESTION DES PROFILS & CONFIGURATION SUITE NAS --------------
function Get-NasSuiteConfig {
    $jsonPath = Join-Path $env:LOCALAPPDATA 'NAS-Connecteur\config.json'
    $default = [PSCustomObject]@{ Name='NAS École'; Server='192.168.0.247'; HomeShare='home'; HomeDrive='H:'; PublicShare='Public'; PublicDrive='P:' }
    $profiles=@($default); $active='NAS École'; $security=[PSCustomObject]@{RequirePin=$false;PinHash='';PinSalt=''}; $theme='Auto'
    if (Test-Path -LiteralPath $jsonPath) { try { $j=Get-Content -LiteralPath $jsonPath -Raw -Encoding UTF8 | ConvertFrom-Json; if ($j.Profiles) { $profiles=@($j.Profiles) }; if ($j.ActiveProfile) {$active=[string]$j.ActiveProfile}; if ($j.Security) {$security=$j.Security}; if ($j.Theme) {$theme=[string]$j.Theme} } catch {} }
    $p=$profiles | Where-Object { $_.Name -eq $active } | Select-Object -First 1; if (!$p) {$p=$profiles[0]}; if (!$p) {$p=$default}
    foreach($x in $profiles) { foreach($n in @('Name','Server','HomeShare','HomeDrive','PublicShare','PublicDrive')) { if (!$x.$n) { if($x -eq $p) { $x | Add-Member -NotePropertyName $n -NotePropertyValue $default.$n -Force } } } }
    [PSCustomObject]@{ ActiveProfile=[string]$p.Name; Server=[string]$p.Server; HomeShare=[string]$p.HomeShare; HomeDrive=(([string]$p.HomeDrive).TrimEnd(':').ToUpper()+':'); PublicShare=[string]$p.PublicShare; PublicDrive=(([string]$p.PublicDrive).TrimEnd(':').ToUpper()+':'); Profiles=[System.Collections.ArrayList]@($profiles); Security=$security; Theme=$theme }
}

$script:NasSuiteConfig = Get-NasSuiteConfig
$NasServer = $script:NasSuiteConfig.Server
$NasAliases = @()
$NasHomeShare = $script:NasSuiteConfig.HomeShare
$NasHomeDrive = $script:NasSuiteConfig.HomeDrive
$NasPublicShare = $script:NasSuiteConfig.PublicShare
$NasPublicDrive = $script:NasSuiteConfig.PublicDrive
$NasCountdown = 8
$NasRememberUser = $true
$NasRegistryPath = 'HKCU:\Software\NAS-Server-Connector'
# ----------------------------------------------------------------------

$NasHomeDrive = $NasHomeDrive.TrimEnd(':') + ':'
$NasPublicDrive = $NasPublicDrive.TrimEnd(':') + ':'
$NasDash = [string][char]0x2014

# ---------- Journal + fenêtre d'erreur --------------------------------
$script:NasScriptName = 'Connexion-NAS'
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
        [System.Windows.MessageBox]::Show($text, 'Erreur - Connecteur NAS', 'OK', 'Error') | Out-Null
    }
    catch {
        try {
            Add-Type -AssemblyName System.Windows.Forms
            [System.Windows.Forms.MessageBox]::Show($text, 'Erreur - Connecteur NAS') | Out-Null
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

    # ---------- Outils communs --------------------------------------------
    function Normalize-NasServerName {
        param([AllowNull()][string]$Name)

        if ([string]::IsNullOrWhiteSpace($Name)) { return '' }
        $value = $Name.Trim()
        $value = $value -replace '^\\\\', ''
        return $value.TrimEnd('\')
    }

    # Serveur configuré + alias + dernière adresse utilisée avec succès (+ extras).
    function Get-NasServerNames {
        param([string[]]$Extra = @())

        $names = @($NasServer) + @($NasAliases) + @($Extra)
        try {
            $last = (Get-ItemProperty -Path $NasRegistryPath -Name LastServer -ErrorAction SilentlyContinue).LastServer
            if ($last) { $names += [string]$last }
        }
        catch { }
        return @($names | ForEach-Object { Normalize-NasServerName $_ } | Where-Object { $_ } | Select-Object -Unique)
    }

    function Test-NasServerName {
        param([AllowNull()][string]$Name)

        if ([string]::IsNullOrWhiteSpace($Name)) { return $false }
        return ($Name.Trim() -match '^[A-Za-z0-9](?:[A-Za-z0-9._-]*[A-Za-z0-9])?$')
    }

    # Vrai si "\\serveur\partage" correspond à un serveur connu ET au bon partage.
    function Test-NasRemotePath {
        param(
            [AllowNull()][string]$RemotePath,
            [Parameter(Mandatory)][string]$Share,
            [string[]]$Extra = @()
        )

        if ([string]::IsNullOrWhiteSpace($RemotePath)) { return $false }
        $match = [regex]::Match($RemotePath.Trim(), '^\\\\([^\\]+)\\(.+)$')
        if (-not $match.Success) { return $false }

        $remoteServer = Normalize-NasServerName $match.Groups[1].Value
        $remoteShare = $match.Groups[2].Value.TrimEnd('\')
        $known = @(Get-NasServerNames -Extra $Extra | Where-Object { $_ -ieq $remoteServer })
        return (($known.Count -gt 0) -and ($remoteShare -ieq $Share))
    }

    # Test rapide d'un port TCP : évite 20-30 s de blocage quand le NAS est éteint.
    function Test-NasPort {
        param([Parameter(Mandatory)][string]$Server, [int]$Port = 445, [int]$TimeoutMs = 3000)

        $client = New-Object System.Net.Sockets.TcpClient
        try {
            $task = $client.ConnectAsync($Server, $Port)
            return ($task.Wait($TimeoutMs) -and $client.Connected)
        }
        catch { return $false }
        finally { $client.Dispose() }
    }

    # Chemin réseau (\\serveur\partage) lié à une lettre de lecteur, ou $null.
    # Trois sources, de la plus fiable à la moins fiable (les lecteurs déconnectés sont inclus).
    function Get-NasDriveRemotePath {
        param([Parameter(Mandatory)][string]$Drive)

        $letter = $Drive.TrimEnd(':')

        # 1) Liaisons SMB
        try {
            $mapping = Get-SmbMapping -ErrorAction SilentlyContinue |
            Where-Object { $_.LocalPath -ieq "${letter}:" } |
            Select-Object -First 1
            if ($mapping -and $mapping.RemotePath) { return [string]$mapping.RemotePath }
        }
        catch { }

        # 2) Disque réseau vu par Windows (couvre les cas absents de la liste SMB)
        try {
            $disk = Get-CimInstance -ClassName Win32_LogicalDisk -Filter "DeviceID='${letter}:'" -ErrorAction SilentlyContinue
            if ($disk -and $disk.ProviderName) { return [string]$disk.ProviderName }
        }
        catch { }

        # 3) Lecteur créé dans cette session
        $psDrive = Get-PSDrive -Name $letter -PSProvider FileSystem -ErrorAction SilentlyContinue
        if ($psDrive -and $psDrive.DisplayRoot) { return [string]$psDrive.DisplayRoot }

        return $null
    }

    # La lettre est-elle déjà prise (clé USB, autre disque, autre partage) ?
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

    # Fonction pour trouver une lettre libre de secours
    function Get-AvailableDriveLetter {
        $candidates = @('M:', 'N:', 'R:', 'W:', 'Z:', 'X:', 'Y:')
        foreach ($letter in $candidates) {
            if (-not (Test-NasDriveLetterInUse $letter)) {
                return $letter
            }
        }
        return $null
    }

    # Le lecteur répond-il vraiment ? (port 445, puis accès au dossier)
    function Test-NasDriveReady {
        param([Parameter(Mandatory)][string]$Drive, [AllowNull()][string]$RemotePath)

        if ([string]::IsNullOrWhiteSpace($RemotePath)) { return $false }
        $server = [regex]::Match($RemotePath, '^\\\\([^\\]+)\\').Groups[1].Value
        if (-not $server) { return $false }
        if (-not (Test-NasPort -Server $server -TimeoutMs 2000)) { return $false }
        return (Test-Path -LiteralPath ($Drive.TrimEnd(':') + ':\'))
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

    function ConvertTo-NasXml {
        param([AllowNull()][string]$Text)
        if ($null -eq $Text) { return '' }
        return [System.Security.SecurityElement]::Escape($Text)
    }

    function Get-NasPinHash {
        param([string]$Pin, [string]$Salt = 'NAS-PRO-SALT-2026')
        if ([string]::IsNullOrEmpty($Pin)) { return '' }
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($Pin + $Salt)
        $hasher = [System.Security.Cryptography.SHA256]::Create()
        $hashBytes = $hasher.ComputeHash($bytes)
        return [BitConverter]::ToString($hashBytes) -replace '-'
    }

    function Invoke-NasPinUnlock {
        param(
            [string]$PinHash,
            [string]$PinSalt = 'NAS-PRO-SALT-2026'
        )

        if ([string]::IsNullOrWhiteSpace($PinHash)) { return $true }

        [xml]$pinXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Sécurité - Déverrouillage Requis"
        Width="430" Height="300"
        WindowStartupLocation="CenterScreen"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        ResizeMode="NoResize" ShowInTaskbar="True" Topmost="True"
        FontFamily="Segoe UI" UseLayoutRounding="True">
    <Window.Resources>
        <DropShadowEffect x:Key="DialogShadow" BlurRadius="26" ShadowDepth="6" Direction="270" Color="#000000" Opacity="0.25"/>
    </Window.Resources>
    <Border Margin="14" Background="#FFFFFF" CornerRadius="12" Effect="{StaticResource DialogShadow}" BorderBrush="#E2E8F0" BorderThickness="1">
        <Grid Margin="24">
            <Grid.RowDefinitions>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="Auto"/>
            </Grid.RowDefinitions>

            <StackPanel Grid.Row="0" Orientation="Horizontal" Margin="0,0,0,14">
                <Border Width="38" Height="38" CornerRadius="8" Background="#EFF6FF" BorderBrush="#DBEAFE" BorderThickness="1" Margin="0,0,12,0">
                    <TextBlock Text="&#xE72E;" FontFamily="Segoe MDL2 Assets" FontSize="18" Foreground="#2563EB" HorizontalAlignment="Center" VerticalAlignment="Center"/>
                </Border>
                <StackPanel VerticalAlignment="Center">
                    <TextBlock Text="Déverrouillage Sécurisé" FontSize="15" FontWeight="SemiBold" Foreground="#0F172A"/>
                    <TextBlock Text="Authentification requise pour monter le NAS" FontSize="11" Foreground="#64748B"/>
                </StackPanel>
            </StackPanel>

            <TextBlock Grid.Row="1" Text="Ce poste exige un déverrouillage préalable. Saisissez votre code PIN pour autoriser l'accès au serveur :" FontSize="12" Foreground="#334155" TextWrapping="Wrap" Margin="0,0,0,12"/>

            <Border x:Name="PinBorder" Grid.Row="2" Background="#FFFFFF" BorderBrush="#CBD5E1" BorderThickness="1" CornerRadius="6" Height="38" Margin="0,0,0,6">
                <PasswordBox x:Name="PinBox" BorderThickness="0" Background="Transparent" Padding="10,0" FontSize="16" VerticalContentAlignment="Center" MaxLength="16"/>
            </Border>

            <TextBlock x:Name="PinErrorText" Grid.Row="3" Text="" FontSize="11" Foreground="#DC2626" Visibility="Collapsed" Margin="2,0,0,10"/>

            <Grid Grid.Row="4" Margin="0,10,0,0">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="10"/>
                    <ColumnDefinition Width="*"/>
                </Grid.ColumnDefinitions>
                <Button x:Name="BtnCancel" Grid.Column="0" Height="36" Content="Annuler" Background="#F1F5F9" Foreground="#334155" BorderThickness="0" FontSize="12" FontWeight="SemiBold" Cursor="Hand">
                    <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="6"/></Style></Button.Resources>
                </Button>
                <Button x:Name="BtnUnlock" Grid.Column="2" Height="36" Content="Déverrouiller" Background="#2563EB" Foreground="#FFFFFF" BorderThickness="0" FontSize="12" FontWeight="SemiBold" Cursor="Hand" IsDefault="True">
                    <Button.Resources><Style TargetType="Border"><Setter Property="CornerRadius" Value="6"/></Style></Button.Resources>
                </Button>
            </Grid>
        </Grid>
    </Border>
</Window>
"@
        $reader = New-Object System.Xml.XmlNodeReader($pinXaml)
        $dialog = [Windows.Markup.XamlReader]::Load($reader)

        $pinBox = $dialog.FindName('PinBox')
        $pinError = $dialog.FindName('PinErrorText')
        $btnUnlock = $dialog.FindName('BtnUnlock')
        $btnCancel = $dialog.FindName('BtnCancel')

        $dialog.Add_MouseLeftButtonDown({ try { $dialog.DragMove() } catch { } })
        $dialog.Add_ContentRendered({ $pinBox.Focus() | Out-Null })

        $script:pinAuthorized = $false
        $script:pinAttempts = 0

        $btnCancel.Add_Click({ $dialog.Close() })

        $btnUnlock.Add_Click({
            $entered = $pinBox.Password
            $computedHash = Get-NasPinHash $entered $PinSalt
            if ($computedHash -eq $PinHash) {
                $script:pinAuthorized = $true
                Write-NasLog 'Déverrouillage PIN réussi'
                $dialog.Close()
            }
            else {
                $script:pinAttempts++
                Write-NasLog "Tentative PIN échouée ($($script:pinAttempts)/3)"
                $remaining = 3 - $script:pinAttempts
                if ($remaining -le 0) {
                    $pinError.Text = "Code PIN incorrect. Nombre maximal de tentatives atteint."
                    $pinError.Visibility = 'Visible'
                    $pinBox.IsEnabled = $false
                    $btnUnlock.IsEnabled = $false
                }
                else {
                    $pinError.Text = "Code PIN incorrect. Il vous reste $remaining tentative(s)."
                    $pinError.Visibility = 'Visible'
                    $pinBox.Clear()
                    $pinBox.Focus() | Out-Null
                }
            }
        })

        $dialog.ShowDialog() | Out-Null
        return $script:pinAuthorized
    }

    # ---------- Popup commune ---------------------------------------------
    function Show-NasPopup {
        param(
            [Parameter(Mandatory)][string]$Title,
            [Parameter(Mandatory)][string]$Message,
            [Parameter(Mandatory)][ValidateSet('Success', 'Info', 'Warning', 'Error')][string]$Type,
            [string[]]$Items = @(),
            [switch]$AutoClose,
            [int]$CountdownSeconds = 8,
            [switch]$OpenThisPc,
            [switch]$ShowConnectButton,
            [string]$ConnectScript
        )

        $seconds = [Math]::Max(1, $CountdownSeconds)

        $accent = switch ($Type) {
            'Success' { '#16A34A' }
            'Info' { '#2563EB' }
            'Warning' { '#EA580C' }
            'Error' { '#DC2626' }
        }
        $symbol = switch ($Type) {
            'Success' { [string][char]0x2713 }
            'Info' { 'i' }
            'Warning' { '!' }
            'Error' { [string][char]0x00D7 }
        }

        $bullet = [string][char]0x2022
        $titleXml = ConvertTo-NasXml $Title
        $messageXml = ConvertTo-NasXml $Message
        $itemLines = if ($Items.Count -gt 0) {
            ($Items | ForEach-Object { "$bullet " + (ConvertTo-NasXml $_) }) -join '&#x0A;'
        }
        else { '' }

        $itemsVisibility = if ($Items.Count -gt 0) { 'Visible' } else { 'Collapsed' }
        $timerVisibility = if ($AutoClose) { 'Visible' } else { 'Collapsed' }
        $connectVisibility = if ($ShowConnectButton) { 'Visible' } else { 'Collapsed' }

        [xml]$popupXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Connexion NAS"
        Width="460" SizeToContent="Height"
        MinHeight="240" MaxHeight="600"
        WindowStartupLocation="CenterScreen"
        ResizeMode="NoResize"
        WindowStyle="None"
        AllowsTransparency="True"
        Background="Transparent"
        ShowInTaskbar="True"
        Topmost="True"
        ShowActivated="True"
        FontFamily="Segoe UI"
        UseLayoutRounding="True">
    <Border Margin="10" Background="#FFFFFF" BorderBrush="#D8DEE8" BorderThickness="1" CornerRadius="16">
        <Border.Effect>
            <DropShadowEffect BlurRadius="22" ShadowDepth="3" Opacity="0.20"/>
        </Border.Effect>
        <ScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled">
            <Grid Margin="28,26,28,25">
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                </Grid.RowDefinitions>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="46"/>
                    <ColumnDefinition Width="*"/>
                </Grid.ColumnDefinitions>

                <Border Width="36" Height="36" Background="$accent" CornerRadius="18"
                        VerticalAlignment="Top" HorizontalAlignment="Left">
                    <TextBlock Text="$symbol" Foreground="White" FontSize="21" FontWeight="SemiBold"
                               HorizontalAlignment="Center" VerticalAlignment="Center" Margin="0,-2,0,0"/>
                </Border>

                <StackPanel Grid.Column="1">
                    <TextBlock Text="$titleXml" FontSize="21" FontWeight="SemiBold" Foreground="#111827"
                               TextWrapping="Wrap"/>
                    <TextBlock Text="$messageXml" Margin="0,7,0,0" FontSize="13" Foreground="#4B5563"
                               TextWrapping="Wrap" LineHeight="20"/>
                </StackPanel>

                <Border Grid.Row="1" Grid.ColumnSpan="2" Margin="0,18,0,0" Padding="13,11"
                        Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="10"
                        Visibility="$itemsVisibility">
                    <TextBlock Text="$itemLines" FontSize="13" Foreground="#1F2937" LineHeight="21"
                               TextWrapping="Wrap"/>
                </Border>

                <Grid Grid.Row="2" Grid.ColumnSpan="2" Margin="0,18,0,0" Visibility="$timerVisibility">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto"/>
                        <RowDefinition Height="Auto"/>
                        <RowDefinition Height="Auto"/>
                    </Grid.RowDefinitions>
                    <TextBlock Text="Fermeture automatique dans" FontSize="12" Foreground="#6B7280"
                               HorizontalAlignment="Center" TextAlignment="Center"/>
                    <TextBlock x:Name="CountdownNumber" Grid.Row="1" Text="$seconds"
                               FontSize="32" FontWeight="SemiBold" Foreground="$accent"
                               HorizontalAlignment="Center" TextAlignment="Center"
                               RenderTransformOrigin="0.5,0.5"/>
                    <TextBlock x:Name="CountdownLabel" Grid.Row="2" Text="secondes" Margin="0,-1,0,0"
                               FontSize="11" Foreground="#94A3B8" HorizontalAlignment="Center"/>
                </Grid>

                <ProgressBar x:Name="CountdownBar" Grid.Row="3" Grid.ColumnSpan="2"
                             Height="7" Margin="0,10,0,0" Minimum="0" Maximum="100" Value="100"
                             Background="#E5E7EB" Foreground="$accent" Visibility="$timerVisibility"/>

                <StackPanel Grid.Row="4" Grid.ColumnSpan="2" Orientation="Horizontal"
                            HorizontalAlignment="Right" Margin="0,18,0,0">
                    <Button x:Name="ConnectButton" Content="Me connecter au NAS" MinWidth="125" Height="38"
                            Margin="0,0,8,0" Padding="18,4" FontSize="14" FontWeight="SemiBold"
                            Foreground="White" Background="#2563EB" BorderBrush="#2563EB"
                            BorderThickness="1" Cursor="Hand" Visibility="$connectVisibility"/>
                    <Button x:Name="CloseButton" Content="OK" MinWidth="100" Height="38"
                            Padding="18,4" FontSize="14" FontWeight="SemiBold"
                            Foreground="White" Background="$accent" BorderBrush="$accent"
                            BorderThickness="1" Cursor="Hand" IsDefault="True"/>
                </StackPanel>
            </Grid>
        </ScrollViewer>
    </Border>
</Window>
"@

        $popupReader = New-Object System.Xml.XmlNodeReader $popupXaml
        $popup = [Windows.Markup.XamlReader]::Load($popupReader)
        $countdownNumber = $popup.FindName('CountdownNumber')
        $countdownLabel = $popup.FindName('CountdownLabel')
        $countdownBar = $popup.FindName('CountdownBar')
        $closeButton = $popup.FindName('CloseButton')
        $connectButton = $popup.FindName('ConnectButton')

        $popupState = [PSCustomObject]@{ Connect = $false; LastSecond = $seconds }
        $popupTimer = $null
        $popupWatch = $null

        $closeButton.Add_Click({
                if ($popupTimer) { $popupTimer.Stop() }
                $popup.Close()
            })

        if ($ShowConnectButton) {
            $connectButton.Add_Click({
                    if ($popupTimer) { $popupTimer.Stop() }
                    $popupState.Connect = $true
                    $popup.Close()
                })
        }

        # Sans barre de titre : glisser pour déplacer, Echap pour fermer.
        $popup.Add_MouseLeftButtonDown({ try { $popup.DragMove() } catch { } })
        $popup.Add_KeyDown({
                if ($_.Key -eq [Windows.Input.Key]::Escape) {
                    if ($popupTimer) { $popupTimer.Stop() }
                    $popup.Close()
                    $_.Handled = $true
                }
            })

        $popup.Add_ContentRendered({
                Set-NasWindowForeground $popup
                if ($OpenThisPc) {
                    try { Start-Process explorer.exe 'shell:MyComputerFolder' } catch { }
                    try { $popup.Dispatcher.BeginInvoke([Action] { Set-NasWindowForeground $popup }, [Windows.Threading.DispatcherPriority]::ApplicationIdle) | Out-Null } catch { }
                }
            })

        if ($AutoClose) {
            $popupScale = New-Object Windows.Media.ScaleTransform(1, 1)
            $countdownNumber.RenderTransform = $popupScale
            $popupWatch = New-Object System.Diagnostics.Stopwatch
            $popupTimer = New-Object Windows.Threading.DispatcherTimer
            $popupTimer.Interval = [TimeSpan]::FromMilliseconds(40)

            $popupTimer.Add_Tick({
                    $remaining = [Math]::Max(0.0, [double]$seconds - $popupWatch.Elapsed.TotalSeconds)
                    $countdownBar.Value = ($remaining / [double]$seconds) * 100.0
                    $currentSecond = [int][Math]::Ceiling($remaining)

                    if ($currentSecond -ne $popupState.LastSecond -and $currentSecond -ge 1) {
                        $popupState.LastSecond = $currentSecond
                        $countdownNumber.Text = [string]$currentSecond
                        $countdownLabel.Text = if ($currentSecond -eq 1) { 'seconde' } else { 'secondes' }
                        try {
                            $duration = New-Object Windows.Duration([TimeSpan]::FromMilliseconds(220))
                            $animX = New-Object Windows.Media.Animation.DoubleAnimation(1.20, 1.00, $duration)
                            $animY = New-Object Windows.Media.Animation.DoubleAnimation(1.20, 1.00, $duration)
                            $popupScale.BeginAnimation([Windows.Media.ScaleTransform]::ScaleXProperty, $animX)
                            $popupScale.BeginAnimation([Windows.Media.ScaleTransform]::ScaleYProperty, $animY)
                        }
                        catch { }
                    }

                    if ($remaining -le 0.0) {
                        $popupTimer.Stop()
                        $popupWatch.Stop()
                        $popup.Close()
                    }
                })

            $popup.Add_ContentRendered({
                    $popupWatch.Restart()
                    $popupTimer.Start()
                })
        }

        $popup.Add_Closed({
                if ($popupTimer) { $popupTimer.Stop() }
                if ($popupWatch) { $popupWatch.Stop() }
            })

        $popup.ShowDialog() | Out-Null

        if ($popupState.Connect -and $ConnectScript -and (Test-Path -LiteralPath $ConnectScript -PathType Leaf)) {
            Write-NasLog "Lancement de $ConnectScript"
            & $ConnectScript
        }
    }

    Write-NasLog 'Initialisation OK'

    # ---------- Connexion -------------------------------------------------
    function Set-Status {
        param([string]$Text, [ValidateSet('None', 'Info', 'Success', 'Warning', 'Error')][string]$Type = 'None')

        if ($Type -eq 'None' -or [string]::IsNullOrWhiteSpace($Text)) {
            $statusPanel.Visibility = 'Collapsed'
            return
        }

        $statusPanel.Visibility = 'Visible'
        $statusText.Text = $Text
        switch ($Type) {
            'Info' { $statusPanel.Background = '#EFF6FF'; $statusPanel.BorderBrush = '#BFDBFE'; $statusIconText.Text = 'i'; $statusIcon.Background = '#2563EB' }
            'Success' { $statusPanel.Background = '#ECFDF3'; $statusPanel.BorderBrush = '#A7F3D0'; $statusIconText.Text = [string][char]0x2713; $statusIcon.Background = '#16A34A' }
            'Warning' { $statusPanel.Background = '#FFF7ED'; $statusPanel.BorderBrush = '#FED7AA'; $statusIconText.Text = '!'; $statusIcon.Background = '#EA580C' }
            'Error' { $statusPanel.Background = '#FEF2F2'; $statusPanel.BorderBrush = '#FECACA'; $statusIconText.Text = [string][char]0x00D7; $statusIcon.Background = '#DC2626' }
        }
    }

    function Set-FieldBorder {
        param($Border, [bool]$IsError = $false, [bool]$Focused = $false)

        $color = if ($IsError) { '#DC2626' } elseif ($Focused) { '#2563EB' } else { '#D1D5DB' }
        $Border.BorderBrush = [Windows.Media.SolidColorBrush]([Windows.Media.ColorConverter]::ConvertFromString($color))
    }

    function Show-NasConnected {
        param([string]$Title, [string]$Message)

        Show-NasPopup -Title $Title -Message $Message -Type Success `
            -Items @("$NasHomeDrive  $NasDash  $NasHomeShare", "$NasPublicDrive  $NasDash  $NasPublicShare") `
            -AutoClose -CountdownSeconds $NasCountdown -OpenThisPc
    }

    # ---------- Diagnostic réseau et lecteurs ----------------------------
    function Invoke-NasDiagnostics {
        param([switch]$ShowPopup)

        Write-NasLog '--- Démarrage du diagnostic réseau et lecteurs ---'
        $results = @()

        # 1. Connectivité Internet globale (DNS Google 8.8.8.8 sur port 53)
        $netClient = New-Object System.Net.Sockets.TcpClient
        $netOk = $false
        try {
            $taskNet = $netClient.ConnectAsync('8.8.8.8', 53)
            $netOk = ($taskNet.Wait(1200) -and $netClient.Connected)
        }
        catch { $netOk = $false }
        finally { $netClient.Dispose() }

        $msgNet = if ($netOk) { 'Réseau / Internet : Accessible' } else { 'Réseau / Internet : Inaccessible (Vérifiez votre câble réseau ou Wi-Fi)' }
        $results += $msgNet
        Write-NasLog $msgNet

        # 2. Joignabilité du NAS (Port SMB 445)
        $nasOk = Test-NasPort -Server $NasServer -Port 445 -TimeoutMs 2000
        $msgNas = if ($nasOk) { "Serveur NAS ($NasServer) : Joignable (port SMB 445 actif)" } else { "Serveur NAS ($NasServer) : Injoignable (NAS éteint ou hors sous-réseau)" }
        $results += $msgNas
        Write-NasLog $msgNas

        # 3. État des lettres de lecteur cibles
        foreach ($drive in @($NasHomeDrive, $NasPublicDrive)) {
            $inUse = Test-NasDriveLetterInUse $drive
            $remote = Get-NasDriveRemotePath $drive
            $msgDrive = if ($remote) {
                "Lecteur $drive : Déjà connecté vers $remote"
            }
            elseif ($inUse) {
                "Lecteur $drive : Occupé par un périphérique local (conflit)"
            }
            else {
                "Lecteur $drive : Libre et disponible"
            }
            $results += $msgDrive
            Write-NasLog $msgDrive
        }

        Write-NasLog '--- Fin du diagnostic ---'

        if ($ShowPopup) {
            $diagType = if ($nasOk) { 'Info' } else { 'Warning' }
            Show-NasPopup -Title 'Diagnostic de connexion' `
                -Message 'Bilan de santé du réseau et des lecteurs :' `
                -Type $diagType -Items $results
        }

        return $results
    }

    # ---------- Auto-Update discret au lancement -------------------------
    function Check-NasAutoUpdate {
        param(
            [string]$UpdatePath = "\\$NasServer\$NasPublicShare\MAJ"
        )

        try {
            # 1. Vérification rapide et non-bloquante du port SMB (timeout 1s)
            if (-not (Test-NasPort -Server $NasServer -Port 445 -TimeoutMs 1000)) {
                return $false
            }

            # 2. Vérification de la présence du dossier et du fichier version.txt
            if (-not (Test-Path -LiteralPath $UpdatePath)) {
                return $false
            }

            $versionFile = Join-Path $UpdatePath 'version.txt'
            if (-not (Test-Path -LiteralPath $versionFile)) {
                return $false
            }

            $remoteVerStr = (Get-Content -LiteralPath $versionFile -TotalCount 1 -ErrorAction Stop).Trim()
            if ([string]::IsNullOrWhiteSpace($remoteVerStr)) { return $false }

            $localVer  = [version]$script:NasVersion
            $remoteVer = [version]$remoteVerStr

            if ($remoteVer -gt $localVer) {
                Write-NasLog "Mise à jour disponible : v$localVer -> v$remoteVer. Copie des fichiers..."

                $scriptNames = @('Connexion-NAS.ps1', 'Deconnexion-NAS.ps1', 'Ouvrir-Espace-Personnel.ps1')
                $updatedCount = 0

                foreach ($fileName in $scriptNames) {
                    $src = Join-Path $UpdatePath $fileName
                    $dst = Join-Path $PSScriptRoot $fileName
                    if (Test-Path -LiteralPath $src) {
                        Copy-Item -LiteralPath $src -Destination $dst -Force -ErrorAction SilentlyContinue
                        $updatedCount++
                    }
                }

                if ($updatedCount -gt 0) {
                    Write-NasLog "Mise à jour v$remoteVer appliquée ($updatedCount fichiers remplacés dans $PSScriptRoot)."
                    return $true
                }
            }
        }
        catch {
            Write-NasLog ("Vérification de mise à jour ignorée : " + $_.Exception.Message)
        }

        return $false
    }

    [xml]$xaml = @'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Connexion au serveur"
        Width="470" SizeToContent="Height" MinHeight="460" MaxHeight="720"
        WindowStartupLocation="CenterScreen" ResizeMode="NoResize"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        ShowInTaskbar="True" Topmost="True" ShowActivated="True"
        FontFamily="Segoe UI" UseLayoutRounding="True">
    <Border Margin="10" Background="#FFFFFF" BorderBrush="#D8DEE8" BorderThickness="1" CornerRadius="16">
        <Border.Effect><DropShadowEffect BlurRadius="22" ShadowDepth="3" Opacity="0.20"/></Border.Effect>
        <ScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled">
            <Grid Margin="30,27,30,26">
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto"/><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/>
                </Grid.RowDefinitions>

                <StackPanel Grid.Row="0" Orientation="Horizontal" Background="Transparent">
                    <Border Width="38" Height="38" Background="#E8F0FE" CornerRadius="19" Margin="0,0,12,0">
                        <TextBlock Text="&#x2194;" FontSize="20" Foreground="#2563EB" FontWeight="SemiBold" HorizontalAlignment="Center" VerticalAlignment="Center"/>
                    </Border>
                    <StackPanel>
                        <TextBlock Text="Connexion au serveur" FontSize="24" FontWeight="SemiBold" Foreground="#111827"/>
                        <TextBlock Text="Connectez vos lecteurs réseau en quelques secondes." Margin="0,3,0,0" FontSize="13" Foreground="#6B7280"/>
                    </StackPanel>
                </StackPanel>

                <StackPanel Grid.Row="1" Margin="0,24,0,0">
                    <TextBlock Text="Adresse du serveur" FontSize="12" FontWeight="SemiBold" Foreground="#374151"/>
                    <Border x:Name="ServerBorder" Margin="0,7,0,0" Height="40" Background="#FFFFFF" BorderBrush="#D1D5DB" BorderThickness="1" CornerRadius="8">
                        <TextBox x:Name="ServerBox" TabIndex="1" Padding="12,6" FontSize="14" Background="Transparent" BorderThickness="0" VerticalContentAlignment="Center"/>
                    </Border>
                </StackPanel>

                <StackPanel Grid.Row="2" Margin="0,15,0,0">
                    <TextBlock Text="Nom d'utilisateur" FontSize="12" FontWeight="SemiBold" Foreground="#374151"/>
                    <Border x:Name="UsernameBorder" Margin="0,7,0,0" Height="40" Background="#FFFFFF" BorderBrush="#D1D5DB" BorderThickness="1" CornerRadius="8">
                        <TextBox x:Name="UsernameBox" TabIndex="2" Padding="12,6" FontSize="14" Background="Transparent" BorderThickness="0" VerticalContentAlignment="Center"/>
                    </Border>
                </StackPanel>

                <StackPanel Grid.Row="3" Margin="0,15,0,0">
                    <TextBlock Text="Mot de passe" FontSize="12" FontWeight="SemiBold" Foreground="#374151"/>
                    <Border x:Name="PasswordBorder" Margin="0,7,0,0" Height="40" Background="#FFFFFF" BorderBrush="#D1D5DB" BorderThickness="1" CornerRadius="8">
                        <Grid>
                            <PasswordBox x:Name="PasswordBox" TabIndex="3" Padding="12,6,48,6" FontSize="14"
                                         Background="Transparent" BorderThickness="0" VerticalContentAlignment="Center"/>
                            <TextBox x:Name="VisiblePasswordBox" TabIndex="3" Padding="12,6,48,6" FontSize="14"
                                     Background="Transparent" BorderThickness="0" VerticalContentAlignment="Center"
                                     Visibility="Collapsed"/>
                            <Button x:Name="EyeButton" Content="&#xE890;" Width="42" Height="38" HorizontalAlignment="Right"
                                    Focusable="False" IsTabStop="False"
                                    FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="16" Foreground="#475569"
                                    Background="Transparent" BorderThickness="0" ToolTip="Afficher le mot de passe" Cursor="Hand"/>
                        </Grid>
                    </Border>
                    <TextBlock Text="Le mot de passe n'est pas enregistré." Margin="1,5,0,0" FontSize="11" Foreground="#94A3B8"/>
                </StackPanel>

                <CheckBox x:Name="RememberUsernameBox" Grid.Row="4" TabIndex="4" Content="Mémoriser le nom d'utilisateur" Margin="0,12,0,0" FontSize="12" Foreground="#4B5563"/>

                <Border x:Name="StatusPanel" Grid.Row="5" Margin="0,15,0,0" Padding="10,9" Background="#F8FAFC" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="8" Visibility="Collapsed">
                    <StackPanel Orientation="Horizontal">
                        <Border x:Name="StatusIcon" Width="22" Height="22" CornerRadius="11" Background="#2563EB" Margin="0,0,9,0" VerticalAlignment="Top">
                            <TextBlock x:Name="StatusIconText" Text="i" Foreground="White" FontWeight="Bold" HorizontalAlignment="Center" VerticalAlignment="Center"/>
                        </Border>
                        <TextBlock x:Name="StatusText" FontSize="12" Foreground="#334155" VerticalAlignment="Center" TextWrapping="Wrap" MaxWidth="340"/>
                    </StackPanel>
                </Border>

                <Grid Grid.Row="6" Margin="0,20,0,0">
                    <Button x:Name="DiagButton" Content="Diagnostic" TabIndex="7" HorizontalAlignment="Left" Height="38" Padding="12,4" FontSize="13"
                            Foreground="#64748B" Background="Transparent" BorderThickness="0" Cursor="Hand" ToolTip="Tester la connexion et l'état des lecteurs"/>
                    <StackPanel Orientation="Horizontal" HorizontalAlignment="Right">
                        <Button x:Name="CancelButton" Content="Annuler" TabIndex="6" MinWidth="100" Height="38" Margin="0,0,8,0" Padding="18,4" FontSize="14"
                                Foreground="#111827" Background="#FFFFFF" BorderBrush="#CBD5E1" BorderThickness="1" Cursor="Hand"/>
                        <Button x:Name="ConnectButton" Content="Se connecter" TabIndex="5" IsDefault="True" MinWidth="125" Height="38" Padding="18,4" FontSize="14" FontWeight="SemiBold"
                                Foreground="White" Background="#2563EB" BorderBrush="#2563EB" BorderThickness="1" Cursor="Hand"/>
                    </StackPanel>
                </Grid>
            </Grid>
        </ScrollViewer>
    </Border>
</Window>
'@

    $reader = New-Object System.Xml.XmlNodeReader $xaml
    $window = [Windows.Markup.XamlReader]::Load($reader)

    $serverBox = $window.FindName('ServerBox')
    $usernameBox = $window.FindName('UsernameBox')
    $passwordBox = $window.FindName('PasswordBox')
    $visiblePasswordBox = $window.FindName('VisiblePasswordBox')
    $eyeButton = $window.FindName('EyeButton')
    $rememberUsernameBox = $window.FindName('RememberUsernameBox')
    $diagButton = $window.FindName('DiagButton')
    $connectButton = $window.FindName('ConnectButton')
    $cancelButton = $window.FindName('CancelButton')
    $statusPanel = $window.FindName('StatusPanel')
    $statusIcon = $window.FindName('StatusIcon')
    $statusIconText = $window.FindName('StatusIconText')
    $statusText = $window.FindName('StatusText')
    $serverBorder = $window.FindName('ServerBorder')
    $usernameBorder = $window.FindName('UsernameBorder')
    $passwordBorder = $window.FindName('PasswordBorder')

    $serverBox.Text = Normalize-NasServerName $NasServer
    $rememberUsernameBox.IsChecked = [bool]$NasRememberUser
    $script:passwordVisible = $false

    # Nom d'utilisateur mémorisé (jamais le mot de passe).
    try {
        if (Test-Path -LiteralPath $NasRegistryPath) {
            $saved = (Get-ItemProperty -Path $NasRegistryPath -Name Username -ErrorAction SilentlyContinue).Username
            if ($saved) {
                $usernameBox.Text = [string]$saved
                $rememberUsernameBox.IsChecked = $true
            }
        }
    }
    catch { }

    # Bordure bleue au focus : chaque champ porte sa bordure dans Tag.
    $serverBox.Tag = $serverBorder
    $usernameBox.Tag = $usernameBorder
    $passwordBox.Tag = $passwordBorder
    $visiblePasswordBox.Tag = $passwordBorder
    $onFocus = { Set-FieldBorder $args[0].Tag $false $true }
    $onBlur = { Set-FieldBorder $args[0].Tag $false $false }
    foreach ($field in @($serverBox, $usernameBox, $passwordBox, $visiblePasswordBox)) {
        $field.Add_GotFocus($onFocus)
        $field.Add_LostFocus($onBlur)
    }

    $window.Add_ContentRendered({
            Set-NasWindowForeground $window
            if ([string]::IsNullOrWhiteSpace($usernameBox.Text)) { $usernameBox.Focus() | Out-Null }
            else { $passwordBox.Focus() | Out-Null }
        })

    # Sans barre de titre : glisser pour déplacer, Echap pour fermer.
    $window.Add_MouseLeftButtonDown({ try { $window.DragMove() } catch { } })
    $window.Add_KeyDown({ if ($_.Key -eq [Windows.Input.Key]::Escape) { $window.Close() } })

    $eyeButton.Add_Click({
            if (-not $script:passwordVisible) {
                $visiblePasswordBox.Text = $passwordBox.Password
                $passwordBox.Visibility = 'Collapsed'
                $visiblePasswordBox.Visibility = 'Visible'
                $eyeButton.Content = [string][char]0xE8F5
                $eyeButton.ToolTip = 'Masquer le mot de passe'
                $visiblePasswordBox.Focus() | Out-Null
                $visiblePasswordBox.CaretIndex = $visiblePasswordBox.Text.Length
                $script:passwordVisible = $true
            }
            else {
                $passwordBox.Password = $visiblePasswordBox.Text
                $visiblePasswordBox.Visibility = 'Collapsed'
                $passwordBox.Visibility = 'Visible'
                $eyeButton.Content = [string][char]0xE890
                $eyeButton.ToolTip = 'Afficher le mot de passe'
                $passwordBox.Focus() | Out-Null
                $script:passwordVisible = $false
            }
        })

    # Entrée passe au champ suivant ; sur le mot de passe, le bouton par défaut se connecte.
    $serverBox.Add_KeyDown({ if ($_.Key -eq [Windows.Input.Key]::Enter) { $usernameBox.Focus() | Out-Null; $_.Handled = $true } })
    $usernameBox.Add_KeyDown({
            if ($_.Key -eq [Windows.Input.Key]::Enter) {
                if ($script:passwordVisible) { $visiblePasswordBox.Focus() | Out-Null } else { $passwordBox.Focus() | Out-Null }
                $_.Handled = $true
            }
        })
    if ($diagButton) {
        $diagButton.Add_Click({ Invoke-NasDiagnostics -ShowPopup })
    }
    $cancelButton.Add_Click({ $window.Close() })

    $connect = {
        Set-Status '' 'None'
        foreach ($b in @($serverBorder, $usernameBorder, $passwordBorder)) { Set-FieldBorder $b $false $false }

        $server = Normalize-NasServerName $serverBox.Text
        $username = $usernameBox.Text.Trim()
        $plainPassword = if ($script:passwordVisible) { [string]$visiblePasswordBox.Text } else { [string]$passwordBox.Password }
        Write-NasLog "Tentative de connexion : serveur=$server utilisateur=$username"

        if (-not (Test-NasServerName $server)) {
            Set-Status "L'adresse du serveur n'est pas valide." 'Error'
            Set-FieldBorder $serverBorder $true $false
            $serverBox.Focus() | Out-Null; $serverBox.SelectAll(); return
        }
        if ([string]::IsNullOrWhiteSpace($username)) {
            Set-Status "Saisissez un nom d'utilisateur." 'Error'
            Set-FieldBorder $usernameBorder $true $false
            $usernameBox.Focus() | Out-Null; return
        }
        if ([string]::IsNullOrEmpty($plainPassword)) {
            Set-Status 'Saisissez votre mot de passe.' 'Error'
            Set-FieldBorder $passwordBorder $true $false
            if ($script:passwordVisible) { $visiblePasswordBox.Focus() | Out-Null } else { $passwordBox.Focus() | Out-Null }
            return
        }

        $homePath = "\\$server\$NasHomeShare"
        $publicPath = "\\$server\$NasPublicShare"

        $hPath = Get-NasDriveRemotePath $NasHomeDrive
        $pPath = Get-NasDriveRemotePath $NasPublicDrive
        $hOurs = Test-NasRemotePath $hPath $NasHomeShare -Extra @($server)
        $pOurs = Test-NasRemotePath $pPath $NasPublicShare -Extra @($server)

        # --- GESTION DYNAMIQUE DES CONFLITS DE LETTRES ---
        $activeHomeDrive = $NasHomeDrive
        $activePublicDrive = $NasPublicDrive

        $conflicts = @()
        if ($hPath) { if (-not $hOurs) { $conflicts += $NasHomeDrive } }
        elseif (Test-NasDriveLetterInUse $NasHomeDrive) { $conflicts += $NasHomeDrive }

        if ($conflicts.Count -gt 0) {
            $secLetter = Get-AvailableDriveLetter
            if ($secLetter) {
                Write-NasLog "Conflit détecté sur $NasHomeDrive, bascule vers la lettre de secours $secLetter"
                $activeHomeDrive = $secLetter
            }
            else {
                Set-Status "Le lecteur $NasHomeDrive est déjà utilisé et aucune lettre de secours n'est disponible." 'Error'
                return
            }
        }

        $conflictsP = @()
        if ($pPath) { if (-not $pOurs) { $conflictsP += $NasPublicDrive } }
        elseif (Test-NasDriveLetterInUse $NasPublicDrive) { $conflictsP += $NasPublicDrive }

        if ($conflictsP.Count -gt 0) {
            $secLetterP = Get-AvailableDriveLetter
            if ($secLetterP) {
                Write-NasLog "Conflit détecté sur $NasPublicDrive, bascule vers la lettre de secours $secLetterP"
                $activePublicDrive = $secLetterP
            }
            else {
                Set-Status "Le lecteur $NasPublicDrive est déjà utilisé et aucune lettre de secours n'est disponible." 'Error'
                return
            }
        }

        # Une session ouverte avec un autre compte bloquerait la connexion (erreur Windows 1219).
        try {
            $names = Get-NasServerNames -Extra @($server)
            $existingUser = @(Get-SmbConnection -ErrorAction SilentlyContinue |
                Where-Object { $names -contains ([string]$_.ServerName) } |
                Select-Object -ExpandProperty UserName -Unique |
                Where-Object { $_ }) | Select-Object -First 1
            if ($existingUser) {
                $requestedShort = ($username -split '\\')[-1]
                $existingShort = ([string]$existingUser -split '\\')[-1]
                if ($requestedShort -ine $existingShort) {
                    Set-Status "Une session est déjà active sur le serveur avec le compte $existingUser. Utilisez d'abord le raccourci de déconnexion." 'Error'
                    $usernameBox.Focus() | Out-Null; return
                }
            }
        }
        catch { }

        $connectButton.IsEnabled = $false
        $cancelButton.IsEnabled = $false
        $connectButton.Content = 'Connexion...'
        Set-Status "Connexion à $server en cours..." 'Info'
        $window.Dispatcher.Invoke([Action] {}, [Windows.Threading.DispatcherPriority]::Render)

        $created = @()
        try {
            if (-not (Test-NasPort -Server $server -Port 445 -TimeoutMs 3000)) {
                throw 'Le serveur ne répond pas sur le réseau (port SMB 445).'
            }

            $secure = ConvertTo-SecureString $plainPassword -AsPlainText -Force
            $cred = New-Object System.Management.Automation.PSCredential($username, $secure)

            $plan = @(
                @{ Drive = $activeHomeDrive; Root = $homePath; Ready = $hReady; Mapped = [bool]$hPath },
                @{ Drive = $activePublicDrive; Root = $publicPath; Ready = $pReady; Mapped = [bool]$pOurs }
            )

            foreach ($item in $plan) {
                if ($item.Ready) { continue }

                if ($item.Mapped) { & net.exe use $item.Drive /delete /y 2>$null | Out-Null }

                New-PSDrive -Name $item.Drive.TrimEnd(':') -PSProvider FileSystem -Root $item.Root `
                    -Credential $cred -Persist -Scope Global -ErrorAction Stop | Out-Null
                $created += $item.Drive
            }

            if (-not (Test-Path -LiteralPath "$activeHomeDrive\") -or -not (Test-Path -LiteralPath "$activePublicDrive\")) {
                Invoke-NasDiagnostics | Out-Null
                throw 'La connexion a été créée mais un ou plusieurs lecteurs restent injoignables.'
            }

            try {
                New-Item -Path $NasRegistryPath -Force | Out-Null
                New-ItemProperty -Path $NasRegistryPath -Name LastServer -Value $server -PropertyType String -Force | Out-Null
                if ($rememberUsernameBox.IsChecked) {
                    New-ItemProperty -Path $NasRegistryPath -Name Username -Value $username -PropertyType String -Force | Out-Null
                }
                else {
                    Remove-ItemProperty -Path $NasRegistryPath -Name Username -ErrorAction SilentlyContinue
                }
            }
            catch { }

            Write-NasLog 'Connexion réussie'
            $plainPassword = $null
            $passwordBox.Clear(); $visiblePasswordBox.Clear()
            $connectButton.IsEnabled = $true
            $cancelButton.IsEnabled = $true
            $window.Hide()

            try { Show-NasConnected 'Connexion réussie' 'Les lecteurs réseau sont maintenant disponibles dans Ce PC.' }
            finally { $window.Close() }
        }
        catch {
            $msg = [string]$_.Exception.Message
            Write-NasLog ("Connexion échouée : " + $msg)

            foreach ($createdDrive in $created) { try { & net.exe use $createdDrive /delete /y 2>$null | Out-Null } catch { } }
            $plainPassword = $null
            $passwordBox.Clear(); $visiblePasswordBox.Clear()
            $connectButton.IsEnabled = $true
            $cancelButton.IsEnabled = $true
            $connectButton.Content = 'Se connecter'

            if ($msg -match '445|répond|network') {
                Set-Status $msg 'Error'
                Set-FieldBorder $serverBorder $true $false
                $serverBox.Focus() | Out-Null
                Invoke-NasDiagnostics -ShowPopup
            }
            elseif ($msg -match '1219|multiple connections|connexions multiples') {
                Set-Status "Une session est déjà ouverte sur le serveur avec un autre compte. Utilisez d'abord le raccourci de déconnexion." 'Error'
                $usernameBox.Focus() | Out-Null
            }
            elseif ($msg -match 'denied|refus|logon|password|credential|mot de passe|incorrect|identif|autoris|1326|1325') {
                Set-Status "Connexion refusée : vérifiez le nom d'utilisateur et le mot de passe." 'Error'
                Set-FieldBorder $passwordBorder $true $false
                $passwordBox.Focus() | Out-Null
            }
            else {
                Set-Status "Connexion impossible : $msg" 'Error'
                $passwordBox.Focus() | Out-Null
            }
        }
    }

    $runConnection = {
        try { & $connect }
        catch {
            Write-NasLog ("Erreur inattendue : " + $_.Exception.Message + " (ligne " + $_.InvocationInfo.ScriptLineNumber + ")")
            $connectButton.IsEnabled = $true
            $cancelButton.IsEnabled = $true
            $connectButton.Content = 'Se connecter'
            Set-Status "Erreur inattendue : $($_.Exception.Message)" 'Error'
        }
    }
    $connectButton.Add_Click($runConnection)

    # AMÉLIORATION 1 : Vérification automatique et transparente de mise à jour au lancement
    if (Check-NasAutoUpdate) {
        Write-NasLog 'Redémarrage du script après mise à jour automatique...'
        try {
            $ps51 = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
            Start-Process -FilePath $ps51 -WindowStyle Hidden -ArgumentList @('-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', ('"{0}"' -f $PSCommandPath))
            exit
        }
        catch { }
    }

    # Contrôle de sécurité : Déverrouillage par code PIN si configuré
    if ($script:NasSuiteConfig.Security -and $script:NasSuiteConfig.Security.RequirePin -and $script:NasSuiteConfig.Security.PinHash) {
        Write-NasLog 'Contrôle de sécurité : demande du code PIN de déverrouillage'
        $unlocked = Invoke-NasPinUnlock -PinHash $script:NasSuiteConfig.Security.PinHash -PinSalt $script:NasSuiteConfig.Security.PinSalt
        if (-not $unlocked) {
            Write-NasLog 'Connexion abandonnée : échec ou fermeture du déverrouillage par code PIN'
            exit
        }
    }

    # Déjà connecté ? Alors on n'affiche même pas le formulaire.
    $startupHome = Get-NasDriveRemotePath $NasHomeDrive
    $startupPublic = Get-NasDriveRemotePath $NasPublicDrive
    if ((Test-NasRemotePath $startupHome $NasHomeShare) -and (Test-NasRemotePath $startupPublic $NasPublicShare) -and
        (Test-NasDriveReady $NasHomeDrive $startupHome) -and (Test-NasDriveReady $NasPublicDrive $startupPublic)) {
        Write-NasLog 'Déjà connecté : formulaire non affiché'
        Show-NasConnected 'Connexion déjà active' 'Les lecteurs du serveur sont déjà disponibles dans Ce PC.'
        exit
    }

    $window.ShowDialog() | Out-Null
    Write-NasLog 'Fenêtre fermée'

}
catch {
    Show-NasFatal $_
    exit 1
}
finally {
    # Erreurs survenues dans les boutons/événements (invisibles sinon) : on les garde dans le journal.
    try {
        foreach ($e in @($Error | Select-Object -First 8)) {
            if ($e.Exception.Message -notmatch 'Could not find|introuvable') {
                Write-NasLog ('(info) ' + $e.Exception.Message)
            }
        }
    }
    catch { }
}
