# Development

## Check a revision

CI reads [the engine SHA](../eng/smoke-engine.version), checks out the public engine next to this repository and builds in Release. For a reproducible run, start in a fresh parent directory with no SmokeEngineRoot override, run the [setup steps](../README.md) and verify that `git -C ../smoke-engine status --short` is empty and `git -C ../smoke-engine rev-parse HEAD` matches the pin. Setup leaves existing directories untouched.

For a candidate use an absolute SmokeEngineRoot environment variable, then repeat restore, build, tests and each README's visual checks. Compare compiler errors, input, camera response and effects against the pinned run. Update only after the new SHA is available from the official remote. Replace the one line in the version file with its full lowercase SHA, check SDK compatibility and validate in a fresh workspace. To roll back, restore the previous SHA and repeat in another fresh workspace. Local changes in an existing checkout remain active regardless of the pin.

If the engine cannot be found, point SmokeEngineRoot to the checkout containing src/Smoke/Smoke.csproj. Check `dotnet --version` in both repositories if SDK resolution fails. For window failures check the driver with `vulkaninfo --summary`. Headless tests do not verify pixels.

## Native AOT and Beacon Run measurements

Run from the samples root on Windows x64.

```powershell
dotnet publish samples/ThirdPerson -c Release -r win-x64
dotnet publish samples/BeaconRun -c Release -r win-x64 -o work/default
dotnet publish samples/BeaconRun -c Release -r win-x64 -o work/minimal -p:SmokeVolumetricFog=false -p:SmokeGrass=false -p:SmokeVolumetricClouds=false
Get-Item work/*/BeaconRun.exe | Select-Object FullName,Length
$env:SMOKE_VULKAN_VALIDATION = '1'
$env:SMOKE_STARTUP_TIMING = '1'
./work/default/BeaconRun.exe
./work/minimal/BeaconRun.exe
```

Compare on the same device, SDK, engine revision and cache state. Record validation messages and startup times separately from executable size.

## Add an example

Create samples/Name with a standalone executable project, Program.cs and README. Follow BeaconRun's project reference and declare only the modules needed. Document controls, prerequisites, limitations, asset licenses and a manual check. Run `dotnet sln smoke-samples.slnx add samples/Name/Name.csproj`, build it alone, add focused headless tests where useful and update the index. Keep shared engine changes in smoke-engine.
