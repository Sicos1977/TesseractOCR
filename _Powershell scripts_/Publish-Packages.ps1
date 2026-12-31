<#
.SYNOPSIS
Builds and publishes the solution's TesseractOCR library packages to nuget.org.
.DESCRIPTION
Packs all library packages in Release mode before publishing any package. Each run
uses a separate output directory so older packages cannot be published by mistake.
Packages are published in dependency order. Language packages are handled separately
by Publish-LanguagePackages.ps1. Existing package versions are skipped by default;
use -SkipDuplicate:$false to stop on duplicates. -WhatIf builds but does not publish.
.EXAMPLE
& '.\_Powershell scripts_\Publish-Packages.ps1' -ApiKey $apiKey
.EXAMPLE
& '.\_Powershell scripts_\Publish-Packages.ps1' -ApiKey $apiKey -SkipDuplicate:$false
.EXAMPLE
& '.\_Powershell scripts_\Publish-Packages.ps1' -ApiKey $apiKey -WhatIf
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
	[Parameter(Mandatory = $true)]
	[ValidateNotNullOrEmpty()]
	[string] $ApiKey,
	[switch] $SkipDuplicate = $true
)

$ErrorActionPreference = 'Stop'
$packageDirectory = Join-Path $PSScriptRoot (Join-Path 'artifacts\release-packages' ([guid]::NewGuid().ToString()))
New-Item -ItemType Directory -Path $packageDirectory -Force -WhatIf:$false -Confirm:$false | Out-Null
$packageDirectory = (Resolve-Path -LiteralPath $packageDirectory).Path
$projects = @(
	# Base packages must precede packages that reference them.
	@{ Name = 'TesseractOCR'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR\TesseractOCR.csproj') },
	@{ Name = 'TesseractOCR.HOCR'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.HOCR\TesseractOCR.HOCR.csproj') },
	# Standalone features and image bridges.
	@{ Name = 'TesseractOCR.Drawing'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.Drawing\TesseractOCR.Drawing.csproj') },
	@{ Name = 'TesseractOCR.ImageMagick'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.ImageMagick\TesseractOCR.ImageMagick.csproj') },
	@{ Name = 'TesseractOCR.SkiaSharp'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.SkiaSharp\TesseractOCR.SkiaSharp.csproj') },
	@{ Name = 'TesseractOCR.ImageMagick.SkiaSharp'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.ImageMagick.SkiaSharp\TesseractOCR.ImageMagick.SkiaSharp.csproj') },
	@{ Name = 'TesseractOCR.AdaptivePreprocessor'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.AdaptivePreprocessor\TesseractOCR.AdaptivePreprocessor.csproj') },
	@{ Name = 'TesseractOCR.Barcodes'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.Barcodes\TesseractOCR.Barcodes.csproj') },
	@{ Name = 'TesseractOCR.CheckBoxes'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.CheckBoxes\TesseractOCR.CheckBoxes.csproj') },
	@{ Name = 'TesseractOCR.PaddleOCR'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.PaddleOCR\TesseractOCR.PaddleOCR.csproj') },
	# Optional Tesseract integrations follow their standalone dependencies.
	@{ Name = 'TesseractOCR.HOCR.Tesseract'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.HOCR.Tesseract\TesseractOCR.HOCR.Tesseract.csproj') },
	@{ Name = 'TesseractOCR.Barcodes.Tesseract'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.Barcodes.Tesseract\TesseractOCR.Barcodes.Tesseract.csproj') },
	@{ Name = 'TesseractOCR.CheckBoxes.Tesseract'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.CheckBoxes.Tesseract\TesseractOCR.CheckBoxes.Tesseract.csproj') },
	# Optional PDF integrations.
	@{ Name = 'TesseractOCR.Pdf.SkiaSharp'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.Pdf.SkiaSharp\TesseractOCR.Pdf.SkiaSharp.csproj') },
	@{ Name = 'TesseractOCR.Pdf.ImageMagick'; Path = (Join-Path $PSScriptRoot '..\TesseractOCR.Pdf.ImageMagick\TesseractOCR.Pdf.ImageMagick.csproj') }
)
$packages = @()
foreach ($project in $projects) {
	$outputDirectory = Join-Path $packageDirectory $project.Name
	New-Item -ItemType Directory -Path $outputDirectory -Force -WhatIf:$false -Confirm:$false | Out-Null
	Write-Host "Building and packing $($project.Name) in Release mode"
	& dotnet pack $project.Path --configuration Release --output $outputDirectory -p:GeneratePackageOnBuild=false
	if ($LASTEXITCODE -ne 0) { throw "dotnet pack failed for $($project.Name) with exit code $LASTEXITCODE." }
	$matches = @(Get-ChildItem -LiteralPath $outputDirectory -Filter "$($project.Name).*.nupkg" -File | Where-Object {
		$_.Name -match ('^' + [regex]::Escape($project.Name) + '\.\d') -and $_.Name -notlike '*.symbols.nupkg'
	})
	if ($matches.Count -ne 1) { throw "Expected one $($project.Name) package in $outputDirectory; found $($matches.Count)." }
	$packages += $matches[0]
}

Write-Host "Packages: $packageDirectory"
$source = 'https://api.nuget.org/v3/index.json'
foreach ($package in $packages) {
	if ($PSCmdlet.ShouldProcess($package.FullName, 'Publish to nuget.org')) {
		Write-Host "Publishing $($package.Name)"
		$pushArguments = @('nuget', 'push', $package.FullName, '--source', $source, '--api-key', $ApiKey, '--no-symbols')
		if ($SkipDuplicate) { $pushArguments += '--skip-duplicate' }
		& dotnet @pushArguments
		if ($LASTEXITCODE -ne 0) { throw "dotnet nuget push failed for $($package.Name) with exit code $LASTEXITCODE." }
	}
}
