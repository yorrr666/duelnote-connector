param([switch]$Msi)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force build | Out-Null
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
# Public web client configuration only. No local accounts or developer credentials.
$config=Invoke-RestMethod -Uri 'https://duelnote.pages.dev/config.json' -MaximumRedirection 0
if($config.url -cnotmatch '^https://[a-z0-9]+\.supabase\.co$' -or $config.key -cnotmatch '^sb_publishable_[A-Za-z0-9_-]+$'){throw 'Invalid public client configuration'}
('class Endpoint {public const string Url="'+$config.url+'", Key="'+$config.key+'";}') | Set-Content build\Endpoint.cs -Encoding ascii
$exe='build\duelnote-Connector.exe'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:app.ico /resource:cards.json,cards /resource:names.json,names /resource:labels.txt,labels /r:System.Security.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:$exe Reader.cs Monitor.cs Queue.cs Diagnostics.cs Version.cs App.cs Link.cs build\Endpoint.cs Window.cs
if($LASTEXITCODE){throw 'Build failed'}
if($Msi){
  & wix build setup.wxs -arch x64 -d Version=0.5.0 -d Product=2864DC8B-A524-4019-8897-B958138B2263 -d "Payload=$exe" -intermediateFolder build\obj -pdbtype none -out build\duelnote-Connector-0.5.0-x64.msi
  if($LASTEXITCODE){throw 'MSI build failed'}
}
