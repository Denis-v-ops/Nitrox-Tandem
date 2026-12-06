<#
.SYNOPSIS
    COOP_FEATURES_SPEC T3 with worn gear: Alice gives Bob items while Bob wears a full set of gear. Alice's copy of Bob's
    inventory (the other side of the give screen) holds only what Bob carries, not what he wears, so the screen doesn't
    list his gear and the room check doesn't count it: the give goes through although Bob's gear and his inventory
    together would overfill an inventory.

.DESCRIPTION
    1. Both players in the shallows a metre apart. Bob puts on seven pieces of gear (console "item": the game equips each
       into its free slot, Inventory.Pickup) and carries titanium, so that his gear plus his inventory take more than
       the 48 cells of an inventory while his inventory alone has room (item sizes read from the game). Alice has
       titanium and fins.
    2. Alice's copy of Bob's inventory holds what Bob's inventory holds (same count, none of his worn items) and has
       room for a titanium.
    3. Alice opens the give screen and clicks a titanium: it is Bob's on every game.
    4. Bob takes his fins off (into his inventory): Alice's copy gets them. Alice drags her fins over, Bob puts them on:
       they leave Alice's copy again. Bob's taken-off fins stay in it.
    5. Restart (save, stop, start, both rejoin): the copy still holds only what Bob carries, and another give goes
       through.

    The two players' report (2026-12-06): mid-game, wearing a lot of gear, "the item didn't move over, or the
    inventory shown is always full because of equipment". Equipping only changes PlayerMetadata, the item stays an
    inventory item of the player, so the partner's game kept worn gear in its copy of the inventory.

    Negative control (2026-12-06): on coop @ 2cc19c71 without the fix, 26 of 39 checks fail: the copy holds Bob's gear
    too (32 items instead of 25) and has no room, so the click and the drag move nothing and the scenario stops where
    Bob would put on fins he never got. With the fix: PASS, 71 checks.

    Starts a fresh world and two games (windowless with $env:NITROX_WINDOWLESS = 1), unless -NoLaunch. Debug build.
#>
param([switch]$NoLaunch, [switch]$Keep)

. (Join-Path $PSScriptRoot 'ScenarioHelpers.ps1')
$A = 'Alice'
$B = 'Bob'
$SaveName = 'bridge-scenario'
# What the two players wore when they reported it (Rebreather, radiation suit and gloves, ultra glide fins, high capacity
# tank, compass, scanner room HUD chip). Each goes into its free equipment slot when picked up.
$Gear = @('Rebreather', 'RadiationSuit', 'RadiationGloves', 'UltraGlideFins', 'HighCapacityTank', 'Compass', 'MapRoomHUDChip')
# Where Alice's game keeps Bob's inventory: the container under his body (see Get-ContainerName)
$Copy = "$B/Inventory"

function Get-State { param([string]$Player) Invoke-BridgeJson $Player 'state' }

function Get-ServerParent {
    param([string]$Id)
    $record = (Get-BridgeEntities 'server').Entities[$Id]
    if ($record) { $record.ParentId }
}

# The container that holds the item in this game, as "<parent>/<name>": the copy of Bob's inventory is "Bob/Inventory"
# (a child of his body).
function Get-ContainerName {
    param([string]$Player, [string]$Id)
    $parent = "$(Invoke-Bridge $Player "get $Id Pickupable.inventoryItem.container.tr.parent.name")".Trim('"')
    $name = "$(Invoke-Bridge $Player "get $Id Pickupable.inventoryItem.container.tr.name")".Trim('"')
    "$parent/$name"
}

function Get-Cells {
    param([string]$Player, [string]$TechType)
    $size = Invoke-BridgeJson $Player "call TechData.GetItemSize $TechType"
    [int]$size.x * [int]$size.y
}

# Alice's copy of Bob's inventory holds exactly what Bob's own inventory holds: none of his worn items, the same count,
# and it has room for one more titanium.
function Assert-CopyIsBobsInventory {
    param([string]$When)
    $worn = (Get-State $B).equipment
    foreach ($slot in $worn.PSObject.Properties) {
        $name = Get-ContainerName $A $slot.Value.id
        Assert-True ($name -ne $Copy) "$When`: Alice's copy of Bob's inventory doesn't list his worn $($slot.Value.techType) ($name)"
    }
    $bobCount = Invoke-Bridge $B 'get Inventory.main.container.count'
    $copyCount = Wait-Until { $c = Invoke-Bridge $A "get $bobId RemotePlayerIdentifier.RemotePlayer.Inventory.count"; if ($c -eq $bobCount) { $c } } -TimeoutSeconds 10
    if (-not $copyCount) { $copyCount = Invoke-Bridge $A "get $bobId RemotePlayerIdentifier.RemotePlayer.Inventory.count" }
    Assert-Equal $bobCount $copyCount "$When`: Alice's copy of Bob's inventory holds as many items as Bob's own"
    Assert-Equal 'true' (Invoke-Bridge $A "call $bobId RemotePlayerIdentifier.RemotePlayer.Inventory.HasRoomFor 1 1") "$When`: Alice's copy has room for a titanium"
}

function Add-Item {
    param([string]$Player, [string]$Command, [string]$TechType)
    $before = @(Get-InventoryItem $Player -TechType $TechType | ForEach-Object { $_.id })
    Invoke-Bridge $Player "console item $Command" | Out-Null
    $item = Wait-Until { Get-InventoryItem $Player -TechType $TechType | Where-Object { $before -notcontains $_.id } | Select-Object -First 1 } -TimeoutSeconds 10
    Assert-True ([bool]$item) "$Player has a $TechType"
    $item
}

# Alice opens the give screen on Bob (the hold), as a player does.
function Open-GiveScreen {
    # Buddy breathing (T2) wins the hold while Bob is low on air, so first his game shows him with enough
    Invoke-Bridge $B 'call Player.main.oxygenMgr.AddOxygen 1000' | Out-Null
    $aired = Wait-Until { $o = [double](Invoke-Bridge $A "get $bobId PartnerHandTarget.Oxygen"); $m = [double](Invoke-Bridge $A "get $bobId PartnerHandTarget.MaxOxygen"); if ($m -gt 0 -and $o -ge 0.5 * $m) { "$o of $m" } } -TimeoutSeconds 15
    Write-Host "  Bob's air on Alice's game: $aired"
    Invoke-Bridge $A "hold $bobId 0.5" | Out-Null
    $status = Wait-Until { $s = Invoke-BridgeJson $A 'hold status'; if (-not $s.active) { $s } } -TimeoutSeconds 10 -IntervalSeconds 0.5
    Write-Host "  hold: $($status | ConvertTo-Json -Compress -Depth 3)"
    $open = Wait-Until { (Invoke-Bridge $A 'get Player.main.pda.isInUse') -eq 'true' } -TimeoutSeconds 5
    Assert-True ([bool]$open) "Alice's PDA is open"
    Assert-Equal 'true' (Invoke-Bridge $A "call Inventory.main.IsUsingStorage $bobId") "the other side is Alice's copy of Bob's inventory"
}

# Both games and the server agree that $Id is in Bob's inventory.
function Assert-WithBob {
    param([string]$Id, [string]$TechType)
    $withBob = Wait-Until { Get-InventoryItem $B -Id $Id } -TimeoutSeconds 10
    Assert-True ([bool]$withBob) "Bob's game has the $TechType ($Id) in his inventory"
    Assert-True (-not (Get-InventoryItem $A -Id $Id)) "Alice's game no longer has the $TechType in her inventory"
    Assert-Equal $bobId (Get-ServerParent $Id) "the server has the $TechType under Bob"
    Assert-Equal $Copy (Get-ContainerName $A $Id) "Alice's game has the $TechType in its copy of Bob's inventory"
}

function Restart-World {
    Write-Host (Invoke-Bridge 'server' 'save')
    Start-Sleep -Seconds 3
    & (Join-Path $script:RepoRoot 'tools\dual-client.ps1') -Stop
    if ($LASTEXITCODE -ne 0) { throw 'The games, server or launcher are still running after dual-client.ps1 -Stop' }
    # Windows gives the stopped games' memory back with a delay; dual-client.ps1 refuses to start before it's free.
    Wait-Until { (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB -ge 11 } -TimeoutSeconds 120 -IntervalSeconds 5 | Out-Null
    Start-ScenarioGames -Players $A, $B -SaveName $SaveName -KeepSave
}

try {
    Start-ScenarioGames -Players $A, $B -SaveName $SaveName -NoLaunch:$NoLaunch
    $script:aliceId = (Get-State $A).playerId
    $script:bobId = (Get-State $B).playerId

    Step 'Bob wears seven pieces of gear and carries titanium: gear plus inventory exceed 48 cells, the inventory alone has room' {
        Invoke-Bridge $A 'teleport -60 -10 380' | Out-Null
        Invoke-Bridge $B 'teleport -59 -10 380' | Out-Null
        Start-Sleep -Seconds 4
        foreach ($techType in $Gear) {
            Invoke-Bridge $B "console item $techType" | Out-Null
            Wait-Until { (Get-State $B).equipment.PSObject.Properties.Value | Where-Object { $_.techType -eq $techType } } -TimeoutSeconds 10 | Out-Null
        }
        $worn = @((Get-State $B).equipment.PSObject.Properties.Value)
        Assert-Equal $Gear.Count $worn.Count "Bob wears all $($Gear.Count) pieces ($(($worn | ForEach-Object { $_.techType }) -join ', '))"
        $script:wornCells = ($worn | ForEach-Object { Get-Cells $B $_.techType } | Measure-Object -Sum).Sum
        $carriedCells = (@(Get-InventoryItem $B) | Group-Object techType | ForEach-Object { $_.Count * (Get-Cells $B $_.Name) } | Measure-Object -Sum).Sum
        # Enough titanium that gear + inventory overfill 48 cells by 4, leaving room for a titanium, the fins and the given fins
        $script:titaniumCount = 48 - $wornCells - $carriedCells + 4
        Invoke-Bridge $B "console item titanium $titaniumCount" | Out-Null
        $carried = Wait-Until { $n = @(Get-InventoryItem $B -TechType 'Titanium').Count; if ($n -ge $titaniumCount) { $n } } -TimeoutSeconds 20
        Assert-Equal $titaniumCount $carried "Bob carries $titaniumCount titanium"
        $bobCount = [int](Invoke-Bridge $B 'get Inventory.main.container.count')
        $bagCells = $carriedCells + $titaniumCount
        Write-Host "  Bob's gear takes $wornCells cells, his inventory $bobCount items in $bagCells cells: together $($wornCells + $bagCells) of 48"
        Assert-True ($wornCells + $bagCells -gt 48) 'gear plus inventory would overfill an inventory'
        Assert-Equal 'true' (Invoke-Bridge $B 'call Inventory.main.container.HasRoomFor 1 1') "Bob's own inventory has room for a titanium"
        # Every item of Bob's has reached Alice's game
        $synced = Wait-Until { (Get-ContainerName $A ($worn[-1].id)) -and (Get-ContainerName $A ((Get-InventoryItem $B -TechType 'Titanium')[-1].id)) } -TimeoutSeconds 20
        Assert-True ([bool]$synced) "Alice's game has Bob's items"
        $script:titanium = Add-Item $A 'titanium' 'Titanium'
        # Alice's free fins slot takes the fins (Inventory.Pickup); she takes them off into her inventory
        Invoke-Bridge $A 'console item fins' | Out-Null
        $aliceFins = Wait-Until { (Get-State $A).equipment.Foots } -TimeoutSeconds 10
        Assert-Equal 'true' (Invoke-Bridge $A "call Inventory.AddOrSwap $($aliceFins.id) player") 'Alice took the fins off'
        $script:fins = Wait-Until { Get-InventoryItem $A -Id $aliceFins.id } -TimeoutSeconds 10
        Assert-True ([bool]$fins) 'Alice carries the fins'
        $onServer = Wait-Until { (Get-ServerParent $fins.id) -eq $aliceId -and (Get-ServerParent $titanium.id) -eq $aliceId } -TimeoutSeconds 10
        Assert-True ([bool]$onServer) "the server has Alice's titanium and fins"
    }

    Step 'Alice''s copy of Bob''s inventory holds only what he carries' {
        Assert-CopyIsBobsInventory 'gear on'
    }

    Step 'Alice opens the give screen and clicks a titanium: it is Bob''s on every game' {
        Open-GiveScreen
        Invoke-Bridge $A "call Inventory.main.ExecuteItemAction $($titanium.id) 0" | Out-Null
        Assert-WithBob $titanium.id 'titanium'
        Assert-NoDiff -Ids $titanium.id 'no desync for the given titanium'
    }

    Step 'Bob takes his fins off, then puts on the fins Alice gives him: only what he carries stays in Alice''s copy' {
        $script:bobFins = (Get-State $B).equipment.Foots
        Assert-Equal 'true' (Invoke-Bridge $B "call Inventory.AddOrSwap $($bobFins.id) player") 'Bob took his fins off'
        $inCopy = Wait-Until { (Get-ContainerName $A $bobFins.id) -eq $Copy } -TimeoutSeconds 10
        Assert-True ([bool]$inCopy) "Alice's copy of Bob's inventory has the fins he took off"
        Assert-CopyIsBobsInventory 'fins taken off'
        Invoke-Bridge $A "call Inventory.AddOrSwap $($fins.id) $bobId" | Out-Null
        Assert-WithBob $fins.id 'fins'
        Invoke-Bridge $A 'call Player.main.pda.Close' | Out-Null
        # (Only if he got them: through the bridge Bob's game could also equip the copy of Alice's fins, which no player can)
        if (-not (Get-InventoryItem $B -Id $fins.id)) { throw "Bob didn't get the fins, so he can't put them on" }
        Assert-Equal 'true' (Invoke-Bridge $B "call Inventory.AddOrSwap $($fins.id) player Foots") 'Bob put on the fins Alice gave him'
        $worn = Wait-Until { (Get-ContainerName $A $fins.id) -eq "$B/WornItems" } -TimeoutSeconds 10
        Assert-True ([bool]$worn) "Alice's copy no longer lists the given fins Bob wears ($(Get-ContainerName $A $fins.id))"
        Assert-Equal $Copy (Get-ContainerName $A $bobFins.id) "the fins Bob took off stay in Alice's copy"
        Assert-CopyIsBobsInventory 'given fins put on'
        Assert-Equal $bobId (Get-ServerParent $fins.id) 'the server has the given fins under Bob'
        Assert-NoDiff -Ids $fins.id, $bobFins.id 'no desync for the fins'
    }

    Step 'Restart: the copy still holds only what Bob carries, and another give goes through' {
        Restart-World
        Wait-Until { Get-InventoryItem $B -Id $titanium.id } -TimeoutSeconds 20 | Out-Null
        Invoke-Bridge $A 'teleport -60 -10 380' | Out-Null
        Invoke-Bridge $B 'teleport -59 -10 380' | Out-Null
        Start-Sleep -Seconds 4
        Assert-Equal $Gear.Count @((Get-State $B).equipment.PSObject.Properties).Count 'Bob still wears all his gear'
        Assert-CopyIsBobsInventory 'after the restart'
        $script:titanium2 = Add-Item $A 'titanium' 'Titanium'
        Wait-Until { (Get-ServerParent $titanium2.id) -eq $aliceId } -TimeoutSeconds 10 | Out-Null
        Open-GiveScreen
        Invoke-Bridge $A "call Inventory.main.ExecuteItemAction $($titanium2.id) 0" | Out-Null
        Assert-WithBob $titanium2.id 'second titanium'
        Assert-NoDiff -Ids $titanium.id, $titanium2.id, $fins.id, $bobFins.id 'no desync for the given items after the restart'
        Invoke-Bridge $A 'call Player.main.pda.Close' | Out-Null
    }
}
catch {
    if ($script:ScenarioFailures.Count -eq 0) { Add-Failure $_.Exception.Message }
}
Complete-Scenario -Name 'T3 GiveToGearedPartner' -Keep:$Keep
