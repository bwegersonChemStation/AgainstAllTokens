[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string] $ModelPath,

    [ValidateRange(1, 65535)]
    [int] $Port = 8080,

    [ValidateRange(1, 2147483647)]
    [int] $ContextSize = 8192,

    [ValidateRange(0, 2147483647)]
    [int] $GpuLayers = 99,

    [ValidateNotNullOrEmpty()]
    [string] $ServerExe = 'llama-server.exe'
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $ModelPath -PathType Leaf)) {
    throw "Model file not found: $ModelPath"
}
if ([System.IO.Path]::GetExtension($ModelPath) -ine '.gguf') {
    throw "Model file must have a .gguf extension: $ModelPath"
}
$server = Get-Command $ServerExe -CommandType Application -ErrorAction Stop
& $server.Source -m $ModelPath --host 127.0.0.1 --port $Port -ngl $GpuLayers -c $ContextSize
if ($LASTEXITCODE -ne 0) {
    throw "llama-server exited with code $LASTEXITCODE."
}
