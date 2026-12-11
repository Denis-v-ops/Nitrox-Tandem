<#
.SYNOPSIS
    FIX_SPEC S20: bulkhead doors built into a base each have their own entity, so both players see every door's state,
    the base keeps its flood level, and all of it survives a restart (two doors, a rejoin of both, a flooded base).

.DESCRIPTION
    Alice builds four corridors, two pairs of two (BaseHelpers.ps1 New-ScenarioBase, then the builder from inside the
    base), and a bulkhead between each pair (BaseAddBulkheadGhost places on the face the camera looks at from the cell it
    is in). The spots are measured for this build spot: corridors run north-south (Builder.lastRotation 0), the ground
    north of the base is too high, and BaseAddCorridorGhost places 8 m in front of the camera.
    Doors are used the way a player does (bridge "use": BulkheadDoor.OnHandClick, its cinematic, then SetState):
      1. Alice opens door 1 (its first toggle registers its entity), Bob opens door 2.
      2. Bob closes door 1: the door has an id now, so its cinematic asks for an exclusive lock (CinematicLocks.UsesLock).
         Alice opens it again afterwards (the lock was given back), then closes door 2.
      3. The base's lock holder crushes the hull until it leaks and the base floods; the server keeps the flood levels on
         the base and the door states on the doors.
      4. Restart (save, close, start from the save; both players rejoin): door 1 open, door 2 closed in both games, the
         flood level where it was.
      5. After the restart (the doors' entities came with the join, BulkheadDoorManager.LoadDoors): both games' doors have
         the server's ids, Bob opens door 2 and Alice closes door 1 through their cinematics, and each reaches the other.
         Not covered: a geometry rebuild after the doors got ids (a window placed from inside got its ghost but never
         changed the base's faces windowless).
    A door whose cinematic doesn't finish windowless within 15 s is toggled with BulkheadDoor.SetState (logged).

    Starts a fresh world "s20-doors" and two games, unless -NoLaunch. Needs a Debug build. Run windowless
    ($env:NITROX_WINDOWLESS = 1).
#>
param(
    [switch]$NoLaunch,
    [switch]$Keep,
    [string]$SaveName = 's20-doors',
    # Flat ground for a base (S5's spot)
    [string]$buildSpot = '-40 -42 360',
    # With -NoLaunch: a base already built by this scenario (skips the building step)
    [string]$ExistingBaseId
)

. (Join-Path $PSScriptRoot 'ScenarioHelpers.ps1')
. (Join-Path $PSScriptRoot 'BaseHelpers.ps1')
$A = 'Alice'
$B = 'Bob'
$script:Fallbacks = @()

function Format-Position {
    param([double[]]$Position, [double]$Up = 0)
    '{0} {1} {2}' -f $Position[0].ToString('0.00', $script:Invariant), ($Position[1] + $Up).ToString('0.00', $script:Invariant), $Position[2].ToString('0.00', $script:Invariant)
}

function Get-BaseCells {
    param([string]$Player)
    @(Invoke-BridgeJson $Player 'find BaseCell 30' | Where-Object { "$($_.id)" -eq "(in $script:baseId)" })
}

function Get-Doors {
    param([string]$Player)
    @(Invoke-BridgeJson $Player 'find BulkheadDoor 30' | Where-Object { "$($_.id)" -eq "(in $script:baseId)" -or "$($_.id)" -match '^[0-9a-f-]{36}$' })
}

<#
    The player stands at x, z of the base (at the height of its cells: 0.35 m above a cell object's origin puts the camera
    inside the cell, measured windowless), looks to yaw, and places and builds the piece.
#>
function Add-BasePiece {
    param([string]$Player, [string]$TechType, [double]$X, [double]$Z, [double]$Yaw, [scriptblock]$Done)
    # Right after the previous piece the builder may refuse for a moment (seen windowless): try again after settling
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        Invoke-Bridge $Player "teleport $(Format-Position @($X, ($script:origin[1] + 0.35), $Z))" | Out-Null
        Invoke-Bridge $Player "call Player.main.SetCurrentSub $script:baseId true" | Out-Null
        Start-Sleep -Seconds (1 + $attempt)
        # A previous TryPlace leaves the builder's input handler on the stack, which blocks the next BeginAsync
        Invoke-Bridge $Player 'call Builder.End' | Out-Null
        Invoke-Bridge $Player 'set Builder.lastRotation 0' | Out-Null
        Invoke-Bridge $Player "call Builder.BeginAsync $TechType" | Out-Null
        Invoke-Bridge $Player "look $Yaw 0" | Out-Null
        $canPlace = Wait-Until { (Invoke-Bridge $Player 'get Builder.canPlace') -eq 'true' } -TimeoutSeconds 6 -IntervalSeconds 0.3
        if ($canPlace) { break }
    }
    if (-not $canPlace) {
        $ghost = Invoke-Bridge $Player 'get Builder.ghostModel.transform.position' -AllowError
        Invoke-Bridge $Player 'call Builder.End' | Out-Null
        throw "$Player can't place a $TechType from $X, $Z looking $Yaw (ghost at $ghost)"
    }
    Assert-Equal 'true' (Invoke-Bridge $Player 'call Builder.TryPlace') "$Player placed a $TechType ghost"
    Invoke-Bridge $Player 'call Builder.End' | Out-Null
    $built = Wait-Until {
        Invoke-Bridge $Player 'call find:ConstructableBase Constructable.Construct' -AllowError | Out-Null
        if (-not @(Invoke-BridgeJson $Player 'find ConstructableBase') -and (& $Done)) { $true }
    } -TimeoutSeconds 30 -IntervalSeconds 0.3
    Assert-True ([bool]$built) "$Player built the $TechType"
}

function Get-DoorOpened {
    param([string]$Player, [double[]]$DoorPosition)
    Invoke-Bridge $Player "teleport $(Format-Position $DoorPosition 0.3)" | Out-Null
    Invoke-Bridge $Player "call Player.main.SetCurrentSub $script:baseId true" | Out-Null
    Start-Sleep -Milliseconds 300
    (Invoke-Bridge $Player 'get find:BulkheadDoor BulkheadDoor.opened') -eq 'true'
}

<#
    The player uses the door at that position (the nearest one) as a player does, and waits until its state flips.
#>
function Use-Door {
    param([string]$Player, [double[]]$DoorPosition, [string]$What)
    $before = Get-DoorOpened $Player $DoorPosition
    Invoke-Bridge $Player 'call Inventory.main.ReturnHeld' -AllowError | Out-Null
    Invoke-Bridge $Player 'use find:BulkheadDoor BulkheadDoor' | Out-Null
    $flipped = Wait-Until { ((Invoke-Bridge $Player 'get find:BulkheadDoor BulkheadDoor.opened') -eq 'true') -ne $before } -TimeoutSeconds 15 -IntervalSeconds 0.5
    if (-not $flipped) {
        $denied = Invoke-Bridge $Player 'get find:BulkheadDoor DenyOwnershipHand' -AllowError
        Write-Host "  $What : the cinematic didn't flip the door within 15 s (lock refused: $(-not "$denied".StartsWith('ERR'))); SetState instead" -ForegroundColor DarkYellow
        $script:Fallbacks += $What
        Invoke-Bridge $Player "call find:BulkheadDoor BulkheadDoor.SetState $((-not $before).ToString().ToLower())" | Out-Null
    }
    Start-Sleep -Seconds 1
    -not $before
}

function Get-ServerDoors {
    $doors = [ordered]@{}
    foreach ($door in @((Get-BridgeEntities 'server').Entities.Values | Where-Object { $_.ParentId -eq $script:baseId -and $_.Kind -eq 'BulkheadDoorEntity' })) {
        $doors[$door.Id] = $door.Metadata
    }
    $doors
}

function Assert-DoorStates {
    param([string]$When, [bool]$FirstOpen, [bool]$SecondOpen)
    foreach ($player in $A, $B) {
        $firstOk = Wait-Until { (Get-DoorOpened $player $script:door1) -eq $FirstOpen } -TimeoutSeconds 10
        Assert-True ([bool]$firstOk) "$When : door 1 is $(if ($FirstOpen) { 'open' } else { 'closed' }) in $player's game"
        $secondOk = Wait-Until { (Get-DoorOpened $player $script:door2) -eq $SecondOpen } -TimeoutSeconds 10
        Assert-True ([bool]$secondOk) "$When : door 2 is $(if ($SecondOpen) { 'open' } else { 'closed' }) in $player's game"
    }
    $doors = Get-ServerDoors
    Write-Host "  $When server doors: $(($doors.Keys | ForEach-Object { "$_ $($doors[$_])" }) -join '; ')"
    Assert-Equal 2 $doors.Count "$When : the server has an entity for each door"
    # The base's own metadata (the server's dump), not its children's
    $baseMetadata = "$((Get-BridgeEntities 'server').Entities[$script:baseId].Metadata)"
    Assert-True ($baseMetadata -notmatch 'BulkheadDoorMetadata') "$When : the base's own metadata isn't a door state ($baseMetadata)"
}

try {
    Start-ScenarioGames -Players $A, $B -SaveName $SaveName -NoLaunch:$NoLaunch

    Step 'Alice builds two pairs of corridors with a bulkhead in each, Bob comes along' {
        Invoke-Bridge $A "teleport $buildSpot" | Out-Null
        Invoke-Bridge $B "teleport $buildSpot" | Out-Null
        Start-Sleep -Seconds 3
        if ($ExistingBaseId) {
            $script:baseId = $ExistingBaseId
        }
        else {
            Invoke-Bridge $A 'set Builder.lastRotation 0' | Out-Null
            $script:baseId = New-ScenarioBase $A
        }
        $script:origin = [double[]](Invoke-BridgeJson $A "get $baseId Transform.position")
        $rotation = (Invoke-BridgeJson $A "get $baseId Transform.eulerAngles")[1]
        Write-Host "  base $baseId at $(Format-Position $origin), rotation $rotation"
        if (-not $ExistingBaseId) {
            # Bob's body stood where the south corridors go, and the builder doesn't place through it
            Invoke-Bridge $B "teleport $(Format-Position @(($origin[0] + 15), ($origin[1] + 8), ($origin[2] + 15)))" | Out-Null
            Assert-True ([math]::Abs($rotation - 180) -lt 1) "the base is turned as measured (180, got $rotation)"
            $x = $origin[0]; $z = $origin[2]
            # 8 m west of the camera: a corridor of its own two cells further, then one cell south of each
            Add-BasePiece $A 'BaseCorridorI' $x $z 270 { (Get-BaseCells $A).Count -ge 2 }
            Add-BasePiece $A 'BaseCorridorI' $x ($z + 1.43) 180 { (Get-BaseCells $A).Count -ge 3 }
            Add-BasePiece $A 'BaseCorridorI' ($x - 10) ($z + 1.43) 180 { (Get-BaseCells $A).Count -ge 4 }
            Add-BasePiece $A 'BaseBulkhead' $x $z 180 { (Get-Doors $A).Count -ge 1 }
            Add-BasePiece $A 'BaseBulkhead' ($x - 10) $z 180 { (Get-Doors $A).Count -ge 2 }
        }
        $doors = Get-Doors $A
        Assert-Equal 2 $doors.Count 'Alice has two bulkhead doors in the base'
        $script:door1 = [double[]]$doors[0].position
        $script:door2 = [double[]]$doors[1].position
        $seen = Wait-Until { (Get-Doors $B).Count -eq 2 } -TimeoutSeconds 30
        Assert-True ([bool]$seen) 'Bob has both doors'
        Assert-Equal 0 (Get-ServerDoors).Count 'no door has an entity before anyone used it'
        $script:owner = Get-BaseLockOwner $baseId
        Write-Host "  doors at $(Format-Position $door1) and $(Format-Position $door2); base lock: $owner"
    }

    Step 'Alice opens door 1, Bob opens door 2: both see both' {
        Use-Door $A $door1 'Alice opens door 1' | Out-Null
        Use-Door $B $door2 'Bob opens door 2' | Out-Null
        Assert-DoorStates 'opened' $true $true
    }

    Step 'Bob closes door 1 (its own id now: cinematic lock), Alice opens it again and closes door 2' {
        Use-Door $B $door1 'Bob closes door 1' | Out-Null
        foreach ($player in $A, $B) {
            Assert-True ([bool](Wait-Until { -not (Get-DoorOpened $player $door1) } -TimeoutSeconds 10)) "door 1 is closed in $player's game"
        }
        Use-Door $A $door1 'Alice opens door 1 again' | Out-Null
        Use-Door $A $door2 'Alice closes door 2' | Out-Null
        Assert-DoorStates 'toggled' $true $false
    }

    Step 'The base floods: the flood levels stay on the base, the doors on their own entities' {
        $crushed = Invoke-HullCrush $owner $baseId
        Assert-True $crushed 'the hull leaks'
        $flooded = Wait-Until { (Get-FloodTotal $owner $baseId) -gt 0.2 } -TimeoutSeconds 60 -IntervalSeconds 2
        Assert-True ([bool]$flooded) "the base floods in $owner's game ($(Get-FloodTotal $owner $baseId))"
        $stored = Wait-Until { (Invoke-Bridge 'server' "query $baseId") -match 'BaseFloodMetadata GridSize: .*?CellWaterLevels: [1-9]' } -TimeoutSeconds 20
        Assert-True ([bool]$stored) 'the server stores the flood levels on the base'
        Assert-DoorStates 'flooded' $true $false
        $script:floodBefore = Get-FloodTotal $owner $baseId
        Write-Host "  flood total before the restart: $floodBefore"
    }

    Step 'Restart, both players back: same doors, same water' {
        Invoke-Bridge 'server' 'save' | Out-Null
        Restart-ScenarioWorld -SaveName $SaveName -Players $A, $B
        foreach ($player in $A, $B) { Invoke-Bridge $player "teleport $(Format-Position $door1 0.3)" | Out-Null }
        $loaded = Wait-Until { (Get-Doors $A).Count -eq 2 -and (Get-Doors $B).Count -eq 2 } -TimeoutSeconds 60
        Assert-True ([bool]$loaded) 'both games have the two doors after the restart'
        Assert-DoorStates 'after restart' $true $false
        foreach ($player in $A, $B) {
            $water = Get-FloodTotal $player $baseId
            Write-Host "  $player`: flood total $water (before the restart $floodBefore)"
            Assert-True ($water -gt 0.1) "$player's base is still flooded after the restart ($water)"
        }
    }

    Step 'After the restart: the joined games know the doors, and each toggle reaches the other' {
        $serverIds = @((Get-ServerDoors).Keys | Sort-Object)
        foreach ($player in $A, $B) {
            $ids = @(Get-Doors $player | ForEach-Object { "$($_.id)" } | Where-Object { $_ -match '^[0-9a-f-]{36}$' } | Sort-Object)
            Assert-Equal ($serverIds -join ',') ($ids -join ',') "after the restart $player's doors have the server's ids"
        }
        Use-Door $B $door2 'Bob opens door 2 after the restart' | Out-Null
        Assert-DoorStates 'opened after restart' $true $true
        Use-Door $A $door1 'Alice closes door 1 after the restart' | Out-Null
        Assert-DoorStates 'closed after restart' $false $true
    }

    Assert-True ($script:Fallbacks.Count -eq 0) "every door was toggled by its cinematic (fallbacks: $($script:Fallbacks -join ', '))"
    Assert-NoDiff -Ids (@($baseId) + @((Get-ServerDoors).Keys)) 'no desync reported for the base or its doors'
}
catch {
    if ($script:ScenarioFailures.Count -eq 0) { Add-Failure $_.Exception.Message }
}
Complete-Scenario -Name 'S20 BaseDoors' -Keep:$Keep
