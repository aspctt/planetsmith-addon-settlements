#Requires -Version 7
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (C) 2026 aspctt

<#
.SYNOPSIS
	Generates the worlds in a test job inside RimWorld and measures their settlements and roads.

.DESCRIPTION
	Runs on Planetsmith's test runner, so Planetsmith has to be checked out next to this
	repository. Both mods are built and installed as mods of their own, and the game starts
	with a save data folder of its own and no window. The player's config, mod list, saves
	and installed copies are never touched.
	
	Steam has to be running, since Harmony and the other helper mods come from the Workshop.

.EXAMPLE
	./Run-Tests.ps1
	./Run-Tests.ps1 -Job game
	./Run-Tests.ps1 -UpdateBaseline
#>

param(
	# A file in tests/jobs, without the extension.
	[string]$Job = "baseline",
	[string]$GameDir = "S:\SteamLibrary\steamapps\common\RimWorld",
	[string]$PlanetsmithDir = (Join-Path $PSScriptRoot "..\..\planetsmith"),
	# Save this run as the job's new baseline.
	[switch]$UpdateBaseline,
	[int]$TimeoutMinutes = 20
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

#### Dependencies

Import-Module (Join-Path $PlanetsmithDir "tests\Harness.psm1") -Force

#### Constants

$REPO_ROOT = Split-Path $PSScriptRoot -Parent

# Full paths, since a build reads a relative one from its project's folder
$BUILD_PATHS = "-p:PlanetsmithDir=$((Resolve-Path $PlanetsmithDir).Path)", "-p:RimWorldDir=$((Resolve-Path $GameDir).Path)"

$ADDON_ID = "aspctt.planetsmithaddonsettlements"
$ADDON_TEST_ID = "aspctt.planetsmithaddonsettlements.testbuild"

# The parts of a world's report the probe adds, and the field that names the entries of each
# list in them
$SECTIONS = "settlements", "roads", "travel"
$LIST_KEYS = @{ biomes = "biome"; factions = "faction"; kinds = "road" }

# Differences smaller than these are reported as unchanged: a fraction of the old value, and
# an absolute amount for shares close to nothing
$RELATIVE_TOLERANCE = 0.05
$ABSOLUTE_TOLERANCE = 0.01

# The kinds of road that need telling apart here
$HIGHWAY = "AncientAsphaltHighway"
$SHORT_ROADS = "DirtPath", "DirtRoad"

# The presets that leave the settlements or the roads of a world to the game, and the one that
# leaves it both
$PRESETS_WITHOUT_SETTLEMENTS = "nothing", "roads-only"
$PRESETS_WITHOUT_ROADS = "nothing", "settlements-only"
$PRESET_WITHOUT_ADDON = "nothing"

# The preset that gathers factions as closely as they go, which puts some out of reach by choice
$PRESET_GATHERED = "most"

# Mods that hand the settlements to other factions once the world is made, grouping them their own
# way. How many factions a colony can reach is theirs to answer for then.
$FACTION_MOVERS = "theroundhead.factionsredistributed", "boots.sensiblefactions"

# The mod that decides which of the game's own worlds another compares with, as it adds roads
$RAILS_ID = "mlie.railsandroadsoftherim"

# How many fewer starts may reach every faction than in the game's own world. A colony lives off
# its neighbours, so gathering factions into regions must not cost more than this.
$REACH_MARGIN = 0.10

# How far the number of settlements may be apart for two worlds to count as equally settled
$SETTLEMENT_MARGIN = 0.25

#### Private Functions

# Writes every number of a section under a path of its own, so two reports can be compared
# without naming each field here
function Get-Figures($Value, [string]$Path, [hashtable]$Figures) {
	if ($Value -is [pscustomobject]) {
		foreach ($property in $Value.PSObject.Properties) {
			if ($property.Value -is [array]) {
				# Two factions of one kind share a name, so a repeated one gets its number
				$seen = @{}
				foreach ($entry in $property.Value) {
					$name = $entry.($LIST_KEYS[$property.Name])
					$seen[$name] = ($seen[$name] ?? 0) + 1
					Get-Figures $entry "$Path.$name$($seen[$name] -gt 1 ? " $($seen[$name])" : '')" $Figures
				}
			}
			else {
				Get-Figures $property.Value "$Path.$($property.Name)" $Figures
			}
		}
	}
	elseif ($Value -isnot [string]) {
		$Figures[$Path] = [double]$Value
	}
}

# Lists the figures that moved between a baseline world and a new one, biggest changes first.
function Compare-World($Old, $New) {
	$before = @{}
	$after = @{}
	foreach ($section in $SECTIONS) {
		Get-Figures $Old.$section $section $before
		Get-Figures $New.$section $section $after
	}
	foreach ($path in @($before.Keys) + @($after.Keys) | Sort-Object -Unique) {
		$oldValue = $before[$path] ?? 0.0
		$newValue = $after[$path] ?? 0.0
		$difference = [math]::Abs($newValue - $oldValue)
		if ($difference -gt $ABSOLUTE_TOLERANCE -and $difference -gt [math]::Abs($oldValue) * $RELATIVE_TOLERANCE) {
			[pscustomobject]@{ Figure = $path; Before = "{0:0.###}" -f $oldValue; After = "{0:0.###}" -f $newValue; Size = $difference / [math]::Max([math]::Abs($oldValue), 1) }
		}
	}
}

# Reports what no world should have, and returns whether there was nothing. The game's own worlds
# only have to come out whole. The addon's also have to keep its promises.
function Test-Worlds($Worlds, [bool]$IsAddonActive) {
	$isSound = $true
	foreach ($world in $Worlds) {
		$faults = [ordered]@{
			"links known to only one of their tiles" = $world.roads.brokenLinks
			"links over impassable ground" = $world.roads.linksOnImpassable
		}
		if ($IsAddonActive -and $world.preset -notin $PRESETS_WITHOUT_ROADS) {
			$faults["links over water"] = $world.roads.linksOnWater
			$faults["links in biomes without roads"] = $world.roads.hiddenLinks
			$faults["roads into towns that want none"] = $world.roads.roadlessTownsOnRoad
			
			# Only a highway may run out in the wild, and only paths and dirt roads may be short
			foreach ($kind in $world.roads.kinds) {
				if ($kind.road -ne $HIGHWAY) {
					$faults["$($kind.road) ends in the wild"] = $kind.endsInTheWild
				}
				if ($SHORT_ROADS -notcontains $kind.road) {
					$faults["short pieces of $($kind.road)"] = $kind.shortPieces
				}
			}
		}
		if ($IsAddonActive -and $world.preset -notin $PRESETS_WITHOUT_SETTLEMENTS) {
			$faults["towns on land their faction's rules forbid"] = $world.settlements.onForbiddenLand
		}
		foreach ($fault in $faults.GetEnumerator() | Where-Object Value -gt 0) {
			Write-Host "$($world.name) #$($world.repeat): $($fault.Value) $($fault.Key)." -ForegroundColor Red
			$isSound = $false
		}
		if ($world.PSObject.Properties["reload"] -and -not ($world.reload.settlementsKept -and $world.reload.roadsKept)) {
			Write-Host "$($world.name) #$($world.repeat): settlements or roads changed over a save, with $($world.reload.linksBefore) links before and $($world.reload.linksAfter) after." -ForegroundColor Red
			$isSound = $false
		}
	}
	return $isSound
}

# Reports a world the addon left to the game without being told to, and returns whether there was
# none. Its patches go on while the game loads, before anybody watches for errors. Without them
# every world would be the game's own and pass.
function Test-AddonActivity($Worlds, [string]$LogPath) {
	$log = Get-Content $LogPath
	$expectations = [ordered]@{
		"Loaded and patched" = 1
		"Chose the land for [1-9]" = @($Worlds | Where-Object preset -notin $PRESETS_WITHOUT_SETTLEMENTS).Count
		"Joined \d+ settlements" = @($Worlds | Where-Object preset -notin $PRESETS_WITHOUT_ROADS).Count
	}
	$isSound = $true
	foreach ($expectation in $expectations.GetEnumerator()) {
		$found = @($log | Select-String "\[Planetsmith - Settlements Addon\] $($expectation.Key)").Count
		if ($found -ne $expectation.Value) {
			Write-Host "The log says '$($expectation.Key)' $found times, and should $($expectation.Value) times. The addon did not do what it was set to." -ForegroundColor Red
			$isSound = $false
		}
	}
	return $isSound
}

# Reports worlds that differ from the game's own although the addon was switched off for them, and
# returns whether there were none. A world whose land the game job has no record of only gets a
# warning: Planetsmith or the game changed, and the game job wants running again.
function Test-Unchanged($Worlds, [string]$GameJob) {
	$game = Get-Content (Join-Path $PSScriptRoot "baselines\$GameJob.json") -Raw | ConvertFrom-Json
	$isSound = $true
	foreach ($world in $Worlds | Where-Object preset -eq $PRESET_WITHOUT_ADDON) {
		$own = @($game.worlds | Where-Object tileFingerprint -eq $world.tileFingerprint)
		if ($own.Count -eq 0) {
			Write-Host "$($world.name): the $GameJob job has no world with this land. Run it again to compare." -ForegroundColor Yellow
			continue
		}
		if (-not ($own | Where-Object { (Get-Fingerprint $_) -eq (Get-Fingerprint $world) })) {
			Write-Host "$($world.name): not the world the game makes by itself, with the addon switched off." -ForegroundColor Red
			$isSound = $false
		}
	}
	return $isSound
}

# Reports worlds where factions are much harder to reach than in the game's own, which the game
# job recorded, and returns whether there were none. Only the same planet with about as many
# people on it compares, since a handful of settlements leaves most factions out of reach anywhere.
function Test-Reach($Worlds) {
	$game = Get-Content (Join-Path $PSScriptRoot "baselines\game.json") -Raw | ConvertFrom-Json
	$isSound = $true
	foreach ($world in $Worlds | Where-Object { $_.repeat -eq 1 -and $_.preset -notin $PRESETS_WITHOUT_SETTLEMENTS -and $_.preset -ne $PRESET_GATHERED }) {
		$own = $game.worlds | Where-Object { $_.tileFingerprint -eq $world.tileFingerprint -and $_.travel.factions -eq $world.travel.factions -and [math]::Abs($_.settlements.count - $world.settlements.count) -le $world.settlements.count * $SETTLEMENT_MARGIN } | Select-Object -First 1
		if ($own -and $world.travel.offRoad.reachingAll -lt $own.travel.offRoad.reachingAll - $REACH_MARGIN) {
			Write-Host "$($world.name): $(Format-Share $world.travel.offRoad.reachingAll) of the starts reach every faction within 15 days, against $(Format-Share $own.travel.offRoad.reachingAll) in the game's own world." -ForegroundColor Red
			$isSound = $false
		}
	}
	return $isSound
}

# What a world's settlements and roads came out as, in one line two runs can be compared by
function Get-Fingerprint($World) {
	return "$($World.settlements.fingerprint)/$($World.roads.fingerprint)"
}

function Show-Worlds($Worlds) {
	Write-Step "Settlements"
	$Worlds | Format-Table -AutoSize @(
		@{ Label = "World"; Expression = { "$($_.name) #$($_.repeat)" } },
		@{ Label = "Seconds"; Expression = { "{0:F1}" -f $_.seconds } },
		@{ Label = "Count"; Expression = { $_.settlements.count } },
		@{ Label = "River (land)"; Expression = { "{0} ({1})" -f (Format-Share $_.settlements.settled.river), (Format-Share $_.settlements.land.river) } },
		@{ Label = "Sea (land)"; Expression = { "{0} ({1})" -f (Format-Share $_.settlements.settled.seaCoast), (Format-Share $_.settlements.land.seaCoast) } },
		@{ Label = "Harsh (land)"; Expression = { "{0} ({1})" -f (Format-Share $_.settlements.settled.harsh), (Format-Share $_.settlements.land.harsh) } },
		@{ Label = "Nearest"; Expression = { "{0:F1}" -f $_.settlements.meanNearest } },
		@{ Label = "Kin (chance)"; Expression = { "{0} ({1})" -f (Format-Share $_.settlements.kinShare), (Format-Share $_.settlements.kinByChance) } },
		@{ Label = "Factions 5/10/15d"; Expression = { "{0:F1} {1:F1} {2:F1} of {3}" -f $_.travel.offRoad.factionsWithin5, $_.travel.offRoad.factionsWithin10, $_.travel.offRoad.factionsWithin15, $_.travel.factions } },
		@{ Label = "All in 15d"; Expression = { Format-Share $_.travel.offRoad.reachingAll } },
		@{ Label = "By road"; Expression = { Format-Share $_.travel.byRoad.reachingAll } },
		@{ Label = "Errors"; Expression = { $_.errorCount } }
	) | Out-String -Width 250 | Out-Host
	
	Write-Step "Roads"
	$Worlds | Format-Table -AutoSize @(
		@{ Label = "World"; Expression = { "$($_.name) #$($_.repeat)" } },
		@{ Label = "Links"; Expression = { $_.roads.links } },
		@{ Label = "Networks"; Expression = { $_.roads.networks } },
		@{ Label = "Largest"; Expression = { Format-Share $_.roads.largestNetworkShare } },
		@{ Label = "Towns on a road"; Expression = { Format-Share $_.roads.settlementsOnRoad } },
		@{ Label = "Passed through"; Expression = { Format-Share $_.roads.settlementsPassedThrough } },
		@{ Label = "Dead ends"; Expression = { $_.roads.deadEnds } },
		@{ Label = "In the wild"; Expression = { $_.roads.deadEndsInTheWild } },
		@{ Label = "Trips"; Expression = { $_.roads.trips.count } },
		@{ Label = "Length"; Expression = { "{0:F0}" -f $_.roads.trips.medianLinks } },
		@{ Label = "Changes/100"; Expression = { "{0:F1}" -f $_.roads.trips.changesPer100Links } },
		@{ Label = "Climbs twice"; Expression = { Format-Share $_.roads.trips.climbingTwice } },
		@{ Label = "Detour"; Expression = { "{0:F2}" -f $_.roads.trips.medianDetour } }
	) | Out-String -Width 250 | Out-Host
	
	Write-Step "Pieces of each kind of road, shortest, median and longest"
	$kinds = foreach ($world in $Worlds | Where-Object repeat -eq 1) {
		foreach ($kind in $world.roads.kinds) {
			[pscustomobject]@{
				World = $world.name
				Road = $kind.road
				Links = $kind.links
				Pieces = $kind.pieces
				"Under 7" = $kind.shortPieces
				Length = "$($kind.shortest)/$($kind.median)/$($kind.longest)"
				"Ends at town" = $kind.endsAtSettlement
				"at junction" = $kind.endsAtJunction
				"at other road" = $kind.endsAtOtherRoad
				"in the wild" = $kind.endsInTheWild
			}
		}
	}
	$kinds | Format-Table -AutoSize | Out-String -Width 250 | Out-Host
}

#### Run

# Check the job and the machine
$harness = New-TestHarness $PSScriptRoot $GameDir $TimeoutMinutes
$jobDocument = Read-Job $harness $Job
Assert-CanRun

# Build and install both mods, the runner and the probe
# The probe references the runner, which Planetsmith's part builds.
Write-Step "Building"
Install-Planetsmith $harness
Invoke-Build (Join-Path $REPO_ROOT "src\PlanetsmithSettlements.csproj") $BUILD_PATHS
Invoke-Build (Join-Path $PSScriptRoot "Probe\PlanetsmithSettlementsProbe.csproj") $BUILD_PATHS
Install-TestBuild $harness (Join-Path $REPO_ROOT "Mod") "planetsmith-settlements-test-build" $ADDON_ID $ADDON_TEST_ID
Install-TestMod $harness (Join-Path $PSScriptRoot "ProbeMod") "planetsmith-settlements-test-probe"
Install-Presets $harness

# Run the job
Write-Step "Running job '$Job' with profile '$($jobDocument.TestJob.profile)'"
Write-ModsConfig $harness (Read-Profile $harness $jobDocument.TestJob.profile)
$resultsName = "{0}-{1:yyyyMMdd-HHmmss}" -f $Job, (Get-Date)
$results = Invoke-Job $harness $jobDocument "Player.log"
$resultsCopy = Save-Results $harness $resultsName
$isFailed = -not (Test-Run $results)
Show-Worlds $results.worlds
$isAddonActive = $results.mods -contains $ADDON_TEST_ID
if (-not (Test-Worlds $results.worlds $isAddonActive)) {
	$isFailed = $true
}
if ($isAddonActive) {
	$gameJob = $results.mods -contains $RAILS_ID ? "game-rails" : "game"
	$isReachOurs = -not ($results.mods | Where-Object { $FACTION_MOVERS -contains $_.ToLowerInvariant() })
	$checks = (Test-AddonActivity $results.worlds (Join-Path $harness.OutputRoot "Player.log")), (-not $isReachOurs -or (Test-Reach $results.worlds)), (Test-Unchanged $results.worlds $gameJob)
	if ($checks -contains $false) {
		$isFailed = $true
	}
}

# Check that repeats of a world came out identical
foreach ($group in $results.worlds | Group-Object name | Where-Object Count -gt 1) {
	if (@($group.Group | ForEach-Object { Get-Fingerprint $_ } | Sort-Object -Unique).Count -eq 1) {
		Write-Host "$($group.Name): all $($group.Count) repeats identical." -ForegroundColor Green
	}
	else {
		Write-Host "$($group.Name): repeats differ, so this seed is not deterministic." -ForegroundColor Red
		$isFailed = $true
	}
}

# Check that a world does not depend on the ones generated before it
# The game starts again for this, since code that keeps something from the first world of a
# session gives every later one the same thing.
if ($jobDocument.SelectSingleNode("/TestJob/checkReversedOrder")?.InnerText -eq "true") {
	Write-Step "Starting RimWorld again, with the worlds in the opposite order"
	$reversedResults = Invoke-Job $harness (Get-ReversedJob $jobDocument) "Player-reversed.log"
	Save-Results $harness "$resultsName-reversed" | Out-Null
	if (-not (Test-Run $reversedResults) -or -not (Test-Worlds $reversedResults.worlds $isAddonActive)) {
		$isFailed = $true
	}
	foreach ($world in $results.worlds | Where-Object repeat -eq 1) {
		$other = $reversedResults.worlds | Where-Object name -eq $world.name | Select-Object -First 1
		if ($other -and (Get-Fingerprint $other) -eq (Get-Fingerprint $world)) {
			Write-Host "$($world.name): the same whatever was generated before it." -ForegroundColor Green
		}
		else {
			Write-Host "$($world.name): depends on the worlds generated before it, or is missing from the second run." -ForegroundColor Red
			$isFailed = $true
		}
	}
}

# Compare with the baseline
$baselinePath = Join-Path $PSScriptRoot "baselines\$Job.json"
if (Test-Path $baselinePath) {
	$baseline = Get-Content $baselinePath -Raw | ConvertFrom-Json
	Write-Step "Against the baseline"
	if ($baseline.gameVersion -ne $results.gameVersion) {
		Write-Host "Baseline came from game $($baseline.gameVersion), this run from $($results.gameVersion)." -ForegroundColor Yellow
	}
	if (($baseline.mods -join ",") -ne ($results.mods -join ",")) {
		Write-Host "Baseline used a different mod list, so differences may come from that." -ForegroundColor Yellow
	}
	foreach ($world in $results.worlds | Where-Object repeat -eq 1) {
		$old = $baseline.worlds | Where-Object { $_.name -eq $world.name -and $_.repeat -eq 1 } | Select-Object -First 1
		if (-not $old) {
			Write-Host "$($world.name): not in the baseline." -ForegroundColor Yellow
		}
		elseif ((Get-Fingerprint $old) -eq (Get-Fingerprint $world) -and $old.tileFingerprint -eq $world.tileFingerprint) {
			Write-Host "$($world.name): identical." -ForegroundColor Green
		}
		else {
			Write-Host "$($world.name): changed$($old.tileFingerprint -eq $world.tileFingerprint ? '' : ', and so did the planet itself')." -ForegroundColor Yellow
			Compare-World $old $world | Sort-Object Size -Descending | Format-Table -AutoSize Figure, Before, After | Out-String -Width 250 | Out-Host
		}
	}
}
else {
	Write-Host "No baseline for '$Job' yet." -ForegroundColor Yellow
}

# Keep this run as the baseline when asked, or when there is none yet and nothing is wrong with it
if ($results.isComplete -and -not ($isFailed -and -not $UpdateBaseline) -and ($UpdateBaseline -or -not (Test-Path $baselinePath))) {
	Copy-Item $resultsCopy $baselinePath -Force
	Write-Host "Saved as the baseline for '$Job'."
}
Write-Host "Results: $resultsCopy"
# robocopy leaves a nonzero exit code even when it succeeds, so the result is set here
exit ($isFailed ? 1 : 0)
