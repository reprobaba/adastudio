param([switch]$AppOnly)
$ErrorActionPreference='Stop'
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$winmeta=Join-Path $env:WINDIR 'System32\WinMetadata'
$source=Join-Path $PSScriptRoot 'src'
$dist=Join-Path $PSScriptRoot 'bin'
$sdk=Join-Path $env:USERPROFILE '.nuget\packages\microsoft.web.webview2\1.0.4370.26'
$dotnetRoot=Split-Path (Get-Command dotnet.exe).Source
$compiler=(Get-ChildItem -Path "$dotnetRoot\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
if(!$compiler){throw 'Install the .NET SDK (9 or later).'}
New-Item -ItemType Directory -Path $dist -Force | Out-Null
if(Test-Path -LiteralPath $sdk){
    Copy-Item "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll","$sdk\lib\net462\Microsoft.Web.WebView2.Wpf.dll","$sdk\runtimes\win-x64\native\WebView2Loader.dll" -Destination $dist
    Copy-Item "$sdk\LICENSE.txt" -Destination "$PSScriptRoot\licenses\WebView2.txt"
    Copy-Item "$sdk\NOTICE.txt" -Destination "$PSScriptRoot\licenses\WebView2-Notice.txt"
}
if(!(Test-Path "$dist\Microsoft.Web.WebView2.Core.dll")){throw 'Restore Microsoft.Web.WebView2 1.0.4370.26 in the NuGet cache first.'}
Copy-Item -LiteralPath "$PSScriptRoot\ui","$PSScriptRoot\licenses" -Destination $dist -Recurse -Force
$common=@('/nologo','/noconfig','/nostdlib+','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/langversion:latest','/deterministic+',"/win32icon:$source\Ada.ico")
foreach($assembly in @('mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Xml','System.Runtime','System.IO.Compression','System.IO.Compression.FileSystem','Microsoft.CSharp')){
    $common+="/reference:$framework\$assembly.dll"
}
$app=@("/out:$dist\Ada.exe","/win32manifest:$source\app.manifest","/reference:$dist\Microsoft.Web.WebView2.Core.dll","/reference:$dist\Microsoft.Web.WebView2.Wpf.dll")
foreach($assembly in @('WindowsBase','PresentationCore','PresentationFramework','UIAutomationClient','UIAutomationTypes','System.Xaml','System.Net.Http','System.Web.Extensions','System.Security','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime','System.Runtime.InteropServices','System.Runtime.Extensions')){
    $dll=Join-Path $framework "$assembly.dll"
    if(!(Test-Path $dll)){$dll=Join-Path $framework "WPF\$assembly.dll"}
    $app+="/reference:$dll"
}
foreach($meta in @('Foundation','Media','Storage','Globalization','System','Devices','Graphics')){
    $app+="/reference:$winmeta\Windows.$meta.winmd"
}
$app+="/reference:$framework\Microsoft.VisualBasic.dll"
$app+=@(Get-ChildItem "$source\*.cs","$source\LocalCore\*.cs" | ForEach-Object FullName)
$app+="/resource:$source\Ada.ico,Ada.ico"
$app+="/resource:$PSScriptRoot\scripts\voice-assets.json,VoiceAssets.json"
& dotnet $compiler @common @app
if($LASTEXITCODE -ne 0){throw 'Ada build failed'}
if(!$AppOnly -and (Test-Path -LiteralPath "$PSScriptRoot\Installer.cs")){
    $zip=Join-Path $PSScriptRoot 'Ada-Windows.zip'
    Copy-Item -LiteralPath "$PSScriptRoot\README.md","$PSScriptRoot\OKU.md" -Destination $dist -Force
    $cache=New-Item -ItemType Directory -Path "$PSScriptRoot\.packages" -Force
    $index=Join-Path $cache.FullName 'bundle.txt'
    $remove=Join-Path $cache.FullName 'Ada-Kaldir.exe'
    $entries=foreach($f in Get-ChildItem -LiteralPath $dist -File -Recurse){
        (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash+' '+$f.FullName.Substring($dist.Length+1).Replace('\','/')
    }
    [IO.File]::WriteAllLines($index,[string[]]($entries|Sort-Object),[Text.UTF8Encoding]::new($false))
    Compress-Archive -Path "$dist\*" -DestinationPath $zip -Force
    $bundle=@("/resource:$index,manifest","$PSScriptRoot\scripts\BundleFiles.cs")
    & dotnet $compiler @common @bundle /define:REMOVE "/out:$remove"
    if($LASTEXITCODE -ne 0){throw 'Uninstaller build failed'}
    $bundle+="/resource:$zip,payload"
    & dotnet $compiler @common @bundle /define:SINGLE_FILE "/out:$PSScriptRoot\Ada.exe" "$PSScriptRoot\scripts\SingleFile.cs"
    if($LASTEXITCODE -ne 0){throw 'Single file build failed'}
    & dotnet $compiler @common @bundle "/resource:$remove,remove" "/out:$PSScriptRoot\Ada-Kurulum.exe" "$PSScriptRoot\Installer.cs"
    if($LASTEXITCODE -ne 0){throw 'Installer build failed'}
}
Write-Output "$dist\Ada.exe"
