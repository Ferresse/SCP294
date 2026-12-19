namespace SCP294
{
    using System;
    using System.Collections.Generic;
    using Exiled.API.Features;
    using Exiled.API.Features.Pickups;
    using MEC;
    using UnityEngine;
    using LabAdminToy = LabApi.Features.Wrappers.AdminToy;
    using LabInteractable = LabApi.Features.Wrappers.InteractableToy;
    using LabLight = LabApi.Features.Wrappers.LightSourceToy;
    using LabPlayer = LabApi.Features.Wrappers.Player;
    using LabPrimitive = LabApi.Features.Wrappers.PrimitiveObjectToy;
    using LabText = LabApi.Features.Wrappers.TextToy;

    /// <summary>One SCP-294 machine in the world: its model parts and its state.</summary>
    public class Machine
    {
        private const string ColorReady = "#5DFF9A";
        private const string ColorBusy = "#FFD27A";
        private const string ColorError = "#FF5A4D";

        private readonly List<LabAdminToy> _parts = new();
        private LabText _display;
        private LabLight _light;
        private float _lightIntensity = 0.6f;

        private int _usesLeft;
        private bool _busy;
        private bool _broken;
        private bool _restocking;
        private CoroutineHandle _statusReset;

        public Machine(Vector3 origin, Quaternion rotation)
        {
            Origin = origin;
            Rotation = rotation;
            _usesLeft = Config.UsesBeforeRestock;
            Build();
            ShowStatus("READY", ColorReady);
        }

        private static Config Config => Plugin.Instance.Config;

        /// <summary>Floor point at the center of the machine.</summary>
        public Vector3 Origin { get; }

        /// <summary>Rotation of the machine; its front faces Rotation * forward.</summary>
        public Quaternion Rotation { get; }

        /// <summary>Point just in front of the machine at chest height, used for range checks.</summary>
        public Vector3 FrontPoint => ToWorld(new Vector3(0, 1f, 0.6f));

        public bool IsBroken => _broken;

        /// <summary>Where it was spawned, e.g. "Heavy / HczArmory (auto)". Shown by 'scp294 list'.</summary>
        public string Label { get; set; } = string.Empty;

        public Vector3 ToWorld(Vector3 local) => Origin + (Rotation * local);

        // ------------------------------------------------------------------ model

        private void Build()
        {
            foreach (ModelPart part in Config.Model)
            {
                try
                {
                    BuildPart(part);
                }
                catch (Exception e)
                {
                    Log.Error($"[SCP294] Could not build model part '{part.Name}': {e.Message}");
                }
            }
        }

        private void BuildPart(ModelPart part)
        {
            Vector3 pos = ToWorld(part.Position);
            Quaternion rot = Rotation * Quaternion.Euler(part.Rotation);
            string name = (part.Name ?? string.Empty).ToLowerInvariant();

            if (name == "use")
            {
                LabInteractable use = LabInteractable.Create(pos, rot, part.Size, null, false);
                use.Shape = AdminToys.InvisibleInteractableToy.ColliderShape.Box;
                use.InteractionDuration = 0f;
                use.OnInteracted += OnInteracted;
                use.Spawn();
                _parts.Add(use);
                return;
            }

            switch (part.Shape)
            {
                case PartShape.Keyboard:
                    BuildKeyboard(part);
                    break;

                case PartShape.Box:
                case PartShape.Cylinder:
                case PartShape.Sphere:
                {
                    Vector3 scale = part.Size;
                    PrimitiveType type = PrimitiveType.Cube;
                    if (part.Shape == PartShape.Cylinder)
                    {
                        type = PrimitiveType.Cylinder;
                        scale.y /= 2f; // Unity's cylinder is 2 units tall at scale 1.
                    }
                    else if (part.Shape == PartShape.Sphere)
                    {
                        type = PrimitiveType.Sphere;
                    }

                    LabPrimitive prim = LabPrimitive.Create(pos, rot, scale, null, false);
                    prim.Type = type;
                    prim.Color = ParseColor(part.Color);
                    prim.Flags = AdminToys.PrimitiveFlags.Visible | (part.Collidable ? AdminToys.PrimitiveFlags.Collidable : AdminToys.PrimitiveFlags.None);

                    prim.IsStatic = true;
                    prim.Spawn();
                    _parts.Add(prim);
                    break;
                }

                case PartShape.Text:
                {
                    LabText text = LabText.Create(pos, rot, part.Size, null, false);
                    if (name == "display")
                    {
                        // The screen's text is changed through Arguments (a synced list), so updates always reach players.
                        text.TextFormat = "{0}";
                        text.Arguments.Add(part.Text ?? string.Empty);
                        _display = text;
                    }
                    else
                    {
                        text.TextFormat = part.Text ?? string.Empty;
                    }

                    text.Spawn();
                    _parts.Add(text);
                    break;
                }

                case PartShape.Light:
                {
                    LabLight light = LabLight.Create(pos, rot, Vector3.one, null, false);
                    light.Color = ParseColor(part.Color);
                    light.Intensity = part.Intensity;
                    light.Range = part.Range;
                    light.Spawn();
                    if (name == "light")
                    {
                        _light = light;
                        _lightIntensity = part.Intensity;
                    }

                    _parts.Add(light);
                    break;
                }
            }
        }

        /// <summary>Builds key caps inside the part's area: rows of 10/9/7 keys (staggered), a space bar and a green enter key.</summary>
        private void BuildKeyboard(ModelPart part)
        {
            Quaternion partRot = Quaternion.Euler(part.Rotation);
            Quaternion worldRot = Rotation * partRot;
            float w = part.Size.x;
            float h = part.Size.y;
            float depth = Mathf.Max(0.005f, part.Size.z);
            float pitch = w / 10.4f;            // key spacing
            float key = pitch * 0.82f;          // key size
            float rowH = h / 4f;
            Color keyColor = ParseColor(part.Color);
            Color enterColor = ParseColor("#3FA34D");

            void Key(float x, float y, float width, Color color)
            {
                Vector3 local = part.Position + (partRot * new Vector3(x, y, 0));
                LabPrimitive k = LabPrimitive.Create(ToWorld(local), worldRot, new Vector3(width, rowH * 0.78f, depth), null, false);
                k.Type = PrimitiveType.Cube;
                k.Color = color;
                k.Flags = AdminToys.PrimitiveFlags.Visible;
                k.IsStatic = true;
                k.Spawn();
                _parts.Add(k);
            }

            int[] rows = { 10, 9, 7 };
            float[] shift = { 0f, 0.25f, 0.75f };
            for (int r = 0; r < rows.Length; r++)
            {
                float y = (h / 2f) - ((r + 0.5f) * rowH);
                for (int i = 0; i < rows[r]; i++)
                {
                    float x = (-w / 2f) + ((i + 0.5f + shift[r]) * pitch);
                    Key(x, y, key, keyColor);
                }
            }

            float bottom = (h / 2f) - (3.5f * rowH);
            Key(-pitch * 0.6f, bottom, pitch * 5.5f, keyColor);              // space bar
            Key((w / 2f) - (pitch * 1.3f), bottom, pitch * 2.1f, enterColor); // enter
        }

        public void Destroy()
        {
            Timing.KillCoroutines(_statusReset);
            foreach (LabAdminToy part in _parts)
            {
                try
                {
                    if (part is LabInteractable use)
                        use.OnInteracted -= OnInteracted;
                    if (!part.IsDestroyed)
                        part.Destroy();
                }
                catch (Exception)
                {
                    // already gone with the map
                }
            }

            _parts.Clear();
        }

        private static Color ParseColor(string hex) =>
            ColorUtility.TryParseHtmlString(hex ?? string.Empty, out Color c) ? c : Color.white;

        // ------------------------------------------------------------------ status display

        private void ShowStatus(string text, string color)
        {
            if (_display == null || _display.IsDestroyed)
                return;

            string value = $"<color={color}>{text}</color>";
            if (_display.Arguments.Count == 0)
                _display.Arguments.Add(value);
            else
                _display.Arguments[0] = value;
        }

        /// <summary>Shows a message on the screen for a few seconds, then goes back to the normal status.</summary>
        private void FlashStatus(string text, string color, float seconds = 3f)
        {
            ShowStatus(text, color);
            Timing.KillCoroutines(_statusReset);
            _statusReset = Timing.CallDelayed(seconds, RefreshStatus);
        }

        private void RefreshStatus()
        {
            if (_broken)
                ShowStatus("OUT OF ORDER", ColorError);
            else if (_restocking)
                ShowStatus("RESTOCKING", ColorBusy);
            else if (_busy)
                ShowStatus("DISPENSING...", ColorBusy);
            else
                ShowStatus("READY", ColorReady);
        }

        // ------------------------------------------------------------------ ordering

        private void OnInteracted(LabPlayer labPlayer)
        {
            Player player = Player.Get(labPlayer.ReferenceHub);
            if (player == null)
                return;

            bool holdingPayment = Config.PaymentItem == ItemType.None
                || (player.CurrentItem != null && player.CurrentItem.Type == Config.PaymentItem);

            if (!holdingPayment)
            {
                player.ShowHint(
                    $"<b>SCP-294</b>\nHold a <b>{Config.PaymentItem}</b> in your hand and press <b>E</b> for a drink.",
                    5);
                return;
            }

            DrinkConfig drink = Drinks.PickRandom();
            if (drink == null)
            {
                player.ShowHint("SCP-294 has nothing to pour.", 3);
                return;
            }

            Order(player, drink, null);
        }

        private bool CanServe(Player player)
        {
            if (!player.IsHuman)
            {
                player.ShowHint("SCP-294 doesn't respond to you.", 3);
                return false;
            }

            if (_broken)
            {
                player.ShowHint("SCP-294 is <color=#FF5A4D>OUT OF ORDER</color>.", 3);
                return false;
            }

            if (_restocking)
            {
                player.ShowHint("SCP-294 is restocking. Try again later.", 3);
                return false;
            }

            if (_busy)
            {
                player.ShowHint("SCP-294 is busy.", 3);
                return false;
            }

            if (MachineManager.IsOnCooldown(player, out float wait))
            {
                player.ShowHint($"Wait {Mathf.CeilToInt(wait)}s before ordering again.", 3);
                return false;
            }

            return true;
        }

        private void Order(Player player, DrinkConfig drink, Player bloodOf)
        {
            if (!CanServe(player))
                return;

            if (!TryPay(player))
            {
                FlashStatus("INSERT COIN", ColorError);
                player.ShowHint($"SCP-294 needs a <b>{Config.PaymentItem}</b> to make a drink.", 4);
                return;
            }

            MachineManager.SetCooldown(player);

            if (drink.Special == DrinkSpecial.BreakMachine)
            {
                Break();
                player.ShowHint(drink.Message, 5);
                return;
            }

            Dispense(player, drink, bloodOf);
        }

        /// <summary>Takes the payment item from the player's hand.</summary>
        private static bool TryPay(Player player)
        {
            if (Config.PaymentItem == ItemType.None)
                return true;

            if (player.CurrentItem == null || player.CurrentItem.Type != Config.PaymentItem)
                return false;

            player.RemoveItem(player.CurrentItem);
            return true;
        }

        private void Dispense(Player player, DrinkConfig drink, Player bloodOf)
        {
            _busy = true;
            _usesLeft--;
            ShowStatus("DISPENSING...", ColorBusy);

            string cupName = Drinks.CupName(drink, bloodOf);
            player.ShowHint($"SCP-294 starts pouring <b>{cupName}</b>...", Config.DispenseTime);

            Timing.CallDelayed(Config.DispenseTime, () =>
            {
                // Floats in front of the machine and drops to the floor.
                Pickup cup = Pickup.CreateAndSpawn(Config.CupItem, ToWorld(Config.CupSpawnOffset), Rotation);
                if (cup != null)
                    Cups.Register(cup.Serial, drink, bloodOf);

                _busy = false;
                if (_usesLeft <= 0)
                    StartRestock();
                else
                    RefreshStatus();
            });
        }

        private void StartRestock()
        {
            _restocking = true;
            RefreshStatus();
            Timing.CallDelayed(Config.RestockTime, () =>
            {
                _restocking = false;
                _usesLeft = Config.UsesBeforeRestock;
                RefreshStatus();
            });
        }

        private void Break()
        {
            _broken = true;
            RefreshStatus();
            Timing.RunCoroutine(FlickerAndDie());
        }

        private IEnumerator<float> FlickerAndDie()
        {
            for (int i = 0; i < 8; i++)
            {
                if (_light == null || _light.IsDestroyed)
                    yield break;

                _light.Intensity = i % 2 == 0 ? 0f : _lightIntensity * 1.5f;
                yield return Timing.WaitForSeconds(UnityEngine.Random.Range(0.05f, 0.25f));
            }

            if (_light != null && !_light.IsDestroyed)
                _light.Intensity = 0f;
        }

        /// <summary>Admin: refill uses and repair.</summary>
        public void Refill()
        {
            _broken = false;
            _restocking = false;
            _busy = false;
            _usesLeft = Config.UsesBeforeRestock;
            if (_light != null && !_light.IsDestroyed)
                _light.Intensity = _lightIntensity;
            RefreshStatus();
        }
    }
}
