namespace SCP294
{
    using System.Collections.Generic;
    using Exiled.API.Enums;
    using Exiled.API.Extensions;
    using Exiled.API.Features;
    using Exiled.Events.EventArgs.Player;

    public class EventHandlers
    {
        /// <summary>Players (by id) currently drinking an SCP-294 cup.</summary>
        private static readonly HashSet<int> DrinkingCup = new();

        private static Config Config => Plugin.Instance.Config;

        public void OnMapGenerated()
        {
            MachineManager.DestroyAll();
            Cups.Clear();
            PrivateAudio.Reset();
            MachineManager.SpawnRoundMachines();
        }

        public void OnRestartingRound()
        {
            DrinkingCup.Clear();
            MachineManager.DestroyAll();
            Cups.Clear();
            PrivateAudio.Reset();
        }

        public void OnUsingItem(UsingItemEventArgs ev)
        {
            if (ev.Usable != null && Cups.TryGet(ev.Usable.Serial, out _, out _))
                DrinkingCup.Add(ev.Player.Id);
        }

        public void OnCancelledItemUse(CancelledItemUseEventArgs ev) => DrinkingCup.Remove(ev.Player.Id);

        /// <summary>
        /// The cup is really a cola can, and cola applies SCP-207 halfway through drinking (before the drink is "completed").
        /// Block that while a cup is being drunk; our own drink (which may itself be cola) is applied afterwards.
        /// </summary>
        public void OnReceivingEffect(ReceivingEffectEventArgs ev)
        {
            if (ev.Player == null || !DrinkingCup.Contains(ev.Player.Id) || ev.Effect == null)
                return;

            if (ev.Effect.TryGetEffectType(out EffectType type) && (type == EffectType.Scp207 || type == EffectType.AntiScp207))
                ev.IsAllowed = false;
        }

        /// <summary>Drinking a cup: cancel the base item's own effect and apply the drink instead.</summary>
        public void OnUsingItemCompleted(UsingItemCompletedEventArgs ev)
        {
            if (ev.Item == null || !Cups.TryGet(ev.Item.Serial, out DrinkConfig drink, out Player bloodOf))
                return;

            DrinkingCup.Remove(ev.Player.Id);
            ev.IsAllowed = false;
            Cups.Remove(ev.Item.Serial);
            ev.Player.RemoveItem(ev.Item);
            Drinks.Apply(ev.Player, drink, bloodOf);
        }

        public void OnChangedItem(ChangedItemEventArgs ev)
        {
            if (ev.Item == null || Config.CupHintDuration <= 0)
                return;

            if (Cups.TryGet(ev.Item.Serial, out DrinkConfig drink, out Player bloodOf))
                ev.Player.ShowHint($"Holding: <b>{Drinks.CupName(drink, bloodOf)}</b>\n<size=70%>from SCP-294. Use it to drink.</size>", Config.CupHintDuration);
        }

        public void OnChangingRole(ChangingRoleEventArgs ev)
        {
            if (ev.Player == null)
                return;

            DrinkingCup.Remove(ev.Player.Id);
            PrivateAudio.StopFor(ev.Player);
        }
    }
}
