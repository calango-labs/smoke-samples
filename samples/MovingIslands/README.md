# Moving Islands

From the [repository root](../../README.md), run `dotnet run --project samples/MovingIslands -c Release`. Use WASD to move, Space to jump and again in the air for a second jump, arrows to look around, R to restart and Escape to exit.

![The ranger rides the first platform](preview.jpg)

Ride the ferry, reach the higher ledge with the second jump, take the lift, cross the turning disc and the shuttle, and touch the red flag. A fall returns you to the last checkpoint with your gems. Restart returns everything to the start.

## How it works

- [Islands](Islands.cs) holds the rules. `AuthoredWorld` fills the scene and the static colliders from the cooked level, and the rules look objects up by semantic ID.
- [MovingPlatform](MovingPlatform.cs) reads its path from the level and drives a kinematic body. In each fixed step the platforms go first, then the character, then the physics world.
- `CoyoteTime` accepts a jump just after an edge. `MaxAirJumps` allows the second one.
- [FollowView](FollowView.cs) is a camera that stops short of geometry.
- `AnimatedCharacter` blends the idle, walk, run and jump clips of the character GLB.

## Change the level

`Assets/level.glb` owns every position, collider, checkpoint and gem. Nodes carry their data in glTF extras:

| Extra | Meaning |
| --- | --- |
| `semanticId` | The unique name the game looks up: `spawn`, `goal`, `rules`, `checkpoint.1`, `gem.1` and so on, without gaps in the numbers |
| `collision` | Adds a box around the mesh |
| `role` = `platform` | Moves by `travel` (metres) and back every `period` (seconds), offset by `phase`, or turns by `spin` (degrees per second) |
| `radius`, `checkpointRadius` | Reach of the goal and the checkpoints |

The height of `rules` is where a fall ends. The level is generated from [Level.cs](../../tools/MovingIslands.Authoring/Level.cs) and the Kenney models next to it. After a change, run this from the repository root. It also cooks the level into `Assets/world`.

```powershell
dotnet run --project tools/MovingIslands.Authoring -c Release
```

To build `player.glb` again, unpack KayKit Adventurers 2.0 and KayKit Character Animations 1.1 into one folder and add `-- <folder>` to the command. [Player.cs](../../tools/MovingIslands.Authoring/Player.cs) picks the character and the clips.

## Limits

The character loads from GLB through `Smoke.Assets.Authoring`, because the engine has no cooked character format yet. There is no sound. The characters, plants, gems, sign and flag are CC0 models by Kay Lousberg and Kenney. See [LICENSES](LICENSES.md).
