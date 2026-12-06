<#
.SYNOPSIS
    COOP_FEATURES_SPEC T6 (Cyclops alerts outside): the Cyclops' critical warnings reach its crew who are outside it,
    within 500 m, as the sub's own voice line plus a subtitle with the sub's name. Players aboard hear the game's own
    line, once; players far away or never aboard hear nothing.

.DESCRIPTION
    Bob spawns a Cyclops, boards through the hatch and takes the helm: he holds its lock, so his game applies its damage
    and starts its fires. The alerts are triggered in his game as the game raises them: LiveMixin.TakeDamage with Normal
    damage (a creature attack for the helm, game:SubFire.OnTakeDamage), Collide damage below 80 % until a fire breaks
    out (SubFire.CreateFire), Collide hits through 50 % (hull low), 25 % (hull critical) and to 0 (abandon ship).

    Checked, per alert:
    - Alice outside, 100 m away, after standing in the Cyclops: the sub's voice line starts in her game where she listens
      (bridge "sounds": the line's FMOD event, under 3 m from her), and her subtitles show
      "Cyclops: <the line's text>" while the sub has no name, "Cyclops 'Nemo': <the line's text>" once it has one;
    - Bob aboard: the line starts in his game once (the game's own), and he never gets the tagged subtitle;
    - Alice nothing: before she was ever aboard (100 m away), and 600 m away; back at 100 m the next one arrives.
    Also printed (the open questions of T6): who holds the lock, whether Alice's game has the Cyclops loaded at 100 and
    600 m and its BehaviourLOD state there, and the voice lines' texts, FMOD events and intervals.

    Starts a fresh world (save t6-cyclops-alerts) and two games, unless -NoLaunch. Run it windowless:
        $env:NITROX_WINDOWLESS = 1; tools\scenarios\T6-CyclopsAlertsOutside.ps1
#>
param([switch]$NoLaunch, [switch]$Keep, [string]$SaveName = 't6-cyclops-alerts',
    # Over the Grassy Plateaus, open water (S13, T4).
    [double[]]$Area = @(263, -60, 64),
    # How long a check waits for a line that must come, or makes sure one doesn't.
    [int]$ListenSeconds = 8)

. (Join-Path $PSScriptRoot 'ScenarioHelpers.ps1')
$A = 'Alice'
$B = 'Bob'
$inv = [Globalization.CultureInfo]::InvariantCulture
$alertFields = [ordered]@{
    CreatureAttack = 'creatureAttackNotification'
    Fire = 'fireNotification'
    HullLow = 'hullLowNotification'
    HullCritical = 'hullCriticalNotification'
    AbandonShip = 'abandonShipNotification'
}

function Format-Position {
    param([double[]]$P)
    ($P | ForEach-Object { $_.ToString('0.###', $inv) }) -join ' '
}

function Get-State { param([string]$Player) Invoke-BridgeJson $Player 'state' }

function Wait-NoCinematic {
    param([string]$Player)
    Wait-Until { [int](Invoke-Bridge $Player 'get PlayerCinematicController.cinematicModeCount') -eq 0 -and (Invoke-Bridge $Player 'get player Player.cinematicModeActive') -eq 'false' } -TimeoutSeconds 20 -IntervalSeconds 0.3
}

function Enter-Cyclops {
    param([string]$Player)
    Invoke-Bridge $Player ('teleport ' + (Format-Position @(($Area[0] + 10), $Area[1], ($Area[2] - 10)))) | Out-Null
    $hatch = Wait-Until { (Invoke-BridgeJson $Player 'find CinematicModeTrigger 60') | Where-Object { $_.name -eq 'EntranceHatch' -and $_.id -eq "(in $script:cyclopsId)" } | Select-Object -First 1 } -TimeoutSeconds 15
    if (-not $hatch) { throw "$Player doesn't see the Cyclops' entrance hatch" }
    Invoke-Bridge $Player ('teleport ' + (Format-Position @($hatch.position[0], ($hatch.position[1] - 6.9), $hatch.position[2]))) | Out-Null
    Start-Sleep -Milliseconds 500
    Invoke-Bridge $Player 'use find:CinematicModeTrigger#EntranceHatch' | Out-Null
    $inside = Wait-Until { (Get-State $Player).currentSub.id -eq $script:cyclopsId } -TimeoutSeconds 15 -IntervalSeconds 0.3
    Wait-NoCinematic $Player | Out-Null
    [bool]$inside
}

function Get-Mode {
    param([string]$Player)
    (Invoke-Bridge $Player 'get player Player.mode').Trim('"')
}

function Enter-Helm {
    param([string]$Player)
    Invoke-Bridge $Player 'use find:PilotingChair' | Out-Null
    $piloting = Wait-Until { (Get-Mode $Player) -eq 'Piloting' } -TimeoutSeconds 15 -IntervalSeconds 0.3
    Wait-NoCinematic $Player | Out-Null
    [bool]$piloting
}

function Get-LockOwner {
    if ((Invoke-Bridge 'server' "query $script:cyclopsId") -match 'Owner: (\w+)') { $Matches[1] } else { '<none>' }
}

function Get-ServerPlayer {
    param([string]$Player)
    @(Invoke-BridgeJson 'server' 'players') | Where-Object { $_.name -eq $Player } | Select-Object -First 1
}

function Get-Sub {
    param([string]$Player, [string]$Member)
    (Invoke-Bridge $Player "get $script:cyclopsId $Member" -AllowError).Trim('"')
}

function Get-Health {
    [double]::Parse((Get-Sub $B 'LiveMixin.health'), $inv)
}

<#
    One hit on the Cyclops in Bob's game (the lock holder). The scenario's no-damage cheat zeroes the damage a game deals,
    so it is off for the hit only (it also keeps fire ticks from eating the hull between steps).
#>
function Invoke-Hit {
    param([double]$Damage, [string]$Type)
    Invoke-Bridge $B 'set NoDamageConsoleCommand.main.noDamageCheat false' | Out-Null
    Invoke-Bridge $B ("call $script:cyclopsId LiveMixin.TakeDamage {0} 0,0,0 {1}" -f $Damage.ToString('0.###', $inv), $Type) | Out-Null
    Invoke-Bridge $B 'set NoDamageConsoleCommand.main.noDamageCheat true' | Out-Null
}

<#
    A Collide hit that leaves the hull at $Fraction of its maximum (Collide isn't a creature attack for the helm).
#>
function Invoke-HitTo {
    param([double]$Fraction)
    $start = Get-Health
    $target = $Fraction * $script:maxHealth
    # The sub's damage modifiers may scale Collide damage: scale the next hit by what the last one did
    $ratio = 1.0
    for ($i = 0; $i -lt 6; $i++) {
        $health = Get-Health
        if ($health -lt $target -or $health -le 0) { break }
        $damage = ($health - $target) / $ratio + 1
        Invoke-Hit $damage 'Collide'
        $dealt = $health - (Get-Health)
        if ($dealt -gt 0) { $ratio = $dealt / $damage }
    }
    $after = Get-Health
    Write-Host ("  hull {0:0} -> {1:0} of {2:0} ({3:0.0} %, {4} hit(s), damage ratio {5:0.##})" -f $start, $after, $script:maxHealth, (100 * $after / $script:maxHealth), $i, $ratio)
}

function Get-Subtitles {
    param([string]$Player)
    $count = @((Invoke-BridgeJson $Player 'get Subtitles.main.queue').messages).Count
    for ($i = 0; $i -lt $count; $i++) {
        try { Invoke-BridgeJson $Player "get Subtitles.main.queue.messages[$i].component.text" } catch { }
    }
}

function Get-TaggedText {
    param([string]$Player, [string]$Kind)
    $line = Invoke-BridgeJson $Player ('call Language.main.Get ' + $script:alerts[$Kind].Text)
    $name = Invoke-BridgeJson $Player "call $script:cyclopsId SubRoot.GetSubName"
    if ([string]::IsNullOrWhiteSpace($name)) {
        # A new Cyclops has no name until someone names it at its name console
        (Invoke-BridgeJson $Player 'call Language.main.Get Nitrox_CyclopsAlertOutsideUnnamed').Replace('{0}', $line)
    }
    else {
        (Invoke-BridgeJson $Player 'call Language.main.Get Nitrox_CyclopsAlertOutside').Replace('{0}', $name.Trim()).Replace('{1}', $line)
    }
}

<#
    Listens in both games for $ListenSeconds after an alert went off in Bob's game. Returns, per player, the line's sound
    events since $Since (bridge "sounds", newest first) and the subtitles seen.
#>
function Watch-Alert {
    param([string]$Kind)
    $path = $script:alerts[$Kind].Path
    $tagged = @{ $A = Get-TaggedText $A $Kind; $B = Get-TaggedText $B $Kind }
    $seen = @{ $A = @{}; $B = @{} }
    $deadline = (Get-Date).AddSeconds($ListenSeconds)
    while ((Get-Date) -lt $deadline) {
        foreach ($player in $A, $B) {
            foreach ($text in @(Get-Subtitles $player)) { if ($text) { $seen[$player][$text] = $true } }
        }
        Start-Sleep -Milliseconds 250
    }
    $result = @{}
    foreach ($player in $A, $B) {
        $sounds = @(Invoke-BridgeJson $player "sounds $($ListenSeconds + 2) $path" | Where-Object { $_.path -eq $path })
        $result[$player] = [pscustomobject]@{
            Sounds = $sounds
            Tagged = [bool]$seen[$player][$tagged[$player]]
            TaggedText = $tagged[$player]
            Subtitles = @($seen[$player].Keys)
        }
    }
    $result
}

function Clear-Listening {
    foreach ($player in $A, $B) { Invoke-Bridge $player 'sounds clear' | Out-Null }
}

<#
    Alice outside gets the line at her ears and the tagged subtitle; Bob aboard gets the game's own line once, untagged.
#>
function Assert-AliceAlerted {
    param([string]$Kind, $Heard, [switch]$BobMayRepeat)
    $alice = $Heard[$A]
    $bob = $Heard[$B]
    $near = @($alice.Sounds | Where-Object { $null -ne $_.distance -and $_.distance -lt 3 })
    Write-Host ("  {0}: Alice {1} event(s) at {2} m; subtitles [{3}]" -f $Kind, $alice.Sounds.Count, (($alice.Sounds | ForEach-Object { $_.distance }) -join ', '), ($alice.Subtitles -join ' | '))
    Write-Host ("  {0}: Bob {1} event(s) at {2} m; subtitles [{3}]" -f $Kind, $bob.Sounds.Count, (($bob.Sounds | ForEach-Object { $_.distance }) -join ', '), ($bob.Subtitles -join ' | '))
    Assert-Equal 1 $near.Count "$Kind`: the line plays once in Alice's game, where she listens"
    Assert-True $alice.Tagged "$Kind`: Alice's subtitle reads `"$($alice.TaggedText)`""
    if ($BobMayRepeat) {
        Assert-True ($bob.Sounds.Count -ge 1) "$Kind`: Bob aboard hears the game's own line"
    }
    else {
        Assert-Equal 1 $bob.Sounds.Count "$Kind`: Bob aboard hears the game's own line once"
    }
    Assert-True (-not $bob.Tagged) "$Kind`: Bob aboard gets no tagged subtitle"
}

function Assert-AliceNotAlerted {
    param([string]$Kind, $Heard, [string]$Why)
    $alice = $Heard[$A]
    Write-Host ("  {0}: Alice {1} event(s); subtitles [{2}]; Bob {3} event(s)" -f $Kind, $alice.Sounds.Count, ($alice.Subtitles -join ' | '), $Heard[$B].Sounds.Count)
    Assert-Equal 0 $alice.Sounds.Count "$Kind`: no line in Alice's game ($Why)"
    Assert-True (-not $alice.Tagged) "$Kind`: no tagged subtitle for Alice ($Why)"
    Assert-True ($Heard[$B].Sounds.Count -ge 1) "$Kind`: the alert did go off (Bob aboard heard it)"
}

function Show-CyclopsSeenBy {
    param([string]$Player, [string]$Where)
    $entity = Invoke-Bridge $Player "entity $script:cyclopsId" -AllowError
    $loaded = [bool]$entity -and -not $entity.StartsWith('ERR')
    $lod = if ($loaded) { Get-Sub $Player 'SubRoot.LOD.current' } else { '-' }
    $position = [double[]](Get-State $Player).position
    $distance = [math]::Sqrt([math]::Pow($position[0] - $subPosition[0], 2) + [math]::Pow($position[1] - $subPosition[1], 2) + [math]::Pow($position[2] - $subPosition[2], 2))
    Write-Host ("  probe: {0} {1} ({2:0} m from the sub's origin): Cyclops loaded {3}, BehaviourLOD {4}" -f $Player, $Where, $distance, $loaded, $lod)
    $loaded
}

try {
    Start-ScenarioGames -Players $A, $B -SaveName $SaveName -NoLaunch:$NoLaunch

    Step 'Bob spawns a Cyclops; Alice waits 100 m away (never aboard)' {
        Invoke-Bridge $B ('teleport ' + (Format-Position $Area)) | Out-Null
        Invoke-Bridge $A ('teleport ' + (Format-Position @(($Area[0] - 5), $Area[1], ($Area[2] - 4)))) | Out-Null
        Invoke-Bridge $B 'look 0 0' | Out-Null
        Start-Sleep -Seconds 3
        $before = @((Invoke-BridgeJson $B 'find SubRoot 20') | ForEach-Object { $_.id })
        Invoke-Bridge $B 'console sub cyclops' | Out-Null
        $cyclops = Wait-Until { (Invoke-BridgeJson $B 'find SubRoot 20') | Where-Object { $_.name -like 'Cyclops*' -and $_.id -match '^[0-9a-f-]{36}$' -and $before -notcontains $_.id } | Select-Object -First 1 } -TimeoutSeconds 30
        if (-not $cyclops) { throw 'the Cyclops did not spawn' }
        $script:cyclopsId = $cyclops.id
        Write-Host "  Cyclops $cyclopsId"
        Assert-True ([bool](Wait-Until { (Invoke-BridgeJson $A 'find SubRoot 20') | Where-Object { $_.id -eq $cyclopsId } } -TimeoutSeconds 30)) "$A sees the Cyclops"
        Start-Sleep -Seconds 3
        $script:subPosition = [double[]](Invoke-BridgeJson $B "get $cyclopsId Transform.position")
        $script:hundred = @(($subPosition[0] + 100), $subPosition[1], $subPosition[2])
        $script:sixHundred = @($subPosition[0], $subPosition[1], ($subPosition[2] + 600))
        $script:maxHealth = [double]::Parse((Get-Sub $B 'LiveMixin.maxHealth'), $inv)
    }

    Step 'Bob boards and takes the helm: his game holds the lock' {
        Assert-True (Enter-Cyclops $B) "$B is in the Cyclops"
        Assert-True (Enter-Helm $B) "$B is piloting"
        Start-Sleep -Seconds 2
        Assert-Equal $B (Get-LockOwner) 'Bob (the pilot) simulates the Cyclops'
        Invoke-Bridge $A ('teleport ' + (Format-Position $hundred)) | Out-Null
        Start-Sleep -Seconds 2
        $script:alerts = [ordered]@{}
        foreach ($kind in $alertFields.Keys) {
            $field = $alertFields[$kind]
            $script:alerts[$kind] = [pscustomobject]@{
                Text = Get-Sub $B "SubRoot.$field.text"
                Path = Get-Sub $B "SubRoot.$field.sound.path"
                MinInterval = [double]::Parse((Get-Sub $B "SubRoot.$field.minInterval"), $inv)
            }
            Write-Host ("  probe: {0,-15} text {1,-12} event {2} minInterval {3} s" -f $kind, $alerts[$kind].Text, $alerts[$kind].Path, $alerts[$kind].MinInterval)
        }
        foreach ($other in 'hullDamageNotification', 'engineOverheatNotification', 'cavitatingNotification') {
            Write-Host ("  probe: {0,-27} text {1} event {2} minInterval {3} s" -f $other, (Get-Sub $B "SubRoot.$other.text"), (Get-Sub $B "SubRoot.$other.sound.path"), (Get-Sub $B "SubRoot.$other.minInterval"))
        }
        Write-Host "  probe: voSpacing $(Get-Sub $B 'VoiceNotificationManager.voSpacing') s, sub name '$(Invoke-BridgeJson $B "call $cyclopsId SubRoot.GetSubName")', max health $maxHealth"
        Show-CyclopsSeenBy $A '100 m away' | Out-Null
    }

    Step 'Creature attack while Alice was never aboard: nothing reaches her' {
        Clear-Listening
        Invoke-Hit 15 'Normal'
        $heard = Watch-Alert 'CreatureAttack'
        Assert-AliceNotAlerted 'CreatureAttack' $heard 'never aboard'
        $script:lastCreatureAlert = Get-Date
    }

    Step 'Alice boards, then leaves the Cyclops for 100 m away' {
        Assert-True (Enter-Cyclops $A) "$A is in the Cyclops"
        $aboard = Wait-Until { (Get-ServerPlayer $A).subRootId -eq $cyclopsId } -TimeoutSeconds 10
        Assert-True ([bool]$aboard) "the server has $A aboard"
        Invoke-Bridge $A ('teleport ' + (Format-Position $hundred)) | Out-Null
        $outside = Wait-Until { -not (Get-State $A).currentSub -and -not (Get-ServerPlayer $A).subRootId } -TimeoutSeconds 10
        Assert-True ([bool]$outside) "$A is outside the Cyclops (game and server)"
        Write-Host "  server: $A's last Cyclops $((Get-ServerPlayer $A).lastCyclopsId)"
        Show-CyclopsSeenBy $A '100 m away' | Out-Null
        Start-Sleep -Seconds 2
    }

    Step 'Creature attack reaches Alice 100 m away' {
        # Bob's game says it again only after the line's interval
        $wait = $alerts.CreatureAttack.MinInterval + 1 - ((Get-Date) - $lastCreatureAlert).TotalSeconds
        if ($wait -gt 0) { Start-Sleep -Seconds ([math]::Ceiling($wait)) }
        Clear-Listening
        Invoke-Hit 15 'Normal'
        Assert-AliceAlerted 'CreatureAttack' (Watch-Alert 'CreatureAttack')
        $script:lastCreatureAlert = Get-Date
    }

    Step 'The crew names the Cyclops "Nemo"' {
        # As the name console does (SubNameInput sets the hull's SubName); the subtitle uses the receiving game's copy
        foreach ($player in $A, $B) { Invoke-Bridge $player "call $cyclopsId SubName.SetName Nemo" | Out-Null }
        foreach ($player in $A, $B) { Assert-Equal 'Nemo' (Invoke-BridgeJson $player "call $cyclopsId SubRoot.GetSubName") "$player's game has the sub named Nemo" }
    }

    Step 'A fire breaks out: it reaches Alice' {
        Clear-Listening
        Invoke-HitTo 0.78
        $fires = [int](Invoke-Bridge $B "call $cyclopsId SubFire.GetFireCount")
        for ($hit = 0; $hit -lt 100 -and $fires -eq 0; $hit++) {
            if ((Get-Health) -lt 0.52 * $maxHealth) { break }
            Invoke-Hit 5 'Collide'
            $fires = [int](Invoke-Bridge $B "call $cyclopsId SubFire.GetFireCount")
        }
        Write-Host ("  {0} fire(s) after {1} hit(s), hull {2:0.0} %" -f $fires, $hit, (100 * (Get-Health) / $maxHealth))
        Assert-True ($fires -gt 0) 'a fire broke out'
        # The helm's fire line comes with the next fire tick (game:SubFire.FireSimulation, every 10 s)
        $script:ListenSeconds = 14
        Assert-AliceAlerted 'Fire' (Watch-Alert 'Fire') -BobMayRepeat
        $script:ListenSeconds = 8
    }

    Step 'The hull falls below 50 %: hull low reaches Alice' {
        Clear-Listening
        Invoke-HitTo 0.49
        Assert-AliceAlerted 'HullLow' (Watch-Alert 'HullLow')
    }

    Step 'The hull falls below 25 %: hull critical reaches Alice' {
        Clear-Listening
        Invoke-HitTo 0.24
        Assert-AliceAlerted 'HullCritical' (Watch-Alert 'HullCritical')
    }

    Step 'Alice 600 m away: a creature attack doesn''t reach her; back at 100 m the next one does' {
        Invoke-Bridge $A ('teleport ' + (Format-Position $sixHundred)) | Out-Null
        Start-Sleep -Seconds 3
        Show-CyclopsSeenBy $A '600 m away' | Out-Null
        $wait = $alerts.CreatureAttack.MinInterval + 1 - ((Get-Date) - $lastCreatureAlert).TotalSeconds
        if ($wait -gt 0) { Start-Sleep -Seconds ([math]::Ceiling($wait)) }
        Clear-Listening
        Invoke-Hit 5 'Normal'
        Assert-AliceNotAlerted 'CreatureAttack' (Watch-Alert 'CreatureAttack') '600 m away'
        $script:lastCreatureAlert = Get-Date

        Invoke-Bridge $A ('teleport ' + (Format-Position $hundred)) | Out-Null
        Start-Sleep -Seconds 3
        $wait = $alerts.CreatureAttack.MinInterval + 1 - ((Get-Date) - $lastCreatureAlert).TotalSeconds
        if ($wait -gt 0) { Start-Sleep -Seconds ([math]::Ceiling($wait)) }
        Clear-Listening
        Invoke-Hit 5 'Normal'
        Assert-AliceAlerted 'CreatureAttack' (Watch-Alert 'CreatureAttack')
    }

    Step 'The hull gives out: abandon ship reaches Alice' {
        # The helm's other lines are still queued in Bob's game; abandon ship cuts the queue (game:SubRoot.OnTakeDamage)
        Clear-Listening
        Invoke-HitTo 0
        Assert-AliceAlerted 'AbandonShip' (Watch-Alert 'AbandonShip')
    }
}
catch {
    if ($script:ScenarioFailures.Count -eq 0) { Add-Failure $_.Exception.Message }
}
Complete-Scenario -Name 'T6 CyclopsAlertsOutside' -Keep:$Keep
