namespace SCP294
{
    using System.Collections.Generic;
    using System.ComponentModel;
    using Exiled.API.Enums;
    using Exiled.API.Interfaces;
    using UnityEngine;

    public class Config : IConfig
    {
        [Description("Whether the plugin is enabled.")]
        public bool IsEnabled { get; set; } = true;

        [Description("Whether debug logs are shown.")]
        public bool Debug { get; set; } = false;

        [Description("One machine spawns in each of these zones, in a random room from its list (rooms missing from the map are skipped).")]
        public List<RoomType> LightRooms { get; set; } = new()
        {
            RoomType.Lcz914,          // SCP-914
            RoomType.LczToilets,      // outside the toilets (WC-00)
            RoomType.LczArmory,       // next to the armory doors
            RoomType.LczCheckpointA,  // elevators
            RoomType.LczCheckpointB,
            RoomType.Lcz330,          // Test Chamber 1 / candy room
        };

        public List<RoomType> HeavyRooms { get; set; } = new()
        {
            RoomType.HczArmory,
            RoomType.HczElevatorA,    // elevators
            RoomType.HczElevatorB,
            RoomType.HczHid,          // Micro-HID room
            RoomType.Hcz127,          // SCP-127 containment
            RoomType.HczEzCheckpointA, // Entrance checkpoints
            RoomType.HczEzCheckpointB,
        };

        public List<RoomType> EntranceRooms { get; set; } = new()
        {
            // Every Entrance room except the evacuation shelter (EzShelter) and the collapsed tunnel (EzCollapsedTunnel).
            RoomType.EzCafeteria,
            RoomType.EzCheckpointHallwayA,
            RoomType.EzCheckpointHallwayB,
            RoomType.EzChef,
            RoomType.EzConference,
            RoomType.EzCrossing,
            RoomType.EzCurve,
            RoomType.EzDownstairsPcs,
            RoomType.EzGateA,
            RoomType.EzGateB,
            RoomType.EzIntercom,
            RoomType.EzPcs,
            RoomType.EzSmallrooms,
            RoomType.EzStraight,
            RoomType.EzStraightColumn,
            RoomType.EzTCross,
            RoomType.EzUpstairsPcs,
            RoomType.EzVent,
        };

        public List<RoomType> SurfaceRooms { get; set; } = new() { RoomType.Surface };

        [Description("Exact machine spots saved with 'scp294 savespot'. If a chosen room has saved spots, one of them is used; otherwise the machine is placed automatically against a free wall.")]
        public List<SpawnPoint> SpawnPoints { get; set; } = new();

        [Description("Spawn a coin on the floor in front of each machine.")]
        public bool SpawnCoin { get; set; } = true;

        [Description("Item each order costs (taken from the inventory). Set to None to make drinks free.")]
        public ItemType PaymentItem { get; set; } = ItemType.Coin;

        [Description("Drinks a machine can make before it needs to restock, and how long restocking takes (seconds).")]
        public int UsesBeforeRestock { get; set; } = 10;
        public float RestockTime { get; set; } = 180;

        [Description("Seconds a player must wait between orders, and how long dispensing takes.")]
        public float OrderCooldown { get; set; } = 5;
        public float DispenseTime { get; set; } = 4;

                [Description("Where the cup appears: (right, up, forward) from the machine's floor center. It floats in front of the machine and falls to the floor.")]
        public Vector3 CupSpawnOffset { get; set; } = new Vector3(0, 1.0f, 0.8f);

        [Description("Item type used for the cup (its model is what players hold). The drink is decided by the plugin, not by this item.")]
        public ItemType CupItem { get; set; } = ItemType.SCP207;

        [Description("Seconds the 'holding: Cup of ...' hint is shown when a cup is equipped.")]
        public float CupHintDuration { get; set; } = 4;

        [Description("Damage taken when a drink backfires (the cup turns out to be your own blood). Each drink sets its own backfire_chance (0-1).")]
        public float BackfireDamage { get; set; } = 25;

        [Description("The machine model, built from simple shapes. Position = (right, up, forward) from the machine's floor center in meters, Rotation = degrees, Size = meters. Shapes: Box, Cylinder, Sphere, Text, Light, Keyboard. Special names: display (status text), light (glow), use (press-E zone).")]
        public List<ModelPart> Model { get; set; } = ModelPart.Defaults();

        [Description("Every drink the machine knows. names = what players can type (first one is the display name). effects use EXILED EffectType names. special: None, Explode, Nitroglycerin, BreakMachine, Voices.")]
        public List<DrinkConfig> Drinks { get; set; } = DrinkConfig.Defaults();
    }

    public class SpawnPoint
    {
        public RoomType Room { get; set; }
        public Vector3 Position { get; set; }
        public float Yaw { get; set; }
    }

    public enum PartShape
    {
        Box,
        Cylinder,
        Sphere,
        Text,
        Light,
        Keyboard,
    }

    public class ModelPart
    {
        public string Name { get; set; } = "part";
        public PartShape Shape { get; set; } = PartShape.Box;
        public Vector3 Position { get; set; }
        public Vector3 Rotation { get; set; }
        public Vector3 Size { get; set; } = Vector3.one;
        public string Color { get; set; } = "#FFFFFF";
        public bool Collidable { get; set; }
        public string Text { get; set; } = string.Empty;
        public float Intensity { get; set; } = 1;
        public float Range { get; set; } = 1;

        private static ModelPart Box(string name, float x, float y, float z, float w, float h, float d, string color, bool collide = false, float rotX = 0) =>
            new() { Name = name, Shape = PartShape.Box, Position = new Vector3(x, y, z), Size = new Vector3(w, h, d), Color = color, Collidable = collide, Rotation = new Vector3(rotX, 0, 0) };

        // Text faces the player standing in front of the machine (rotated 180 deg so it isn't mirrored).
        private static ModelPart Label(string name, float x, float y, float z, float scale, string text, float rotX = 0) =>
            new() { Name = name, Shape = PartShape.Text, Position = new Vector3(x, y, z), Size = new Vector3(scale, scale, scale), Text = text, Rotation = new Vector3(rotX, 180, 0) };

        public static List<ModelPart> Defaults() => new()
        {
            // Body (the machine faces +forward, i.e. toward the player).
            Box("body", 0, 1.04f, 0, 0.90f, 1.92f, 0.68f, "#7D8187", collide: true),
            Box("base", 0, 0.04f, 0, 0.94f, 0.08f, 0.72f, "#2B2B2B", collide: true),
            Box("front_panel", 0, 1.10f, 0.35f, 0.80f, 1.60f, 0.02f, "#9AA0A6"),
            Box("header", 0, 1.84f, 0.37f, 0.80f, 0.22f, 0.03f, "#E9E2CF"),
            Box("brand_strip", 0, 0.40f, 0.365f, 0.80f, 0.10f, 0.02f, "#4A4F55"),
            Box("alcove", 0, 0.88f, 0.367f, 0.36f, 0.38f, 0.012f, "#0B0B0B"),
            Box("screen", 0.12f, 1.53f, 0.37f, 0.36f, 0.12f, 0.03f, "#0F3D24"),
            Box("keypad", 0.12f, 1.30f, 0.375f, 0.42f, 0.26f, 0.04f, "#151515", rotX: -12),
            Box("coin_slot", -0.25f, 1.45f, 0.37f, 0.06f, 0.14f, 0.03f, "#111111"),
            Box("button", -0.25f, 1.27f, 0.38f, 0.08f, 0.08f, 0.05f, "#B3261E"),
            Box("tray", 0, 0.70f, 0.40f, 0.38f, 0.03f, 0.10f, "#3A3A3A"),

            // Keyboard: real key caps generated inside this area (3 letter rows + space bar + green enter key).
            new() { Name = "keyboard", Shape = PartShape.Keyboard, Position = new Vector3(0.12f, 1.3057f, 0.4019f), Rotation = new Vector3(-12, 0, 0), Size = new Vector3(0.38f, 0.22f, 0.012f), Color = "#D9D9D9" },

            // Labels.
            Label("label_title", 0, 1.84f, 0.388f, 0.05f, "<b>SCP-294</b>"),
            Label("display", 0.12f, 1.53f, 0.388f, 0.03f, "READY"),
            Label("label_coin", -0.25f, 1.57f, 0.362f, 0.035f, "<color=#000000><b>COIN</b></color>"),
            Label("label_brand", 0, 0.40f, 0.377f, 0.02f, "ANOMALOUS BEVERAGES"),
            Label("label_use", 0, 1.12f, 0.362f, 0.015f, "HOLD A COIN + PRESS [E]"),

            // Warm glow in the alcove.
            new() { Name = "light", Shape = PartShape.Light, Position = new Vector3(0, 1.0f, 0.30f), Color = "#FFD27A", Intensity = 0.6f, Range = 1.2f },

            // Invisible press-E zone covering the front.
            new() { Name = "use", Shape = PartShape.Box, Position = new Vector3(0, 1.0f, 0.45f), Size = new Vector3(0.9f, 1.6f, 0.25f) },
        };
    }

    public enum DrinkSpecial
    {
        None,
        Explode,
        Nitroglycerin,
        BreakMachine,
        Voices,
    }

    public class DrinkEffect
    {
        public EffectType Type { get; set; }
        public byte Intensity { get; set; } = 1;
        public float Duration { get; set; }
    }

    public class DrinkConfig
    {
        public List<string> Names { get; set; } = new();
        public string Message { get; set; } = string.Empty;
        public string LiquidColor { get; set; } = "#6B3F1D";
        public float Heal { get; set; }
        public float Damage { get; set; }
        public bool Kill { get; set; }
        public string DeathReason { get; set; } = string.Empty;
        public List<DrinkEffect> Effects { get; set; } = new();
        public DrinkSpecial Special { get; set; } = DrinkSpecial.None;
        public float SpecialDuration { get; set; }
        public float BackfireChance { get; set; }

        [Description("How likely this drink is when someone presses E with a coin. All drinks default to the same weight (10); 0 = never.")]
        public int RandomWeight { get; set; } = 10;

        private static DrinkEffect E(EffectType type, float duration, byte intensity = 1) => new() { Type = type, Duration = duration, Intensity = intensity };

        public static List<DrinkConfig> Defaults() => new()
        {
            new() { Names = { "Water", "H2O", "Mineral water", "Soda water" }, Message = "Well, that was refreshing.", LiquidColor = "#BFE3FF", Heal = 20 },
            new() { Names = { "Coffee", "Espresso", "Latte", "Cappuccino", "Cup of joe" }, Message = "Hot and bitter. You feel awake.", LiquidColor = "#3B2314", Effects = { E(EffectType.Invigorated, 30) } },
            new() { Names = { "Tea", "Green tea", "Black tea" }, Message = "A calm, warm cup of tea.", LiquidColor = "#9C6B2F", Heal = 10, Effects = { E(EffectType.Invigorated, 20) } },
            new() { Names = { "Hot chocolate", "Cocoa", "Chocolate" }, Message = "Sweet and warm. Just like home.", LiquidColor = "#5A3520", Heal = 25 },
            new() { Names = { "Milk" }, Message = "It's milk. Good for your bones.", LiquidColor = "#F7F7F2", Heal = 15 },
            new() { Names = { "Cola", "Coke", "Soda", "SCP-207", "207" }, Message = "Cold and fizzy. Your legs feel restless.", LiquidColor = "#2B1208", BackfireChance = 0.25f, Effects = { E(EffectType.Scp207, 0) } },
            new() { Names = { "Anti-cola", "Anti cola", "SCP-207b", "Anti-207" }, Message = "It tastes... backwards.", LiquidColor = "#6A2BA8", BackfireChance = 0.25f, Effects = { E(EffectType.AntiScp207, 0) } },
            new() { Names = { "Energy drink", "Red bull", "Monster", "Speed" }, Message = "You could run a marathon!", LiquidColor = "#D4F542", BackfireChance = 0.15f, Effects = { E(EffectType.MovementBoost, 20, 20) } },
            new() { Names = { "Courage", "Bravery", "Liquid courage" }, Message = "You feel unstoppable.", LiquidColor = "#E0A030", BackfireChance = 0.3f, Effects = { E(EffectType.DamageReduction, 20, 40) } },
            new() { Names = { "Health", "Medicine", "Pertinent medical knowledge", "Healing potion" }, Message = "Suddenly you know exactly how to patch yourself up.", LiquidColor = "#D9F2E6", Heal = 50, BackfireChance = 0.25f },
            new() { Names = { "Invisibility", "Ghost", "Nothing" }, Message = "You look down... and see nothing.", LiquidColor = "#E8F4FF", BackfireChance = 0.35f, Effects = { E(EffectType.Invisible, 10) } },
            new() { Names = { "Happiness", "Joy", "Rainbow" }, Message = "Everything tastes like rainbows.", LiquidColor = "#FF6EC7", Heal = 10, Effects = { E(EffectType.RainbowTaste, 30), E(EffectType.Invigorated, 15) } },
            new() { Names = { "Beer", "Alcohol", "Vodka", "Whiskey", "Wine" }, Message = "Woah. The room is spinning.", LiquidColor = "#E2A73B", Heal = 10, Effects = { E(EffectType.Concussed, 15), E(EffectType.BodyshotReduction, 15, 1) } },
            new() { Names = { "Sleep", "Sleeping pills", "Melatonin" }, Message = "So... tired...", LiquidColor = "#3A3F6B", Effects = { E(EffectType.Blinded, 5), E(EffectType.Ensnared, 5) } },
            new() { Names = { "Liquid nitrogen", "Nitrogen", "Ice", "Cold" }, Message = "Your insides freeze solid.", LiquidColor = "#DFF6FF", Damage = 20, Effects = { E(EffectType.Hypothermia, 10), E(EffectType.Slowness, 10, 40) } },
            new() { Names = { "Radioactive", "Radiation", "Uranium", "Plutonium" }, Message = "It glows. You probably shouldn't have drunk that.", LiquidColor = "#5DFF5D", Effects = { E(EffectType.Decontaminating, 8) } },
            new() { Names = { "Mercury", "Poison", "Cyanide" }, Message = "Metallic... you don't feel so good.", LiquidColor = "#B8B8C8", Effects = { E(EffectType.Poisoned, 20) } },
            new() { Names = { "Sadness", "Tears", "Grief", "Despair" }, Message = "Warm and salty... and now you can hear them.", LiquidColor = "#8FB3D9", Special = DrinkSpecial.Voices, SpecialDuration = 30 },
            new() { Names = { "Blood" }, Message = "Thick, warm and metallic. Disgusting.", LiquidColor = "#7A0A0A", Damage = 5, Effects = { E(EffectType.Stained, 10) } },
            new() { Names = { "Lava", "Magma", "Molten iron" }, Message = string.Empty, LiquidColor = "#FF4500", Kill = true, DeathReason = "Drank lava from SCP-294." },
            new() { Names = { "Acid", "Sulfuric acid", "Hydrochloric acid" }, Message = string.Empty, LiquidColor = "#C6FF4D", Kill = true, DeathReason = "Drank acid from SCP-294." },
            new() { Names = { "Bleach", "Cleaning product", "Ammonia" }, Message = string.Empty, LiquidColor = "#F2F7FF", Kill = true, DeathReason = "Drank bleach from SCP-294." },
            new() { Names = { "Explosive", "TNT", "Gunpowder" }, Message = "That was a mistake.", LiquidColor = "#55330F", Special = DrinkSpecial.Explode },
            new() { Names = { "Nitroglycerin", "Nitro" }, Message = "Whatever you do... don't run.", LiquidColor = "#F5E6A0", Special = DrinkSpecial.Nitroglycerin, SpecialDuration = 10 },
            new() { Names = { "SCP-294", "294", "Itself" }, Message = "The machine shudders violently. You hear something break inside.", LiquidColor = "#222222", Special = DrinkSpecial.BreakMachine },
        };
    }
}
