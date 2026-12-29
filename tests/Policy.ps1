$ErrorActionPreference = 'Stop'
# Guardrails for review. These rules only cover direct references in source.
$rules = @{
    'System\.Net\b|HttpClient|WebClient|WinHttp|UrlDownloadToFile|TcpClient|UdpClient' = 0
    'requireAdministrator|highestAvailable|Verb\s*=\s*"runas"|powershell\.exe|cmd\.exe' = 0
    'Process\.Start\(' = 3
    '\.SetValue\(' = 1
    'File\.Move\(' = 1
    '\.Kill\(' = 1
    'File\.Delete\(|Directory\.Delete\(|DeleteSubKey|CreateSubKey' = 0
}
$source = (Get-ChildItem src -File | Get-Content -Raw) -join "`n"
foreach ($item in $rules.GetEnumerator()) {
    if ([regex]::Matches($source,$item.Key,'IgnoreCase').Count -ne $item.Value) {
        throw "Review direct API references: $($item.Key)"
    }
}
Write-Output "Static review gates passed ($($rules.Count) rules)"
