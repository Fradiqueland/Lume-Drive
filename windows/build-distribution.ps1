param(
    [Parameter(Mandatory=$true)][string]$RegistrationPath,
    [Parameter(Mandatory=$true)][string]$NodeArchive,
    [Parameter(Mandatory=$true)][string]$BuildDirectory,
    [Parameter(Mandatory=$true)][string]$OutputDirectory
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Security
Add-Type -AssemblyName System.IO.Compression.FileSystem
$buildRoot=[IO.Path]::GetFullPath($BuildDirectory)
$releaseRoot=[IO.Path]::GetFullPath($OutputDirectory)
if((Test-Path -LiteralPath $buildRoot) -or (Test-Path -LiteralPath $releaseRoot)){throw 'Output directories must be new; existing data preserved.'}
if((Get-FileHash -LiteralPath $NodeArchive -Algorithm SHA256).Hash -ine '6E50CE5498C0CEBC20FD39AB3FF5DF836ED2F8A31AA093CECAD8497CFF126D70'){throw 'Node archive does not match verified official v24.14.1 checksum.'}
New-Item -ItemType Directory -Path $buildRoot,$releaseRoot | Out-Null
foreach($item in @('src','tests','localization','build.ps1')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $item) -Destination $buildRoot -Recurse}
New-Item -ItemType Directory -Path (Join-Path $buildRoot 'telegram'),(Join-Path $releaseRoot 'telegram'),(Join-Path $releaseRoot 'runtime') | Out-Null
# The only private input is the application registration, never a user's account/session vault.
$registrationFile=Join-Path $buildRoot ('application-resource-'+[Guid]::NewGuid().ToString('N')+'.json')
$plain=$null
try{
    $plain=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $RegistrationPath).Path),[Text.Encoding]::UTF8.GetBytes('LumeDrive.Telegram.Application.v1'),[Security.Cryptography.DataProtectionScope]::CurrentUser)
    $identity=[Text.Encoding]::UTF8.GetString($plain)|ConvertFrom-Json
    if(($identity.ApiId -isnot [int] -and $identity.ApiId -isnot [long]) -or $identity.ApiId -le 0 -or $identity.ApiId -gt 2147483647 -or $identity.ApiHash -notmatch '^[a-fA-F0-9]{32}$'){throw 'Invalid application registration.'}
    # Whitelist application fields. No source payload or user session can be embedded.
    $json=@{ApiId=$identity.ApiId;ApiHash=$identity.ApiHash.ToLowerInvariant()}|ConvertTo-Json -Compress
    [IO.File]::WriteAllText($registrationFile,$json,[Text.UTF8Encoding]::new($false))
    & (Join-Path $buildRoot 'build.ps1') -BundledRegistrationFile $registrationFile
    if(-not(Test-Path -LiteralPath (Join-Path $buildRoot 'LumeDrive.exe'))){throw 'Distribution build failed.'}
}finally{
    if($null -ne $plain){[Array]::Clear($plain,0,$plain.Length)}
    $identity=$null;$json=$null
    if(Test-Path -LiteralPath $registrationFile){Remove-Item -LiteralPath $registrationFile -Force}
}
Copy-Item -LiteralPath (Join-Path $buildRoot 'LumeDrive.exe') -Destination $releaseRoot
foreach($item in @('adapter.cjs','media.cjs','bridge.cjs','package.json','package-lock.json','node_modules')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('telegram\'+$item)) -Destination (Join-Path $releaseRoot 'telegram') -Recurse}
[IO.File]::WriteAllText((Join-Path $releaseRoot 'telegram/runtime.json'),'{"nodePath":"runtime/node.exe"}',[Text.UTF8Encoding]::new($false))
$archive=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $NodeArchive).Path)
try{
    foreach($name in @('node.exe','LICENSE')){
        $entry=$archive.GetEntry('node-v24.14.1-win-x64/'+$name)
        if($null -eq $entry){throw 'Required runtime archive entry missing.'}
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $releaseRoot ('runtime\'+$name)))
    }
}finally{$archive.Dispose()}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'DISTRIBUTION-README.txt') -Destination (Join-Path $releaseRoot 'LEIA-ME.txt')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'DISTRIBUTION-README.html') -Destination (Join-Path $releaseRoot 'LEIA-ME.html')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'documentation') -Destination (Join-Path $releaseRoot 'ajuda') -Recurse
Write-Output 'Distribution prepared with embedded application identity and bundled runtime; no personal data copied.'
