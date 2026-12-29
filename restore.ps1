# Restore the pinned Windows x64 runtime files into bin for a source checkout.
param([string]$Cache=(Join-Path $PSScriptRoot '.packages'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$bin=Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Path $Cache,$bin -Force | Out-Null

function Expand-AdaDependency {
    param([string]$Name,[string]$Url,[string]$Hash,[string]$Pattern,[switch]$Model)
    $path=Join-Path $Cache $Name
    if(!(Test-Path -LiteralPath $path)){
        Write-Output "Downloading $Name"
        Invoke-WebRequest -Uri $Url -OutFile $path -UseBasicParsing
    }
    if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $Hash){
        throw "Unexpected package checksum: $Name. Verify the download in $Cache."
    }
    $archive=[IO.Compression.ZipFile]::OpenRead([IO.Path]::GetFullPath($path))
    try {
        $matchesFound=0
        foreach($entry in $archive.Entries){
            if(!$entry.Name -or $entry.FullName -notmatch $Pattern){continue}
            $relative=if($Model){$entry.FullName}else{$entry.Name}
            $target=[IO.Path]::GetFullPath((Join-Path $bin $relative))
            if(!$target.StartsWith($bin+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw "Unexpected entry in $Name"}
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$target,$true)
            $matchesFound++
        }
        if(!$matchesFound){throw "Missing files in $Name"}
    } finally {
        $archive.Dispose()
    }
}

Expand-AdaDependency -Name 'webview2-1.0.4370.26.nupkg' -Url 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4370.26/microsoft.web.webview2.1.0.4370.26.nupkg' -Hash '1C0DACAC84B70109B3FD42F90C53A0BA942ABC3A87590D7A4E0CCD86E4A06CF4' -Pattern '^(lib/net462/Microsoft\.Web\.WebView2\.(Core|Wpf)|runtimes/win-x64/native/WebView2Loader)\.dll$'
Expand-AdaDependency -Name 'vosk-0.3.38.nupkg' -Url 'https://api.nuget.org/v3-flatcontainer/vosk/0.3.38/vosk.0.3.38.nupkg' -Hash 'D01F96E306F3B6ABD68BD0EEF6D8AACB15C870B7873A74074C775B13DD50397F' -Pattern '^build/lib/win-x64/[^/]+\.dll$'
Expand-AdaDependency -Name 'vosk-model-small-tr-0.3.zip' -Url 'https://alphacephei.com/vosk/models/vosk-model-small-tr-0.3.zip' -Hash '8C8D07CEC1BCE31ADD14967C16891C84152CDF76D391E33C08278119B9EA96E5' -Pattern '^vosk-model-small-tr-0\.3/' -Model
& "$PSScriptRoot/scripts/restore-voice.ps1" -Cache $cache -Destination $bin
Write-Output 'Windows x64 dependencies restored.'
