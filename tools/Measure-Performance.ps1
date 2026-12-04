param([int]$SampleSeconds = 30, [int]$WarmupSeconds = 10)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$exe = Join-Path $root 'dist\ChiikawaDesktopPets.exe'
$results = @()
foreach ($mode in @('Eco','Balanced','Active')) {
    $data = Join-Path $root "artifacts\profile-$mode"
    New-Item -ItemType Directory -Path $data -Force | Out-Null
    $fps = switch ($mode) { 'Eco' {15} 'Balanced' {30} 'Active' {60} }
    @{ performanceMode=$mode; renderFps=$fps; pauseOnFullscreen=$false } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $data 'settings.json')
    $report = Join-Path $data 'run.json'
    $duration = $WarmupSeconds + $SampleSeconds + 3
    $arguments = @('--data-dir',('"'+$data+'"'),'--exit-after',$duration,'--report',('"'+$report+'"'))
    $pet = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru -WindowStyle Hidden
    for ($second=0; $second -lt $WarmupSeconds; $second++) { Start-Sleep -Seconds 1 }
    $pet.Refresh()
    if ($pet.HasExited) { throw 'App exited before profiling. Close an existing instance first.' }
    $cpuStart = $pet.TotalProcessorTime.TotalSeconds
    $watch = [Diagnostics.Stopwatch]::StartNew(); $samples=@()
    for ($second=0; $second -lt $SampleSeconds; $second++) {
        Start-Sleep -Seconds 1; $pet.Refresh()
        if ($pet.HasExited) { throw 'Unexpected app exit while profiling.' }
        $samples += [pscustomobject]@{ elapsed=$watch.Elapsed.TotalSeconds; workingSetMiB=$pet.WorkingSet64/1MB; privateMiB=$pet.PrivateMemorySize64/1MB; handles=$pet.HandleCount; threads=$pet.Threads.Count }
    }
    $cpu=$pet.TotalProcessorTime.TotalSeconds-$cpuStart; $elapsed=$watch.Elapsed.TotalSeconds
    $result=[pscustomobject]@{ mode=$mode; durationSeconds=$elapsed; cpuSeconds=$cpu; oneCorePercent=100*$cpu/$elapsed;
        machineCpuPercent=100*$cpu/$elapsed/[Environment]::ProcessorCount; logicalProcessors=[Environment]::ProcessorCount;
        minWorkingSetMiB=($samples|Measure-Object workingSetMiB -Minimum).Minimum;
        maxWorkingSetMiB=($samples|Measure-Object workingSetMiB -Maximum).Maximum; samples=$samples }
    $result | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $data 'samples.json')
    $results += $result
    for ($second=0; $second -lt 10 -and !$pet.HasExited; $second++) { Start-Sleep -Seconds 1; $pet.Refresh() }
    if (!$pet.HasExited -or $pet.ExitCode -ne 0) { throw 'App did not exit cleanly after profiling.' }
    Write-Host ('{0}: {1:N3}% machine CPU / {2:N3}% of one core, working set {3:N1}–{4:N1} MiB, clean exit' -f $mode,$result.machineCpuPercent,$result.oneCorePercent,$result.minWorkingSetMiB,$result.maxWorkingSetMiB)
}
$results | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $root 'artifacts\performance-final.json')
