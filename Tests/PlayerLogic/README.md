# Player timing regression checks

Run with .NET SDK 8 or newer:

    dotnet run --project Tests/PlayerLogic/PlayerLogic.csproj

These dependency-free checks execute the production jump-buffer and attack-timing
state directly. They cover input buffering, ledge grace, repeated input, landing,
cancellation, windup, cooldown, animation-event deduplication and frame-rate variation.
They do not replace Unity Play Mode tests of physics, animation or prefab integration.
