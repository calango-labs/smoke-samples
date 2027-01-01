# Smoke Samples

Official C# examples for [Smoke Engine](https://github.com/calango-labs/smoke-engine). Each program is a small 3D scene that runs without an editor or downloaded art.

## Sample gallery

| Example | What to look for |
| --- | --- |
| [Beacon Run](samples/BeaconRun/README.md) | Fly through three targets with a follow camera and progress HUD. |
| [Kart](samples/Kart/README.md) | Race three laps against the ghost of your best one, and drift for a boost. The circuit is a GLB file. |
| [Moving Islands](samples/MovingIslands/README.md) | Finish a low poly course with moving platforms, a double jump and an animated character. The level and character are GLB files. |
| [Third Person](samples/ThirdPerson/README.md) | Walk a physics course with a collision-aware camera, crouching and landing effects. |

## Requirements

Install Git and the .NET 11 SDK matching [global.json](global.json). Use Windows with a Vulkan 1.3+ driver for the interactive checks. Restore needs NuGet access. Builds and headless tests require no GPU. Native AOT publication on Windows also needs the Visual Studio C++ desktop tools and Windows SDK.

## Getting started

Use PowerShell 7 in a fresh parent folder. Setup creates a sibling checkout at the [compatible engine revision](eng/smoke-engine.version). If the directory already exists, it reports the current state and leaves your work untouched.

```powershell
git clone https://github.com/calango-labs/smoke-samples.git
cd smoke-samples
./eng/setup.ps1
```

## Build and test

```powershell
dotnet restore smoke-samples.slnx
dotnet build smoke-samples.slnx -c Release
dotnet test smoke-samples.slnx -c Release
```

## Run an example

Close one window before launching the next.

```powershell
dotnet run --project samples/BeaconRun -c Release
dotnet run --project samples/ThirdPerson -c Release
dotnet run --project samples/MovingIslands -c Release
dotnet run --project samples/Kart -c Release
```

## Use a local engine checkout

To use an existing checkout anywhere, skip setup and set the environment variable for this shell or override a single build.

```powershell
$env:SmokeEngineRoot = 'D:/dev/Smoke Engine'
dotnet build smoke-samples.slnx -c Release
dotnet build smoke-samples.slnx -c Release "-p:SmokeEngineRoot=../engine candidate"
```

Relative overrides resolve from this repository root. The default is `../smoke-engine`. Builds use local project references and never fetch or switch engine revisions. See [development](docs/development.md) for version updates, troubleshooting, publishing and adding examples.

## Add an example

Create a standalone project under `samples/`, document its controls and register it in the solution. Follow the [contribution steps](docs/development.md#add-an-example).

## License and history

[MIT](LICENSE), Calango Labs. The examples and ThirdPerson integration tests were extracted from [smoke-engine at a3fbaae](https://github.com/calango-labs/smoke-engine/tree/a3fbaae6dfb52f1c721d3ac6ed20bafd9c557b9a). Earlier history remains there under `samples/` and `tests/Integration/Smoke.Platform.Tests/`.
