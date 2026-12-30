using Smoke.Graphics.Abstractions;
using Smoke.Hosting;
using System.Numerics;

internal static class Course
{
    public static Entity CreateShip(GameScene scene)
    {
        Vector3 hull = new(.06f, .76f, .95f), jet = new(1, .32f, .08f);
        var ship = scene.Add(Primitives.Box(new(.66f, .38f, 2)), Vector3.Zero, hull);
        scene.Attach(ship, Primitives.Box(new(.44f, .24f, .72f)), new(0, .24f, -.1f), new(.04f, .12f, .26f));
        scene.Attach(ship, Primitives.Box(new(2.8f, .12f, .52f)), new(0, 0, .28f), hull);
        for (int i = 0; i < 2; i++)
            scene.Attach(ship, Primitives.Box(new(.25f, .22f, .48f)), new(i == 0 ? -1 : 1, 0, .58f), jet);
        return ship;
    }

    public static void Configure(IViewportRenderer renderer)
    {
        renderer.ShadowsEnabled = false;
        renderer.Atmosphere = new ViewportAtmosphere(
            new(.47f, .78f, .95f), new(.09f, .36f, .78f), 14, 85,
            new(.5f, .64f, .85f), new(.28f, .28f, .37f), toneMappingEnabled: true);
    }

    public static void Build(GameScene scene)
    {
        scene.Add(Primitives.Box(new(180, .5f, 180)), new(0, -.25f, 0), new(.025f, .13f, .23f));
        Vector3 foam = new(.13f, .45f, .54f);
        for (int z = -56; z <= 14; z += 2)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                scene.Add(Primitives.Box(new(.14f, .05f, 1)), new(side * 9, .02f, z), foam);
                if (z % 6 != 0) continue;
                scene.Add(Primitives.Box(new(.5f, 1, .5f)), new(side * 10, .5f, z), new(.1f, .2f, .34f));
                scene.Add(Primitives.Box(new(.52f, .2f, .52f)), new(side * 10, 1, z), new(1, .3f, .11f));
            }
        }
        var random = new Random(53);
        for (int i = 0; i < 180; i++)
        {
            float x = random.Next(-40, 41), z = random.Next(-80, 20);
            scene.Add(Primitives.Box(new(.4f + random.NextSingle() * 2, .02f, .08f)), new(x, .01f, z), foam);
            if (Math.Abs(x) < 15 || i % 2 != 0) continue;
            float height = random.Next(2, 12);
            scene.Add(Primitives.Box(new(5, height, 5)), new(x, height / 2, z), new(.09f, .21f, .3f));
            scene.Add(Primitives.Box(new(5, .35f, 5)), new(x, height, z), new(.18f, .56f, .48f));
        }
    }
}
