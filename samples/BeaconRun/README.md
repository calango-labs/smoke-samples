# Beacon Run

From the [repository root](../../README.md), run `dotnet run --project samples/BeaconRun -c Release`. Use WASD to fly horizontally and Q/E to descend or climb. R restarts and Escape exits.

Follow the gold beacon. Collect all three in sequence and check the progress bars and title after each one. The last beacon disappears on completion. Restart to return to the initial position with empty bars.

[Program.cs](Program.cs) uses Game.RunAsync, Scene, Camera.Follow and a rectangle overlay. [Course.cs](Course.cs) builds the environment and configures rendering. Movement is bounded by coordinates. The example uses proximity checks without a rigid-body simulation.
