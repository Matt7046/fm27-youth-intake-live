# Requires PowerShell 7 and the project's non-exportable Windows signing key.
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Package
)

$ErrorActionPreference = 'Stop'
if ($Version -cnotmatch '^(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})(\.(0|[1-9][0-9]{0,5}))?$') {
    throw 'Expected a version such as 0.20 or 0.20.1.'
}
$zip = Get-Item -LiteralPath $Package
if ($zip.Name -cne "Youth-Intake-Live-$Version-Windows-x64.zip" -or $zip.Length -lt 1 -or $zip.Length -gt 32MB) {
    throw 'The Windows package name or size is invalid.'
}

$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\Updates\UpdateTrust.cs')
$embeddedKey = [regex]::Match($source, '"([A-Za-z0-9+/]{120,}={0,2})"').Groups[1].Value
$provider = [Security.Cryptography.CngProvider]::MicrosoftSoftwareKeyStorageProvider
$key = [Security.Cryptography.CngKey]::Open('ColorsDev Youth Intake Live Update Signing v1', $provider)
try {
    $signer = [Security.Cryptography.ECDsaCng]::new($key)
    try {
        if ($key.ExportPolicy -ne [Security.Cryptography.CngExportPolicies]::None -or
            [Convert]::ToBase64String($signer.ExportSubjectPublicKeyInfo()) -cne $embeddedKey) {
            throw 'The local key does not match the public key in Youth Intake Live.'
        }
        $document = [ordered]@{
            protocol = 1
            version = $Version
            size = $zip.Length
            sha256 = (Get-FileHash -LiteralPath $zip.FullName).Hash.ToLowerInvariant()
        } | ConvertTo-Json -Compress
        [byte[]]$bytes = [Text.Encoding]::UTF8.GetBytes($document)
        [byte[]]$signature = $signer.SignData($bytes, [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)
        if (!$signer.VerifyData($bytes, $signature, [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)) {
            throw 'The local signature could not be verified.'
        }
        [IO.File]::WriteAllBytes((Join-Path $zip.DirectoryName 'YIL-Update.json'), $bytes)
        [IO.File]::WriteAllBytes((Join-Path $zip.DirectoryName 'YIL-Update.json.sig'), $signature)
    }
    finally { $signer.Dispose() }
}
finally { $key.Dispose() }
