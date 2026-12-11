<#
.SYNOPSIS
    COOP_FEATURES_SPEC F2b: how a ping feels. A ping on a creature, an item or the partner follows it in both games; every
    ping shows a pulsing ring and light in the world; its sound is the soft game ping, played from the ping's side.

.DESCRIPTION
    Alice pings with PlayerPingManager.RequestPing (what the key binding calls), aimed with the bridge's "hold". Both
    games' pings are read with PlayerPingManager.Describe (Debug builds): what each follows, the ring (shown, shader,
    sprite, colour), the light, the pulse period; the last ping sound with PlayerPingManager.DescribeLastSound.

    Steps: the sound events FMOD places in 3D; Danger on a frozen Stalker (follow ids, ring and light, sound position and
    volume), then the Stalker moved by the game that simulates it: each game's ping stays on its own copy; Look on
    titanium, then picked up: the ping stops following and stays; Come here marks a place; a ping at Bob follows his body
    on Alice's game and his own player on his, where his own camera shows no ring.

    Windowless games don't render or play sound: this checks the objects, numbers and positions, not the look or the
    loudness. On a build without F2b the first step fails (PlayerPingManager.IsSound3D is missing): the negative control.
    Starts a fresh world and two games (opens windows unless $env:NITROX_WINDOWLESS=1), unless -NoLaunch. Needs a Debug
    build (dual-client.ps1 -NoBuild is used, so build first).
#>
param([switch]$NoLaunch, [switch]$Keep)

. (Join-Path $PSScriptRoot 'ScenarioHelpers.ps1')
. (Join-Path $PSScriptRoot 'CreatureAggroHelpers.ps1')
$SaveName = 'f2b-ping-feel'
$inv = [Globalization.CultureInfo]::InvariantCulture
$PingSound = 'event:/interface/ping'
$RingSprite = 'Nitrox_PlayerPingRing'

function Get-Pings {
    param([string]$Player)
    @(Invoke-BridgeJson $Player 'call PlayerPingManager.Describe' | Where-Object { $_ })
}

function Get-Ping {
    param([string]$Player, [string]$PingId)
    Get-Pings $Player | Where-Object { $_.pingId -eq $PingId } | Select-Object -First 1
}

function Format-Vector3Arg {
    param([double[]]$P)
    ($P | ForEach-Object { $_.ToString('0.###', $inv) }) -join ','
}

function Get-Distance {
    param([double[]]$P, [double[]]$Q)
    [math]::Sqrt(($P[0] - $Q[0]) * ($P[0] - $Q[0]) + ($P[1] - $Q[1]) * ($P[1] - $Q[1]) + ($P[2] - $Q[2]) * ($P[2] - $Q[2]))
}

# The player aims at the target (a NitroxId; none: the current view) and presses the ping key (F2-ContextPings.ps1).
function Send-Ping {
    param([string]$Player, [string]$Target)
    $before = @(Get-Pings $Player | ForEach-Object { $_.pingId })
    if ($Target) {
        Invoke-Bridge $Player "hold $Target 3 None" | Out-Null
        Start-Sleep -Milliseconds 500
    }
    Start-Sleep -Milliseconds 600
    Invoke-Bridge $Player 'call PlayerPingManager.RequestPing' | Out-Null
    # Windowless only: run the manager's Update between frames, where the cursor is hidden (F2-ContextPings.ps1).
    Invoke-Bridge $Player 'call PlayerPingManager.instance.Update' | Out-Null
    $new = Wait-Until { Get-Pings $Player | Where-Object { $before -notcontains $_.pingId } | Select-Object -First 1 } -TimeoutSeconds 5 -IntervalSeconds 0.25
    if ($Target) { Invoke-Bridge $Player 'hold off' | Out-Null }
    if (-not $new) { throw "$Player's ping made no ping" }
    $new
}

function Wait-RemotePing {
    param([string]$Player, [string]$PingId)
    Wait-Until { Get-Ping $Player $PingId } -TimeoutSeconds 5 -IntervalSeconds 0.25
}

function Get-CameraPosition {
    param([string]$Player)
    [double[]](Invoke-BridgeJson $Player 'get MainCamera.camera.transform.position')
}

# The ring and the light in the world: the default UI shader, the drawn ring, the ping's colours and pulse.
function Assert-Pulse {
    param($Ping, [string]$Who, [double]$Period, [string]$Color, [bool]$Shown = $true)
    Assert-Equal $Period ([double]$Ping.pulsePeriod) "${Who}: pulse period"
    Assert-Equal $RingSprite $Ping.ringSprite "${Who}: the ring has its sprite"
    Assert-True ([bool]$Ping.ringShader) "${Who}: the ring has a shader ($($Ping.ringShader))"
    if ($Color) { Assert-Equal $Color $Ping.ringColor "${Who}: ring colour" }
    Assert-Equal $Ping.ringColor $Ping.lightColor "${Who}: the light has the ring's colour"
    Assert-Equal $Shown ([bool]$Ping.ringShown) "${Who}: ring shown"
    Assert-Equal $Shown ([bool]$Ping.lightOn) "${Who}: light on"
}

# The last ping sound: the soft ping, quiet, placed toward the ping close to the camera (at the ping when it is closer).
function Assert-Sound {
    param([string]$Player, [double[]]$PingPosition)
    $sound = Invoke-BridgeJson $Player 'call PlayerPingManager.DescribeLastSound'
    Assert-True ([bool]$sound) "${Player} played a ping sound"
    if (-not $sound) { return }
    $camera = Get-CameraPosition $Player
    $toPing = Get-Distance $PingPosition $camera
    $toSound = Get-Distance ([double[]]$sound.position) $camera
    Write-Host ("  {0}: sound {1} at {2} m toward a ping {3} m away, volume {4}, 3D {5}" -f $Player, $sound.path, [math]::Round($toSound, 2), [math]::Round($toPing, 1), $sound.volume, $sound.is3D)
    Assert-Equal $PingSound $sound.path "${Player}: the ping sound"
    Assert-Equal $true $sound.is3D "${Player}: FMOD places it in 3D"
    Assert-True ([double]$sound.volume -gt 0.2 -and [double]$sound.volume -le 0.6) "${Player}: soft volume ($($sound.volume))"
    $want = [math]::Min($toPing, 4)
    Assert-True ([math]::Abs($toSound - $want) -lt 0.5) "${Player}: it plays $want m from the camera ($([math]::Round($toSound, 2)) m)"
    # Same direction as the ping.
    $s = [double[]]$sound.position
    $dot = 0
    for ($i = 0; $i -lt 3; $i++) { $dot += ($s[$i] - $camera[$i]) * ($PingPosition[$i] - $camera[$i]) }
    $cos = if ($toSound -gt 0 -and $toPing -gt 0) { $dot / ($toSound * $toPing) } else { 0 }
    Assert-True ($cos -gt 0.97) "${Player}: it comes from the ping's side (cos $([math]::Round($cos, 3)))"
}

# On each game the ping keeps its place on that game's own copy of the target.
function Assert-OnTarget {
    param([string]$Player, [string]$PingId, [string]$TargetId, [double]$Offset, [string]$What)
    $ping = Get-Ping $Player $PingId
    Assert-True ([bool]$ping) "${Player} still shows the $What ping"
    if (-not $ping) { return $null }
    $target = Get-Position $Player $TargetId
    $distance = Get-Distance ([double[]]$ping.position) $target
    Assert-True ([math]::Abs($distance - $Offset) -lt 1.0) "${Player}: the ping is on the $What ($([math]::Round($distance, 2)) m from it, was $([math]::Round($Offset, 2)) m)"
    [double[]]$ping.position
}

try {
    Start-ScenarioGames -Players $A, $B -SaveName $SaveName -NoLaunch:$NoLaunch
    $pod = (Invoke-BridgeJson $A 'find EscapePod 1') | Select-Object -First 1
    $center = if ($pod) { [double[]](Invoke-BridgeJson $A "entity $($pod.id)").position } else { [double[]](Invoke-BridgeJson $A 'state').position }
    # Open water in the Safe Shallows, 70 m from the pod; Bob 25 m away.
    $spot = @(($center[0] + 70), -6, $center[2])
    $bobSpot = @($spot[0], -6, ($spot[2] + 25))
    Invoke-Bridge $A "teleport $(Format-Point $spot)" | Out-Null
    Invoke-Bridge $B "teleport $(Format-Point $bobSpot)" | Out-Null
    Start-Sleep -Seconds 3

    Step 'The sound events FMOD places in 3D' {
        Assert-True (-not (Invoke-Bridge $A "call PlayerPingManager.IsSound3D $PingSound" -AllowError).StartsWith('ERR ')) 'the build has F2b (PlayerPingManager.IsSound3D)'
        foreach ($event in $PingSound, 'event:/sub/cyclops/sonar', 'event:/sub/cyclops/interface_popup', 'event:/interface/select', 'event:/tools/scanner/scan_complete') {
            Write-Host ("  {0}: 3D {1}" -f $event, (Invoke-Bridge $A "call PlayerPingManager.IsSound3D $event" -AllowError))
        }
        Assert-Equal 'true' (Invoke-Bridge $A "call PlayerPingManager.IsSound3D $PingSound") "$PingSound is a 3D event (it can come from a side)"
    }

    Step 'Danger on a Stalker: ring, light and sound on both games; the ping follows the Stalker' {
        Invoke-Bridge $A 'look 90 0' | Out-Null
        $script:stalker = New-Creature $A 'Stalker' 10
        Invoke-Bridge $A "set $stalker Rigidbody.isKinematic true" | Out-Null
        Start-Sleep -Milliseconds 500
        $own = Send-Ping $A $stalker
        Assert-Equal 'Danger' $own.kind "$A's ping"
        $remote = Wait-RemotePing $B $own.pingId
        Assert-True ([bool]$remote) "$B shows the ping"
        if (-not $remote) { return }
        Assert-Equal $stalker $own.followingId "$A's ping follows the Stalker"
        Assert-Equal $stalker $remote.followingId "$B's ping follows his own copy of the Stalker"
        Assert-Pulse $own "$A (own)" 0.8 'FF0000'
        Assert-Pulse $remote $B 0.8 'FF0000'
        Assert-Sound $A ([double[]]$own.position)
        Assert-Sound $B ([double[]]$remote.position)

        $offsetA = Get-Distance ([double[]]$own.position) (Get-Position $A $stalker)
        $offsetB = Get-Distance ([double[]]$remote.position) (Get-Position $B $stalker)
        $owner = Get-LockOwner $stalker
        $mover = if ($owner -eq $B) { $B } else { $A }
        $from = Get-Position $mover $stalker
        $to = @(($from[0] + 8), ($from[1] - 3), ($from[2] + 8))
        Write-Host "  $mover simulates the Stalker (lock: $owner); moving it 11 m"
        Invoke-Bridge $mover "set $stalker Transform.position $(Format-Vector3Arg $to)" | Out-Null
        $moved = Wait-Until { (Get-Distance (Get-Position $B $stalker) $to) -lt 1.5 -and (Get-Distance (Get-Position $A $stalker) $to) -lt 1.5 } -TimeoutSeconds 6 -IntervalSeconds 0.3
        Assert-True ([bool]$moved) 'both games have the Stalker at its new place'
        Start-Sleep -Milliseconds 300
        $afterA = Assert-OnTarget $A $own.pingId $stalker $offsetA 'Stalker'
        $afterB = Assert-OnTarget $B $own.pingId $stalker $offsetB 'Stalker'
        if ($afterA) { Assert-True ((Get-Distance $afterA ([double[]]$own.position)) -gt 8) "$A's ping moved with the Stalker" }
        if ($afterB) { Assert-True ((Get-Distance $afterB ([double[]]$remote.position)) -gt 8) "$B's ping moved with the Stalker" }
    }

    Step 'Look on titanium follows it; once picked up the ping stays where it was' {
        $before = @((Invoke-BridgeJson $A 'find Pickupable 50') | ForEach-Object { $_.id })
        Invoke-Bridge $A 'look -90 0' | Out-Null
        Invoke-Bridge $A 'console spawn titanium 1 5' | Out-Null
        $item = Wait-Until { (Invoke-BridgeJson $A 'find Pickupable 50') | Where-Object { $_.id -match '^[0-9a-f-]{36}$' -and $before -notcontains $_.id -and $_.techType -eq 'Titanium' } | Select-Object -First 1 } -TimeoutSeconds 10
        if (-not $item) { throw 'the titanium did not spawn' }
        $titanium = $item.id
        Invoke-Bridge $A "set $titanium Rigidbody.isKinematic true" | Out-Null
        Wait-Until { Test-Loaded $B $titanium } -TimeoutSeconds 10 | Out-Null
        $own = Send-Ping $A $titanium
        Assert-Equal 'Look' $own.kind "$A's ping"
        $remote = Wait-RemotePing $B $own.pingId
        Assert-True ([bool]$remote) "$B shows the ping"
        Assert-Equal $titanium $own.followingId "$A's ping follows the titanium"
        if ($remote) { Assert-Equal $titanium $remote.followingId "$B's ping follows the titanium" }
        # The marker shows the item's own icon in white; the ring is in Alice's colour.
        Assert-Pulse $own "$A (own)" 1.4 $null
        Assert-True ($own.ringColor -ne 'FFFFFF' -or $own.expectedColor -ne 'FFFFFF') "$A's ring isn't the marker's white ($($own.ringColor))"

        Invoke-Bridge $A "use $titanium" | Out-Null
        $picked = Wait-Until { Get-InventoryItem $A -Id $titanium } -TimeoutSeconds 5 -IntervalSeconds 0.3
        Assert-True ([bool]$picked) "$A picked the titanium up"
        $stoppedA = Wait-Until { $p = Get-Ping $A $own.pingId; if ($p -and -not $p.following) { $p } } -TimeoutSeconds 3 -IntervalSeconds 0.25
        Assert-True ([bool]$stoppedA) "$A's ping stops following the picked-up titanium and stays"
        if ($stoppedA) { Assert-True ((Get-Distance ([double[]]$stoppedA.position) ([double[]]$own.position)) -lt 1) "$A's ping stays where the titanium was" }
        $stoppedB = Wait-Until { $p = Get-Ping $B $own.pingId; if ($p -and -not $p.following) { $p } } -TimeoutSeconds 3 -IntervalSeconds 0.25
        Assert-True ([bool]$stoppedB) "$B's ping stops following and stays"
    }

    Step 'Come here marks a place: it follows nothing, ring in the player colour' {
        Invoke-Bridge $A 'look 0 -75' | Out-Null
        Start-Sleep -Milliseconds 300
        $own = Send-Ping $A $null
        Assert-Equal 'ComeHere' $own.kind "$A's ping"
        Assert-True (-not $own.following) "$A's ping follows nothing ($($own.following))"
        Assert-Pulse $own "$A (own)" 2 $own.expectedColor
        $remote = Wait-RemotePing $B $own.pingId
        if ($remote) {
            Assert-True (-not $remote.following) "$B's ping follows nothing ($($remote.following))"
            Assert-Pulse $remote $B 2 $own.expectedColor
        }
    }

    Step "A ping at Bob follows his body on Alice's game and his own player on his; he sees no ring on himself" {
        $bobId = (Invoke-BridgeJson $B 'state').playerId
        Invoke-Bridge $B "teleport $(Format-Point @(($spot[0] + 8), $spot[1], $spot[2]))" | Out-Null
        Start-Sleep -Seconds 2
        $own = Send-Ping $A $bobId
        Assert-Equal 'Look' $own.kind "$A's ping"
        Assert-Equal 'Player' $own.targetTechType "$A's target"
        Assert-Equal $bobId $own.followingId "$A's ping follows Bob's body"
        Assert-Pulse $own "$A (own)" 1.4 $null
        $remote = Wait-RemotePing $B $own.pingId
        Assert-True ([bool]$remote) "$B shows the ping"
        if ($remote) {
            Assert-Equal $bobId $remote.followingId "$B's ping follows his own player (the same id)"
            Assert-Pulse $remote "$B (on himself)" 1.4 $null $false
        }
        $offset = Get-Distance ([double[]]$own.position) (Get-Position $A $bobId)
        Invoke-Bridge $B "teleport $(Format-Point @(($spot[0] + 8), ($spot[1] - 4), ($spot[2] + 10)))" | Out-Null
        Start-Sleep -Seconds 2
        $after = Assert-OnTarget $A $own.pingId $bobId $offset 'Bob'
        if ($after) { Assert-True ((Get-Distance $after ([double[]]$own.position)) -gt 8) "$A's ping moved with Bob" }
    }
}
catch {
    if ($script:ScenarioFailures.Count -eq 0) { Add-Failure $_.Exception.Message }
}
Complete-Scenario -Name 'F2b PingFeel' -Keep:$Keep
