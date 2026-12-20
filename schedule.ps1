<#
.SYNOPSIS
    Manages the optional daily Storage Watch scheduled task with safe legacy compatibility.
.DESCRIPTION
    Supports legacy Storage Watch task names (for example, "Storage Watch - C and D" or
    any task executing StorageWatch.exe with /check) as well as the SID-based task name
    ("StorageWatch-<SID>"). Never modifies unrelated Windows tasks such as StorageSense.

    Modes:
      Enable  - Creates a new task if none exists, or updates a single compatible task in place.
                Refuses to create a third task when duplicate compatible tasks are detected.
                When -At is omitted during an update, existing trigger time and enabled state
                are preserved along with principal, run level, and battery settings.
      Disable - Disables all matched compatible Storage Watch tasks safely.
      Status  - Read-only check that outputs structured JSON describing matched tasks.
      Preview - Read-only dry-run that outputs structured JSON describing the exact action
                Enable would take without modifying Task Scheduler.
.PARAMETER Mode
    Operation mode: Enable, Disable, Status, or Preview.
.PARAMETER At
    Optional daily trigger time (for example, "10:00" or "09:30"). When omitted while
    updating an existing task, the existing trigger time and enabled state are preserved.
.PARAMETER TaskName
    Optional explicit task name override. If an existing task uses that name, it is only
    modified if its action executes StorageWatch.exe with /check.
.PARAMETER ExePath
    Optional explicit path to StorageWatch.exe. Defaults to bin\StorageWatch.exe or
    StorageWatch.exe relative to this script.
.PARAMETER PreserveEnabled
    When updating an existing task, preserve its current enabled/disabled state even if
    -At is explicitly supplied. Automatically applied when -At is omitted.
#>
[CmdletBinding()]
param(
	[ValidateSet('Enable', 'Disable', 'Status', 'Preview')]
	[string]$Mode = 'Enable',

	[string]$At = '',

	[string]$TaskName = '',

	[string]$ExePath = '',

	[switch]$PreserveEnabled
)

$ErrorActionPreference = 'Stop'

function Get-StorageWatchIdentityInfo {
	$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
	return [pscustomobject]@{
		Sid = [string]$identity.User.Value
		Name = [string]$identity.Name
		SidTaskName = "StorageWatch-$($identity.User.Value)"
	}
}

function Normalize-ExecutablePath {
	param([string]$RawPath)
	if ([string]::IsNullOrWhiteSpace($RawPath)) {
		return ''
	}
	$trimmed = $RawPath.Trim()
	while ($trimmed.Length -ge 2 -and (($trimmed.StartsWith('"') -and $trimmed.EndsWith('"')) -or ($trimmed.StartsWith("'") -and $trimmed.EndsWith("'")))) {
		$trimmed = $trimmed.Substring(1, $trimmed.Length - 2).Trim()
	}
	if ([string]::IsNullOrWhiteSpace($trimmed)) {
		return ''
	}
	$expanded = [Environment]::ExpandEnvironmentVariables($trimmed)
	try {
		if ([System.IO.Path]::IsPathRooted($expanded)) {
			return [System.IO.Path]::GetFullPath($expanded)
		}
	} catch {
		# Keep expanded raw value if path cannot be canonicalized.
	}
	return $expanded
}

function Test-IsOwnedStorageWatchTask {
	param(
		[object]$Task,
		[string]$ExpectedExeName = 'StorageWatch.exe'
	)
	if ($null -eq $Task) {
		return $false
	}
	$taskPath = [string]$Task.TaskPath
	if (-not [string]::IsNullOrEmpty($taskPath) -and $taskPath.StartsWith('\Microsoft\', [System.StringComparison]::OrdinalIgnoreCase)) {
		return $false
	}
	$actions = @($Task.Actions)
	if ($actions.Count -eq 0) {
		return $false
	}
	foreach ($action in $actions) {
		if ($null -eq $action) {
			continue
		}
		$rawExec = [string]$action.Execute
		$rawArgs = [string]$action.Arguments
		if ([string]::IsNullOrWhiteSpace($rawExec) -or [string]::IsNullOrWhiteSpace($rawArgs)) {
			continue
		}
		$cleanExec = Normalize-ExecutablePath -RawPath $rawExec
		if ([string]::IsNullOrWhiteSpace($cleanExec)) {
			continue
		}
		$invalidChars = [System.IO.Path]::GetInvalidPathChars()
		if ($cleanExec.IndexOfAny($invalidChars) -ge 0) {
			continue
		}
		$baseName = ''
		try {
			$baseName = [System.IO.Path]::GetFileName($cleanExec)
		} catch {
			continue
		}
		if (-not [string]::Equals($baseName, $ExpectedExeName, [System.StringComparison]::OrdinalIgnoreCase)) {
			continue
		}
		# Match /check as a standalone argument token (never /check-updates or similar).
		if ($rawArgs -match '(?i)(^|[\s"])/check($|[\s"])') {
			return $true
		}
	}
	return $false
}

function Get-TaskTriggerTimeText {
	param([object]$Task)
	if ($null -eq $Task) {
		return $null
	}
	$triggers = @($Task.Triggers)
	foreach ($trigger in $triggers) {
		if ($null -eq $trigger -or $null -eq $trigger.StartBoundary) {
			continue
		}
		if ($trigger.StartBoundary -is [datetime]) {
			$dtVal = [datetime]$trigger.StartBoundary
			if ($dtVal.Kind -eq [System.DateTimeKind]::Utc) {
				$dtVal = $dtVal.ToLocalTime()
			}
			return $dtVal.ToString('HH:mm', [System.Globalization.CultureInfo]::InvariantCulture)
		}
		$boundary = ([string]$trigger.StartBoundary).Trim()
		if ([string]::IsNullOrWhiteSpace($boundary)) {
			continue
		}
		# Explicit UTC ('Z') or numeric offset ('+HH:mm', '-HH:mm', '+HHmm', '-HHmm'): convert to local time.
		if ($boundary -match '(Z|[+\-]\d{2}:\d{2}|[+\-]\d{4})$') {
			$dto = [datetimeoffset]::MinValue
			if ([datetimeoffset]::TryParse($boundary, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::RoundtripKind, [ref]$dto)) {
				return $dto.ToLocalTime().ToString('HH:mm', [System.Globalization.CultureInfo]::InvariantCulture)
			}
		}
		if ($boundary -match 'T(\d{2}:\d{2})') {
			return $Matches[1]
		}
		try {
			$parsed = [datetime]::Parse($boundary, [System.Globalization.CultureInfo]::InvariantCulture)
			if ($parsed.Kind -eq [System.DateTimeKind]::Utc) {
				$parsed = $parsed.ToLocalTime()
			}
			return $parsed.ToString('HH:mm', [System.Globalization.CultureInfo]::InvariantCulture)
		} catch {
			# Try next trigger if this boundary cannot be parsed.
		}
	}
	return $null
}

function Get-TaskEnabledFlag {
	param([object]$Task)
	if ($null -eq $Task) {
		return $false
	}
	if ($null -ne $Task.Settings -and $null -ne $Task.Settings.PSObject.Properties['Enabled']) {
		if ($null -ne $Task.Settings.Enabled) {
			return [bool]$Task.Settings.Enabled
		}
	}
	$state = [string]$Task.State
	if ([string]::Equals($state, 'Disabled', [System.StringComparison]::OrdinalIgnoreCase)) {
		return $false
	}
	return $true
}

function ConvertTo-TaskRecordDto {
	param(
		[object]$Task,
		[string]$SidTaskName
	)
	$firstAction = $null
	foreach ($a in @($Task.Actions)) {
		if ($null -ne $a) {
			$rawExec = [string]$a.Execute
			$rawArgs = [string]$a.Arguments
			$cleanExec = Normalize-ExecutablePath -RawPath $rawExec
			$base = ''
			try { $base = [System.IO.Path]::GetFileName($cleanExec) } catch { }
			if ([string]::Equals($base, 'StorageWatch.exe', [System.StringComparison]::OrdinalIgnoreCase) -and ($rawArgs -match '(?i)(^|[\s"])/check($|[\s"])')) {
				$firstAction = $a
				break
			}
		}
	}
	$tName = [string]$Task.TaskName
	$tPath = if ([string]::IsNullOrWhiteSpace([string]$Task.TaskPath)) { '\' } else { [string]$Task.TaskPath }
	$userId = if ($null -ne $Task.Principal) { [string]$Task.Principal.UserId } else { '' }
	$isSid = [string]::Equals($tName, $SidTaskName, [System.StringComparison]::OrdinalIgnoreCase)
	return [pscustomobject]@{
		taskName = $tName
		taskPath = $tPath
		executePath = if ($null -ne $firstAction) { Normalize-ExecutablePath -RawPath ([string]$firstAction.Execute) } else { '' }
		arguments = if ($null -ne $firstAction) { [string]$firstAction.Arguments } else { '' }
		enabled = (Get-TaskEnabledFlag -Task $Task)
		state = [string]$Task.State
		dailyTime = (Get-TaskTriggerTimeText -Task $Task)
		userId = $userId
		isSidTask = $isSid
		isLegacy = (-not $isSid)
	}
}

function Parse-RequestedTime {
	param([string]$TimeInput)
	if ([string]::IsNullOrWhiteSpace($TimeInput)) {
		return $null
	}
	$trimmed = $TimeInput.Trim()
	if ($trimmed -match '^(\d{1,2}):(\d{2})(?::(\d{2}))?$') {
		$hour = [int]$Matches[1]
		$minute = [int]$Matches[2]
		$second = if ($Matches[3]) { [int]$Matches[3] } else { 0 }
		if ($hour -lt 0 -or $hour -gt 23 -or $minute -lt 0 -or $minute -gt 59 -or $second -lt 0 -or $second -gt 59) {
			throw "Invalid -At time '$TimeInput'. Expected 24-hour HH:mm format (00:00 to 23:59)."
		}
		return [datetime]::Today.AddHours($hour).AddMinutes($minute).AddSeconds($second)
	}
	$parsed = [datetime]::MinValue
	if ([datetime]::TryParse($trimmed, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::None, [ref]$parsed)) {
		return $parsed
	}
	if ([datetime]::TryParse($trimmed, [ref]$parsed)) {
		return $parsed
	}
	throw "Invalid -At time '$TimeInput'. Expected HH:mm format (for example, 10:00)."
}

function Resolve-TargetExePath {
	param(
		[string]$OverrideExePath,
		[switch]$AllowMissing
	)
	$candidate = ''
	if (-not [string]::IsNullOrWhiteSpace($OverrideExePath)) {
		$candidate = $OverrideExePath.Trim()
	} else {
		$binCandidate = Join-Path $PSScriptRoot 'bin\StorageWatch.exe'
		if (Test-Path -LiteralPath $binCandidate -PathType Leaf) {
			$candidate = $binCandidate
		} else {
			$candidate = Join-Path $PSScriptRoot 'StorageWatch.exe'
		}
	}
	if (Test-Path -LiteralPath $candidate -PathType Leaf) {
		return (Resolve-Path -LiteralPath $candidate).Path
	}
	if ($AllowMissing) {
		return Normalize-ExecutablePath -RawPath $candidate
	}
	throw "StorageWatch.exe was not found at '$candidate'."
}

function Get-AllScheduledTasks {
	$raw = Get-ScheduledTask -ErrorAction Stop
	if ($null -eq $raw) {
		return @()
	}
	return @($raw)
}

$identityInfo = Get-StorageWatchIdentityInfo
$hasExplicitAt = -not [string]::IsNullOrWhiteSpace($At)
$requestedDateTime = Parse-RequestedTime -TimeInput $At
$requestedTimeText = if ($null -ne $requestedDateTime) { $requestedDateTime.ToString('HH:mm', [System.Globalization.CultureInfo]::InvariantCulture) } else { $null }
$preserveEnabledState = $PreserveEnabled.IsPresent -or (-not $hasExplicitAt)

try {
	$allTasks = Get-AllScheduledTasks
} catch {
	$queryErrorMessage = "Failed to query Task Scheduler: $($_.Exception.Message)"
	[pscustomobject]@{
		mode = $Mode
		actionKind = 'Error'
		error = $true
		message = $queryErrorMessage
		sidTaskName = $identityInfo.SidTaskName
		matchedCount = 0
		duplicateDetected = $false
		enabled = $false
		taskName = ''
		dailyTime = $null
		tasks = @()
		summary = $queryErrorMessage
	} | ConvertTo-Json -Depth 5
	exit 1
}
$matchedTasks = @()
foreach ($t in $allTasks) {
	if (Test-IsOwnedStorageWatchTask -Task $t -ExpectedExeName 'StorageWatch.exe') {
		$matchedTasks += $t
	}
}

# If -TaskName is explicitly specified, check for an unrelated task collision before continuing.
$explicitExisting = $null
if (-not [string]::IsNullOrWhiteSpace($TaskName)) {
	$cleanOverride = $TaskName.Trim()
	foreach ($t in $allTasks) {
		if ([string]::Equals([string]$t.TaskName, $cleanOverride, [System.StringComparison]::OrdinalIgnoreCase)) {
			if (-not (Test-IsOwnedStorageWatchTask -Task $t -ExpectedExeName 'StorageWatch.exe')) {
				throw "Refusing to modify task '$cleanOverride' because it does not execute StorageWatch.exe with /check."
			}
			$explicitExisting = $t
			break
		}
	}
	if ($null -ne $explicitExisting) {
		$matchedTasks = @($explicitExisting)
	} elseif ($Mode -eq 'Disable') {
		$matchedTasks = @()
	}
}

$matchedDtos = @()
foreach ($m in $matchedTasks) {
	$matchedDtos += (ConvertTo-TaskRecordDto -Task $m -SidTaskName $identityInfo.SidTaskName)
}
$duplicateDetected = ($matchedTasks.Count -gt 1)

if ($Mode -eq 'Status') {
	$recommendedAction = 'CreateNew'
	$summary = "No compatible Storage Watch scheduled task found."
	if ($duplicateDetected) {
		$recommendedAction = 'ReportDuplicate'
		$names = ($matchedDtos | ForEach-Object { $_.taskName }) -join ', '
		$summary = "Duplicate compatible Storage Watch tasks detected ($names). Review and remove one manually before enabling."
	} elseif ($matchedTasks.Count -eq 1) {
		$recommendedAction = 'ReuseExisting'
		$singleDto = $matchedDtos[0]
		$stateLabel = if ($singleDto.enabled) { 'enabled' } else { 'disabled' }
		$timeLabel = if ($singleDto.dailyTime) { " at $($singleDto.dailyTime)" } else { '' }
		$summary = "Compatible task '$($singleDto.taskName)' found ($stateLabel$timeLabel)."
	}
	$anyEnabled = (@($matchedDtos | Where-Object { $_.enabled })).Count -gt 0
	$primaryTaskName = if ($matchedDtos.Count -eq 1) { $matchedDtos[0].taskName } else { '' }
	$primaryDailyTime = if ($matchedDtos.Count -eq 1) { $matchedDtos[0].dailyTime } else { $null }
	$statusObj = [pscustomobject]@{
		mode = 'Status'
		actionKind = $recommendedAction
		error = $false
		sidTaskName = $identityInfo.SidTaskName
		matchedCount = $matchedDtos.Count
		duplicateDetected = $duplicateDetected
		enabled = $anyEnabled
		taskName = $primaryTaskName
		dailyTime = $primaryDailyTime
		recommendedAction = $recommendedAction
		tasks = @($matchedDtos)
		summary = $summary
	}
	$statusObj | ConvertTo-Json -Depth 5
	return
}

if ($Mode -eq 'Preview') {
	$targetExe = Resolve-TargetExePath -OverrideExePath $ExePath -AllowMissing
	$actionKind = 'CreateNew'
	$targetName = if (-not [string]::IsNullOrWhiteSpace($TaskName)) { $TaskName.Trim() } else { $identityInfo.SidTaskName }
	$targetPath = '\'
	$preservedTime = $requestedTimeText
	$preservedEnabledVal = $null
	$wouldModify = $true
	$summary = "Dry-run preview: would create new task '$targetName' executing '$targetExe /check'"
	if ($requestedTimeText) {
		$summary += " daily at $requestedTimeText."
	} else {
		$summary += " daily at 10:00 (default)."
		$preservedTime = '10:00'
	}

	if ($duplicateDetected) {
		$actionKind = 'ReportDuplicate'
		$targetName = ''
		$targetPath = ''
		$preservedTime = $null
		$wouldModify = $false
		$names = ($matchedDtos | ForEach-Object { $_.taskName }) -join ', '
		$summary = "Dry-run preview: duplicate Storage Watch tasks detected ($names). No third task would be created and no task would be modified."
	} elseif ($matchedTasks.Count -eq 1) {
		$singleDto = $matchedDtos[0]
		$targetName = $singleDto.taskName
		$targetPath = $singleDto.taskPath
		$preservedEnabledVal = $singleDto.enabled
		$preservedTime = if ($hasExplicitAt) { $requestedTimeText } else { $singleDto.dailyTime }
		$exeMatches = [string]::Equals((Normalize-ExecutablePath -RawPath $singleDto.executePath), (Normalize-ExecutablePath -RawPath $targetExe), [System.StringComparison]::OrdinalIgnoreCase)
		$timeMatches = (-not $hasExplicitAt) -or [string]::Equals([string]$singleDto.dailyTime, [string]$requestedTimeText, [System.StringComparison]::OrdinalIgnoreCase)
		$enabledMatches = $preserveEnabledState -or $singleDto.enabled
		if ($exeMatches -and $timeMatches -and $enabledMatches) {
			$actionKind = 'NoChange'
			$wouldModify = $false
			$summary = "Dry-run preview: existing task '$targetName' already matches target configuration. No change needed."
		} else {
			$actionKind = 'ReuseExisting'
			$wouldModify = $true
			$timeNote = if ($hasExplicitAt) { "trigger time $requestedTimeText" } elseif ($singleDto.dailyTime) { "preserved trigger time $($singleDto.dailyTime)" } else { "preserved trigger" }
			$enabledNote = if ($preserveEnabledState) { "preserved enabled state ($($singleDto.enabled))" } else { "enabled" }
			$summary = "Dry-run preview: would reuse and update existing task '$targetName' in place with $timeNote and $enabledNote."
		}
	}

	$previewObj = [pscustomobject]@{
		mode = 'Preview'
		actionKind = $actionKind
		targetTaskName = $targetName
		targetTaskPath = $targetPath
		targetExePath = $targetExe
		requestedTime = $requestedTimeText
		preservedTime = $preservedTime
		preservedEnabled = $preservedEnabledVal
		duplicateDetected = $duplicateDetected
		wouldModify = $wouldModify
		matchedTasks = @($matchedDtos)
		summary = $summary
	}
	$previewObj | ConvertTo-Json -Depth 5
	return
}

if ($Mode -eq 'Disable') {
	if ($matchedTasks.Count -eq 0) {
		[pscustomobject]@{
			mode = 'Disable'
			actionKind = 'NoneFound'
			duplicateDetected = $false
			disabledTasks = @()
			summary = 'No compatible Storage Watch scheduled task was found to disable.'
		} | ConvertTo-Json -Depth 5
		return
	}
	$disabledNames = @()
	$alreadyDisabled = @()
	foreach ($task in $matchedTasks) {
		$dto = ConvertTo-TaskRecordDto -Task $task -SidTaskName $identityInfo.SidTaskName
		if (-not $dto.enabled) {
			$alreadyDisabled += $dto.taskName
			continue
		}
		if ($dto.taskPath -and $dto.taskPath -ne '\') {
			Disable-ScheduledTask -TaskPath $dto.taskPath -TaskName $dto.taskName | Out-Null
		} else {
			Disable-ScheduledTask -TaskName $dto.taskName | Out-Null
		}
		$disabledNames += $dto.taskName
	}
	$actionKind = if ($disabledNames.Count -gt 0) { 'DisableExisting' } else { 'NoChange' }
	$summary = if ($disabledNames.Count -gt 0) {
		"Disabled compatible Storage Watch task(s): $($disabledNames -join ', ')."
	} else {
		"Matched Storage Watch task(s) were already disabled: $($alreadyDisabled -join ', ')."
	}
	if ($duplicateDetected) {
		$summary += " DuplicateDetected=true ($($matchedDtos.Count) compatible tasks matched)."
	}
	[pscustomobject]@{
		mode = 'Disable'
		actionKind = $actionKind
		duplicateDetected = $duplicateDetected
		disabledTasks = @($disabledNames)
		alreadyDisabledTasks = @($alreadyDisabled)
		summary = $summary
	} | ConvertTo-Json -Depth 5
	return
}

# Mode = Enable
if ($duplicateDetected) {
	$names = ($matchedDtos | ForEach-Object { $_.taskName }) -join ', '
	$dupSummary = "DuplicateDetected=true: multiple compatible Storage Watch tasks found ($names). No third task was created and no existing task was modified."
	$dupResult = [pscustomobject]@{
		mode = 'Enable'
		actionKind = 'ReportDuplicate'
		error = $true
		message = $dupSummary
		targetTaskName = ''
		duplicateDetected = $true
		preservedTime = $null
		matchedTasks = @($matchedDtos)
		summary = $dupSummary
	}
	$dupResult | ConvertTo-Json -Depth 5
	exit 1
}

$exe = Resolve-TargetExePath -OverrideExePath $ExePath
$action = New-ScheduledTaskAction -Execute $exe -Argument '/check'

if ($matchedTasks.Count -eq 1) {
	$existing = $matchedTasks[0]
	$singleDto = $matchedDtos[0]
	$wasDisabled = (-not $singleDto.enabled)

	$exeMatches = [string]::Equals((Normalize-ExecutablePath -RawPath $singleDto.executePath), (Normalize-ExecutablePath -RawPath $exe), [System.StringComparison]::OrdinalIgnoreCase)
	$timeMatches = (-not $hasExplicitAt) -or [string]::Equals([string]$singleDto.dailyTime, [string]$requestedTimeText, [System.StringComparison]::OrdinalIgnoreCase)
	$enabledMatches = $preserveEnabledState -or $singleDto.enabled

	if ($exeMatches -and $timeMatches -and $enabledMatches) {
		[pscustomobject]@{
			mode = 'Enable'
			actionKind = 'NoChange'
			targetTaskName = $singleDto.taskName
			targetTaskPath = $singleDto.taskPath
			duplicateDetected = $false
			preservedTime = $singleDto.dailyTime
			preservedEnabled = $singleDto.enabled
			summary = "Existing task '$($singleDto.taskName)' is already up to date. No change made."
		} | ConvertTo-Json -Depth 5
		return
	}

	# Preserve existing trigger(s) when -At is omitted.
	$triggersToUse = @($existing.Triggers)
	$resultingTime = $singleDto.dailyTime
	if ($hasExplicitAt -or $triggersToUse.Count -eq 0) {
		$atToUse = if ($null -ne $requestedDateTime) { $requestedDateTime } else { [datetime]::Today.AddHours(10) }
		$triggersToUse = @(New-ScheduledTaskTrigger -Daily -At $atToUse)
		$resultingTime = $atToUse.ToString('HH:mm', [System.Globalization.CultureInfo]::InvariantCulture)
	}

	# Preserve principal, run level, settings, battery rules, and description.
	$principalToUse = if ($null -ne $existing.Principal) {
		$existing.Principal
	} else {
		New-ScheduledTaskPrincipal -UserId $identityInfo.Name -LogonType Interactive -RunLevel Limited
	}
	$settingsToUse = if ($null -ne $existing.Settings) {
		$existing.Settings
	} else {
		New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
	}
	$keepDisabled = $preserveEnabledState -and $wasDisabled
	if ($null -ne $settingsToUse -and $null -ne $settingsToUse.PSObject.Properties['Enabled']) {
		$settingsToUse.Enabled = (-not $keepDisabled)
	}
	$descriptionToUse = if (-not [string]::IsNullOrWhiteSpace([string]$existing.Description)) {
		[string]$existing.Description
	} else {
		'Storage Watch daily report check'
	}

	$registerParams = @{
		TaskName = $singleDto.taskName
		Action = $action
		Trigger = $triggersToUse
		Principal = $principalToUse
		Settings = $settingsToUse
		Description = $descriptionToUse
		Force = $true
	}
	if (-not [string]::IsNullOrWhiteSpace($singleDto.taskPath) -and $singleDto.taskPath -ne '\') {
		$registerParams['TaskPath'] = $singleDto.taskPath
	}
	Register-ScheduledTask @registerParams | Out-Null

	# Guarantee disabled state is preserved even if Task Scheduler ignores Settings.Enabled on register.
	if ($keepDisabled) {
		if (-not [string]::IsNullOrWhiteSpace($singleDto.taskPath) -and $singleDto.taskPath -ne '\') {
			Disable-ScheduledTask -TaskPath $singleDto.taskPath -TaskName $singleDto.taskName | Out-Null
		} else {
			Disable-ScheduledTask -TaskName $singleDto.taskName | Out-Null
		}
	}

	[pscustomobject]@{
		mode = 'Enable'
		actionKind = 'ReuseExisting'
		targetTaskName = $singleDto.taskName
		targetTaskPath = $singleDto.taskPath
		duplicateDetected = $false
		preservedTime = $resultingTime
		preservedEnabled = (-not $keepDisabled)
		summary = "Reused and updated existing task '$($singleDto.taskName)' in place."
	} | ConvertTo-Json -Depth 5
	return
}

# Zero compatible tasks exist: register a single new task.
$newTaskName = if (-not [string]::IsNullOrWhiteSpace($TaskName)) { $TaskName.Trim() } else { $identityInfo.SidTaskName }
$newAt = if ($null -ne $requestedDateTime) { $requestedDateTime } else { [datetime]::Today.AddHours(10) }
$newTimeText = $newAt.ToString('HH:mm', [System.Globalization.CultureInfo]::InvariantCulture)
$trigger = New-ScheduledTaskTrigger -Daily -At $newAt
$principal = New-ScheduledTaskPrincipal -UserId $identityInfo.Name -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries

Register-ScheduledTask -TaskName $newTaskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description 'Storage Watch daily report check' -Force | Out-Null

[pscustomobject]@{
	mode = 'Enable'
	actionKind = 'CreateNew'
	targetTaskName = $newTaskName
	targetTaskPath = '\'
	duplicateDetected = $false
	preservedTime = $newTimeText
	preservedEnabled = $true
	summary = "Created new Storage Watch task '$newTaskName' for daily check at $newTimeText."
} | ConvertTo-Json -Depth 5
