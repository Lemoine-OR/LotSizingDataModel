[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$version = '15.1.1'
$file = "windows_10_cmake_Release_Graphviz-$version-win64.zip"
$url = "https://gitlab.com/api/v4/projects/4207231/packages/generic/graphviz-releases/$version/$file"
$expected = 'e8256ef077e601d9f284378d96cd17faa7910832cf6bb85c43005e66ec2f255e'
$workingDirectory = Join-Path ([IO.Path]::GetTempPath()) ("graphviz-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $workingDirectory | Out-Null
$archive = Join-Path $workingDirectory $file

Invoke-WebRequest -Uri $url -OutFile $archive -TimeoutSec 30 -MaximumRetryCount 2
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $expected) {
    throw 'Graphviz archive SHA-256 does not match the pinned release.'
}
Expand-Archive -LiteralPath $archive -DestinationPath $workingDirectory

$executables = @(Get-ChildItem -LiteralPath $workingDirectory -Filter 'dot.exe' -Recurse -File)
if ($executables.Count -ne 1) {
    throw 'Expected exactly one dot.exe in the Graphviz Windows archive.'
}
$dot = $executables[0]
& $dot.FullName -V
if ($LASTEXITCODE -ne 0) {
    throw 'Graphviz failed to start.'
}
if ($env:GITHUB_PATH) {
    Add-Content -LiteralPath $env:GITHUB_PATH -Value $dot.DirectoryName -Encoding utf8
}
