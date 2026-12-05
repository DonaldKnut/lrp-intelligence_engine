# Run this script as Administrator (right-click PowerShell → Run as administrator)
# Starts local Microsoft SQL Server Express for LRP development.

$ErrorActionPreference = "Stop"

Write-Host "Starting SQL Server (SQLEXPRESS)..."
Start-Service -Name "MSSQL`$SQLEXPRESS"
Start-Service -Name "SQLBrowser" -ErrorAction SilentlyContinue

Get-Service "MSSQL`$SQLEXPRESS", "SQLBrowser" | Format-Table Name, Status, DisplayName -AutoSize

Write-Host ""
Write-Host "If Status is Running, from the aspnet folder run:"
Write-Host "  dotnet run --project src/Lrp.Api"
Write-Host ""
Write-Host "Connection: localhost\SQLEXPRESS  (Windows auth via IntegratedSecurity=true)"
Write-Host "Database:   lrp_revenue (created automatically on first API start)"
