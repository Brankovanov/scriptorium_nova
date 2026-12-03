$ErrorActionPreference = "Stop"

Remove-Item -Recurse -Force TestResults, coverage-report -ErrorAction SilentlyContinue

dotnet test --settings Scriptorium_Nova.Web\coverage.runsettings --collect:"XPlat Code Coverage" --results-directory TestResults
if ($LASTEXITCODE -ne 0) {
    throw "dotnet test failed with exit code $LASTEXITCODE."
}

dotnet reportgenerator `
    "-reports:TestResults/**/coverage.cobertura.xml" `
    "-targetdir:coverage-report/services" `
    "-classfilters:+Scriptorium_Nova.Web.Services.*" `
    "-reporttypes:Html;TextSummary"
if ($LASTEXITCODE -ne 0) {
    throw "Service coverage report generation failed with exit code $LASTEXITCODE."
}

dotnet reportgenerator `
    "-reports:TestResults/**/coverage.cobertura.xml" `
    "-targetdir:coverage-report/all" `
    "-reporttypes:Html;TextSummary"
if ($LASTEXITCODE -ne 0) {
    throw "Whole-application coverage report generation failed with exit code $LASTEXITCODE."
}

Write-Host ""
Write-Host "=== Service layer ==="
Get-Content coverage-report/services/Summary.txt | Select-Object -First 14

Write-Host ""
Write-Host "=== Whole application ==="
Get-Content coverage-report/all/Summary.txt | Select-Object -First 14