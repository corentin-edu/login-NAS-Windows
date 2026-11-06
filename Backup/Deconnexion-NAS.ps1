# =====================================================================
# Deconnexion-NAS - fichier AUTONOME (aucun autre fichier requis, sauf les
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
$script:NasScriptName = 'Deconnexion-NAS'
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

    # ---------- Déconnexion -----------------------------------------------
    $removed = @()
    $failed = @()
    $serversToClean = @(Get-NasServerNames)

    # 1) Retire uniquement H: et P: quand ils pointent vers ce serveur.
    foreach ($driveInfo in @(
            @{ Drive = $NasHomeDrive; Share = $NasHomeShare },
            @{ Drive = $NasPublicDrive; Share = $NasPublicShare }
        )) {
        $drive = $driveInfo.Drive
        $share = $driveInfo.Share
        $remote = Get-NasDriveRemotePath $drive
        if (-not (Test-NasRemotePath $remote $share)) { continue }

        $usedServer = [regex]::Match([string]$remote, '^\\\\([^\\]+)\\').Groups[1].Value
        if ($usedServer) { $serversToClean += $usedServer }

        $ok = $false
        try {
            Remove-SmbMapping -LocalPath $drive -Force -UpdateProfile -ErrorAction Stop
            $ok = $true
        }
        catch {
            & net.exe use $drive /delete /y 2>$null | Out-Null
            $ok = ($LASTEXITCODE -eq 0)
        }

        Write-NasLog ("Déconnexion {0} : {1}" -f $drive, $(if ($ok) { 'OK' } else { 'ECHEC' }))
        if ($ok) { $removed += "$drive  $NasDash  $share" } else { $failed += "$drive  $NasDash  $share" }
    }

    # 2) Ferme la session SMB ouverte vers ce serveur et oublie ses identifiants.
    #    Sans cette étape, Windows garde le compte en mémoire plusieurs minutes et
    #    refuse de se reconnecter avec un autre compte. Les autres serveurs ne sont pas touchés.
    if ($failed.Count -eq 0) {
        foreach ($server in @($serversToClean | Where-Object { $_ } | Select-Object -Unique)) {
            foreach ($target in @("\\$server\IPC$", "\\$server\$NasHomeShare", "\\$server\$NasPublicShare", "\\$server")) {
                & net.exe use $target /delete /y 2>$null | Out-Null
            }
            # Purge obligatoire du gestionnaire d'identification Windows
            & cmdkey.exe "/delete:$server" 2>&1 | Out-Null
        }
    }

    if ($failed.Count -gt 0) {
        $items = @($removed) + @($failed | ForEach-Object { "Échec : $_" })
        Show-NasPopup -Title 'Déconnexion partielle' `
            -Message "Certains lecteurs n'ont pas pu être déconnectés (fichiers ouverts ?). Fermez-les puis réessayez." `
            -Type Warning -Items $items
    }
    elseif ($removed.Count -gt 0) {
        Show-NasPopup -Title 'Déconnexion terminée' `
            -Message "Les lecteurs du serveur ont été déconnectés. Aucun autre lecteur réseau n'a été modifié." `
            -Type Success -Items $removed -AutoClose -CountdownSeconds $NasCountdown
    }
    else {
        Show-NasPopup -Title 'Aucune connexion active' `
            -Message "Aucun lecteur configuré pour ce serveur n'est actuellement connecté." `
            -Type Info -ShowConnectButton -ConnectScript (Join-Path $PSScriptRoot 'Connexion-NAS.ps1')
    }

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
