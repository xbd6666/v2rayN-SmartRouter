param([string]$OutputDir='..\build',[switch]$Tests)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $dest=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot $OutputDir))
 [void][IO.Directory]::CreateDirectory($dest)
 $ref=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
 $sdk=(dotnet --list-sdks | Select-Object -Last 1)
 if($sdk -notmatch '^(.*?) \[(.+)\]'){throw '需要 .NET SDK'}
 $csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
 $libs='mscorlib','System','System.Core','Microsoft.CSharp','System.Xaml','System.Xml','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.Web','System.Security','WindowsBase','PresentationCore','PresentationFramework'
 $refs=$libs|ForEach-Object {"/reference:$ref\$_.dll"}
 $files=(Get-ChildItem -LiteralPath . -Filter '*.cs').FullName
 $args1=@('/nologo','/nostdlib+','/optimize+','/deterministic+','/langversion:latest','/platform:x64','/utf8output',"/win32manifest:app.manifest")+$refs
 if(Test-Path -LiteralPath .\app.ico){$args1+='/win32icon:app.ico'}
 & dotnet $csc @args1 '/target:winexe' "/out:$dest\Qingzhou.exe" @files
 if($LASTEXITCODE){throw '编译失败'}
 if($Tests){
  & dotnet $csc @args1 '/target:exe' '/main:QZ.Tests' '/define:TESTS' "/out:$dest\Tests.exe" @files "..\tests\Tests.cs"
  if($LASTEXITCODE){throw '测试编译失败'}
 }
}finally{Pop-Location}
