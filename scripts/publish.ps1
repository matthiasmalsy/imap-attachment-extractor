$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repositoryRoot 'src\ImapAttachmentExtractor\ImapAttachmentExtractor.csproj'
$backgroundProjectPath = Join-Path $repositoryRoot 'src\ImapAttachmentExtractor.Background\ImapAttachmentExtractor.Background.csproj'
$nugetConfigPath = Join-Path $repositoryRoot 'NuGet.Config'
$outputPath = Join-Path $repositoryRoot 'artifacts\win-x64'

Push-Location $repositoryRoot
try {
    & dotnet restore $projectPath --runtime win-x64 --configfile $nugetConfigPath
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet restore failed with exit code $LASTEXITCODE."
    }

    & dotnet publish $projectPath `
        --configuration Release `
        --runtime win-x64 `
        --self-contained true `
        --no-restore `
        --output $outputPath `
        -p:PublishSingleFile=true
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    & dotnet restore $backgroundProjectPath --runtime win-x64 --configfile $nugetConfigPath
    if ($LASTEXITCODE -ne 0) {
        throw "Background launcher restore failed with exit code $LASTEXITCODE."
    }

    & dotnet publish $backgroundProjectPath `
        --configuration Release `
        --runtime win-x64 `
        --self-contained true `
        --no-restore `
        --output $outputPath `
        -p:PublishSingleFile=true
    if ($LASTEXITCODE -ne 0) {
        throw "Background launcher publish failed with exit code $LASTEXITCODE."
    }

    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'HOWTO.md') `
        -Destination (Join-Path $outputPath 'HOWTO.md') `
        -Force
}
finally {
    Pop-Location
}
