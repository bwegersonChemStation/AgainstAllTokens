<#
.SYNOPSIS
Starts the app with Aspire and opens the dashboard, already signed in.
.DESCRIPTION
Picks the graphics card and the optional OpenVINO build for the NPU if they are not already
set, and leaves your terminal's own settings as they were afterward. Press Ctrl+C to stop.
#>
[CmdletBinding()]
param(
    # Starts this model automatically. Without it, choose one in the dashboard.
    [string] $ModelPath,

    # Used with -ModelPath.
    [ValidateSet('gpu', 'npu')]
    [string] $Device,

    # A name from 'llama-server --list-devices', such as Vulkan0.
    [string] $GpuDevice,

    # Folder that holds an extracted OpenVINO build of llama.cpp.
    [string] $OpenVinoDirectory = (Join-Path $HOME 'llama-openvino'),

    [switch] $NoBrowser
)

$ErrorActionPreference = 'Stop'

function Find-GraphicsCard([string] $ServerExe) {
    $server = Get-Command $ServerExe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $server) { return }
    # Native error output must not stop the script in Windows PowerShell.
    $ErrorActionPreference = 'Continue'
    $devices = @(& $server.Source --list-devices 2>$null | ForEach-Object {
        if ($_ -match '^\s*(\w+\d+):\s+(.+)$') { [pscustomobject]@{ Id = $Matches[1]; Name = $Matches[2] } }
    })
    if ($devices.Count -lt 2) { return }
    $nvidia = @($devices | Where-Object Name -Match 'NVIDIA')
    if ($nvidia.Count -eq 1) { return $nvidia[0] }
    Write-Warning "Several graphics devices were found, and llama-server will decide. To choose one, use -GpuDevice: $(($devices | ForEach-Object { "$($_.Id) ($($_.Name))" }) -join ', ')"
}

$settings = @{}
if ($ModelPath) {
    if (-not (Test-Path -LiteralPath $ModelPath -PathType Leaf)) { throw "Model file not found: $ModelPath" }
    $settings['LlamaServer__ModelPath'] = (Resolve-Path -LiteralPath $ModelPath).ProviderPath
}
if ($Device) { $settings['LlamaServer__Device'] = $Device }

if (-not $env:LlamaServer__BaseUrl) {
    if ($GpuDevice) {
        $settings['LLAMA_ARG_DEVICE'] = $GpuDevice
    } elseif (-not $env:LLAMA_ARG_DEVICE) {
        $serverExe = if ($env:LlamaServer__ServerExe) { $env:LlamaServer__ServerExe } else { 'llama-server' }
        $card = Find-GraphicsCard $serverExe
        if ($card) {
            $settings['LLAMA_ARG_DEVICE'] = $card.Id
            Write-Host "Graphics card: $($card.Id) ($($card.Name))"
        }
    }

    if (-not $env:LlamaServer__NpuServerExe -and (Test-Path -LiteralPath $OpenVinoDirectory -PathType Container)) {
        $build = Get-ChildItem -LiteralPath $OpenVinoDirectory -Recurse -File -Filter 'llama-server.exe' |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($build) { $settings['LlamaServer__NpuServerExe'] = $build.FullName }
    }
    Write-Host "NPU: $(if ($env:LlamaServer__NpuServerExe -or $settings['LlamaServer__NpuServerExe']) { 'offered' } else { 'not offered, because no OpenVINO build was found' })"
}

# Lists running AppHosts started from this folder, with their dashboard links.
$findDashboard = {
    param($Folder)
    $json = & aspire ps --format Json --non-interactive --nologo 2>$null | Out-String
    if ($json.Trim()) {
        # Two steps, because Windows PowerShell returns a JSON list as one item.
        $running = $json | ConvertFrom-Json
        $running | Where-Object { $_.appHostPath -and $_.appHostPath.StartsWith($Folder, [StringComparison]::OrdinalIgnoreCase) }
    }
}

# Opens the dashboard from the side, so that Aspire's own output and Ctrl+C work as usual.
$openDashboard = {
    param($Folder, $FindDashboard, $EarlierIds)
    $find = [scriptblock]::Create($FindDashboard)
    $deadline = (Get-Date).AddMinutes(5)
    while ((Get-Date) -lt $deadline) {
        $url = & $find $Folder | Where-Object { $_.appHostPid -notin $EarlierIds -and $_.dashboardUrl } |
            Select-Object -First 1 -ExpandProperty dashboardUrl
        if ($url) { Start-Process $url; return }
        Start-Sleep -Seconds 1
    }
}

$appHost = Join-Path (Split-Path -Parent $PSScriptRoot) 'AgainstAllTokens.AppHost'
$appHostPrefix = $appHost + [IO.Path]::DirectorySeparatorChar
$opener = $null
if (-not $NoBrowser) {
    if (Get-Command aspire -CommandType Application -ErrorAction SilentlyContinue) {
        $earlierIds = @(& $findDashboard $appHostPrefix | ForEach-Object appHostPid)
        $opener = Start-Job -ScriptBlock $openDashboard -ArgumentList $appHostPrefix, $findDashboard.ToString(), $earlierIds
    } else {
        Write-Warning 'The Aspire CLI was not found, so the browser will not open. Use the dashboard link below.'
    }
}

$previous = @{}
foreach ($name in $settings.Keys) { $previous[$name] = [Environment]::GetEnvironmentVariable($name) }
$exitCode = 0
try {
    foreach ($name in $settings.Keys) { [Environment]::SetEnvironmentVariable($name, $settings[$name]) }
    & dotnet run --project $appHost
    $exitCode = $LASTEXITCODE
} finally {
    foreach ($name in $settings.Keys) {
        # Removed rather than blanked, because llama-server also reads blank values.
        if ($previous[$name]) { Set-Item "Env:$name" $previous[$name] } else { Remove-Item "Env:$name" -ErrorAction SilentlyContinue }
    }
    if ($opener) { Remove-Job $opener -Force }
}
if ($exitCode -ne 0) { throw "The app exited with code $exitCode." }
