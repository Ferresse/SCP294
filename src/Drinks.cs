namespace SCP294
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using CustomPlayerEffects;
    using Exiled.API.Enums;
    using Exiled.API.Features;
    using Exiled.API.Features.Roles;
    using MEC;
    using PlayerRoles.FirstPersonControl;

    /// <summary>Turns typed orders into drinks, and applies a drink when it is drunk.</summary>
    public static class Drinks
    {
        private static readonly System.Random Rng = new();
        private static readonly string[] Fillers = { "a cup of ", "cup of ", "a glass of ", "glass of ", "a mug of ", "mug of ", "some ", "a ", "an ", "the " };

        private static Config Config => Plugin.Instance.Config;

        /// <summary>Lower-case, trimmed, single spaces, without "a cup of" etc.</summary>
        public static string Clean(string input)
        {
            string s = Regex.Replace((input ?? string.Empty).Trim().ToLowerInvariant(), @"\s+", " ");
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (string filler in Fillers)
                {
                    if (s.StartsWith(filler) && s.Length > filler.Length)
                    {
                        s = s.Substring(filler.Length);
                        changed = true;
                    }
                }
            }

            return s.Length > 48 ? s.Substring(0, 48) : s;
        }

        /// <summary>Comparison key: letters and digits only ("SCP-207" == "scp 207" == "scp207").</summary>
        private static string Key(string s) => new((s ?? string.Empty).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

        public static bool TryMatch(string order, out DrinkConfig drink, out Player bloodOf)
        {
            drink = null;
            bloodOf = null;
            string clean = Clean(order);
            if (clean.Length == 0)
                return false;

            // "blood of <player>"
            Match m = Regex.Match(clean, @"^(?:blood of|blood from) (.+)$");
            if (m.Success)
            {
                Player target = Player.Get(m.Groups[1].Value);
                if (target != null && target.IsAlive && target.IsHuman)
                {
                    drink = Config.Drinks.FirstOrDefault(d => d.Names.Any(n => Key(n) == "blood"));
                    bloodOf = target;
                    return drink != null;
                }

                return false;
            }

            string key = Key(clean);
            if (key.Length == 0)
                return false;

            // Exact match on any name.
            drink = Config.Drinks.FirstOrDefault(d => d.Names.Any(n => Key(n) == key));
            if (drink != null)
                return true;

            // Forgive small typos: 1 wrong letter for short words, 2 for longer ones.
            int allowed = key.Length <= 4 ? 0 : key.Length <= 7 ? 1 : 2;
            int best = int.MaxValue;
            foreach (DrinkConfig d in Config.Drinks)
            {
                foreach (string name in d.Names)
                {
                    int dist = Distance(key, Key(name));
                    if (dist < best)
                    {
                        best = dist;
                        drink = d;
                    }
                }
            }

            if (best <= allowed)
                return true;

            drink = null;
            return false;
        }

        /// <summary>Weighted random drink (RandomWeight), used when someone presses E with a coin.</summary>
        public static DrinkConfig PickRandom()
        {
            List<DrinkConfig> pool = Config.Drinks.Where(d => d.RandomWeight > 0).ToList();
            int total = pool.Sum(d => d.RandomWeight);
            if (total <= 0)
                return null;

            int roll = Rng.Next(total);
            foreach (DrinkConfig d in pool)
            {
                if (roll < d.RandomWeight)
                    return d;
                roll -= d.RandomWeight;
            }

            return pool[pool.Count - 1];
        }

        public static string CupName(DrinkConfig drink, Player bloodOf) =>
            bloodOf != null ? $"Cup of {bloodOf.Nickname}'s blood" : $"Cup of {drink.Names.FirstOrDefault() ?? "something"}";

        private static int Distance(string a, string b)
        {
            int[,] d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++)
                d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++)
                d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                }
            }

            return d[a.Length, b.Length];
        }

        // ------------------------------------------------------------------ drinking

        public static void Apply(Player p, DrinkConfig drink, Player bloodOf)
        {
            if (drink.BackfireChance > 0 && Rng.NextDouble() < drink.BackfireChance)
            {
                p.EnableEffect(EffectType.Bleeding, 5f, true);
                p.Hurt(Config.BackfireDamage, "Drank their own blood from SCP-294");
                p.ShowHint("<color=#FF5A4D>The cup was full of your own blood!</color>", 4);
                return;
            }

            if (drink.Kill)
            {
                p.Kill(string.IsNullOrEmpty(drink.DeathReason) ? "Drank something lethal from SCP-294." : drink.DeathReason);
                return;
            }

            if (drink.Heal > 0)
                p.Heal(drink.Heal);
            if (drink.Damage > 0)
                p.Hurt(drink.Damage, "Drank something nasty from SCP-294");

            foreach (DrinkEffect effect in drink.Effects)
                ApplyEffect(p, effect);

            string message = drink.Message;

            if (bloodOf != null && bloodOf.IsConnected)
            {
                message = $"It tastes like {ZoneName(bloodOf.Zone)}... {bloodOf.Nickname} is somewhere there.";
                if (bloodOf.IsAlive)
                {
                    bloodOf.Hurt(15, "Someone drank their blood through SCP-294");
                    bloodOf.ShowHint("<color=#FF5A4D>You feel a sharp pain... someone is drinking your blood.</color>", 4);
                }
            }

            switch (drink.Special)
            {
                case DrinkSpecial.Explode:
                    Timing.CallDelayed(0.5f, () =>
                    {
                        if (p.IsAlive)
                            p.Explode();
                    });
                    break;
                case DrinkSpecial.Nitroglycerin:
                    Timing.RunCoroutine(Nitroglycerin(p, drink.SpecialDuration > 0 ? drink.SpecialDuration : 10));
                    break;
                case DrinkSpecial.Voices:
                    PrivateAudio.PlayToPlayer(p, "voices", drink.SpecialDuration > 0 ? drink.SpecialDuration : 30, 1f);
                    break;
            }

            if (!string.IsNullOrEmpty(message))
                p.ShowHint(message, 4);
        }

        private static void ApplyEffect(Player p, DrinkEffect effect)
        {
            // SCP-207 / anti-207 stack like the real drinks; other effects just refresh.
            if ((effect.Type == EffectType.Scp207 || effect.Type == EffectType.AntiScp207)
                && p.TryGetEffect(effect.Type, out StatusEffectBase current) && current.IsEnabled)
            {
                byte stacked = (byte)Math.Min(255, current.Intensity + effect.Intensity);
                p.EnableEffect(effect.Type, stacked, effect.Duration, false);
                return;
            }

            p.EnableEffect(effect.Type, effect.Intensity, effect.Duration, true);
        }

        private static IEnumerator<float> Nitroglycerin(Player p, float duration)
        {
            for (float t = 0; t < duration; t += 0.25f)
            {
                if (!p.IsConnected || !p.IsAlive)
                    yield break;

                if (p.Role is FpcRole fpc && fpc.MoveState == PlayerMovementState.Sprinting)
                {
                    p.Explode();
                    yield break;
                }

                yield return Timing.WaitForSeconds(0.25f);
            }

            if (p.IsConnected && p.IsAlive)
                p.ShowHint("The nitroglycerin settles. You can run again.", 3);
        }

        public static string ZoneName(ZoneType zone) => zone switch
        {
            ZoneType.LightContainment => "Light Containment",
            ZoneType.HeavyContainment => "Heavy Containment",
            ZoneType.Entrance => "the Entrance Zone",
            ZoneType.Surface => "the Surface",
            ZoneType.Pocket => "the Pocket Dimension",
            _ => "somewhere unknown",
        };
    }
}
