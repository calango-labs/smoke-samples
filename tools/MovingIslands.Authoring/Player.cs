namespace MovingIslands.Authoring;

/// <summary>Joins the KayKit ranger with the four clips the game plays.</summary>
internal static class Player
{
    // The ranger is 2.27 m tall with the hood. The game uses a 1.6 m capsule.
    private const double Scale = .7;

    /// <param name="packs">Holds the unpacked KayKit Adventurers 2.0 and KayKit Character Animations 1.1.</param>
    public static byte[] Build(string packs)
    {
        var ranger = new Glb(Path.Combine(packs, "KayKit_Adventurers_2.0_FREE", "Characters", "gltf", "Ranger.glb"));
        var clips = Path.Combine(packs, "KayKit_Character_Animations_1.1", "Animations", "gltf", "Rig_Medium");
        var general = new Glb(Path.Combine(clips, "Rig_Medium_General.glb"));
        var movement = new Glb(Path.Combine(clips, "Rig_Medium_MovementBasic.glb"));
        ranger.AddAnimation(general, "Idle_A", "Idle");
        ranger.AddAnimation(movement, "Walking_A", "Walk");
        ranger.AddAnimation(movement, "Running_A", "Run");
        ranger.AddAnimation(movement, "Jump_Idle", "Jump");
        var rig = ranger.Json["nodes"]!.AsArray().Single(node => (string?)node!["name"] == "Rig_Medium")!;
        rig["scale"] = new System.Text.Json.Nodes.JsonArray(Scale, Scale, Scale);
        return ranger.ToArray();
    }
}
