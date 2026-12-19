namespace SCP294
{
    using System;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using CommandSystem;
    using Exiled.API.Features;
    using Exiled.API.Features.Items;
    using Exiled.Permissions.Extensions;
    using UnityEngine;

    /// <summary>Admin command: scp294 spawn | savespot | remove | reload | refill | list | give &lt;drink&gt;.</summary>
    [CommandHandler(typeof(RemoteAdminCommandHandler))]
    public class AdminCommand : ICommand, IUsageProvider
    {
        private const string Help =
            "scp294 spawn - place a machine where you look (against a wall if one is close)\n" +
            "scp294 savespot - same as spawn, and prints a spawn_points entry to paste into the config\n" +
            "scp294 remove - delete the nearest machine (within 5 m)\n" +
            "scp294 reload - rebuild all machines from the model in the config (run 'reload configs' first)\n" +
            "scp294 refill - repair and refill all machines\n" +
            "scp294 list - list this round's machines (zone / room)\n" +
            "scp294 tp <number> - teleport to a machine from the list\n" +
            "scp294 give <drink> - give yourself a cup";

        public string Command => "scp294";
        public string[] Aliases => new[] { "294" };
        public string Description => "SCP-294 admin tools.";
        public string[] Usage => new[] { "spawn/savespot/remove/reload/refill/list/tp/give" };

        public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
        {
            try
            {
                bool ok = Run(arguments, sender, out response);
                Echo(sender, response, ok);
                return ok;
            }
            catch (Exception e)
            {
                Log.Error($"[SCP294] 'scp294' command failed: {e}");
                response = $"Error: {e.Message} (details in the server console)";
                Echo(sender, response, false);
                return false;
            }
        }

        private static bool Run(ArraySegment<string> arguments, ICommandSender sender, out string response)
        {
            if (!sender.CheckPermission("scp294.admin"))
            {
                response = "You need the scp294.admin permission.";
                return false;
            }

            string sub = arguments.Count > 0 ? arguments.ElementAt(0).ToLowerInvariant() : "help";
            Player player = Player.Get(sender);

            switch (sub)
            {
                case "spawn":
                case "savespot":
                {
                    if (player == null)
                    {
                        response = "Run this in game.";
                        return false;
                    }

                    MachineManager.TryGetPlacement(player, out Vector3 floor, out Quaternion rotation);
                    MachineManager.Spawn(floor, rotation);

                    if (sub == "spawn")
                    {
                        response = "SCP-294 placed.";
                        return true;
                    }

                    Room room = Room.Get(floor);
                    if (room == null)
                    {
                        response = "Machine placed, but this spot isn't inside a room, so it can't be saved.";
                        return false;
                    }

                    Vector3 local = room.LocalPosition(floor);
                    float yaw = (Quaternion.Inverse(room.Rotation) * rotation).eulerAngles.y;
                    var sb = new StringBuilder();
                    sb.AppendLine($"Machine placed. Add this under spawn_points in the SCP294 config:");
                    sb.AppendLine($"- room: {room.Type}");
                    sb.AppendLine("  position:");
                    sb.AppendLine($"    x: {F(local.x)}");
                    sb.AppendLine($"    y: {F(local.y)}");
                    sb.AppendLine($"    z: {F(local.z)}");
                    sb.Append($"  yaw: {F(yaw)}");
                    Log.Info(sb.ToString());
                    response = sb.ToString();
                    return true;
                }

                case "remove":
                {
                    Vector3 from = player?.Position ?? Vector3.zero;
                    Machine machine = MachineManager.Machines
                        .OrderBy(m => Vector3.Distance(from, m.Origin))
                        .FirstOrDefault(m => Vector3.Distance(from, m.Origin) <= 5f);
                    if (machine == null)
                    {
                        response = "No machine within 5 m.";
                        return false;
                    }

                    machine.Destroy();
                    MachineManager.Machines.Remove(machine);
                    response = "Machine removed.";
                    return true;
                }

                case "reload":
                    response = $"Rebuilt {MachineManager.RebuildAll()} machine(s) from the current config.";
                    return true;

                case "refill":
                    foreach (Machine m in MachineManager.Machines)
                        m.Refill();
                    response = $"Refilled {MachineManager.Machines.Count} machine(s).";
                    return true;

                case "list":
                {
                    if (MachineManager.Machines.Count == 0)
                    {
                        response = "No machines this round.";
                        return true;
                    }

                    response = $"SCP-294 machines this round ({MachineManager.Machines.Count}):\n" + string.Join("\n", MachineManager.Machines.Select((m, i) =>
                        $"#{i + 1}: {m.Label}{(m.IsBroken ? "  [BROKEN]" : string.Empty)}"));
                    return true;
                }

                case "tp":
                {
                    if (player == null || arguments.Count < 2 || !int.TryParse(arguments.ElementAt(1), out int number)
                        || number < 1 || number > MachineManager.Machines.Count)
                    {
                        response = "Usage (in game): scp294 tp <number from 'scp294 list'>";
                        return false;
                    }

                    Machine target = MachineManager.Machines[number - 1];
                    player.Teleport(target.ToWorld(new Vector3(0, 0.1f, 1.3f)) + (Vector3.up * 1f));
                    response = $"Teleported to #{number}: {target.Label}";
                    return true;
                }

                case "give":
                {
                    if (player == null || arguments.Count < 2)
                    {
                        response = "Usage (in game): scp294 give <drink>";
                        return false;
                    }

                    string order = string.Join(" ", arguments.Skip(1));
                    if (!Drinks.TryMatch(order, out DrinkConfig drink, out Player bloodOf))
                    {
                        response = $"'{order}' is OUT OF RANGE.";
                        return false;
                    }

                    Item cup = player.AddItem(Plugin.Instance.Config.CupItem);
                    if (cup == null)
                    {
                        response = "Your inventory is full.";
                        return false;
                    }

                    Cups.Register(cup.Serial, drink, bloodOf);
                    response = $"Gave you a {Drinks.CupName(drink, bloodOf)}.";
                    return true;
                }

                default:
                    response = Help;
                    return sub == "help";
            }
        }

        /// <summary>RA replies don't always show in the client's ~ console, so also print them there directly.</summary>
        private static void Echo(ICommandSender sender, string response, bool ok)
        {
            Player player = Player.Get(sender);
            if (player != null && !string.IsNullOrEmpty(response))
                player.SendConsoleMessage(response, ok ? "green" : "red");
        }

        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
