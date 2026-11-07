<#
.SYNOPSIS
    Playtest finding: the lifepod had to be repaired again in the next session. A repaired pod and radio must stay
    repaired for both players after a server restart.

.DESCRIPTION
    The metadata extractors were root-container singletons, so EscapePodMetadataExtractor had a LocalPlayer whose
    session never logged in: PlayerName threw, the repair's EscapePodMetadata was never sent, and the server kept
    PodRepaired/RadioRepaired false.

    Fresh world: Alice heals the pod's and the radio's LiveMixin to full (what the welder does, and the game then calls
    EscapePod.OnRepair / Radio.OnRepair). Checks: the server's pod metadata says both are repaired, Bob's pod and radio
    are at full health, no NullReferenceException in Alice's log, and after a restart both games still have a repaired
    pod and radio.

        $env:NITROX_WINDOWLESS = 1; tools\scenarios\PT2-PodRepairPersists.ps1
#>
param(
    [switch]$NoLaunch,
    [switch]$Keep,
    # With -NoLaunch: the save the running server has (the restart step starts it again)
    [string]$SaveName = 'pt2-pod-repair'
)

. (Join-Path $PSScriptRoot 'ScenarioHelpers.ps1')
. (Join-Path $PSScriptRoot 'BaseHelpers.ps1')
$A = 'Alice'
$B = 'Bob'

function Get-Health {
    param([string]$Player, [string]$Target)
    [double]::Parse((Invoke-Bridge $Player "get $Target LiveMixin.health"), [Globalization.CultureInfo]::InvariantCulture)
}

function Get-MaxHealth {
    param([string]$Player, [string]$Target)
    [double]::Parse((Invoke-Bridge $Player "get $Target LiveMixin.maxHealth"), [Globalization.CultureInfo]::InvariantCulture)
}

function Test-Repaired {
    param([string]$Player, [string]$Target)
    (Get-Health $Player $Target) -ge (Get-MaxHealth $Player $Target)
}

try {
    Start-ScenarioGames -Players $A, $B -SaveName $SaveName -NoLaunch:$NoLaunch
    $script:podId = (Invoke-BridgeJson $A 'find EscapePod 1')[0].id
    $script:radio = 'find:Radio'
    Write-Host "  pod $podId"

    Step 'A fresh world starts with a damaged pod and radio' {
        foreach ($player in $A, $B) {
            Assert-True (-not (Test-Repaired $player $podId)) "$player's pod is damaged ($(Get-Health $player $podId) of $(Get-MaxHealth $player $podId))"
            Assert-True (-not (Test-Repaired $player $radio)) "$player's radio is damaged ($(Get-Health $player $radio) of $(Get-MaxHealth $player $radio))"
        }
        $script:marks = Get-LogMarks -Players $A, $B -SaveName $SaveName
    }

    Step 'Alice repairs the pod and the radio' {
        Invoke-Bridge $A "call $podId LiveMixin.AddHealth 1000" | Out-Null
        Invoke-Bridge $A "call $radio LiveMixin.AddHealth 1000" | Out-Null
        Assert-True (Test-Repaired $A $podId) "Alice's pod is at full health"
        Assert-True (Test-Repaired $A $radio) "Alice's radio is at full health"
        $query = Wait-Until { $q = Invoke-Bridge 'server' "query $podId"; if ($q -match 'PodRepaired: True' -and $q -match 'RadioRepaired: True') { $q } } -TimeoutSeconds 10
        Write-Host "  server: $(((Invoke-Bridge 'server' "query $podId") -split "`n" | Where-Object { $_ -match 'EscapePodMetadata' }) -join ' | ')"
        Assert-True ([bool]$query) 'the server has the pod and the radio as repaired'
        $bobPod = Wait-Until { if (Test-Repaired $B $podId) { $true } } -TimeoutSeconds 10
        Assert-True ([bool]$bobPod) "Bob's pod is repaired"
        $bobRadio = Wait-Until { if (Test-Repaired $B $radio) { $true } } -TimeoutSeconds 10
        Assert-True ([bool]$bobRadio) "Bob's radio is repaired"
        $texts = Get-LogTextSince -Marks $marks -Players $A, $B -SaveName $SaveName
        $errors = @($texts.GetEnumerator() | Where-Object { $_.Value -match 'NullReferenceException[\s\S]{0,400}EscapePodMetadataExtractor' } | ForEach-Object { Split-Path -Leaf $_.Key })
        Assert-True ($errors.Count -eq 0) "no exception extracting the pod's metadata ($($errors -join ', '))"
    }

    Step 'Restart: the pod and the radio are still repaired for both' {
        Restart-ScenarioWorld -SaveName $SaveName
        $podId2 = (Invoke-BridgeJson $A 'find EscapePod 1')[0].id
        Assert-Equal $podId $podId2 'the same pod after the restart'
        foreach ($player in $A, $B) {
            $pod = Wait-Until { if (Test-Repaired $player $podId) { $true } } -TimeoutSeconds 20
            Assert-True ([bool]$pod) "$player's pod is still repaired ($(Get-Health $player $podId) of $(Get-MaxHealth $player $podId))"
            $radioOk = Wait-Until { if (Test-Repaired $player $radio) { $true } } -TimeoutSeconds 20
            Assert-True ([bool]$radioOk) "$player's radio is still repaired ($(Get-Health $player $radio) of $(Get-MaxHealth $player $radio))"
        }
    }
}
catch {
    if ($script:ScenarioFailures.Count -eq 0) { Add-Failure $_.Exception.Message }
}
Complete-Scenario -Name 'PT2 PodRepairPersists' -Keep:$Keep
