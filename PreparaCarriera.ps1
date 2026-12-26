# Windows PowerShell 5.1 / PowerShell 7
[CmdletBinding()]
param(
    [string]$Partita,
    [string]$NomeCopia,
    [string]$BepInEx,
    [string]$CartellaPartite,
    [switch]$SoloNuova,
    [switch]$Controlla
)
$ErrorActionPreference='Stop'
if (!$CartellaPartite) {
    $CartellaPartite=Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Sports Interactive\Football Manager 27\games'
}
if (!$BepInEx) {
    $BepInEx=@((Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
        "${env:ProgramFiles(x86)}\Steam\steamapps\common\Football Manager 27\BepInEx") |
        Where-Object {Test-Path -LiteralPath (Join-Path $_ 'plugins\YouthIntakeLive\ColorsDev.FM27.YouthIntakeLive.dll') -PathType Leaf} |
        Select-Object -First 1
}
if (!$BepInEx) {throw 'BepInEx non trovato. Specificare -BepInEx con la cartella di FM27.'}
$folder=(Get-Item -LiteralPath $CartellaPartite).FullName
$config=(Get-Item -LiteralPath (Join-Path $BepInEx 'config')).FullName
$dll=Join-Path $BepInEx 'plugins\YouthIntakeLive\ColorsDev.FM27.YouthIntakeLive.dll'
if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'Installare prima il plugin Youth Intake Live.' }
if (!$Partita) {
    Add-Type -AssemblyName System.Windows.Forms
    $dialog=New-Object System.Windows.Forms.OpenFileDialog
    $dialog.Title='Scegli una partita da copiare. Il file originale resta intatto.'
    $dialog.InitialDirectory=$folder
    $dialog.Filter='Carriere FM27 (*.fm)|*.fm'
    try {
        if ($dialog.ShowDialog() -ne 'OK') { Write-Output 'Operazione annullata.';return }
        $Partita=$dialog.FileName
    } finally { $dialog.Dispose() }
}
if ($Partita -eq [IO.Path]::GetFileName($Partita)) { $Partita=Join-Path $folder $Partita }
$source=Get-Item -LiteralPath $Partita
if ($source.BaseName -like 'YIL - *') {
    throw 'Copia YIL. Aprire direttamente la versione desiderata in FM. Per una nuova carriera scegliere il file originale.'
}
if ($source.PSIsContainer -or $source.DirectoryName -ne $folder -or $source.Extension -ne '.fm' -or
    ($source.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $source.Length -lt 30) {
    throw 'Scegliere una partita .fm locale nella cartella games.'
}
$stream=[IO.File]::Open($source.FullName,'Open','Read','Read')
try {
    $head=New-Object byte[] 9
    if ($stream.Read($head,0,9) -ne 9 -or [BitConverter]::ToString($head) -ne '02-01-66-6D-66-2E-08-00-00') {
        throw 'Il file non ha il formato atteso per FM27.'
    }
} finally { $stream.Dispose() }
if (!$NomeCopia) { $NomeCopia=$source.BaseName }
$NomeCopia=$NomeCopia.Trim()
if ($NomeCopia -match ' \(v[0-9]{2}\)$') {
    throw 'Suffisso riservato alla rotazione. Scegliere il file principale o specificare -NomeCopia senza suffisso.'
}
if (!$NomeCopia -or $NomeCopia.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0 -or
    $NomeCopia.EndsWith('.fm',[StringComparison]::OrdinalIgnoreCase)) {throw 'Usare un nome semplice senza estensione.'}
$name="YIL - $NomeCopia.fm"
$rotated=@("YIL - $NomeCopia (v02).fm","YIL - $NomeCopia (v03).fm")
$dest=Join-Path $folder $name
$registry=Join-Path $config 'YouthIntakeLive.careers'
if ($name.Length -gt 150 -or $dest.Length -gt 245) {throw 'Scegliere un nome piu breve con -NomeCopia.'}
if ($source.FullName -eq $dest) {throw 'Selezionare il salvataggio originale e non la destinazione.'}
$registered=$false
foreach ($file in @($registry,(Join-Path $config 'YouthIntakeLive.trial'),(Join-Path $config 'YouthIntakeLive.annual'))) {
    if (Test-Path -LiteralPath $file) {
        $names=[IO.File]::ReadAllLines($file)
        if ($names | Where-Object {$rotated -contains $_.Trim()}) {
            throw 'Una versione della rotazione ha gia una registrazione separata. Usare un nome diverso.'
        }
        $count=@($names | Where-Object {$_.Trim() -eq $name}).Count
        if ($file -ne $registry -and $count) {throw 'Nome riservato da una vecchia prova. Usare un altro nome.'}
        if ($count -gt 1) {throw 'Registrazione duplicata. Controllare YouthIntakeLive.careers.'}
        if ($file -eq $registry) {
            $registered=($count -eq 1)
            if (!$registered -and $names.Length -ge 128) {throw 'Elenco carriere pieno.'}
        }
    }
}
$old=Test-Path -LiteralPath $dest
if ($old) {
    $item=Get-Item -LiteralPath $dest
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'La destinazione non e un file locale normale.'
    }
}
$ticket="$registry.$name.season"
if ($SoloNuova) {
    if ($old -or $registered) {throw 'La copia o il suo registro esistono gia. Preparazione automatica annullata.'}
    foreach ($slot in @($name)+$rotated) {
        if (Test-Path -LiteralPath "$registry.$slot.season") {throw 'Registro stagionale gia presente.'}
    }
    if ((Test-Path -LiteralPath $registry) -and
        ((Get-Item -LiteralPath $registry).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Il registro carriere non e un file locale normale.'
    }
}
$hash=(Get-FileHash -LiteralPath $source.FullName -Algorithm SHA256).Hash
$same=$old -and (Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -eq $hash
if (!$registered -or !$same) {
    foreach ($sibling in $rotated) {
        if (Test-Path -LiteralPath (Join-Path $folder $sibling)) {
            throw 'Esiste gia una rotazione con questo nome. Caricarla da FM oppure usare -NomeCopia con un nome libero.'
        }
    }
}
if ($Controlla) { Write-Output "Controllo completato. Copia prevista $dest"; return }
if (!$same) {
    $hasTicket=Test-Path -LiteralPath $ticket -PathType Leaf
    if ($hasTicket -and (Get-Process -Name fm -ErrorAction SilentlyContinue)) {
        throw 'La copia ha un registro di marzo. Chiudere FM prima di sostituirla per conservare il ripristino.'
    }
    $backup=$null
    $id=[Guid]::NewGuid().ToString('N')
    if ($old -or $hasTicket) {
        $archive=Join-Path (Split-Path -Parent $folder) ('YIL Backup\'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+$id.Substring(0,8))
        [void][IO.Directory]::CreateDirectory($archive)
        $backup=Join-Path $archive $name
    }
    $stage=Join-Path $folder ('.yil-'+$id+'.tmp')
    $savedTicket=$null
    try {
        [IO.File]::Copy($source.FullName,$stage,$false)
        if ((Get-FileHash -LiteralPath $stage -Algorithm SHA256).Hash -ne $hash -or
            (Get-FileHash -LiteralPath $source.FullName -Algorithm SHA256).Hash -ne $hash) {
            throw 'Copia non verificata. Destinazione invariata.'
        }
        if ($hasTicket) {
            $savedTicket=$ticket+'.'+$id+'.bak'
            [IO.File]::Copy($ticket,$backup+'.season',$false)
            [IO.File]::Move($ticket,$savedTicket)
        }
        if ($old) { [IO.File]::Replace($stage,$dest,$backup) }
        else { [IO.File]::Move($stage,$dest) }
    } catch {
        if ($savedTicket -and [IO.File]::Exists($savedTicket) -and ![IO.File]::Exists($ticket)) {
            [IO.File]::Move($savedTicket,$ticket)
        }
        throw
    } finally {
        if ([IO.File]::Exists($stage)) { [IO.File]::Delete($stage) }
    }
    if ($backup) { Write-Output "Backup precedente in $archive" }
}
if ((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -ne $hash) {
    throw 'Verifica finale fallita. Non caricare la copia.'
}
if ($registered) { Write-Output "Copia verificata. Da Carica partita scegliere $name"; return }
$existing=if(Test-Path -LiteralPath $registry){[IO.File]::ReadAllText($registry)}else{''}
if ($existing.Length -gt 0 -and !$existing.EndsWith([Environment]::NewLine) -and !$existing.EndsWith([char]10)) {
    $existing+=[Environment]::NewLine
}
$temp=$registry+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
[IO.File]::WriteAllText($temp,$existing+$name+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
if (Test-Path -LiteralPath $registry) { [IO.File]::Replace($temp,$registry,$registry+'.bak') }
else { [IO.File]::Move($temp,$registry) }
Write-Output "Copia verificata. Da Carica partita scegliere $name"
Write-Output "L'originale e rimasto invariato. Il plugin ricontrolla la compatibilita al caricamento."
