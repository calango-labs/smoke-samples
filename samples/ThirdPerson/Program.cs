using Smoke;
using ThirdPerson;

await Game.RunAsync<Walk>(options =>
{
    options.Window.Title = "Third Person   |   WASD walk   Arrows orbit   C crouch   Space jump   F shoulder   PgUp/PgDn zoom   R reset";
    options.Window.Width = 1280;
    options.Window.Height = 720;
});
