param([string]$Cache="$PSScriptRoot/../.packages",[string]$Destination="$PSScriptRoot/../bin")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
 $files=[ordered]@{
'piper.zip'='https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip'
'whisper.zip'='https://github.com/ggml-org/whisper.cpp/releases/download/v1.8.2/whisper-bin-x64.zip'
'ilkiz.onnx.json'='https://huggingface.co/ilkeraktuna/piper-tts-tr-ilkiz-medium/resolve/main/ilkiz.onnx.json'
'ilkiz.onnx'='https://huggingface.co/ilkeraktuna/piper-tts-tr-ilkiz-medium/resolve/main/ilkiz.onnx'
'ggml-base-q5_1.bin'='https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base-q5_1.bin'
}

[IO.Directory]::CreateDirectory($Cache) | Out-Null
foreach($file in $files.Keys){
    $path=Join-Path $Cache $file
    if(!(Test-Path -LiteralPath $path)){
        Invoke-WebRequest -Uri $files[$file] -OutFile "$path.part" -UseBasicParsing
        Move-Item -LiteralPath "$path.part" -Destination $path
    }
}
$manifest=Get-Content "$PSScriptRoot/voice-assets.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$archives=@{}
try {
    foreach($pair in @{voice='piper.zip';whisper='whisper.zip'}.GetEnumerator()){
        $archives[$pair.Key]=[IO.Compression.ZipFile]::OpenRead((Join-Path $Cache $pair.Value))
    }
    foreach($item in $manifest.PSObject.Properties){
        $name=$item.Name
        if($name -notmatch '^(voice|whisper)/[a-zA-Z0-9_/+.! -]+$' -or $name.Contains('..')){throw "Invalid asset path $name"}
        $folder,$suffix=$name.Split('/',2)
        $size,$hash=$item.Value
        $dest=Join-Path $Destination $name
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest)) | Out-Null
        if($files.Contains($suffix)){
            Copy-Item -LiteralPath (Join-Path $Cache $suffix) -Destination "$dest.part" -Force
        }else{
            $entry=@($archives[$folder].Entries | Where-Object { $_.Length -eq $size -and ('/'+$_.FullName.Replace('\','/')).EndsWith('/'+$suffix,[StringComparison]::Ordinal) })
            if($entry.Count -ne 1){throw "Missing or ambiguous asset $name"}
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry[0],"$dest.part",$true)
        }
        if((Get-Item -LiteralPath "$dest.part").Length -ne $size -or (Get-FileHash -LiteralPath "$dest.part" -Algorithm SHA256).Hash -ne $hash){throw "Verification failed: $name"}
        Move-Item -LiteralPath "$dest.part" -Destination $dest -Force
    }
    Write-Output "Verified $(@($manifest.PSObject.Properties).Count) speech assets."
}finally{foreach($archive in $archives.Values){$archive.Dispose()}}
