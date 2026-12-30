# Third Person

From the [repository root](../../README.md), run `dotnet run --project samples/ThirdPerson -c Release`. Use WASD to move, arrows to orbit, F to swap shoulders, Page Up/Down to zoom, C to crouch, Space to jump, R to reset and Escape to exit.

Release C under the low roof and check that the character stands only after leaving it. Back up to the wall and change shoulders. The camera should pull in. Jump in open space and look for one landing burst. Reset and check that effects clear.

[Walk](Walk.cs) buffers jump edges until a fixed step and adjusts the CharacterController capsule while keeping the feet fixed. [Orbit](Orbit.cs) sweeps the final camera offset including shoulder and shake. [Impact](Impact.cs) combines particles with optional camera impulses. [Course](Course.cs) defines the static test geometry. Moving platforms and animated characters are outside this example.
