<#
.SYNOPSIS
    FIX_SPEC S13b: walking inside the Cyclops feels like walking anywhere else. Measures the local player's own track
    every frame, walking in a base room (the game's own GroundMotor, the reference) and inside the Cyclops (Nitrox's
    CyclopsMotor), then standing and walking while the partner drives, then piloting.

.DESCRIPTION
    The players reported walking in the Cyclops as "lower refresh rate" and "glued to the floor". Per walk: horizontal
    top speed, time to 90 % of it, stop distance after letting go, jump height, and the share of frames in which the
    position didn't change while walking at speed (stallShare: what the screen shows). The Cyclops walk must match the
    base walk, and no Cyclops phase may show more stalled frames than -MaxStallShare.

    Needs a frame rate above the physics rate (50 Hz inside the Cyclops) to say anything about stepping, so it runs
    windowed (opens two game windows) and asserts the frame rate first. Starts a fresh world (save s13b-walk) unless
    -NoLaunch. Needs a Debug build. Raw recordings are saved to -OutDir.
#>
param([switch]$NoLaunch, [switch]$Keep, [string]$SaveName = 's13b-walk',
    # Open water over the Grassy Plateaus (as S13).
    [double[]]$Area = @(263, -60, 64),
    # Safe Shallows seabed where a base room can be placed (as B3).
    [double[]]$BaseArea = @(-118, -27, 238),
    [string]$OutDir = (Join-Path $env:TEMP 's13b-recordings'),
    [double]$MinFps = 70, [double]$MaxStallShare = 0.1,
    # Cyclops walk vs base walk: relative difference allowed in top speed and jump height, absolute in the rest.
    [double]$MaxSpeedDiff = 0.1, [double]$MaxJumpDiff = 0.15, [double]$MaxT90DiffMs = 120, [double]$MaxStopDiff = 0.25)

. (Join-Path $PSScriptRoot 'ScenarioHelpers.ps1')
. (Join-Path $PSScriptRoot 'S13Helpers.ps1')
. (Join-Path $PSScriptRoot 'BaseHelpers.ps1')
$A = 'Alice'
$B = 'Bob'
New-Item -ItemType Directory -Force $OutDir | Out-Null

function Now-Ms { [DateTime]::UtcNow.Ticks / 10000.0 }

function Get-State {
    param([string]$Player)
    Invoke-BridgeJson $Player 'state'
}

function Get-Mode {
    param([string]$Player)
    (Invoke-Bridge $Player 'get player Player.mode').Trim('"')
}

function Test-InCyclops {
    param($State)
    $State.currentSub -and $State.currentSub.id -eq $script:cyclopsId
}

function Wait-NoCinematic {
    param([string]$Player)
    Wait-Until { [int](Invoke-Bridge $Player 'get PlayerCinematicController.cinematicModeCount') -eq 0 -and (Invoke-Bridge $Player 'get player Player.cinematicModeActive') -eq 'false' } -TimeoutSeconds 20 -IntervalSeconds 0.3
}

function Enter-Cyclops {
    param([string]$Player)
    $hatch = (Invoke-BridgeJson $Player 'find CinematicModeTrigger 40') | Where-Object { $_.name -eq 'EntranceHatch' -and $_.id -eq "(in $script:cyclopsId)" } | Select-Object -First 1
    if (-not $hatch) { throw "$Player doesn't see the Cyclops' entrance hatch" }
    $p = [double[]]$hatch.position
    Invoke-Bridge $Player ('teleport {0} {1} {2}' -f $p[0], ($p[1] - 6.9), $p[2]) | Out-Null
    Start-Sleep -Milliseconds 500
    Invoke-Bridge $Player 'use find:CinematicModeTrigger#EntranceHatch' | Out-Null
    $inside = Wait-Until { Test-InCyclops (Get-State $Player) } -TimeoutSeconds 15 -IntervalSeconds 0.3
    Wait-NoCinematic $Player | Out-Null
    [bool]$inside
}

function Enter-Helm {
    param([string]$Player)
    Invoke-Bridge $Player 'use find:PilotingChair' | Out-Null
    $piloting = Wait-Until { (Get-Mode $Player) -eq 'Piloting' } -TimeoutSeconds 15 -IntervalSeconds 0.3
    Wait-NoCinematic $Player | Out-Null
    [bool]$piloting
}

function Exit-Helm {
    param([string]$Player)
    Invoke-Bridge $Player 'call player Player.TryEject' | Out-Null
    $left = Wait-Until { (Get-Mode $Player) -eq 'Normal' } -TimeoutSeconds 15 -IntervalSeconds 0.3
    Wait-NoCinematic $Player | Out-Null
    [bool]$left
}

<#
    One walk: look along Yaw (relative to what carries the player), hold forward for WalkSeconds, let go, then jump.
    Returns the profile (S13Analysis.Walk) of the player's position relative to RelativeTo.
#>
function Measure-Walk {
    param([string]$Player, [string]$Name, [string]$RelativeTo, [double]$Yaw, [double]$WalkSeconds = 1.2)
    Invoke-Bridge $Player "look $Yaw 0" | Out-Null
    Start-Sleep -Milliseconds 800
    Start-Recording $Player $Name 'player' $RelativeTo
    Start-Sleep -Milliseconds 400
    $on = Now-Ms
    Invoke-Bridge $Player 'input move 0 0 1' | Out-Null
    Start-Sleep -Milliseconds ([int]($WalkSeconds * 1000))
    $off = Now-Ms
    Invoke-Bridge $Player 'input off' | Out-Null
    Start-Sleep -Milliseconds 1500
    $jump = Now-Ms
    Invoke-Bridge $Player 'hold none 0.15 Jump noaim' | Out-Null
    Start-Sleep -Milliseconds 1800
    $track = Stop-Recording $Player $Name -SaveTo (Join-Path $OutDir "$Name.json")
    $walk = [S13Analysis]::Walk($track, 'lx', $on, $off, $jump, $jump + 1700)
    Write-Host "  $Name : $(Format-Result $walk)"
    Show-Events $track @('motorMode', 'kinematic', 'interpolation', 'sub')
    $walk
}

<#
    The player stands still for Seconds while something else moves them (the sub); returns the per-frame stillness of
    their world position, which is what their camera shows.
#>
function Measure-Carried {
    param([string]$Player, [string]$Name, [double]$Seconds = 4)
    Start-Recording $Player $Name 'player' $script:cyclopsId
    $from = Now-Ms
    Start-Sleep -Milliseconds ([int]($Seconds * 1000))
    $to = Now-Ms
    $track = Stop-Recording $Player $Name -SaveTo (Join-Path $OutDir "$Name.json")
    $still = [S13Analysis]::StillFrames($track, 'px', $from + 200, $to)
    Write-Host "  $Name : $(Format-Result $still)"
    Show-Events $track @('interpolation', 'kinematic')
    $still
}

<#
    Stillness says nothing if the sub didn't move (engine off, stuck on terrain): check that first.
#>
function Assert-CarriedSmoothly {
    param($Result, [string]$Message)
    Assert-True ($Result.moved -ge 2) "$Message - the sub moved ($($Result.moved) m in the window)"
    if ($Result.moved -ge 2) {
        Assert-True ($Result.stallShare -le $MaxStallShare) "$Message - the view moves every frame (stalled share $($Result.stallShare) <= $MaxStallShare)"
    }
}

function Assert-Close {
    param([double]$Actual, [double]$Expected, [double]$Allowed, [string]$Message)
    Assert-True ([math]::Abs($Actual - $Expected) -le $Allowed) ("{0}: {1:0.###} vs {2:0.###} (allowed +-{3:0.###})" -f $Message, $Actual, $Expected, $Allowed)
}

$results = [ordered]@{}
try {
    Start-ScenarioGames -Players $A, $B -SaveName $SaveName -NoLaunch:$NoLaunch

    if (-not $env:NITROX_WINDOWLESS) {
        Write-Host 'Windowed run: the measurement needs frame rates above the 50 Hz physics rate.'
    }

    Step 'Reference: Alice walks in a base room (the game''s own GroundMotor)' {
        Invoke-Bridge $A 'console bobthebuilder' | Out-Null
        Invoke-Bridge $A ('teleport {0} {1} {2}' -f $BaseArea[0], $BaseArea[1], $BaseArea[2]) | Out-Null
        Start-Sleep -Seconds 2
        $baseId = New-ScenarioBase $A 'BaseRoom'
        Invoke-Bridge $A 'call Builder.End' | Out-Null
        $origin = [double[]](Invoke-BridgeJson $A "get $baseId Transform.position")
        $yawDeg = (Invoke-BridgeJson $A "get $baseId Transform.eulerAngles")[1]
        $yaw = $yawDeg * [math]::PI / 180
        # Middle cell (1,0,1) of 5 m cells, rotated like the base (B3-BasePowerPersists.ps1)
        $middle = @(($origin[0] + 5 * [math]::Cos($yaw) + 5 * [math]::Sin($yaw)), $origin[1], ($origin[2] - 5 * [math]::Sin($yaw) + 5 * [math]::Cos($yaw)))
        # Start 3.5 m from the middle on the base's -x side and walk along its +x axis, through the middle
        $stand = @(($middle[0] - 3.5 * [math]::Cos($yaw)), ($middle[1] + 0.9), ($middle[2] + 3.5 * [math]::Sin($yaw)))
        Invoke-Bridge $A ('teleport {0} {1} {2}' -f $stand[0], $stand[1], $stand[2]) | Out-Null
        Invoke-Bridge $A "call Player.main.SetCurrentSub $baseId true" | Out-Null
        Start-Sleep -Seconds 2
        $state = Get-State $A
        Assert-True (-not $state.isUnderwater) "$A stands in the dry room (motor mode $(Invoke-Bridge $A 'get player Player.motorMode'))"
        $script:baseWalk = Measure-Walk $A 'baseWalk' $baseId ($yawDeg + 90)
        $results['base'] = $script:baseWalk
        Assert-True ($script:baseWalk.fps -ge $MinFps) "the game renders faster than the physics rate while walking ($($script:baseWalk.fps) fps >= $MinFps)"
        if ($script:baseWalk.fps -lt $MinFps) { throw 'Frame rate too low to measure stepping; run windowed on an idle PC' }
    }

    Step 'Bob spawns a Cyclops; both board; Bob takes the helm and leaves it again' {
        Invoke-Bridge $B ('teleport {0} {1} {2}' -f $Area[0], $Area[1], $Area[2]) | Out-Null
        Invoke-Bridge $A ('teleport {0} {1} {2}' -f ($Area[0] - 5), $Area[1], ($Area[2] - 4)) | Out-Null
        Invoke-Bridge $B 'look 0 0' | Out-Null
        Start-Sleep -Seconds 3
        $before = @((Invoke-BridgeJson $B 'find SubRoot 20') | ForEach-Object { $_.id })
        Invoke-Bridge $B 'console sub cyclops' | Out-Null
        $cyclops = Wait-Until { (Invoke-BridgeJson $B 'find SubRoot 20') | Where-Object { $_.name -like 'Cyclops*' -and $before -notcontains $_.id } | Select-Object -First 1 } -TimeoutSeconds 30
        if (-not $cyclops) { throw 'the Cyclops did not spawn' }
        $script:cyclopsId = $cyclops.id
        Write-Host "  Cyclops $script:cyclopsId"
        Wait-Until { (Invoke-BridgeJson $A 'find SubRoot 20') | Where-Object { $_.id -eq $script:cyclopsId } } -TimeoutSeconds 30 | Out-Null
        Start-Sleep -Seconds 3
        Assert-True (Enter-Cyclops $B) "$B is in the Cyclops"
        Assert-True (Enter-Cyclops $A) "$A is in the Cyclops"
        # Alice takes the helm and leaves it: she then stands behind the chair with the command room behind her
        Assert-True (Enter-Helm $A) "$A is piloting"
        Invoke-Bridge $A 'call find:CyclopsEngineChangeState CyclopsEngineChangeState.OnClick' | Out-Null
        Wait-Until { (Invoke-Bridge $A "get $script:cyclopsId SubControl.canAccel") -eq 'true' } -TimeoutSeconds 15 -IntervalSeconds 0.5 | Out-Null
        Assert-True (Exit-Helm $A) "$A left the helm"
        Start-Sleep -Seconds 2
    }

    Step 'Alice walks inside the parked Cyclops (CyclopsMotor)' {
        # Yaw is relative to the sub (the player's body turns with it). From where the helm lets her off, 0 is free floor; the second walk goes back the same way (180)
        $script:cycWalk = Measure-Walk $A 'cyclopsWalk' $script:cyclopsId 0
        $results['cyclopsParked'] = $script:cycWalk
        Assert-True ($script:cycWalk.fps -ge $MinFps) "frame rate while walking in the Cyclops ($($script:cycWalk.fps) fps)"
        Assert-True ($script:cycWalk.stallShare -le $MaxStallShare) "the view moves every frame while walking in the Cyclops (stalled share $($script:cycWalk.stallShare) <= $MaxStallShare; base $($script:baseWalk.stallShare))"
        Assert-Close $script:cycWalk.topSpeed $script:baseWalk.topSpeed ($MaxSpeedDiff * $script:baseWalk.topSpeed) 'walking speed, Cyclops vs base (m/s)'
        Assert-Close $script:cycWalk.t90Ms $script:baseWalk.t90Ms $MaxT90DiffMs 'time to 90 % speed, Cyclops vs base (ms)'
        Assert-Close $script:cycWalk.stopDist $script:baseWalk.stopDist $MaxStopDiff 'stop distance after letting go, Cyclops vs base (m)'
        Assert-Close $script:cycWalk.jumpApex $script:baseWalk.jumpApex ($MaxJumpDiff * $script:baseWalk.jumpApex) 'jump height, Cyclops vs base (m)'
    }

    Step 'Bob drives; Alice stands, then walks (the sub moved by Bob''s game, replicated in hers)' {
        Assert-True (Enter-Helm $B) "$B is piloting"
        Invoke-Bridge $B 'input move 0 0 1' | Out-Null
        Start-Sleep -Seconds 4
        $carried = Measure-Carried $A 'carriedByPartner'
        $results['standPartnerDrives'] = $carried
        Assert-CarriedSmoothly $carried "Alice standing while Bob drives"
        $walk = Measure-Walk $A 'walkPartnerDrives' $script:cyclopsId 180 1.0
        $results['walkPartnerDrives'] = $walk
        Assert-True ($walk.stallShare -le $MaxStallShare) "Alice's walk inside the moving sub moves every frame (stalled share $($walk.stallShare))"
        Invoke-Bridge $B 'input off' | Out-Null
        Assert-True (Exit-Helm $B) "$B left the helm"
    }

    Step 'Alice drives; her own view and Bob''s while he stands' {
        Assert-True (Enter-Helm $A) "$A is piloting"
        # Backwards: Bob drove forward, toward the rising ground S13 met about 100 m on
        Invoke-Bridge $A 'input move 0 0 -1' | Out-Null
        Start-Sleep -Seconds 4
        Start-Recording $B 'bobCarried' 'player' $script:cyclopsId
        $self = Measure-Carried $A 'pilotSelf'
        $bobTrack = Stop-Recording $B 'bobCarried' -SaveTo (Join-Path $OutDir 'bobCarried.json')
        $bobFrom = $bobTrack.Times[0] + 200
        $bob = [S13Analysis]::StillFrames($bobTrack, 'px', $bobFrom, $bobTrack.Times[-1])
        Write-Host "  bobCarried : $(Format-Result $bob)"
        $results['pilotSelf'] = $self
        $results['standOwnSubDriven'] = $bob
        Assert-CarriedSmoothly $self "Alice piloting"
        Assert-CarriedSmoothly $bob "Bob standing while Alice drives"
        Invoke-Bridge $A 'input off' | Out-Null
    }
}
catch {
    if ($script:ScenarioFailures.Count -eq 0) { Add-Failure $_.Exception.Message }
    Write-Host $_.ScriptStackTrace
}
finally {
    foreach ($player in $A, $B) { try { Invoke-Bridge $player 'input off' | Out-Null } catch { } }
    $results | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $OutDir 'summary.json')
    Write-Host "Summary: $(Join-Path $OutDir 'summary.json')"
}
Complete-Scenario -Name 'S13b CyclopsWalkSmooth' -Keep:$Keep
