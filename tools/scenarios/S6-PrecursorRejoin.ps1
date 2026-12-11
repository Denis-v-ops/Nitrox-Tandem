<#
.SYNOPSIS
    FIX_SPEC S6 (#2306, #2712): players in dry precursor rooms must walk, not swim: after a warp to a partner standing
    in one, after /back, after both relog there, and a Cyclops nearby must not flip the precursor water state.

.DESCRIPTION
    Dry precursor rooms only exist through Player.precursorOutOfWater, which trigger volumes set
    (PrecursorDoorMotorModeSetter, PrecursorMoonPoolTrigger) and OnPlayerPositionCheat clears.

    1. Alice enters the Primary Containment Facility from its moon pool and walks through the main door's
       DoorSetMotorModeCollider_Walk (the trigger's real OnTriggerEnter with her collider; a teleport skips triggers).
    2. Bob warps to her with the server's "warp Bob Alice": Bob must be out of water too.
    3. Bob uses /back (out of water again) and /warp Alice.
    4. Both relog (server save, games closed, same save started again): both still out of water, the server agrees.
    5. Both go into a Cyclops near the Quarantine Enforcement Platform. In Alice's game, the platform's moon pool trigger
       and a ForceWalk door trigger get OnTriggerEnter from Bob's body and from the Cyclops' docking bay collider (both
       children of the Cyclops there): Alice's state must not change, and once she leaves the Cyclops she must swim in
       the open water. Without the CyclopsTriggerFilter patches the docking bay flips Alice's precursorOutOfWater and
       gives her the moon pool's water plane (Bob's body doesn't: it resolves to its own entity root).

    7. FIX_SPEC S24 (-SkipTerminal leaves it out, -TerminalOnly runs only it): the Quarantine Enforcement Platform's beach entry door
       (Precursor_Gun_BeachEntry_DoorTerminalsRoot, key PrecursorGunDoor; its purple tablet terminals are child entities
       of the root) is opened by the story (StoryGoalManager.OnGoalComplete in Alice's game, synced as a story goal): both
       games' terminals must be slotted. Then both rejoin (save, restart): both terminals must still be slotted. Without
       PrecursorKeyTerminal_Start_Patch they offer an empty slot (seen in both games, 2026-12-11).

    Checked: precursorOutOfWater, IsUnderwater, motor mode (not Dive/Seaglide), server InPrecursor.
    Starts a fresh world (save s6-precursor) and two games (opens windows), unless -NoLaunch. Needs a Debug build.
#>
param([switch]$NoLaunch, [switch]$Keep, [string]$SaveName = 's6-precursor', [switch]$SkipCyclops,
    # Only the Cyclops part (steps 5-6).
    [switch]$CyclopsOnly,
    # The tablet terminal part (step 7) runs after the others; -TerminalOnly runs only it
    [switch]$SkipTerminal, [switch]$TerminalOnly)

. (Join-Path $PSScriptRoot 'ScenarioHelpers.ps1')
$A = 'Alice'
$B = 'Bob'
$inv = [Globalization.CultureInfo]::InvariantCulture
# Primary Containment Facility (game coordinates read through the bridge): above the water of its moon pool, and the
# dry corridor between the moon pool room and the main door (the Walk side of DoorSetMotorModeCollider_Walk).
$moonPoolAboveWater = '318.5 -1445 -443.9'
$dryCorridor = '226,-1451.6,-280'
$moonPoolTrigger = 'find:PrecursorMoonPoolTrigger'
$walkDoorTrigger = 'find:PrecursorDoorMotorModeSetter#DoorSetMotorModeCollider_Walk'
# On the beach in front of the Quarantine Enforcement Platform's entry door, between its two tablet terminals
$gunBeachDoor = '388 5 1109'

function Get-State {
    param([string]$Player)
    Invoke-BridgeJson $Player 'state'
}

function Get-ServerInPrecursor {
    param([string]$Player)
    $id = (Get-State $Player).playerId
    if ((Invoke-Bridge 'server' "query $id") -match 'InPrecursor: (\w+)') { $Matches[1] } else { '?' }
}

function Get-WaterState {
    param([string]$Player)
    $state = Get-State $Player
    [pscustomobject]@{
        Position = Format-Vector ([double[]]$state.position)
        OutOfWater = [bool]$state.precursorOutOfWater
        Underwater = [bool]$state.isUnderwater
        Motor = (Invoke-Bridge $Player 'get player Player.motorMode').Trim('"')
        Cinematic = (Invoke-Bridge $Player 'get player Player.cinematicModeActive') -eq 'true'
    }
}

<#
    Out of water in a dry precursor room: flag set, not underwater, walking/running (not diving), server agrees.
#>
function Assert-Walking {
    param([string]$Player, [string]$When)
    $ok = Wait-Until { $s = Get-WaterState $Player; if (-not $s.Cinematic -and $s.OutOfWater -and -not $s.Underwater -and $s.Motor -notin 'Dive', 'Seaglide') { $s } } -TimeoutSeconds 15 -IntervalSeconds 0.5
    $s = Get-WaterState $Player
    Assert-True ([bool]$ok) "$When : $Player walks in the dry precursor room (at $($s.Position): precursorOutOfWater $($s.OutOfWater), underwater $($s.Underwater), motor $($s.Motor))"
    $server = Wait-Until { if ((Get-ServerInPrecursor $Player) -eq 'True') { 'True' } } -TimeoutSeconds 5 -IntervalSeconds 0.5
    Assert-True ([bool]$server) "$When : the server has InPrecursor true for $Player"
}

function Test-Near {
    param([string]$Player, [string]$Other)
    (Get-Distance ([double[]](Get-State $Player).position) ([double[]](Get-State $Other).position)) -lt 3
}

function Wait-Loaded {
    param([string]$Player, [string]$Target)
    Wait-Until { Invoke-Bridge $Player "get $Target GameObject.name" } -TimeoutSeconds 60
}

<#
    Slotted state of the tablet terminal nearest to the position, read in the player's game after going there.
#>
function Get-TerminalSlotted {
    param([string]$Player, [string]$Position)
    Invoke-Bridge $Player "teleport $Position" | Out-Null
    $loaded = Wait-Until { Invoke-Bridge $Player 'get find:PrecursorKeyTerminal PrecursorKeyTerminal.slotted' -AllowError | Where-Object { $_ -in 'true', 'false' } } -TimeoutSeconds 60
    "$loaded"
}

if ($TerminalOnly) { $SkipCyclops = $true; $SkipTerminal = $false }

try {
    Start-ScenarioGames -Players $A, $B -SaveName $SaveName -NoLaunch:$NoLaunch
    if (-not $TerminalOnly) {

    if (-not $CyclopsOnly) {
    Step 'Alice walks into the Primary Containment Facility' {
        Invoke-Bridge $A "teleport $moonPoolAboveWater" | Out-Null
        Assert-True ([bool](Wait-Loaded $A $moonPoolTrigger)) 'the moon pool trigger is loaded'
        Start-Sleep -Seconds 2
        # SetPosition, not teleport: it keeps the moon pool's hold on her, like walking out of it would until the exit.
        Invoke-Bridge $A "call player Player.SetPosition $dryCorridor" | Out-Null
        # The main door is about 200 m from the moon pool and only loads near it.
        Assert-True ([bool](Wait-Loaded $A $walkDoorTrigger)) 'the main door trigger is loaded'
        # What walking would do: leave the moon pool volume, then pass the door's Walk volume.
        Invoke-Bridge $A "call $moonPoolTrigger PrecursorMoonPoolTrigger.OnTriggerExit player" | Out-Null
        Invoke-Bridge $A "call $walkDoorTrigger PrecursorDoorMotorModeSetter.OnTriggerEnter player" | Out-Null
        Assert-Walking $A 'after the door'
    }

    Step 'Bob warps to Alice (server warp)' {
        Invoke-Bridge 'server' "warp $B $A" | Out-Null
        $arrived = Wait-Until { (Test-Near $B $A) -and -not (Get-WaterState $B).Cinematic } -TimeoutSeconds 30
        Assert-True ([bool]$arrived) "$B arrived where $A stands"
        Assert-Walking $B 'after the warp'
    }

    Step 'Bob goes back (/back) and warps again (/warp Alice)' {
        Invoke-Bridge $B 'chat /back' | Out-Null
        $back = Wait-Until { -not (Test-Near $B $A) -and -not (Get-WaterState $B).OutOfWater } -TimeoutSeconds 30
        Assert-True ([bool]$back) "$B is back outside, precursorOutOfWater false"
        Assert-Equal 'False' (Get-ServerInPrecursor $B) "the server has InPrecursor false for $B after /back"
        Invoke-Bridge $B "chat /warp $A" | Out-Null
        Wait-Until { Test-Near $B $A } -TimeoutSeconds 30 | Out-Null
        Assert-Walking $B 'after /warp'
    }

    Step 'Both relog in the dry room' {
        Invoke-Bridge 'server' 'save' | Out-Null
        Start-Sleep -Seconds 3
        # -Stop waits until they are gone.
        & (Join-Path $script:RepoRoot 'tools\dual-client.ps1') -Stop | Out-Null
        Start-Sleep -Seconds 3
        Start-ScenarioGames -Players $A, $B -SaveName $SaveName -KeepSave
        foreach ($player in $A, $B) {
            Assert-Walking $player 'after relogging'
        }
        Start-Sleep -Seconds 5
        foreach ($player in $A, $B) {
            Assert-Walking $player '5 s after relogging'
        }
    }
    }

    }

    if (-not $SkipCyclops) {
        Step 'A Cyclops near the Quarantine Enforcement Platform, both inside' {
            # Open water next to the platform; its moon pool trigger and door triggers stay loaded from here.
            Invoke-Bridge $A 'teleport 430 -40 1160' | Out-Null
            Invoke-Bridge $B 'teleport 425 -40 1156' | Out-Null
            Invoke-Bridge $A 'look 0 0' | Out-Null
            Start-Sleep -Seconds 5
            $before = @((Invoke-BridgeJson $A 'find SubRoot 20') | ForEach-Object { $_.id })
            Invoke-Bridge $A 'console sub cyclops' | Out-Null
            $cyclops = Wait-Until { (Invoke-BridgeJson $A 'find SubRoot 20') | Where-Object { $_.name -like 'Cyclops*' -and $before -notcontains $_.id } | Select-Object -First 1 } -TimeoutSeconds 30
            Assert-True ([bool]$cyclops) 'the Cyclops spawned'
            $script:cyclopsId = $cyclops.id
            Wait-Until { (Invoke-BridgeJson $B 'find SubRoot 20') | Where-Object { $_.id -eq $cyclopsId } } -TimeoutSeconds 30 | Out-Null
            Start-Sleep -Seconds 3
            foreach ($player in $B, $A) {
                $hatch = (Invoke-BridgeJson $player 'find CinematicModeTrigger 40') | Where-Object { $_.name -eq 'EntranceHatch' -and $_.id -eq "(in $cyclopsId)" } | Select-Object -First 1
                $p = [double[]]$hatch.position
                Invoke-Bridge $player ('teleport ' + (($p[0], ($p[1] - 6.9), $p[2] | ForEach-Object { $_.ToString('0.###', $inv) }) -join ' ')) | Out-Null
                Start-Sleep -Milliseconds 500
                Invoke-Bridge $player 'use find:CinematicModeTrigger#EntranceHatch' | Out-Null
                $inside = Wait-Until { $s = Get-State $player; if ($s.currentSub.id -eq $cyclopsId) { $s } } -TimeoutSeconds 15
                Assert-True ([bool]$inside) "$player is in the Cyclops"
                Wait-Until { (Invoke-Bridge $player 'get player Player.cinematicModeActive') -eq 'false' } -TimeoutSeconds 20 | Out-Null
            }
            # Drive-by fix: the pawns that carry the players' movement in the VirtualCyclops are on the Player layer now
            # (they were on TransparentFX), and Alice's pawn still stands on the floor.
            $playerLayer = Invoke-Bridge $A 'call UnityEngine.LayerMask.NameToLayer Player'
            Assert-Equal $playerLayer (Invoke-Bridge $A 'get find:CyclopsPawnIdentifier GameObject.layer') "$A's Cyclops pawn is on the Player layer"
            $grounded = Wait-Until { (Invoke-Bridge $A 'get player CyclopsMotor.grounded') -eq 'true' } -TimeoutSeconds 10
            Assert-True ([bool]$grounded) "$A's Cyclops motor is grounded (the pawn stands on the virtual floor)"
            Assert-True ([bool](Wait-Loaded $A 'find:PrecursorMoonPoolTrigger')) "$A has the platform's moon pool trigger loaded"
            $script:forceWalkDoor = (Invoke-BridgeJson $A 'find PrecursorDoorMotorModeSetter 10') | Where-Object { $_.name -like 'DoorSetMotorModeCollider*' } | ForEach-Object {
                $name = $_.name
                $mode = (Invoke-Bridge $A "get find:PrecursorDoorMotorModeSetter#$name PrecursorDoorMotorModeSetter.setToMotorModeOnEnter").Trim('"')
                if ($mode -eq 'ForceWalk') { $name }
            } | Select-Object -First 1
            Write-Host "  ForceWalk door trigger: $forceWalkDoor"
        }

        Step "Colliders inside the Cyclops touch precursor triggers in Alice's game" {
            # Bob's body (a child of the Cyclops there) and the Cyclops' docking bay trigger (a Cyclops child collider
            # without its own PrefabIdentifier, so UWE.Utils.GetEntityRoot resolves it to the Cyclops, under which Nitrox
            # parents Alice).
            $bayId = ((Invoke-BridgeJson $A 'find VehicleDockingBay 5') | Where-Object { $_.id -match '^[0-9a-f-]{36}$' } | Select-Object -First 1).id
            $colliders = [ordered]@{ "$B's body" = (Get-State $B).playerId; 'the docking bay' = $bayId }
            foreach ($what in $colliders.Keys) {
                $id = $colliders[$what]
                $before = Get-WaterState $A
                Invoke-Bridge $A "call find:PrecursorMoonPoolTrigger PrecursorMoonPoolTrigger.OnTriggerEnter $id" | Out-Null
                Start-Sleep -Seconds 1
                Assert-Equal 'null' (Invoke-Bridge $A 'get player Player.waterPlaneOverride') "$what in the platform's moon pool trigger: $A didn't get its water plane"
                Assert-Equal $before.OutOfWater (Get-WaterState $A).OutOfWater "$what in the moon pool trigger: $A's precursorOutOfWater didn't change"
                # Undo whatever an unfiltered trigger did, so the next collider starts clean.
                Invoke-Bridge $A "call find:PrecursorMoonPoolTrigger PrecursorMoonPoolTrigger.OnTriggerExit $id" | Out-Null
                Invoke-Bridge $A 'set player Player.precursorOutOfWater false' | Out-Null
                if ($forceWalkDoor) {
                    Invoke-Bridge $A "call find:PrecursorDoorMotorModeSetter#$forceWalkDoor PrecursorDoorMotorModeSetter.OnTriggerEnter $id" | Out-Null
                    Start-Sleep -Milliseconds 500
                    Assert-Equal 'False' (Get-WaterState $A).OutOfWater "$what in a ForceWalk door trigger: $A's precursorOutOfWater stays false"
                    Invoke-Bridge $A 'set player Player.precursorOutOfWater false' | Out-Null
                }
            }
            $after = Get-WaterState $A
            Assert-True ($after.Motor -eq 'Walk' -and -not $after.Underwater) "$A still walks in the Cyclops (motor $($after.Motor), underwater $($after.Underwater))"
        }

        Step 'Alice leaves the Cyclops into open water' {
            Invoke-Bridge $A 'use find:CinematicModeTrigger#InternalDiveHatch' | Out-Null
            $out = Wait-Until { -not (Get-State $A).currentSub } -TimeoutSeconds 15
            Assert-True ([bool]$out) "$A left the Cyclops"
            $swimming = Wait-Until { $s = Get-WaterState $A; if (-not $s.Cinematic -and $s.Underwater -and -not $s.OutOfWater) { $s } } -TimeoutSeconds 10
            $s = Get-WaterState $A
            Assert-True ([bool]$swimming) "$A swims in the open water (precursorOutOfWater $($s.OutOfWater), underwater $($s.Underwater), motor $($s.Motor))"
        }
    }

    if (-not $SkipTerminal) {
        Step 'The gun''s beach door opens by the story: both terminals slotted' {
            foreach ($player in $A, $B) { Invoke-Bridge $player "teleport $gunBeachDoor" | Out-Null }
            $found = Wait-Until { @(Invoke-BridgeJson $A 'find PrecursorKeyTerminal 20') | Where-Object { $_.position[1] -gt 0 } | Select-Object -First 1 } -TimeoutSeconds 90
            Assert-True ([bool]$found) 'a tablet terminal of the beach door is loaded'
            $pos = [double[]]$found.position
            $script:terminalSpot = '{0} {1} {2}' -f $pos[0].ToString('0.0', $inv), ($pos[1] + 1).ToString('0.0', $inv), $pos[2].ToString('0.0', $inv)
            Invoke-Bridge $A "teleport $terminalSpot" | Out-Null
            Start-Sleep -Seconds 2
            $key = (Invoke-Bridge $A 'get find:PrecursorGlobalKeyActivator PrecursorGlobalKeyActivator.doorActivationKey').Trim('"')
            $keyType = (Invoke-Bridge $A 'get find:PrecursorKeyTerminal PrecursorKeyTerminal.acceptKeyType').Trim('"')
            Write-Host "  terminal $($found.name) at $terminalSpot accepts $keyType; door key $key"
            foreach ($player in $A, $B) {
                Assert-Equal 'false' (Get-TerminalSlotted $player $terminalSpot) "the terminal offers its slot in $player's game before the door opens"
            }
            Invoke-Bridge $A "call Story.StoryGoalManager.main.OnGoalComplete $key" | Out-Null
            foreach ($player in $A, $B) {
                $slotted = Wait-Until { (Get-TerminalSlotted $player $terminalSpot) -eq 'true' } -TimeoutSeconds 20
                Assert-True ([bool]$slotted) "the story opened the door: the terminal is slotted in $player's game"
            }
        }

        Step 'Both rejoin: is the terminal of the opened door still slotted?' {
            Invoke-Bridge 'server' 'save' | Out-Null
            Start-Sleep -Seconds 3
            & (Join-Path $script:RepoRoot 'tools\dual-client.ps1') -Stop | Out-Null
            Start-Sleep -Seconds 3
            Start-ScenarioGames -Players $A, $B -SaveName $SaveName -KeepSave
            foreach ($player in $A, $B) {
                $slotted = Get-TerminalSlotted $player $terminalSpot
                Assert-Equal 'true' $slotted "after the rejoin the terminal of the opened door is slotted in $player's game (no empty slot)"
            }
        }
    }
}
catch {
    if ($script:ScenarioFailures.Count -eq 0) { Add-Failure $_.Exception.Message }
}
Complete-Scenario -Name 'S6 PrecursorRejoin' -Keep:$Keep
