param([string]$BundledRegistrationFile)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$framework = Split-Path $compiler
$wpf = Join-Path $framework 'WPF'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Compilador .NET Framework não encontrado. Nada foi instalado.' }
$references = @('System.dll','System.Core.dll','System.Runtime.Serialization.dll','System.Xaml.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Security.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll') | ForEach-Object { '/r:' + (Join-Path $framework $_) }
$references += @('PresentationFramework.dll','PresentationCore.dll','WindowsBase.dll') | ForEach-Object { '/r:' + (Join-Path $wpf $_) }
$sdk=Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\UnionMetadata\*\Windows.winmd' | Where-Object {$_.Directory.Name -match '^10\.0\.'} | Sort-Object FullName -Descending | Select-Object -First 1
if(-not $sdk){throw 'Windows SDK metadata required to build PDF preview.'}
$references+=('/r:'+$sdk.FullName)
$references+=('/r:'+(Join-Path $framework 'System.Runtime.WindowsRuntime.dll'))
foreach($name in @('System.Runtime','System.Runtime.InteropServices.WindowsRuntime')){$assembly=Get-ChildItem ('C:\Windows\Microsoft.NET\assembly\GAC_MSIL\'+$name+'\*\'+$name+'.dll') | Select-Object -First 1;$references+=('/r:'+$assembly.FullName)}
Push-Location $PSScriptRoot
try {
    $applicationResources=@()
    if($BundledRegistrationFile){$registrationFile=Get-Item -LiteralPath $BundledRegistrationFile; if($registrationFile.Length -gt 16384){throw 'Registration too large'}; $registration=Get-Content -LiteralPath $registrationFile.FullName -Raw | ConvertFrom-Json; if(($registration.ApiId -isnot [int] -and $registration.ApiId -isnot [long]) -or $registration.ApiId -le 0 -or $registration.ApiId -gt 2147483647 -or $registration.ApiHash -notmatch '^[a-fA-F0-9]{32}$'){throw 'Invalid application registration'}; $applicationResources+=('/resource:'+$registrationFile.FullName+',LumeDrive.Telegram.Application.json');$registration=$null}
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ /out:LumeDrive.exe /resource:src\MainWindow.xaml,MainWindow.xaml /resource:localization\translations.tsv,translations.tsv @applicationResources @references src\Appearance.cs src\SettingsWindow.cs src\UploadBatch.cs src\PersistentProfile.cs src\ShareHistory.cs src\TemporaryPreview.cs src\PdfPreview.cs src\PreviewWindow.cs src\BackupWindow.cs src\LocalBackup.cs src\Localization.cs src\LocalizedUI.cs src\LibraryStore.cs src\App.cs src\TelegramBridge.cs src\TelegramAccounts.cs src\TelegramWindow.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compilação da aplicação falhou.' }
    & $compiler /nologo /target:exe /platform:x64 /optimize+ /warnaserror+ /out:ConfigureTelegram.exe /r:System.Core.dll /r:System.Runtime.Serialization.dll /r:System.Web.Extensions.dll /r:System.Security.dll src\LibraryStore.cs src\TelegramBridge.cs src\TelegramAccounts.cs src\ConfigureTelegram.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compilação da configuração Telegram falhou.' }
    & $compiler /nologo /target:exe /platform:x64 /optimize+ /warnaserror+ /out:tests\StoreTests.exe /r:System.Core.dll /r:System.Runtime.Serialization.dll src\LibraryStore.cs tests\StoreTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compilação dos testes falhou.' }
    & $compiler /nologo /target:exe /platform:x64 /optimize+ /warnaserror+ /out:tests\BackupTests.exe /r:System.Core.dll /r:System.Runtime.Serialization.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll src\LibraryStore.cs src\TelegramBridge.cs src\LocalBackup.cs tests\BackupTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Backup tests compilation failed.' }
    if(Test-Path 'tests\TelegramHostTests.cs') { & $compiler /nologo /target:exe /platform:x64 /optimize+ /warnaserror+ /resource:localization\translations.tsv,translations.tsv /out:tests\TelegramHostTests.exe /r:System.Core.dll /r:System.Runtime.Serialization.dll /r:System.Web.Extensions.dll /r:System.Security.dll src\LibraryStore.cs src\TelegramBridge.cs src\TelegramAccounts.cs src\Localization.cs tests\TelegramHostTests.cs; if($LASTEXITCODE -ne 0){throw 'Compilação dos testes Telegram falhou.'} }
    & $compiler /nologo /target:exe /platform:x64 /warnaserror+ /out:PreviewTests.exe /r:LumeDrive.exe @references tests\PreviewTests.cs
    if($LASTEXITCODE -ne 0){throw 'Preview test compilation failed.'}
    & $compiler /nologo /target:exe /platform:x64 /warnaserror+ /out:ProfileTests.exe /r:LumeDrive.exe @references tests\ProfileTests.cs
    if($LASTEXITCODE -ne 0){throw 'Profile test compilation failed.'}
    & $compiler /nologo /target:exe /platform:x64 /warnaserror+ /out:ReferenceTests.exe /r:LumeDrive.exe @references tests\ReferenceTests.cs
    if($LASTEXITCODE -ne 0){throw 'Reference test compilation failed.'}
    & $compiler /nologo /target:exe /platform:x64 /warnaserror+ /out:OrganizationTests.exe /r:LumeDrive.exe @references tests\OrganizationTests.cs
    if($LASTEXITCODE -ne 0){throw 'Organization test compilation failed.'}
    & $compiler /nologo /target:exe /platform:x64 /warnaserror+ /out:BatchTests.exe /r:LumeDrive.exe @references tests\BatchTests.cs
    if($LASTEXITCODE -ne 0){throw 'Batch test compilation failed.'}
    $nodeCommand = Get-Command node.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if($nodeCommand) {
        $runtimePath=Join-Path $PSScriptRoot 'telegram\runtime.json'
        $runtimeExists=Test-Path -LiteralPath $runtimePath
        $currentNode=if($runtimeExists){(Get-Content -LiteralPath $runtimePath -Raw | ConvertFrom-Json).nodePath}else{$null}
        if($currentNode -isnot [string] -or $currentNode -cne $nodeCommand.Source) {
            if($runtimeExists){Copy-Item -LiteralPath $runtimePath -Destination ($runtimePath+'.bak') -Force}
            @{nodePath=$nodeCommand.Source} | ConvertTo-Json | Set-Content -LiteralPath $runtimePath -Encoding utf8
        }
    }
    Write-Output 'LumeDrive.exe e testes compilados; componente Telegram usa as dependências locais.'
} finally { Pop-Location }
