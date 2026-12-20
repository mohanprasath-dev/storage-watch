[CmdletBinding()]
param(
    [ValidateSet('Enable','Disable')]
    [string]$Mode = 'Enable',
    [datetime]$At = '10:00'
)
$ErrorActionPreference = 'Stop'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$name = "StorageWatch-$($identity.User.Value)"
if ($Mode -eq 'Disable') {
    Disable-ScheduledTask -TaskName $name
    return
}
$exe = (Resolve-Path -LiteralPath "$PSScriptRoot\bin\StorageWatch.exe").Path
$action = New-ScheduledTaskAction -Execute $exe -Argument '/check'
$trigger = New-ScheduledTaskTrigger -Daily -At $At
$principal = New-ScheduledTaskPrincipal -UserId $identity.Name -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
Register-ScheduledTask -TaskName $name -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description 'Storage Watch daily report check' -Force
