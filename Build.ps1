param(
    [Parameter(Mandatory = $true)][string]$OriginalData,
    [Parameter(Mandatory = $true)][string]$LocalizedData,
    [string]$PreviousData
)
$ErrorActionPreference = 'Stop'
$OriginalData = (Resolve-Path -LiteralPath $OriginalData).Path.TrimEnd('\')
$LocalizedData = (Resolve-Path -LiteralPath $LocalizedData).Path.TrimEnd('\')
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location -LiteralPath $PSScriptRoot
try {
    & $csc /nologo /optimize+ /out:JuiceChinesePatch.exe /r:System.Windows.Forms.dll Delta.cs Payload.cs Installer.cs
    if ($LASTEXITCODE) { throw 'Installer compilation failed.' }
    & $csc /nologo /optimize+ /out:BuildPayload.exe Delta.cs Payload.cs BuildPayload.cs
    if ($LASTEXITCODE) { throw 'Builder compilation failed.' }
    $buildArgs = @($OriginalData, $LocalizedData, 'payload')
    if ($PreviousData) {
        $buildArgs += (Resolve-Path -LiteralPath $PreviousData).Path.TrimEnd('\')
    }
    & .\BuildPayload.exe @buildArgs
    if ($LASTEXITCODE) { throw 'Payload generation failed.' }
} finally {
    Pop-Location
}
