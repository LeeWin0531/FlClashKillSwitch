$ErrorActionPreference = "Continue"

Write-Host "==============================================="
Write-Host "  FlClashKillSwitch - Emergency Restore Fuse"
Write-Host "==============================================="

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host "[ERROR] Administrator privileges required."
    exit 1
}

function N([object]$v) {
    if ($null -eq $v) { return "" }
    return [string]$v
}

$policy = New-Object -ComObject HNetCfg.FwPolicy2

Write-Host "[1/4] Restoring DefaultOutboundAction to Allow (1) on Domain, Private, Public..."
foreach ($prof in @(1, 2, 4)) {
    try {
        $policy.DefaultOutboundAction($prof) = 1
    } catch {
        Write-Host "  [WARN] Failed to reset profile ${prof}: $_"
    }
}

$backupPath = Join-Path $PSScriptRoot "disabled_rules_backup.json"
$restoredCount = 0
$failedCount = 0

if (Test-Path $backupPath) {
    Write-Host "[2/4] Restoring backed-up outbound rules from disabled_rules_backup.json..."
    try {
        $jsonText = [System.IO.File]::ReadAllText($backupPath, [System.Text.Encoding]::UTF8)
        Add-Type -AssemblyName System.Web.Extensions
        $ser = New-Object System.Web.Script.Serialization.JavaScriptSerializer
        $ser.MaxJsonLength = [int]::MaxValue
        $backups = $ser.DeserializeObject($jsonText)

        if ($backups -and $backups.Count -gt 0) {
            foreach ($rule in $policy.Rules) {
                if ($rule.Direction -ne 2 -or $rule.Action -ne 1 -or $rule.Enabled) {
                    continue
                }
                foreach ($b in $backups) {
                    $match = (N($b["Name"]) -ceq N($rule.Name)) `
                        -and (N($b["Grouping"]) -ceq N($rule.Grouping)) `
                        -and (N($b["ApplicationName"]) -ieq N($rule.ApplicationName)) `
                        -and (N($b["ServiceName"]) -ieq N($rule.ServiceName)) `
                        -and ([int]$b["Protocol"] -eq [int]$rule.Protocol) `
                        -and (N($b["LocalPorts"]) -ceq N($rule.LocalPorts)) `
                        -and (N($b["RemotePorts"]) -ceq N($rule.RemotePorts)) `
                        -and (N($b["LocalAddresses"]) -ceq N($rule.LocalAddresses)) `
                        -and (N($b["RemoteAddresses"]) -ceq N($rule.RemoteAddresses)) `
                        -and ([int]$b["Profiles"] -eq [int]$rule.Profiles) `
                        -and (N($b["InterfaceTypes"]) -ceq N($rule.InterfaceTypes)) `
                        -and (N($b["Description"]) -ceq N($rule.Description))

                    if ($match) {
                        try {
                            $rule.Enabled = $true
                            $restoredCount++
                        } catch {
                            $failedCount++
                            Write-Host "  [WARN] Failed to re-enable rule: $_"
                        }
                        break
                    }
                }
            }
        }

        Remove-Item -Path $backupPath -Force -ErrorAction SilentlyContinue
        Write-Host "  Restored: $restoredCount, Failed: $failedCount"
    } catch {
        Write-Host "  [WARN] Error processing backup file: $_"
    }
} else {
    Write-Host "[2/4] No disabled_rules_backup.json found, skipping rule restore."
}

Write-Host "[3/4] Removing FlClash-KillSwitch whitelist rules..."
$toRemove = @()
foreach ($rule in $policy.Rules) {
    if ((N($rule.Grouping)) -ceq "FlClash-KillSwitch") {
        if (-not [string]::IsNullOrEmpty($rule.Name)) {
            $toRemove += $rule.Name
        }
    }
}
$removedCount = 0
foreach ($name in $toRemove) {
    try {
        $policy.Rules.Remove($name)
        $removedCount++
    } catch {
        Write-Host "  [WARN] Failed to remove rule ${name}: $_"
    }
}
Write-Host "  Removed whitelist rules: $removedCount"

Write-Host "[4/4] Removing scheduled task FlClashKillSwitch (if present)..."
& schtasks.exe /Delete /TN "FlClashKillSwitch" /F 2>$null | Out-Null

Write-Host ""
Write-Host "Done! Windows Firewall outbound traffic has been restored to normal."
