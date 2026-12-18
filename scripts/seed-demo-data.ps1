#Requires -Version 5.1
[CmdletBinding()]
param(
    [string] $User,
    [switch] $Reset,
    [string] $Connection,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]] $ForwardArgs
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

$cliArgs = New-Object System.Collections.Generic.List[string]
if (-not [string]::IsNullOrWhiteSpace($User)) {
    $cliArgs.Add('--user')
    $cliArgs.Add($User)
}
if ($Reset) {
    $cliArgs.Add('--reset')
}
if (-not [string]::IsNullOrWhiteSpace($Connection)) {
    $cliArgs.Add('--connection')
    $cliArgs.Add($Connection)
}
if ($ForwardArgs) {
    foreach ($arg in $ForwardArgs) {
        $cliArgs.Add($arg)
    }
}

& dotnet run --project (Join-Path $repoRoot 'Tools/App.DemoSeeder/App.DemoSeeder.csproj') -- @cliArgs
exit $LASTEXITCODE
