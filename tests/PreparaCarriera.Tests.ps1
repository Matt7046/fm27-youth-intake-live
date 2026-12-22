$ErrorActionPreference='Stop'
$bat=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\PreparaCarriera.bat')).Path
$folder=Join-Path ([IO.Path]::GetTempPath()) ('YIL test '+[Guid]::NewGuid().ToString('N'))
$cfg=Join-Path $folder 'config'
$saves=Join-Path $folder 'games'
$dllDir=Join-Path $folder 'plugins\YouthIntakeLive'
$reg=Join-Path $cfg 'YouthIntakeLive.careers'
$source=Join-Path $saves 'Test locale.fm'
$dest=Join-Path $saves "YIL - Prova citt$([char]0xE0).fm"
$second=$dest.Replace('.fm',' (v02).fm')
$prepare=Join-Path $PSScriptRoot '..\PreparaCarriera.ps1'
function Assert-YilRefusal($file,$copy,$reason) {
    try { & $prepare -Partita $file -NomeCopia $copy -CartellaPartite $saves -BepInEx $folder -Controlla }
    catch { if ($_.Exception.Message -like "$reason*"){return}; throw }
    throw "Doveva rifiutare $reason"
}
$dll=Join-Path $dllDir 'ColorsDev.FM27.YouthIntakeLive.dll'
foreach($dir in @($cfg,$saves,$dllDir)){[void][IO.Directory]::CreateDirectory($dir)}
$backup=$null
try {
    [IO.File]::WriteAllBytes($dll,[byte[]]@())
    [IO.File]::WriteAllLines($reg,[string[]]@('YIL - Prima.fm'))
    [IO.File]::WriteAllBytes($source, [byte[]](@(2,1,102,109,102,46,8,0,0) + (1..60)))
    $params=@('-CartellaPartite',$saves,'-BepInEx',$folder,'-Partita','Test locale.fm','-NomeCopia',"Prova citt$([char]0xE0)")
    & $bat @params
    if($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $dest).Hash){throw 'Test copia fallito'}
    if(([IO.File]::ReadAllLines($reg) -join '|') -cne "YIL - Prima.fm|YIL - Prova citt$([char]0xE0).fm"){throw 'Test elenco fallito'}

    $before=(Get-FileHash -LiteralPath $dest).Hash
    $regHash=(Get-FileHash -LiteralPath $reg).Hash
    [IO.File]::Copy($dest,$second)
    Assert-YilRefusal $second 'Altro' 'Copia YIL'
    Assert-YilRefusal $source 'Altro (v03)' 'Suffisso riservato'
    & $bat @params
    if($LASTEXITCODE -ne 0){throw 'Idempotenza'}
    [IO.File]::AppendAllText($source,'v2')
    Assert-YilRefusal $source $params[-1] 'Esiste gia una rotazione'
    if ((Get-FileHash -LiteralPath $second).Hash -ne $before -or (Get-FileHash -LiteralPath $dest).Hash -ne $before -or
        (Get-FileHash -LiteralPath $reg).Hash -ne $regHash){throw 'Rotazione alterata'}
    Remove-Item -LiteralPath $second
    'OK rotazione e registro protetti'
    & $bat @params
    $backup=Get-ChildItem (Join-Path $folder 'YIL Backup') -Recurse -Filter '*.fm' | Select-Object -First 1
    if($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $backup.FullName).Hash -ne $before -or (Get-FileHash -LiteralPath $dest).Hash -ne (Get-FileHash -LiteralPath $source).Hash){throw 'Test sostituzione fallito'}
    Remove-Item -LiteralPath $dest
    & $bat @params
    if($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $dest).Hash -ne (Get-FileHash -LiteralPath $source).Hash -or (Get-FileHash -LiteralPath $reg).Hash -ne $regHash){throw 'Voce preesistente con copia rimossa'}
    'OK prima copia, ripetizione, sostituzione, backup, recupero nome e registro invariato'
} finally {
    if($backup -and $backup.FullName.StartsWith($folder+'\')){Remove-Item -LiteralPath $backup.FullName;[IO.Directory]::Delete($backup.Directory.FullName,$false);[IO.Directory]::Delete((Join-Path $folder 'YIL Backup'),$false)}
    foreach ($item in @($dll,$source,$dest,$second,$reg,($reg+'.bak'))) {if(Test-Path -LiteralPath $item -PathType Leaf){Remove-Item -LiteralPath $item}}
    foreach ($dir in @($cfg,$saves,$dllDir,(Join-Path $folder 'plugins'),$folder)){[IO.Directory]::Delete($dir,$false)}
}
