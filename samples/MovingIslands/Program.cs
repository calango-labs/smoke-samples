using MovingIslands;
using Smoke;

await Game.RunAsync<Islands>(options =>
{
    options.Window.Title = Islands.Title;
    options.Window.Width = 1280;
    options.Window.Height = 720;
});
