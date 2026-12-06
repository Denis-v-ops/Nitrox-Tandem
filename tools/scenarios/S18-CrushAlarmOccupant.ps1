<#
.SYNOPSIS
    FIX_SPEC S18: a vehicle's crush-depth alarm (voice line and subtitle) and its crush-damage creak are only for whoever
    is in that vehicle (Seamoth and Prawn: the pilot; Cyclops: everyone aboard). The crush damage itself is applied once,
    by the game that simulates the vehicle, also when nobody is aboard.

.DESCRIPTION
    1. Alice pilots a Seamoth below its crush depth (200 m) while Bob is 1.4 km away at the lifepod. Alice's game plays
       the alarm (DepthAlarms.crushDepthNotification: event:/sub/seamoth/crush_depth_warning, subtitle WarningCrushDepth)
       and one creak (CrushDamage.soundOnDamage, event:/sub/seamoth/crush_damage) per crush; Bob's game plays none of
       it. The hull loses damagePerCrush (20) every crushPeriod (3 s) in both games: the single rate.
    2. Bob swims next to the Seamoth, not in it: still nothing for him, and still the single rate.
    3. Alice gets out and the empty Seamoth goes below its crush depth: it loses 20 HP per 3 s all the same (its
       simulator applies it), and neither game plays the alarm or a creak.
    4. Bob pilots it down while Alice is at the lifepod: Bob's game gets the alarm and the creaks, Alice's none.
    5. Prawn (crush depth lowered to 100 m in both games, so the same spot works): Alice pilots, Bob is away. The
       Prawn's alarm is its CrushDepthNow line (event:/sub/seamoth/crush_depth_update); only Alice gets it and the creaks.
    6. Cyclops (crush depth lowered in both games to 30 m; the sub floats at about 45 m): Alice aboard, Bob far away:
       the alarm (event:/sub/cyclops/AI_depth_warning_2) for Alice only. Then Bob comes aboard too: both get it.

    Negative control (coop before S18): Bob's game shows the subtitle and plays the alarm in 1, 5 and 6, both games play
    it in 3 and Alice's in 4; and every game plays two creaks per crush, its own and the relayed one of the other game.

    Starts a fresh world and two games (windowless with $env:NITROX_WINDOWLESS = 1), unless -NoLaunch. Debug build.
#>
param([switch]$NoLaunch, [switch]$Keep,
    # Open water over the Grand Reef: at 230 m there is still water below (checked 2026-12-06)
    [double[]]$Deep = @(-806, -230, -882),
    [double[]]$Safe = @(-806, -170, -882),
    # Next to the lifepod, about 1.4 km from $Deep
    [double[]]$Away = @(-70, -3, 380),
    # Open water over the Grassy Plateaus (T4, S13, M1)
    [double[]]$CyclopsArea = @(263, -45, 64),
    [int]$WatchSeconds = 10)

. (Join-Path $PSScriptRoot 'ScenarioHelpers.ps1')
$A = 'Alice'
$B = 'Bob'
$inv = [Globalization.CultureInfo]::InvariantCulture

function Format-Position { param([double[]]$P) ($P | ForEach-Object { $_.ToString('0.###', $inv) }) -join ' ' }
function Format-Vector3Arg { param([double[]]$P) ($P | ForEach-Object { $_.ToString('0.###', $inv) }) -join ',' }
function Get-State { param([string]$Player) Invoke-BridgeJson $Player 'state' }
function Get-Value { param([string]$Player, [string]$Path) (Invoke-Bridge $Player "get $Path" -AllowError).Trim('"') }
function Get-Other { param([string]$Player) if ($Player -eq $A) { $B } else { $A } }

function Get-Number {
    param([string]$Player, [string]$Path)
    $value = 0.0
    if ([double]::TryParse((Get-Value $Player $Path), [Globalization.NumberStyles]::Float, $inv, [ref]$value)) { $value } else { $null }
}

function Get-LockOwner {
    param([string]$Id)
    if ((Invoke-Bridge 'server' "query $Id" -AllowError) -match 'Owner: (\w+)') { $Matches[1] } else { '<none>' }
}

function Wait-NoCinematic {
    param([string]$Player)
    Wait-Until { [int](Invoke-Bridge $Player 'get PlayerCinematicController.cinematicModeCount') -eq 0 -and (Invoke-Bridge $Player 'get player Player.cinematicModeActive') -eq 'false' } -TimeoutSeconds 20 -IntervalSeconds 0.3
}

<#
    What the vehicle's alarm and creak are in the game: sound paths, the alarm's language key and its text up to the
    crush depth number (a subtitle starts with it), the hull damage per crush and the crush period.
#>
function Get-CrushSetup {
    param([string]$Id)
    $key = Get-Value $A "$Id DepthAlarms.crushDepthNotification.text"
    $template = (Invoke-Bridge $A "call Language.main.Get $key").Trim('"')
    $creak = Get-Value $A "$Id CrushDamage.soundOnDamage.asset.path"
    [pscustomobject]@{
        alarmPath  = Get-Value $A "$Id DepthAlarms.crushDepthNotification.sound.path"
        alarmKey   = $key
        textPrefix = ($template -split '\{')[0]
        creakPath  = if ($creak -and $creak -ne 'null' -and $creak -notmatch 'Exception') { $creak } else { $null }
        damage     = Get-Number $A "$Id CrushDamage.damagePerCrush"
        period     = Get-Number $A "$Id CrushDamage.crushPeriod"
    }
}

<#
    The texts on the subtitle line now. A line stays about 5 s, so sampling twice a second sees each one.
#>
function Get-Subtitles {
    param([string]$Player)
    $count = @((Invoke-BridgeJson $Player 'get Subtitles.main.queue').messages).Count
    for ($i = 0; $i -lt $count; $i++) {
        (Invoke-Bridge $Player "get Subtitles.main.queue.messages[$i].component.text" -AllowError).Trim('"')
    }
}

<#
    Runs $Start, then watches both games for $Seconds: the vehicle's health in each (sampled), the alarm subtitles each
    shows, and afterwards the alarm and creak sounds each started since the window began.
#>
function Watch-Crush {
    param([string]$Id, [pscustomobject]$Setup, [scriptblock]$Start, [int]$Seconds = $WatchSeconds)
    foreach ($player in $A, $B) { Invoke-Bridge $player 'sounds clear' | Out-Null }
    $subtitles = @{ $A = New-Object System.Collections.Generic.HashSet[string]; $B = New-Object System.Collections.Generic.HashSet[string] }
    $samples = New-Object System.Collections.ArrayList
    if ($Start) { & $Start }
    $t0 = Get-Date
    while (((Get-Date) - $t0).TotalSeconds -lt $Seconds) {
        [void]$samples.Add([pscustomobject]@{ t = ((Get-Date) - $t0).TotalSeconds; $A = Get-Number $A "$Id LiveMixin.health"; $B = Get-Number $B "$Id LiveMixin.health" })
        foreach ($player in $A, $B) {
            foreach ($text in @(Get-Subtitles $player)) {
                if ($text -and $text.StartsWith($Setup.textPrefix)) { [void]$subtitles[$player].Add($text) }
            }
        }
        Start-Sleep -Milliseconds 200
    }
    $result = @{ samples = $samples }
    foreach ($player in $A, $B) {
        $sounds = @(Invoke-BridgeJson $player 'sounds 600')
        $result[$player] = [pscustomobject]@{
            subtitles = @($subtitles[$player])
            alarms    = @($sounds | Where-Object { $_.path -eq $Setup.alarmPath })
            creaks    = @($sounds | Where-Object { $Setup.creakPath -and $_.path -eq $Setup.creakPath })
        }
        Write-Host ("  {0}: alarm sounds {1}, alarm subtitles {2}, creaks {3}" -f $player, $result[$player].alarms.Count, $result[$player].subtitles.Count, $result[$player].creaks.Count)
    }
    Write-Host ('  health ' + (($samples | ForEach-Object { '{0:0.0}s {1}/{2}' -f $_.t, $_.$A, $_.$B }) -join ', '))
    $result
}

<#
    The alarm reached exactly the players in $Hear: its sound and its subtitle in their games, neither in the others'.
#>
function Assert-Audience {
    param($Watch, [pscustomobject]$Setup, [string[]]$Hear, [string]$When)
    foreach ($player in $A, $B) {
        $seen = $Watch[$player]
        if ($Hear -contains $player) {
            Assert-True ($seen.alarms.Count -ge 1) "$When : $player's game plays the alarm $($Setup.alarmPath) ($($seen.alarms.Count))"
            Assert-True ($seen.subtitles.Count -ge 1) "$When : $player's game shows the alarm subtitle $($Setup.alarmKey) ($($seen.subtitles -join ' | '))"
        }
        else {
            Assert-Equal 0 $seen.alarms.Count "$When : $player's game plays no alarm"
            Assert-Equal 0 $seen.subtitles.Count "$When : $player's game shows no alarm subtitle"
        }
    }
}

<#
    The creak: one per crush in the pilot's game (none if nobody is aboard), none in the other game.
#>
function Assert-Creaks {
    param($Watch, [pscustomobject]$Setup, [string]$Pilot, [int]$Crushes, [string]$When)
    foreach ($player in $A, $B) {
        $count = $Watch[$player].creaks.Count
        if ($player -eq $Pilot) {
            Assert-True ([Math]::Abs($count - $Crushes) -le 1) "$When : $player's game plays one creak per crush ($count creaks, $Crushes crushes)"
        }
        else {
            Assert-Equal 0 $count "$When : $player's game plays no creak"
        }
    }
}

<#
    The hull loses damagePerCrush once per crushPeriod in both games (not twice: only the simulating game applies it),
    and both games end with the same health. Returns the number of crushes seen.
#>
function Assert-SingleRate {
    param($Watch, [pscustomobject]$Setup, [string]$When)
    $samples = @($Watch.samples | Where-Object { $null -ne $_.$A -and $null -ne $_.$B })
    if ($samples.Count -lt 2) { Add-Failure "$When : no health samples"; return 0 }
    $first = $samples[0]
    $last = $samples[-1]
    $elapsed = $last.t - $first.t
    $crushes = 0
    foreach ($player in $A, $B) {
        $steps = @()
        for ($i = 1; $i -lt $samples.Count; $i++) {
            $drop = $samples[$i - 1].$player - $samples[$i].$player
            if ($drop -gt 0.01) { $steps += $drop }
        }
        $lost = $first.$player - $last.$player
        $count = [Math]::Round($lost / $Setup.damage)
        $most = [Math]::Ceiling($elapsed / $Setup.period)
        Assert-True ($count -ge 1 -and $count -le $most -and $count -ge $most - 2) ("$When : in $player's game the hull lost {0} in {1:0.0} s, {2} crushes of {3} (at most {4} at one per {5} s; steps {6})" -f $lost, $elapsed, $count, $Setup.damage, $most, $Setup.period, ($steps -join ' '))
        if ($player -eq $A) { $crushes = $count }
    }
    $settled = Wait-Until { $a = Get-Number $A "$($Watch.id) LiveMixin.health"; $b = Get-Number $B "$($Watch.id) LiveMixin.health"; if ($null -ne $a -and [Math]::Abs($a - $b) -lt 0.5) { "$a" } } -TimeoutSeconds 5 -IntervalSeconds 0.3
    Assert-True ([bool]$settled) "$When : both games agree on the hull's health ($settled)"
    $crushes
}

function Move-Vehicle {
    param([string]$Id, [double[]]$To)
    $owner = Get-LockOwner $Id
    foreach ($player in @($owner, (Get-Other $owner)) | Where-Object { $_ -in $A, $B }) {
        Invoke-Bridge $player "set $Id Transform.position $(Format-Vector3Arg $To)" -AllowError | Out-Null
    }
}

function Restore-Hull {
    param([string]$Id)
    $owner = Get-LockOwner $Id
    if ($owner -notin $A, $B) { $owner = $A }
    $max = Get-Number $owner "$Id LiveMixin.maxHealth"
    Invoke-Bridge $owner ("call $Id LiveMixin.AddHealth " + $max.ToString($inv)) | Out-Null
    Wait-Until { (Get-Number (Get-Other $owner) "$Id LiveMixin.health") -ge $max - 0.5 } -TimeoutSeconds 10 | Out-Null
}

function Enter-Vehicle {
    param([string]$Player, [string]$Id)
    $p = [double[]](Invoke-BridgeJson $Player "entity $Id").position
    Invoke-Bridge $Player "teleport $(Format-Position @($p[0], ($p[1] + 2), $p[2]))" | Out-Null
    Start-Sleep -Milliseconds 500
    Invoke-Bridge $Player "use $Id" | Out-Null
    $inside = Wait-Until { if ((Get-State $Player).vehicle.id -eq $Id) { 'yes' } } -TimeoutSeconds 10 -IntervalSeconds 0.3
    Assert-True ([bool]$inside) "$Player pilots $Id"
    Wait-Until { if ((Get-LockOwner $Id) -eq $Player) { 'yes' } } -TimeoutSeconds 10 | Out-Null
}

function Exit-Vehicle {
    param([string]$Player)
    Invoke-Bridge $Player 'call player Player.ExitLockedMode false true' -AllowError | Out-Null
    Wait-Until { if (-not (Get-State $Player).vehicle) { 'yes' } } -TimeoutSeconds 10 -IntervalSeconds 0.3 | Out-Null
}

function New-Vehicle {
    param([string]$Player, [string]$Type, [string]$Component)
    $before = @(@(Invoke-BridgeJson $Player "find $Component 50") | ForEach-Object { $_.id })
    Invoke-Bridge $Player "console spawn $Type 1 6" | Out-Null
    $vehicle = Wait-Until { @(Invoke-BridgeJson $Player "find $Component 50") | Where-Object { $_.id -match '^[0-9a-f-]{36}$' -and $before -notcontains $_.id } | Select-Object -First 1 } -TimeoutSeconds 20
    if (-not $vehicle) { throw "no $Type spawned" }
    if (-not (Wait-Until { Invoke-BridgeJson (Get-Other $Player) "entity $($vehicle.id)" } -TimeoutSeconds 30)) { throw "$(Get-Other $Player)'s game doesn't have the $Type" }
    $vehicle.id
}

# The alarm may play once per minInterval (Seamoth 20 s): let it play again in this check.
function Reset-AlarmInterval {
    param([string]$Id)
    foreach ($player in $A, $B) { Invoke-Bridge $player "set $Id DepthAlarms.crushDepthNotification.timeNextPlay -1" -AllowError | Out-Null }
}

function Set-CrushDepthOffset {
    param([string]$Id, [double]$Extra)
    # Per game: each game evaluates the alarm on its own copy. Bob's first, so his game isn't silent for the wrong reason.
    foreach ($player in $B, $A) { Invoke-Bridge $player ("call $Id CrushDamage.SetExtraCrushDepth " + $Extra.ToString($inv)) | Out-Null }
}

function Enter-Cyclops {
    param([string]$Player, [string]$CyclopsId)
    $hatch = @(Invoke-BridgeJson $Player 'find CinematicModeTrigger 40') | Where-Object { $_.name -eq 'EntranceHatch' -and $_.id -eq "(in $CyclopsId)" } | Select-Object -First 1
    if (-not $hatch) { throw "$Player doesn't see the Cyclops' entrance hatch" }
    Invoke-Bridge $Player ('teleport ' + (Format-Position @($hatch.position[0], ($hatch.position[1] - 6.9), $hatch.position[2]))) | Out-Null
    Start-Sleep -Milliseconds 500
    Invoke-Bridge $Player 'use find:CinematicModeTrigger#EntranceHatch' | Out-Null
    $inside = Wait-Until { if ((Get-State $Player).currentSub.id -eq $CyclopsId) { 'yes' } } -TimeoutSeconds 15 -IntervalSeconds 0.3
    Wait-NoCinematic $Player | Out-Null
    Assert-True ([bool]$inside) "$Player is aboard the Cyclops"
}

try {
    Start-ScenarioGames -Players $A, $B -NoLaunch:$NoLaunch
    # The no-damage cheat zeroes all damage a game deals (DamageSystem.CalculateDamage), crush damage included: off in
    # both games, so a second game applying crush damage would show.
    foreach ($player in $A, $B) { Invoke-Bridge $player 'set NoDamageConsoleCommand.main.noDamageCheat false' | Out-Null }
    Invoke-Bridge $B "teleport $(Format-Position $Away)" | Out-Null

    Step 'Seamoth: Alice dives below crush depth, Bob is 1.4 km away' {
        Invoke-Bridge $A "teleport $(Format-Position $Safe)" | Out-Null
        Start-Sleep -Seconds 2
        $script:seamothId = New-Vehicle $A 'seamoth' 'SeaMoth'
        Write-Host "  Seamoth $seamothId"
        $script:seamoth = Get-CrushSetup $seamothId
        Write-Host "  $($seamoth | ConvertTo-Json -Compress)"
        Enter-Vehicle $A $seamothId
        Move-Vehicle $seamothId $Safe
        Start-Sleep -Seconds 1
        $watch = Watch-Crush $seamothId $seamoth { Move-Vehicle $seamothId $Deep }
        $watch.id = $seamothId
        Assert-Audience $watch $seamoth @($A) 'Alice pilots, Bob away'
        $crushes = Assert-SingleRate $watch $seamoth 'Alice pilots, Bob away'
        Assert-Creaks $watch $seamoth $A $crushes 'Alice pilots, Bob away'
        Move-Vehicle $seamothId $Safe
        Restore-Hull $seamothId
    }

    Step 'Seamoth: Bob swims next to it, not in it' {
        Reset-AlarmInterval $seamothId
        $watch = Watch-Crush $seamothId $seamoth {
            Move-Vehicle $seamothId $Deep
            Invoke-Bridge $B "teleport $(Format-Position @($Deep[0], $Deep[1], ($Deep[2] + 5)))" | Out-Null
        }
        $watch.id = $seamothId
        $distance = (@(Invoke-BridgeJson $B 'find SeaMoth 3') | Where-Object { $_.id -eq $seamothId }).distance
        Write-Host "  Bob is $distance m from the Seamoth"
        Assert-Audience $watch $seamoth @($A) 'Bob next to it'
        $crushes = Assert-SingleRate $watch $seamoth 'Bob next to it'
        Assert-Creaks $watch $seamoth $A $crushes 'Bob next to it'
        Invoke-Bridge $B "teleport $(Format-Position $Away)" | Out-Null
        Move-Vehicle $seamothId $Safe
        Restore-Hull $seamothId
    }

    Step 'Seamoth: Alice gets out, the empty Seamoth goes below its crush depth' {
        Exit-Vehicle $A
        Assert-True (-not (Get-State $A).vehicle) 'Alice is out of the Seamoth'
        Start-Sleep -Seconds 2
        Reset-AlarmInterval $seamothId
        Write-Host "  simulated by $(Get-LockOwner $seamothId)"
        $watch = Watch-Crush $seamothId $seamoth { Move-Vehicle $seamothId $Deep }
        $watch.id = $seamothId
        Assert-Audience $watch $seamoth @() 'empty Seamoth'
        Assert-SingleRate $watch $seamoth 'empty Seamoth' | Out-Null
        Assert-Creaks $watch $seamoth '' 0 'empty Seamoth'
        Move-Vehicle $seamothId $Safe
        Restore-Hull $seamothId
    }

    Step 'Seamoth: Bob pilots it down, Alice is at the lifepod' {
        Invoke-Bridge $A "teleport $(Format-Position $Away)" | Out-Null
        Invoke-Bridge $B "teleport $(Format-Position $Safe)" | Out-Null
        Start-Sleep -Seconds 2
        Enter-Vehicle $B $seamothId
        Reset-AlarmInterval $seamothId
        $watch = Watch-Crush $seamothId $seamoth { Move-Vehicle $seamothId $Deep }
        $watch.id = $seamothId
        Assert-Audience $watch $seamoth @($B) 'Bob pilots, Alice away'
        $crushes = Assert-SingleRate $watch $seamoth 'Bob pilots, Alice away'
        Assert-Creaks $watch $seamoth $B $crushes 'Bob pilots, Alice away'
        Move-Vehicle $seamothId $Safe
        Restore-Hull $seamothId
        Exit-Vehicle $B
        Invoke-Bridge $B "teleport $(Format-Position $Away)" | Out-Null
    }

    Step 'Prawn: Alice pilots below its (lowered) crush depth, Bob away' {
        Invoke-Bridge $A "teleport $(Format-Position $Safe)" | Out-Null
        Start-Sleep -Seconds 2
        $script:prawnId = New-Vehicle $A 'exosuit' 'Exosuit'
        $prawn = Get-CrushSetup $prawnId
        Write-Host "  Prawn $prawnId $($prawn | ConvertTo-Json -Compress)"
        Enter-Vehicle $A $prawnId
        $base = Get-Number $A "$prawnId CrushDamage.kBaseCrushDepth"
        $watch = Watch-Crush $prawnId $prawn { Set-CrushDepthOffset $prawnId (100 - $base) }
        $watch.id = $prawnId
        Set-CrushDepthOffset $prawnId 0
        Assert-Audience $watch $prawn @($A) 'Prawn'
        $crushes = Assert-SingleRate $watch $prawn 'Prawn'
        Assert-Creaks $watch $prawn $A $crushes 'Prawn'
        Exit-Vehicle $A
    }

    Step 'Cyclops: Alice aboard, Bob far away; then both aboard' {
        Invoke-Bridge $A "teleport $(Format-Position $CyclopsArea)" | Out-Null
        Start-Sleep -Seconds 3
        $before = @(@(Invoke-BridgeJson $A 'find SubRoot') | ForEach-Object { $_.id })
        Invoke-Bridge $A 'console sub cyclops' | Out-Null
        $sub = Wait-Until { @(Invoke-BridgeJson $A 'find SubRoot') | Where-Object { $_.name -like 'Cyclops*' -and $_.id -match '^[0-9a-f-]{36}$' -and $before -notcontains $_.id } | Select-Object -First 1 } -TimeoutSeconds 60
        if (-not $sub) { throw 'no Cyclops spawned' }
        $script:cyclopsId = $sub.id
        if (-not (Wait-Until { Invoke-BridgeJson $B "entity $cyclopsId" } -TimeoutSeconds 60)) { throw "Bob doesn't have the Cyclops" }
        Start-Sleep -Seconds 3
        $cyclops = Get-CrushSetup $cyclopsId
        Write-Host "  Cyclops $cyclopsId $($cyclops | ConvertTo-Json -Compress)"
        Enter-Cyclops $A $cyclopsId
        $base = Get-Number $A "$cyclopsId CrushDamage.kBaseCrushDepth"
        $watch = Watch-Crush $cyclopsId $cyclops { Set-CrushDepthOffset $cyclopsId (30 - $base) } -Seconds 6
        Set-CrushDepthOffset $cyclopsId 0
        Assert-Audience $watch $cyclops @($A) 'Cyclops, Alice aboard, Bob away'

        Invoke-Bridge $B "teleport $(Format-Position @(($CyclopsArea[0] + 5), $CyclopsArea[1], $CyclopsArea[2]))" | Out-Null
        Start-Sleep -Seconds 3
        Enter-Cyclops $B $cyclopsId
        Reset-AlarmInterval $cyclopsId
        $watch = Watch-Crush $cyclopsId $cyclops { Set-CrushDepthOffset $cyclopsId (30 - $base) } -Seconds 6
        Set-CrushDepthOffset $cyclopsId 0
        Assert-Audience $watch $cyclops @($A, $B) 'Cyclops, both aboard'
    }
}
catch {
    Add-Failure "scenario stopped: $($_.Exception.Message)"
}

Complete-Scenario -Name 'S18 CrushAlarmOccupant' -Keep:$Keep
