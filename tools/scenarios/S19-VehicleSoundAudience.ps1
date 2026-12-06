<#
.SYNOPSIS
    FIX_SPEC S19: vehicle and sub sounds reach the players they're for. Voice lines and cockpit or interface (2D) sounds
    are for the people in the vehicle; 3D sounds a bystander would hear nearby stay positional. Alice does each vehicle
    action while Bob is about 550 m away; every sound Bob's game starts that he could hear (a 2D event, or a 3D one
    within its maximum distance: bridge `sounds` reports is3D, maxDistance, audible) and every subtitle line it adds is
    listed per action next to what Alice's game started.

.DESCRIPTION
    Actions, all by Alice near a Cyclops on the Grassy Plateaus while Bob floats near the wreck about 550 m away (and 710 m
    from the moonpool):
      Seamoth: get in, sonar module, perimeter defense (charge and release), torpedo module select, dock in the Cyclops,
      undock, get out, power runs out. Prawn: get in, jump, dock in the Cyclops, undock, get out. Cyclops: board alone,
      take the helm, engine on, silent running, shield, sonar, decoy, engine off, leave. Moonpool: the Seamoth docks,
      undocks; the Prawn docks, undocks.
    -BobNear: during the Cyclops group Bob floats 15 m beside the hull instead (3D sounds may reach him there; a 2D sound
    or a subtitle may not).
    Then Bob boards the Cyclops and Alice docks again: Bob, aboard, hears the docking.
    Every action is checked: Bob's game, 550 m away, starts nothing he can hear (Alice's own game still plays the
    docking, Bob's does while he is aboard). -ReportOnly only reports.

    Negative control (coop + S18, before S19's fix): the Seamoth docking in the Cyclops plays event:/sub/seamoth/dock
    (2D) in Bob's game 560 m away.

    Starts a fresh world and two games (windowless with $env:NITROX_WINDOWLESS = 1), unless -NoLaunch. Debug build.
#>
param([switch]$NoLaunch, [switch]$Keep, [switch]$ReportOnly,
    # Open water over the Grassy Plateaus (T4, S13, M1)
    [double[]]$CyclopsArea = @(263, -45, 64),
    # Bob, uninvolved: above the wreck at (-33, -25, -398), 550 m from $CyclopsArea and 710 m from the moonpool
    [double[]]$Away = @(-33, -12, -398),
    [int]$SettleSeconds = 6,
    # Only these groups (Seamoth, Prawn, Cyclops, Moonpool); all when empty
    [string[]]$Only = @(),
    # Bridge 'sounds trace': the stack of the code that starts sounds whose path contains this, shown for what Bob hears
    [string]$Trace,
    # Cyclops group: Bob floats 15 m beside the hull instead of far away (then only 2D sounds and subtitles count as wrong)
    [switch]$BobNear)
$Assert = -not $ReportOnly

. (Join-Path $PSScriptRoot 'ScenarioHelpers.ps1')
. (Join-Path $PSScriptRoot 'BaseEquipmentHelpers.ps1')
$A = 'Alice'
$B = 'Bob'
$inv = [Globalization.CultureInfo]::InvariantCulture

function Format-Position { param([double[]]$P) ($P | ForEach-Object { $_.ToString('0.###', $inv) }) -join ' ' }
function Format-Vector3Arg { param([double[]]$P) ($P | ForEach-Object { $_.ToString('0.###', $inv) }) -join ',' }
function Get-State { param([string]$Player) Invoke-BridgeJson $Player 'state' }
function Get-Value { param([string]$Player, [string]$Path) (Invoke-Bridge $Player "get $Path" -AllowError).Trim('"') }

function Get-LockOwner {
    param([string]$Id)
    if ((Invoke-Bridge 'server' "query $Id" -AllowError) -match 'Owner: (\w+)') { $Matches[1] } else { '<none>' }
}

function Wait-NoCinematic {
    param([string]$Player)
    Wait-Until { [int](Invoke-Bridge $Player 'get PlayerCinematicController.cinematicModeCount') -eq 0 -and (Invoke-Bridge $Player 'get player Player.cinematicModeActive') -eq 'false' } -TimeoutSeconds 20 -IntervalSeconds 0.3
}

$script:results = New-Object System.Collections.ArrayList
$script:nearMode = $false
$script:vehicleIds = @()

<#
    A sound or subtitle a game started that concerns the vehicles: from one of them, or a sub/interface event, or a
    subtitle line added by key (voice notifications); the player's own body, the world (creatures, environment) and the
    PDA's story lines aside.
#>
function Test-VehicleSound {
    param($Entry)
    if ($Entry.localPlayer) { return $false }
    # PDA story lines (Goal_*) are story progress, not the vehicles' (COOP_FEATURES_SPEC D5)
    if ($Entry.source -eq 'Subtitles.Add') { return $Entry.path -notlike 'Goal_*' }
    if ($Entry.ownerId -and $script:vehicleIds -contains $Entry.ownerId) { return $true }
    $Entry.path -match '^event:/(sub|sub_module|interface)/'
}

<#
    Runs one action and records what each game started within $SettleSeconds after it.
#>
function Measure-Action {
    param([string]$Name, [scriptblock]$Action, [int]$Settle = $SettleSeconds,
        # With -Assert: a sound Alice's game must play; a sound Bob's game must play (he's aboard, so nothing else is checked for him)
        [string]$AliceHears, [string]$BobHears, [switch]$BobAboard)
    Write-Host ''
    Write-Host "-- $Name" -ForegroundColor Cyan
    foreach ($player in $A, $B) { Invoke-Bridge $player 'sounds clear' | Out-Null }
    $ok = $true
    try { & $Action }
    catch { $ok = $false; Write-Host "  action failed: $($_.Exception.Message)" -ForegroundColor Yellow }
    Start-Sleep -Seconds $Settle
    $alice = @(Invoke-BridgeJson $A 'sounds 600') | Where-Object { Test-VehicleSound $_ }
    $bob = @(Invoke-BridgeJson $B 'sounds 600') | Where-Object { Test-VehicleSound $_ }
    $heard = @($bob | Where-Object { $_.source -eq 'Subtitles.Add' -or $_.audible -eq $true })
    $aliceSummary = ($alice | Group-Object path | ForEach-Object { "$($_.Name) x$($_.Count)" }) -join ', '
    Write-Host "  Alice: $aliceSummary"
    foreach ($entry in $bob) {
        $mark = if ($heard -contains $entry) { 'HEARD' } else { 'quiet' }
        Write-Host ("  Bob {0}: {1} [{2}] 3D={3} max={4} at {5} m" -f $mark, $entry.path, $entry.source, $entry.is3D, $entry.maxDistance, $entry.distance)
        if ($entry.stack -and $mark -eq 'HEARD') {
            ($entry.stack -split "`n" | Select-Object -First 14) | ForEach-Object { Write-Host "      $($_.Trim())" }
        }
    }
    $row = [pscustomobject]@{ Action = $Name; Done = $ok; Alice = $aliceSummary; BobHeard = (($heard | ForEach-Object { "$($_.path) [$($_.source)]" } | Sort-Object -Unique) -join ', '); BobStarted = $bob.Count }
    [void]$script:results.Add($row)
    if ($Assert) {
        Assert-True ($ok) "$Name : the action ran"
        if ($BobHears) {
            Assert-True (@($bob | Where-Object { $_.path -eq $BobHears }).Count -ge 1) "$Name : Bob's game, aboard, plays $BobHears"
        }
        elseif (-not $BobAboard) {
            if ($script:nearMode) {
                # A 2D event Nitrox relays (FMODEmitterController) reaches only players within its whitelist radius, at a
                # volume scaled by distance (FMODEventInstanceProcessor): positional by design, e.g. the hatch at 20 m
                $wrong = ((@($heard | Where-Object { $_.source -eq 'Subtitles.Add' -or ($_.is3D -eq $false -and $_.source -notlike 'FMODEmitterController.*') }) | ForEach-Object { "$($_.path) [$($_.source)]" } | Sort-Object -Unique) -join ', ')
                Assert-Equal '' $wrong "$Name : no 2D sound or subtitle in Bob's game, just outside"
            }
            else {
                Assert-Equal '' $row.BobHeard "$Name : nothing audible in Bob's game, 550 m away"
            }
        }
        if ($AliceHears) {
            Assert-True (@($alice | Where-Object { $_.path -eq $AliceHears }).Count -ge 1) "$Name : Alice's game plays $AliceHears"
        }
    }
}

function Enter-Vehicle {
    param([string]$Player, [string]$Id)
    $p = [double[]](Invoke-BridgeJson $Player "entity $Id").position
    Invoke-Bridge $Player "teleport $(Format-Position @($p[0], ($p[1] + 2), $p[2]))" | Out-Null
    Start-Sleep -Milliseconds 500
    Invoke-Bridge $Player "use $Id Vehicle" | Out-Null
    if (-not (Wait-Until { if ((Get-State $Player).vehicle.id -eq $Id) { 'yes' } } -TimeoutSeconds 10 -IntervalSeconds 0.3)) { throw "$Player couldn't get in $Id" }
}

function Exit-Vehicle {
    param([string]$Player)
    Invoke-Bridge $Player 'call player Player.ExitLockedMode false true' -AllowError | Out-Null
    if (-not (Wait-Until { if (-not (Get-State $Player).vehicle) { 'yes' } } -TimeoutSeconds 10 -IntervalSeconds 0.3)) { throw "$Player is still in the vehicle" }
}

function New-Vehicle {
    param([string]$Player, [string]$Type, [string]$Component)
    $before = @(@(Invoke-BridgeJson $Player "find $Component 50") | ForEach-Object { $_.id })
    Invoke-Bridge $Player "console spawn $Type 1 6" | Out-Null
    $vehicle = Wait-Until { @(Invoke-BridgeJson $Player "find $Component 50") | Where-Object { $_.id -match '^[0-9a-f-]{36}$' -and $before -notcontains $_.id } | Select-Object -First 1 } -TimeoutSeconds 20
    if (-not $vehicle) { throw "no $Type spawned" }
    $script:vehicleIds += $vehicle.id
    $vehicle.id
}

function Install-Module {
    param([string]$Player, [string]$Item, [string]$Owner, [string]$Slot)
    $before = @(Get-InventoryItem $Player | ForEach-Object { $_.id })
    Invoke-Bridge $Player "console item $Item" | Out-Null
    $new = Wait-Until { Get-InventoryItem $Player | Where-Object { $before -notcontains $_.id } | Select-Object -First 1 } -TimeoutSeconds 10
    if (-not $new) { throw "$Player didn't get $Item" }
    $result = Invoke-Bridge $Player "call Inventory.AddOrSwap $($new.id) $Owner $Slot" -AllowError
    Write-Host "  $Item into $Slot : $result"
}

# ---- Cyclops ----

function Get-HatchPosition {
    param([string]$Player, [string]$Name)
    $hatch = @(Invoke-BridgeJson $Player 'find CinematicModeTrigger 60') | Where-Object { $_.name -eq $Name -and $_.id -eq "(in $script:cyclopsId)" } | Select-Object -First 1
    if (-not $hatch) { throw "$Player doesn't see the Cyclops' $Name" }
    [double[]]$hatch.position
}

function Enter-Cyclops {
    param([string]$Player)
    $hatch = Get-HatchPosition $Player 'EntranceHatch'
    Invoke-Bridge $Player ('teleport ' + (Format-Position @($hatch[0], ($hatch[1] - 6.9), $hatch[2]))) | Out-Null
    Start-Sleep -Milliseconds 500
    Invoke-Bridge $Player 'use find:CinematicModeTrigger#EntranceHatch' | Out-Null
    $inside = Wait-Until { if ((Get-State $Player).currentSub.id -eq $script:cyclopsId) { 'yes' } } -TimeoutSeconds 15 -IntervalSeconds 0.3
    Wait-NoCinematic $Player | Out-Null
    if (-not $inside) { throw "$Player didn't get into the Cyclops" }
}

function Exit-Cyclops {
    param([string]$Player)
    Invoke-Bridge $Player 'use find:CinematicModeTrigger#InternalDiveHatch' | Out-Null
    $outside = Wait-Until { if (-not (Get-State $Player).currentSub) { 'yes' } } -TimeoutSeconds 15 -IntervalSeconds 0.3
    Wait-NoCinematic $Player | Out-Null
    if (-not $outside) { throw "$Player didn't get out of the Cyclops" }
}


function Get-DockingBay {
    param([double]$Within = 80)
    $bay = @(Invoke-BridgeJson $A 'find VehicleDockingBay 5') | Where-Object { $_.id -match '^[0-9a-f-]{36}$' -and $_.distance -lt $Within } | Select-Object -First 1
    if (-not $bay) { throw 'no docking bay near Alice' }
    $bay
}

$script:openedHash = -1386862757    # Animator.StringToHash("opened")
function Get-BayAnimator {
    @(Invoke-BridgeJson $A "animator $script:cyclopsId all") | Where-Object { $_.object -eq 'cyclops_launch_bay_launch_cin' } | Select-Object -First 1
}

<#
    Alice pilots the vehicle into the Cyclops' bay (S6): from below, wait for the doors, then into the trigger.
#>
function Invoke-CyclopsDock {
    param([string]$VehicleId)
    $bay = Get-DockingBay
    Invoke-Bridge (Get-LockOwner $script:cyclopsId) "set $script:cyclopsId Rigidbody.velocity 0,0,0" -AllowError | Out-Null
    for ($try = 1; $try -le 3; $try++) {
        $p = [double[]](Get-DockingBay).position
        Invoke-Bridge $A ("set $VehicleId Transform.position " + (Format-Vector3Arg @($p[0], ($p[1] - 25), $p[2]))) | Out-Null
        Start-Sleep -Seconds 2
        $p = [double[]](Get-DockingBay).position
        Invoke-Bridge $A ("set $VehicleId Transform.position " + (Format-Vector3Arg @($p[0], ($p[1] - 8), $p[2]))) | Out-Null
        Wait-Until { (Invoke-Bridge $A "get $($bay.id) VehicleDockingBay.nearbyVehicle") -ne 'null' } -TimeoutSeconds 8 | Out-Null
        Wait-Until { (Get-BayAnimator).layers[0].stateHash -eq $script:openedHash } -TimeoutSeconds 8 -IntervalSeconds 0.5 | Out-Null
        Start-Sleep -Seconds 1
        $p = [double[]](Get-DockingBay).position
        Invoke-Bridge $A ("set $VehicleId Transform.position " + (Format-Vector3Arg @($p[0], ($p[1] - 0.4), $p[2]))) | Out-Null
        if (Wait-Until { $s = Get-State $A; if ($s.currentSub.id -eq $script:cyclopsId -and -not $s.vehicle) { 'yes' } } -TimeoutSeconds 15 -IntervalSeconds 0.5) {
            Wait-NoCinematic $A | Out-Null
            return
        }
        Write-Host "  docking try $try didn't dock"
    }
    throw 'the vehicle did not dock in the Cyclops'
}

<#
    Sounds that animation events start (AnimationSound.OnAnimationSound) on the objects of $RootId. Windowless games fire no
    animation events, so these never show up in `sounds` there: listed with whether each event is 3D.
#>
function Show-AnimationSounds {
    param([string]$RootId, [string]$Label)
    foreach ($component in @(Invoke-BridgeJson $A "call $RootId GameObject.GetComponentsInChildren AnimationSound true")) {
        for ($i = 0; $i -lt 12; $i++) {
            $path = (Invoke-Bridge $A "get find:AnimationSound#$($component.name) AnimationSound.sounds[$i].path" -AllowError).Trim('"')
            if (-not $path -or $path -match 'Exception|out of range|null') { break }
            $d = Invoke-BridgeJson $A "sounds describe $path"
            Write-Host ("  {0} animation sound on {1}[{2}]: {3} 3D={4} max={5}" -f $Label, $component.name, $i, $path, $d.is3D, $d.maxDistance)
        }
    }
}

function Invoke-Undock {
    Invoke-Bridge $A 'use find:DockedVehicleHandTarget' | Out-Null
    if (-not (Wait-Until { $s = Get-State $A; if (-not $s.currentSub -and $s.vehicle) { 'yes' } } -TimeoutSeconds 30 -IntervalSeconds 0.5)) { throw "undocking didn't put Alice in the vehicle outside" }
}

try {
    Start-ScenarioGames -Players $A, $B -NoLaunch:$NoLaunch
    Invoke-Bridge $B "teleport $(Format-Position $Away)" | Out-Null
    foreach ($player in $A, $B) {
        if ((Invoke-Bridge $player 'call GameModeUtils.RequiresPower') -eq 'true') { Invoke-Bridge $player 'console noenergy' | Out-Null }
        Invoke-Bridge $player "sounds trace $(if ($Trace) { $Trace } else { 'off' })" | Out-Null
    }

    Step 'Alice spawns a Cyclops; Bob is far away' {
        Invoke-Bridge $A "teleport $(Format-Position $CyclopsArea)" | Out-Null
        Invoke-Bridge $A 'look 0 0' | Out-Null
        Start-Sleep -Seconds 3
        $before = @(@(Invoke-BridgeJson $A 'find SubRoot') | ForEach-Object { $_.id })
        Invoke-Bridge $A 'console sub cyclops' | Out-Null
        $sub = Wait-Until { @(Invoke-BridgeJson $A 'find SubRoot') | Where-Object { $_.name -like 'Cyclops*' -and $_.id -match '^[0-9a-f-]{36}$' -and $before -notcontains $_.id } | Select-Object -First 1 } -TimeoutSeconds 60
        if (-not $sub) { throw 'no Cyclops spawned' }
        $script:cyclopsId = $sub.id
        $script:vehicleIds += $sub.id
        Assert-True ([bool](Wait-Until { Invoke-BridgeJson $B "entity $cyclopsId" } -TimeoutSeconds 60)) "Bob's game has the Cyclops"
        $d = (@(Invoke-BridgeJson $B 'find SubRoot') | Where-Object { $_.id -eq $cyclopsId }).distance
        Write-Host "  Cyclops $cyclopsId, $d m from Bob"
        Start-Sleep -Seconds 3
    }

    if (-not $Only -or $Only -contains 'Seamoth') { Step 'Seamoth' {
        $hatch = Get-HatchPosition $A 'EntranceHatch'
        Invoke-Bridge $A ('teleport ' + (Format-Position @(($hatch[0] + 25), ($hatch[1] - 8), $hatch[2]))) | Out-Null
        Start-Sleep -Seconds 1
        $script:seamothId = New-Vehicle $A 'seamoth' 'SeaMoth'
        Install-Module $A 'seamothsonarmodule' $seamothId 'SeamothModule1'
        Install-Module $A 'seamothtorpedomodule' $seamothId 'SeamothModule2'
        Install-Module $A 'seamothelectricaldefense' $seamothId 'SeamothModule3'
        Show-AnimationSounds $seamothId 'Seamoth'
        Start-Sleep -Seconds 2
        Measure-Action 'Seamoth: get in' { Enter-Vehicle $A $seamothId }
        Measure-Action 'Seamoth: sonar' { Invoke-Bridge $A "call $seamothId SeaMoth.OnUpgradeModuleUse SeamothSonarModule 0" | Out-Null }
        Measure-Action 'Seamoth: torpedo select' { Invoke-Bridge $A "call $seamothId Vehicle.SlotKeyDown 1" | Out-Null; Start-Sleep -Seconds 1; Invoke-Bridge $A "call $seamothId Vehicle.SlotKeyDown 1" | Out-Null }
        Measure-Action 'Seamoth: perimeter defense' {
            Invoke-Bridge $A "call $seamothId Vehicle.SlotKeyDown 2" | Out-Null
            for ($i = 0; $i -lt 10; $i++) { Invoke-Bridge $A "call $seamothId Vehicle.SlotLeftHeld" | Out-Null; Start-Sleep -Milliseconds 100 }
            Invoke-Bridge $A "call $seamothId Vehicle.SlotLeftUp" | Out-Null
        }
        Measure-Action 'Seamoth: docks in the Cyclops' { Invoke-CyclopsDock $seamothId } -Settle 8 -AliceHears 'event:/sub/seamoth/dock'
        Measure-Action 'Seamoth: undocks from the Cyclops' { Invoke-Undock } -Settle 8
        $hatch = Get-HatchPosition $A 'EntranceHatch'
        Invoke-Bridge $B ('teleport ' + (Format-Position @(($hatch[0] + 3), ($hatch[1] - 8), $hatch[2]))) | Out-Null
        Start-Sleep -Seconds 3
        Enter-Cyclops $B
        Measure-Action 'Seamoth: docks while Bob is aboard' { Invoke-CyclopsDock $seamothId } -Settle 8 -AliceHears 'event:/sub/seamoth/dock' -BobHears 'event:/sub/seamoth/dock'
        Measure-Action 'Seamoth: undocks while Bob is aboard' { Invoke-Undock } -Settle 8 -BobAboard
        Invoke-Bridge $B "teleport $(Format-Position $Away)" | Out-Null
        Measure-Action 'Seamoth: get out' { Exit-Vehicle $A }
        Measure-Action 'Seamoth: power runs out' {
            foreach ($player in $A, $B) { if ((Invoke-Bridge $player 'call GameModeUtils.RequiresPower') -eq 'false') { Invoke-Bridge $player 'console noenergy' | Out-Null } }
            Invoke-Bridge (Get-LockOwner $seamothId) "call $seamothId EnergyInterface.ConsumeEnergy 100000" | Out-Null
        }
        foreach ($player in $A, $B) { if ((Invoke-Bridge $player 'call GameModeUtils.RequiresPower') -eq 'true') { Invoke-Bridge $player 'console noenergy' | Out-Null } }
    } }

    if (-not $Only -or $Only -contains 'Prawn') { Step 'Prawn' {
        $hatch = Get-HatchPosition $A 'EntranceHatch'
        Invoke-Bridge $A ('teleport ' + (Format-Position @(($hatch[0] + 25), ($hatch[1] - 8), ($hatch[2] + 15)))) | Out-Null
        Start-Sleep -Seconds 1
        $script:prawnId = New-Vehicle $A 'exosuit' 'Exosuit'
        Show-AnimationSounds $prawnId 'Prawn'
        Start-Sleep -Seconds 4
        Measure-Action 'Prawn: get in' { Enter-Vehicle $A $prawnId }
        Wait-Until { (Get-Value $A "$prawnId Exosuit.onGround") -eq 'true' } -TimeoutSeconds 20 | Out-Null
        Measure-Action 'Prawn: jump' { Invoke-Bridge $A "call $prawnId Exosuit.ApplyJumpForce" | Out-Null }
        Measure-Action 'Prawn: docks in the Cyclops' { Invoke-CyclopsDock $prawnId } -Settle 8
        Measure-Action 'Prawn: undocks from the Cyclops' { Invoke-Undock } -Settle 8
        Measure-Action 'Prawn: get out' { Exit-Vehicle $A }
    } }

    if (-not $Only -or $Only -contains 'Cyclops') { Step 'Cyclops' {
        if ($BobNear) {
            $hatch = Get-HatchPosition $A 'EntranceHatch'
            Invoke-Bridge $B ('teleport ' + (Format-Position @($hatch[0], ($hatch[1] + 4), ($hatch[2] + 15)))) | Out-Null
            $script:nearMode = $true
            Start-Sleep -Seconds 3
            $d = (@(Invoke-BridgeJson $B 'find SubRoot') | Where-Object { $_.id -eq $cyclopsId }).distance
            Write-Host "  Bob is $d m from the Cyclops' origin, outside (currentSub: $((Get-State $B).currentSub.id))"
        }
        Measure-Action 'Cyclops: Alice boards alone' { Enter-Cyclops $A }
        Show-AnimationSounds $cyclopsId 'Cyclops'
        Install-Module $A 'cyclopsshieldmodule' 'find:UpgradeConsole' 'Module1'
        Install-Module $A 'cyclopssonarmodule' 'find:UpgradeConsole' 'Module2'
        Install-Module $A 'cyclopsdecoy' 'find:CyclopsDecoyLoadingTube' 'DecoySlot1'
        Start-Sleep -Seconds 3
        Measure-Action 'Cyclops: take the helm' {
            Invoke-Bridge $A 'use find:PilotingChair' | Out-Null
            Wait-Until { (Get-Value $A 'player Player.mode') -eq 'Piloting' } -TimeoutSeconds 15 | Out-Null
        }
        Measure-Action 'Cyclops: engine on' { Invoke-Bridge $A 'call find:CyclopsEngineChangeState CyclopsEngineChangeState.OnClick' | Out-Null } -Settle 8
        Measure-Action 'Cyclops: silent running on' { Invoke-Bridge $A 'call find:CyclopsSilentRunningAbilityButton CyclopsSilentRunningAbilityButton.OnClick' | Out-Null }
        Measure-Action 'Cyclops: silent running off' { Invoke-Bridge $A 'call find:CyclopsSilentRunningAbilityButton CyclopsSilentRunningAbilityButton.OnClick' | Out-Null }
        Measure-Action 'Cyclops: shield on' { Invoke-Bridge $A 'call find:CyclopsShieldButton CyclopsShieldButton.OnClick' | Out-Null }
        $shieldInBob = Get-Value $B "$cyclopsId CyclopsShieldButton.active"
        Write-Host "  shield on in Bob's game: $shieldInBob"
        if ($Assert) { Assert-Equal 'true' $shieldInBob "Bob's game turned the shield on too (the state reached it)" }
        Measure-Action 'Cyclops: shield off' { Invoke-Bridge $A 'call find:CyclopsShieldButton CyclopsShieldButton.OnClick' | Out-Null }
        Measure-Action 'Cyclops: sonar on' { Invoke-Bridge $A 'call find:CyclopsSonarButton CyclopsSonarButton.OnClick' | Out-Null }
        Measure-Action 'Cyclops: sonar off' { Invoke-Bridge $A 'call find:CyclopsSonarButton CyclopsSonarButton.OnClick' | Out-Null }
        Measure-Action 'Cyclops: decoy' { Invoke-Bridge $A 'call find:CyclopsDecoyLaunchButton CyclopsDecoyLaunchButton.OnClick' | Out-Null }
        Measure-Action 'Cyclops: engine off' { Invoke-Bridge $A 'call find:CyclopsEngineChangeState CyclopsEngineChangeState.OnClick' | Out-Null } -Settle 8
        Measure-Action 'Cyclops: leave the helm' { Invoke-Bridge $A 'call player Player.TryEject' | Out-Null; Wait-NoCinematic $A | Out-Null }
        Measure-Action 'Cyclops: Alice leaves' { Exit-Cyclops $A }
        $script:nearMode = $false
        Invoke-Bridge $B "teleport $(Format-Position $Away)" | Out-Null
    } }

    if (-not $Only -or $Only -contains 'Moonpool') { Step 'Moonpool' {
        $s = $script:MoonpoolStand
        Enable-BuildCheats $A
        New-Construction -Player $A -TechType BaseMoonpool -StandAt $s -Yaw 0 -Pitch -30 -ConstructableType ConstructableBase | Out-Null
        $dock = Wait-Until { @(Invoke-BridgeJson $A 'find VehicleDockingBay') | Where-Object { $_.distance -lt 40 -and $_.id } | Select-Object -First 1 } -TimeoutSeconds 20
        if (-not $dock) { throw 'no moonpool docking bay' }
        $script:moonpoolDockId = $dock.id
        Show-AnimationSounds (Invoke-BridgeJson $A "entity $($dock.id)").parentId 'Moonpool'
        $p = [double[]]$dock.position
        Invoke-Bridge $A ('teleport ' + (Format-Position @(($p[0] + 15), ($p[1] - 6), $p[2]))) | Out-Null
        Start-Sleep -Seconds 1
        $script:moonSeamothId = New-Vehicle $A 'seamoth' 'SeaMoth'
        Start-Sleep -Seconds 2
        Enter-Vehicle $A $moonSeamothId
        Measure-Action 'Moonpool: Seamoth docks' {
            Invoke-Bridge $A ('set {0} Transform.position {1}' -f $moonSeamothId, (Format-Vector3Arg @($p[0], ($p[1] + 3), $p[2]))) | Out-Null
            Start-Sleep -Seconds 1
            Invoke-Bridge $A "call $moonpoolDockId VehicleDockingBay.OnTriggerEnter $moonSeamothId" | Out-Null
            if (-not (Wait-Until { if ((Invoke-Bridge $A "get $moonSeamothId Vehicle.docked" -AllowError) -eq 'true') { 'yes' } } -TimeoutSeconds 20)) { throw "the Seamoth didn't dock in the moonpool" }
            Wait-NoCinematic $A | Out-Null
        } -Settle 8
        Measure-Action 'Moonpool: Seamoth undocks' { Invoke-Undock } -Settle 8
        Exit-Vehicle $A
        Invoke-Bridge $A ('teleport ' + (Format-Position @(($p[0] + 15), ($p[1] - 6), ($p[2] + 8)))) | Out-Null
        Start-Sleep -Seconds 1
        $script:moonPrawnId = New-Vehicle $A 'exosuit' 'Exosuit'
        Start-Sleep -Seconds 2
        Enter-Vehicle $A $moonPrawnId
        Measure-Action 'Moonpool: Prawn docks' {
            Invoke-Bridge $A ('set {0} Transform.position {1}' -f $moonPrawnId, (Format-Vector3Arg @($p[0], ($p[1] + 3), $p[2]))) | Out-Null
            Start-Sleep -Seconds 1
            Invoke-Bridge $A "call $moonpoolDockId VehicleDockingBay.OnTriggerEnter $moonPrawnId" | Out-Null
            if (-not (Wait-Until { if ((Invoke-Bridge $A "get $moonPrawnId Vehicle.docked" -AllowError) -eq 'true') { 'yes' } } -TimeoutSeconds 20)) { throw "the Prawn didn't dock in the moonpool" }
            Wait-NoCinematic $A | Out-Null
        } -Settle 8
        Measure-Action 'Moonpool: Prawn undocks' { Invoke-Undock } -Settle 8
    } }
}
catch {
    Add-Failure "scenario stopped: $($_.Exception.Message)"
}

Write-Host ''
Write-Host 'Per action: what Bob (550 m away) could hear' -ForegroundColor Cyan
$script:results | Format-Table -AutoSize -Wrap | Out-String -Width 250 | Write-Host
Complete-Scenario -Name 'S19 VehicleSoundAudience' -Keep:$Keep
