# Windows PowerShell 5.1 or later; run from a normal developer session.
[CmdletBinding()]
param(
    [string]$InnoCompiler,
    [ValidatePattern('^([A-Fa-f0-9]{64})?$')]
    [string]$SpeakerModelSha256 = ''
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$root = $PSScriptRoot
if ($env:OS -ne 'Windows_NT' -or -not [Environment]::Is64BitOperatingSystem) {
    throw 'Build this installer on 64-bit Windows.'
}
if (-not $InnoCompiler) {
    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 7\ISCC.exe"
    )
    $InnoCompiler = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $InnoCompiler) {
        $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
        if ($command) { $InnoCompiler = $command.Source }
    }
}
if (-not $InnoCompiler -or -not (Test-Path -LiteralPath $InnoCompiler -PathType Leaf)) {
    throw 'Install Inno Setup 6.3 or newer (winget install --id JRSoftware.InnoSetup -e), then retry. Or pass -InnoCompiler with the ISCC.exe path.'
}
$version = '0.20.0'
$work = Join-Path ([IO.Path]::GetTempPath()) ("StenoFox-installer-" + [guid]::NewGuid().ToString('N'))
$stage = Join-Path $work 'compile'
$payload = Join-Path $work 'payload'
$download = Join-Path $work 'downloads'
$prereq = Join-Path $work 'prerequisites'
$dist = Join-Path $work 'dist'
foreach ($dir in @($stage,$payload,$download,$prereq,$dist)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
$records = New-Object 'System.Collections.Generic.List[string]'
function Get-Download([string]$url,[string]$file,[string]$sha='') {
    Write-Host "Downloading $([IO.Path]::GetFileName($file))"
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $file
    $actual = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($sha -and $actual -ne $sha.ToLowerInvariant()) { throw "Checksum mismatch for $file" }
    $records.Add("$actual  $([IO.Path]::GetFileName($file))  $url")
}
function Get-Package([string]$name,[string]$v) {
    $id = $name.ToLowerInvariant()
    $zip = Join-Path $download "$id.$v.zip"
    $dest = Join-Path $download $id
    Get-Download "https://api.nuget.org/v3-flatcontainer/$id/$v/$id.$v.nupkg" $zip
    Expand-Archive -LiteralPath $zip -DestinationPath $dest
    return $dest
}
function Copy-Native([string]$folder,[string]$dll) {
    $matches = @(Get-ChildItem -LiteralPath $folder -Recurse -File -Filter $dll |
        Where-Object { $_.FullName -match 'win-x64|win64' })
    if ($matches.Count -ne 1) { throw "Expected exactly one Windows x64 $dll in $folder." }
    Get-ChildItem -LiteralPath $matches[0].DirectoryName -File -Filter '*.dll' |
        Copy-Item -Destination $stage -Force
}
function Expand-Model([string]$archive,[string]$prefix,[string]$dest) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    # Validate all names before expanding to the fresh temporary directory.
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        $total = 0L
        foreach ($entry in $zip.Entries) {
            $name = $entry.FullName.Replace('\','/')
            if (-not $name.StartsWith("$prefix/",[StringComparison]::Ordinal) -or
                $name.Contains(':') -or ($name.Split('/') -contains '..')) {
                throw "Unexpected path in model ZIP: $name"
            }
            $total += $entry.Length
            if ($total -gt 1000000000L) { throw 'Model extraction size limit exceeded.' }
        }
    } finally { $zip.Dispose() }
    $expanded = Join-Path $work ("extract-" + [guid]::NewGuid().ToString('N'))
    Expand-Archive -LiteralPath $archive -DestinationPath $expanded
    Move-Item -LiteralPath (Join-Path $expanded $prefix) -Destination $dest
}
function Compile([string]$script,[string[]]$outputs) {
    # Existing batch files pause on error; redirect stdin so unattended builds cannot hang.
    & cmd.exe /d /c "call $script < nul"
    if ($LASTEXITCODE -ne 0) { throw "$script failed (exit $LASTEXITCODE)." }
    foreach ($file in $outputs) {
        if (-not (Test-Path -LiteralPath (Join-Path $stage $file) -PathType Leaf)) { throw "$script did not produce $file." }
    }
}
try {
    # Restore exact versions used in the existing 0.20.0 source ABI.
    $naudio = Get-Package 'NAudio' '1.10.0'
    $vosk = Get-Package 'Vosk' '0.3.38'
    $whisper = Get-Package 'Whisper.net.Runtime' '1.8.1'
    $sherpa = Get-Package 'org.k2fsa.sherpa.onnx' '1.12.40'
    $native = Get-Package 'org.k2fsa.sherpa.onnx.runtime.win-x64' '1.12.40'
    Copy-Item -LiteralPath (Join-Path $naudio 'lib\net35\NAudio.dll') -Destination $stage
    Copy-Item -LiteralPath (Join-Path $sherpa 'lib\net45\sherpa-onnx.dll') -Destination $stage
    Copy-Native $vosk 'libvosk.dll'
    Copy-Native $whisper 'whisper.dll'
    Copy-Native $native 'sherpa-onnx-c-api.dll'
    Get-ChildItem -LiteralPath $root -File | Where-Object {
        $_.Extension -in '.cs','.cmd','.ico','.png'
    } | Copy-Item -Destination $stage
    Push-Location $stage
    try {
        Compile 'Rebuild.cmd' @('StenoFox.exe','StenoFox.Inference.exe')
        Compile 'RebuildCheck.cmd' @('WindowsCheck.exe')
        Compile 'RebuildRelease.cmd' @('ReleaseTool.exe')
    } finally { Pop-Location }
    foreach ($required in @('StenoFox.exe','StenoFox.Inference.exe','WindowsCheck.exe',
        'NAudio.dll','libvosk.dll','whisper.dll','sherpa-onnx.dll','sherpa-onnx-c-api.dll','onnxruntime.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $stage $required) -PathType Leaf)) { throw "Missing $required." }
    }
    # Only runtime DLLs, the app, diagnostic executable and worker are installed.
    Get-ChildItem -LiteralPath $stage -File -Filter '*.dll' | Copy-Item -Destination $payload
    foreach ($exe in @('StenoFox.exe','StenoFox.Inference.exe','WindowsCheck.exe')) {
        Copy-Item -LiteralPath (Join-Path $stage $exe) -Destination $payload
    }
    foreach ($model in @(
        @{ Name='vosk-model-small-en-us-0.15'; Dir='model'; Hash='30f26242c4eb449f948e42cb302dd7a686cb29a3423a8367f99ff41780942498' },
        @{ Name='vosk-model-small-it-0.22'; Dir='model-it'; Hash='9ec65e75861d1c6c2e457cccd932705340dcdf233f5b239f00733b4de0bf3267' },
        @{ Name='vosk-model-spk-0.4'; Dir='vosk-model-spk-0.4'; Hash=$SpeakerModelSha256 }
    )) {
        $archive = Join-Path $download ($model.Name + '.zip')
        Get-Download ("https://alphacephei.com/vosk/models/" + $model.Name + '.zip') $archive $model.Hash
        Expand-Model $archive $model.Name (Join-Path $payload $model.Dir)
    }
    foreach ($name in @('model','model-it')) {
        if (-not (Test-Path -LiteralPath (Join-Path $payload "$name\am\final.mdl")) -or
            -not (Test-Path -LiteralPath (Join-Path $payload "$name\conf\model.conf"))) {
            throw "Invalid $name layout."
        }
    }
    if (-not (Test-Path -LiteralPath (Join-Path $payload 'vosk-model-spk-0.4\final.ext.raw'))) { throw 'Invalid speaker model layout.' }
    Get-Download 'https://huggingface.co/ggerganov/whisper.cpp/resolve/fb5ed9369c26eaf08392504d8446da431e0fffb9/ggml-small-q5_1.bin' (Join-Path $payload 'small-q5.bin') 'ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb'
    Get-Download 'https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/silero_vad.onnx' (Join-Path $payload 'silero_vad.onnx') '9e2449e1087496d8d4caba907f23e0bd3f78d91fa552479bb9c23ac09cbb1fd6'
    Get-ChildItem -LiteralPath $root -File | Where-Object {
        $_.Name -eq 'LICENSE' -or $_.Name -eq 'README.md' -or
        $_.Name -in 'Apache-2.0.txt','GPL-3.txt','GCC-runtime.txt','winpthreads.txt','ONNXRuntime-ThirdPartyNotices.txt','INSTALL-WINDOWS.md' -or
        $_.Name -match '(LICENSE|NOTICES)\.txt$'
    } | Copy-Item -Destination $payload
    # Keep a provenance log. For the speaker ZIP and NuGet downloads these hashes
    # record the retrieved bytes; they are not independent pre-pinned hashes.
    $records | Set-Content -LiteralPath (Join-Path $payload 'BUILD-PROVENANCE.txt') -Encoding UTF8
    # The redistributable is the official, signed Microsoft installer; never ship system DLLs.
    $redist = Join-Path $prereq 'vc_redist.x64.exe'
    Get-Download 'https://aka.ms/vc14/vc_redist.x64.exe' $redist
    $signature = Get-AuthenticodeSignature -LiteralPath $redist
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation(,|$)') {
        throw 'Invalid Microsoft redistributable signature.'
    }
    & $InnoCompiler "/DPayloadDir=$payload" "/DPrereqDir=$prereq" "/DOutputDir=$dist" (Join-Path $root 'StenoFox.iss')
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed (exit $LASTEXITCODE)." }
    $name = "StenoFox-$version-Setup-x64.exe"
    $setup = Join-Path $dist $name
    if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'No installer was produced.' }
    $output = Join-Path $root ("builds\" + $version + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,6))
    New-Item -ItemType Directory -Path $output -Force | Out-Null
    Copy-Item -LiteralPath $setup -Destination $output
    $hash = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name" | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding ASCII
    $records | Set-Content -LiteralPath (Join-Path $output 'BUILD-PROVENANCE.txt') -Encoding UTF8
    Write-Host "Installer: $(Join-Path $output $name)" -ForegroundColor Green
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
