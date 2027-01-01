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
    [int] $GpuLayers = 99
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $ModelPath -PathType Leaf)) {
    throw "Model file not found: $ModelPath"
}
$server = Get-Command llama-server.exe -CommandType Application -ErrorAction Stop
& $server.Source --model $ModelPath --host 127.0.0.1 --port $Port --ctx-size $ContextSize --n-gpu-layers $GpuLayers
if ($LASTEXITCODE -ne 0) {
    throw "llama-server exited with code $LASTEXITCODE."
}
