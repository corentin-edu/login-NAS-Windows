# Signe le .msi avec un certificat auto-signe local (aucun Windows SDK/signtool requis).
# Important : un certificat auto-signe n'est reconnu que sur CETTE machine (ou toute machine
# ou il est ajoute manuellement aux autorites de confiance) ; sur un autre PC, Windows
# affichera toujours "Editeur inconnu" a l'installation. Cela garantit l'integrite (le .msi
# n'a pas ete modifie depuis la signature) et affiche le nom d'auteur ci-dessous dans les
# proprietes du fichier, mais ne remplace pas un certificat achete auprès d'une autorite
# reconnue si une confiance Windows SmartScreen totale est recherchee.
param([Parameter(Mandatory = $true)][string]$MsiPath)

$subject = 'CN=Corentin P., O=NAS Connector Edition'
$cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
    Where-Object { $_.Subject -eq $subject -and $_.NotAfter -gt (Get-Date) } |
    Select-Object -First 1

if (-not $cert) {
    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject `
        -CertStoreLocation Cert:\CurrentUser\My -KeyExportPolicy Exportable `
        -KeyUsage DigitalSignature -NotAfter (Get-Date).AddYears(10)
}

try {
    $result = Set-AuthenticodeSignature -FilePath $MsiPath -Certificate $cert `
        -TimestampServer 'http://timestamp.digicert.com' -HashAlgorithm SHA256
} catch {
    $result = Set-AuthenticodeSignature -FilePath $MsiPath -Certificate $cert -HashAlgorithm SHA256
}

# "UnknownError" ici signifie juste que la chaine remonte a un certificat racine auto-signe,
# non approuve par Windows : attendu et sans gravite tant que la signature a bien ete apposee
# (StatusMessage le confirme). Seul un echec de signature (fichier verrouille, cle invalide...)
# doit faire echouer le build.
if ($result.Status -eq 'NotSigned' -or $result.Status -eq 'Incompatible' -or $result.Status -eq 'HashMismatch') {
    throw "Signature du .msi invalide : $($result.StatusMessage)"
}

Write-Output "MSI signe par '$subject' (empreinte $($cert.Thumbprint)) ; statut : $($result.Status)."
