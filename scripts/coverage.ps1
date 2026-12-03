$ErrorActionPreference = "Stop"

Remove-Item -Recurse -Force TestResults, coverage-report -ErrorAction SilentlyContinue

dotnet test --settings coverage.runsettings --collect:"XPlat Code Coverage" --results-directory TestResults

dotnet reportgenerator `
    "-reports:TestResults/**/coverage.cobertura.xml" `
    "-targetdir:coverage-report/services" `
    "-classfilters:+Scriptorium_Nova.Web.Services.*" `
    "-reporttypes:Html;TextSummary"

dotnet reportgenerator `
    "-reports:TestResults/**/coverage.cobertura.xml" `
    "-targetdir:coverage-report/all" `
    "-reporttypes:Html;TextSummary"

Write-Host ""
Write-Host "=== Service layer ==="
Get-Content coverage-report/services/Summary.txt | Select-Object -First 14

Write-Host ""
Write-Host "=== Whole application ==="
Get-Content coverage-report/all/Summary.txt | Select-Object -First 14