# Development

## Check a version

CI restores the pinned `Calango.Smoke` version from [Directory.Packages.props](../Directory.Packages.props) and builds in Release. For a reproducible run, start in a clean checkout with no local NuGet overrides and run the [build and test steps](../README.md).

To test a newer engine package, update the `SmokeVersion` property in `Directory.Packages.props`, then repeat restore, build, tests and each README's visual checks. Compare compiler errors, input, camera response and effects against the previous version. To roll back, restore the previous version and repeat restore, build and tests.

Check `dotnet --version` if SDK resolution fails. For window failures check the driver with `vulkaninfo --summary`. Headless tests do not verify pixels.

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

Create samples/Name with a standalone executable project, Program.cs and README. Follow BeaconRun's `Calango.Smoke` package reference and declare only the features needed. Document controls, prerequisites, limitations, asset licenses and a manual check. Run `dotnet sln smoke-samples.slnx add samples/Name/Name.csproj`, build it alone, add focused headless tests where useful and update the index. Keep shared engine changes in smoke-engine.

The authoring tools and tests use [Authoring.props](../tools/Authoring.props) to load the GLB importer from the matching Calango.Smoke.Cli package. Check the assembly path when upgrading the CLI. The four games use only the runtime package.
