namespace SCP294
{
    using System;
    using Exiled.API.Features;
    using MapEvents = Exiled.Events.Handlers.Map;
    using PlayerEvents = Exiled.Events.Handlers.Player;
    using ServerEvents = Exiled.Events.Handlers.Server;

    /// <summary>
    /// SCP-294, the anomalous drink vending machine. Built from primitive admin toys,
    /// hold a coin and press E for a random drink, pays with a coin, dispenses a cup item.
    /// </summary>
    public class Plugin : Plugin<Config>
    {
        public static Plugin Instance { get; private set; }

        public override string Name => "SCP294";
        public override string Prefix => "scp294";
        public override string Author => "stefa & Claude";
        public override Version Version => new(0, 4, 0);
        public override Version RequiredExiledVersion => new(9, 15, 0);

        private EventHandlers _handlers;

        public override void OnEnabled()
        {
            Instance = this;
            _handlers = new EventHandlers();

            MapEvents.Generated += _handlers.OnMapGenerated;
            ServerEvents.RestartingRound += _handlers.OnRestartingRound;
            PlayerEvents.UsingItem += _handlers.OnUsingItem;
            PlayerEvents.CancelledItemUse += _handlers.OnCancelledItemUse;
            PlayerEvents.ReceivingEffect += _handlers.OnReceivingEffect;
            PlayerEvents.UsingItemCompleted += _handlers.OnUsingItemCompleted;
            PlayerEvents.ChangedItem += _handlers.OnChangedItem;
            PlayerEvents.ChangingRole += _handlers.OnChangingRole;

            base.OnEnabled();
        }

        public override void OnDisabled()
        {
            MapEvents.Generated -= _handlers.OnMapGenerated;
            ServerEvents.RestartingRound -= _handlers.OnRestartingRound;
            PlayerEvents.UsingItem -= _handlers.OnUsingItem;
            PlayerEvents.CancelledItemUse -= _handlers.OnCancelledItemUse;
            PlayerEvents.ReceivingEffect -= _handlers.OnReceivingEffect;
            PlayerEvents.UsingItemCompleted -= _handlers.OnUsingItemCompleted;
            PlayerEvents.ChangedItem -= _handlers.OnChangedItem;
            PlayerEvents.ChangingRole -= _handlers.OnChangingRole;

            MachineManager.DestroyAll();
            _handlers = null;
            Instance = null;
            base.OnDisabled();
        }
    }
}
