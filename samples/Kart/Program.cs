using Kart;
using Smoke;

await Game.RunAsync<KartRace>(options =>
{
    options.Window.Title = KartRace.Title;
    options.Window.Width = 1280;
    options.Window.Height = 720;
});
