#Requires -Version 7.2
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../artifacts'),
    [string]$Version
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $project = 'src/Pip/Pip.csproj'
    $expectedVersion = ([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version
    if ($PSBoundParameters.ContainsKey('Version') -and $Version -cne $expectedVersion) {
        throw "Version '$Version' does not match Pip $expectedVersion."
    }
    $sdk = (Get-Content -Raw global.json | ConvertFrom-Json).sdk.version
    $installed = dotnet --version
    if ($LASTEXITCODE -ne 0 -or $installed -cne $sdk) { throw "Install the Windows x64 .NET SDK $sdk." }

    # A clean output folder and explicit file list keep local files out of the ZIP.
    $publish = Join-Path $PWD "artifacts/publish/$([guid]::NewGuid().ToString('N'))"
    $properties = @('-p:Configuration=Release', '-p:SelfContained=true', '-p:PipTests=false')
    dotnet restore $project --locked-mode --configfile NuGet.Config -r win-x64 @properties
    if ($LASTEXITCODE -ne 0) { throw 'Package restore failed.' }
    dotnet publish $project --no-restore -c Release -r win-x64 --self-contained true -p:PipTests=false -o $publish
    if ($LASTEXITCODE -ne 0) { throw 'Publishing Pip failed.' }

    $exe = Get-Item -LiteralPath (Join-Path $publish 'Pip.exe')
    $info = $exe.VersionInfo
    if ($info.ProductName -cne 'Pip' -or $info.ProductVersion -cne "$expectedVersion-community-local" -or
        $info.FileVersion -cne "$expectedVersion.0" -or $exe.Length -gt 192MB) {
        throw 'Unexpected executable metadata or size.'
    }

    # Resolve notices from the same packages used by this restore.
    $assets = Get-Content -Raw src/Pip/obj/project.assets.json | ConvertFrom-Json -AsHashtable
    function Find-PipPackageFile([string]$Id, [string]$Name) {
        $key = $Id.ToLowerInvariant()
        if ($Id -in @('System.Speech', 'Microsoft.ML.OnnxRuntime', 'Microsoft.ML.OnnxRuntime.Managed')) {
            $entry = $assets.libraries.Keys | Where-Object { $_ -like "$Id/*" }
            $version = $entry.Split('/')[1]
        } else {
            $dependency = $assets.project.frameworks.Values.downloadDependencies | Where-Object name -eq $Id
            $version = $dependency.version.TrimStart('[').Split(',')[0]
        }
        foreach ($folder in $assets.packageFolders.Keys) {
            $path = Join-Path $folder "$key/$version/$Name"
            if (Test-Path -LiteralPath $path -PathType Leaf) { return $path }
        }
        throw "Missing $Name for $Id."
    }
    $sdks = dotnet --list-sdks
    $line = $sdks | Where-Object { $_.StartsWith("$sdk [") } | Select-Object -First 1
    $sdkRoot = Split-Path ($line.Split('[',2)[1].TrimEnd(']')) -Parent
    $guide = (Get-Content -Raw docs/start.txt).Replace('{{VERSION}}', $expectedVersion)
    $guidePath = Join-Path $publish 'Read me first.txt'
    [IO.File]::WriteAllText($guidePath, $guide)
    $files = [ordered]@{
        'Pip.exe' = $exe.FullName
        'Start Community.cmd' = 'src/Community/Start Community.cmd'
        'Set up Bot-Hosting.cmd' = 'src/Community/Set up Bot-Hosting.cmd'
        'CommunityServer/index.js' = 'src/Community/index.js'
        'CommunityServer/configure.cjs' = 'src/Community/configure.cjs'
        'CommunityServer/places.txt' = 'src/Community/places.txt'
        'CommunityServer/README.md' = 'src/Community/README.md'
        'Read me first.txt' = $guidePath
        'LICENSE' = 'LICENSE'
        'Notices/StarCitizenSDK/LICENSE' = 'third-party/StarCitizenSDK/LICENSE'
        'Notices/StarCitizenSDK/NOTICE' = 'third-party/StarCitizenSDK/NOTICE'
        'Notices/Kitten-Apache-2.0.txt' = 'third-party/Kitten/LICENSE.txt'
        'Notices/Kitten-model-card.md' = 'third-party/Kitten/README.md'
        'Notices/Voice-sources.txt' = 'docs/voices.txt'
        'Notices/ONNX-LICENSE.txt' = Find-PipPackageFile Microsoft.ML.OnnxRuntime LICENSE
        'Notices/ONNX-third-party-notices.txt' = Find-PipPackageFile Microsoft.ML.OnnxRuntime ThirdPartyNotices.txt
        'Notices/ONNX-Managed-LICENSE.txt' = Find-PipPackageFile Microsoft.ML.OnnxRuntime.Managed LICENSE.txt
        'Notices/ONNX-Managed-third-party-notices.txt' = Find-PipPackageFile Microsoft.ML.OnnxRuntime.Managed ThirdPartyNotices.txt
        'Notices/Dotnet-LICENSE.txt' = Find-PipPackageFile Microsoft.NETCore.App.Runtime.win-x64 LICENSE.TXT
        'Notices/Desktop-LICENSE.txt' = Find-PipPackageFile Microsoft.WindowsDesktop.App.Runtime.win-x64 LICENSE
        'Notices/Dotnet-third-party-notices.txt' = Find-PipPackageFile Microsoft.NETCore.App.Runtime.win-x64 THIRD-PARTY-NOTICES.TXT
        'Notices/Speech-third-party-notices.txt' = Find-PipPackageFile System.Speech THIRD-PARTY-NOTICES.TXT
        'Notices/Microsoft-third-party-notices.txt' = Join-Path $sdkRoot 'ThirdPartyNotices.txt'
    }

    # Pip.exe is already compressed. Keep the entry order, metadata and timestamp stable.
    $candidate = Join-Path $publish 'Pip-win-x64.zip'
    $zip = [IO.Compression.ZipFile]::Open($candidate, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $files.GetEnumerator()) {
            $path = (Get-Item -LiteralPath $file.Value).FullName
            $entry = $zip.CreateEntry("Pip-win-x64/$($file.Key)", [IO.Compression.CompressionLevel]::NoCompression)
            $entry.LastWriteTime = [DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
            $entry.ExternalAttributes = 0
            $inputFile = [IO.File]::OpenRead($path)
            try {
                $outputStream = $entry.Open()
                try { $inputFile.CopyTo($outputStream) } finally { $outputStream.Dispose() }
            } finally { $inputFile.Dispose() }
        }
    } finally { $zip.Dispose() }
    if ((Get-Item $candidate).Length -gt 128MB) { throw 'ZIP exceeds the update size limit.' }
    $hash = (Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash.ToLowerInvariant()
    New-Item -ItemType Directory -Force -Path $destination | Out-Null
    $output = Join-Path $destination 'Pip-win-x64.zip'
    Copy-Item -LiteralPath $candidate -Destination $output -Force
    $serverZip = Join-Path $destination 'Pip-Community-BotHosting.zip'
    Compress-Archive -LiteralPath @('src/Community/index.js','src/Community/places.txt','src/Community/README.md','LICENSE') -DestinationPath $serverZip -Force
    "$hash  Pip-win-x64.zip" | Set-Content -LiteralPath "$output.sha256" -Encoding ascii
    Write-Host "Pip $expectedVersion Windows x64 (unsigned) SHA-256 $hash"
} finally {
    Pop-Location
}
