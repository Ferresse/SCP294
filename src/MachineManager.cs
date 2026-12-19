namespace SCP294
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Exiled.API.Features;
    using UnityEngine;

    /// <summary>Spawns and tracks all SCP-294 machines, plus per-player order cooldowns.</summary>
    public static class MachineManager
    {
        private static readonly Dictionary<string, DateTime> LastOrder = new();

        public static List<Machine> Machines { get; } = new();

        private static Config Config => Plugin.Instance.Config;

        public static Machine Spawn(Vector3 floorPosition, Quaternion rotation, string label = null)
        {
            var machine = new Machine(floorPosition, rotation) { Label = label ?? DescribeSpot(floorPosition) };
            Machines.Add(machine);

            if (Config.SpawnCoin)
                Exiled.API.Features.Pickups.Pickup.CreateAndSpawn(ItemType.Coin, machine.ToWorld(new Vector3(0.3f, 0.3f, 0.75f)), rotation);

            return machine;
        }

        private static string DescribeSpot(Vector3 position)
        {
            Room room = Room.Get(position);
            return room == null ? "no room" : $"{room.Zone} / {room.Type}";
        }

        /// <summary>One machine per zone (Light, Heavy, Entrance, Surface), in a random room from that zone's list.</summary>
        public static void SpawnRoundMachines()
        {
            var rng = new System.Random();
            SpawnInZone("Light", Config.LightRooms, rng);
            SpawnInZone("Heavy", Config.HeavyRooms, rng);
            SpawnInZone("Entrance", Config.EntranceRooms, rng);
            SpawnInZone("Surface", Config.SurfaceRooms, rng);
        }

        private static void SpawnInZone(string zoneName, List<Exiled.API.Enums.RoomType> roomTypes, System.Random rng)
        {
            if (roomTypes == null || roomTypes.Count == 0)
                return;

            List<Room> rooms = Room.List.Where(r => roomTypes.Contains(r.Type)).OrderBy(_ => rng.Next()).ToList();
            foreach (Room room in rooms)
            {
                if (TryGetSpot(room, rng, out Vector3 floor, out Quaternion rotation, out bool saved))
                {
                    Spawn(floor, rotation, $"{zoneName} / {room.Type}{(saved ? " (saved spot)" : " (auto)")}");
                    Log.Debug($"[SCP294] {zoneName}: machine in {room.Type} at {floor}.");
                    return;
                }

                Log.Debug($"[SCP294] {zoneName}: no free wall found in {room.Type}, trying another room.");
            }

            Log.Warn($"[SCP294] Could not place a machine in the {zoneName} zone (none of its rooms had a free spot).");
        }

        private static bool TryGetSpot(Room room, System.Random rng, out Vector3 floor, out Quaternion rotation, out bool saved)
        {
            List<SpawnPoint> savedSpots = Config.SpawnPoints.Where(p => p.Room == room.Type).ToList();
            if (savedSpots.Count > 0)
            {
                SpawnPoint point = savedSpots[rng.Next(savedSpots.Count)];
                floor = room.WorldPosition(point.Position);
                rotation = room.Rotation * Quaternion.Euler(0, point.Yaw, 0);
                saved = true;
                return true;
            }

            saved = false;
            return AutoPlace(room, rng, out floor, out rotation);
        }

        /// <summary>
        /// Finds a free piece of wall in the room: shoots rays from random points in the room, puts the machine's back
        /// against the wall it hits, and checks there is floor under it, nothing inside its volume, space in front,
        /// and no door within 2 m.
        /// </summary>
        public static bool AutoPlace(Room room, System.Random rng, out Vector3 floor, out Quaternion rotation)
        {
            const int mask = ~0;
            float radius = room.Type == Exiled.API.Enums.RoomType.Surface ? 60f : 5f;
            Vector3 halfExtents = new(0.5f, 0.95f, 0.38f);

            for (int attempt = 0; attempt < 60; attempt++)
            {
                Vector3 start = room.Position + new Vector3(((float)rng.NextDouble() * 2 - 1) * radius, 1.2f, ((float)rng.NextDouble() * 2 - 1) * radius);
                if (Room.Get(start) != room)
                    continue;

                // Find the floor below the start point so rays run at chest height.
                if (!Physics.Raycast(start + (Vector3.up * 1.5f), Vector3.down, out RaycastHit startFloor, 6f, mask, QueryTriggerInteraction.Ignore))
                    continue;
                start = startFloor.point + (Vector3.up * 1.1f);

                float angle = (float)(rng.NextDouble() * Math.PI * 2);
                Vector3 dir = new((float)Math.Cos(angle), 0, (float)Math.Sin(angle));
                if (!Physics.Raycast(start, dir, out RaycastHit wall, 15f, mask, QueryTriggerInteraction.Ignore))
                    continue;

                Vector3 normal = Vector3.ProjectOnPlane(wall.normal, Vector3.up);
                if (normal.sqrMagnitude < 0.8f || Room.Get(wall.point) != room)
                    continue; // not a vertical wall, or it's another room's wall
                normal.Normalize();

                Vector3 spot = wall.point + (normal * 0.40f);
                if (!Physics.Raycast(spot + (Vector3.up * 0.5f), Vector3.down, out RaycastHit ground, 2.5f, mask, QueryTriggerInteraction.Ignore))
                    continue;
                if (Vector3.Angle(ground.normal, Vector3.up) > 10f || Mathf.Abs(ground.point.y - startFloor.point.y) > 0.3f)
                    continue; // slope, step or a different level

                Quaternion rot = Quaternion.LookRotation(normal, Vector3.up);
                Vector3 center = ground.point + (Vector3.up * 1.05f);
                if (Physics.CheckBox(center, halfExtents, rot, mask, QueryTriggerInteraction.Ignore))
                    continue; // something is in the way (pillar, locker, pipes...)

                // Players need room to stand in front of it.
                if (Physics.Raycast(ground.point + (Vector3.up * 1.0f), normal, 1.5f, mask, QueryTriggerInteraction.Ignore))
                    continue;

                if (room.Doors != null && room.Doors.Any(d => Vector3.Distance(Flat(d.Position), Flat(ground.point)) < 2.0f))
                    continue;

                floor = ground.point;
                rotation = rot;
                return true;
            }

            floor = default;
            rotation = default;
            return false;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        public static void DestroyAll()
        {
            foreach (Machine machine in Machines)
                machine.Destroy();
            Machines.Clear();
            LastOrder.Clear();
        }

        /// <summary>Rebuilds every machine in place (e.g. after editing the model in the config).</summary>
        public static int RebuildAll()
        {
            var spots = Machines.Select(m => (m.Origin, m.Rotation, m.Label)).ToList();
            foreach (Machine machine in Machines)
                machine.Destroy();
            Machines.Clear();
            foreach (var (origin, rotation, label) in spots)
            {
                var machine = new Machine(origin, rotation) { Label = label };
                Machines.Add(machine);
            }
            return spots.Count;
        }

        public static Machine Nearest(Vector3 position, float maxDistance)
        {
            Machine best = null;
            float bestDist = maxDistance;
            foreach (Machine machine in Machines)
            {
                float dist = Vector3.Distance(position, machine.FrontPoint);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = machine;
                }
            }

            return best;
        }

        public static bool IsOnCooldown(Player player, out float secondsLeft)
        {
            secondsLeft = 0;
            if (!LastOrder.TryGetValue(player.UserId, out DateTime last))
                return false;

            secondsLeft = Config.OrderCooldown - (float)(DateTime.UtcNow - last).TotalSeconds;
            return secondsLeft > 0;
        }

        public static void SetCooldown(Player player) => LastOrder[player.UserId] = DateTime.UtcNow;

        /// <summary>
        /// Where a machine should go when an admin places one: against the wall they are looking at
        /// (if one is within 3 m), otherwise 1.5 m in front of them. The machine faces the admin.
        /// </summary>
        public static bool TryGetPlacement(Player admin, out Vector3 floor, out Quaternion rotation)
        {
            Vector3 forward = Vector3.ProjectOnPlane(admin.CameraTransform.forward, Vector3.up).normalized;
            if (forward == Vector3.zero)
                forward = Vector3.forward;

            Vector3 eye = admin.CameraTransform.position;
            Vector3 spot = Physics.Raycast(eye, forward, out RaycastHit wall, 3f, ~0, QueryTriggerInteraction.Ignore)
                ? wall.point - (forward * 0.40f)
                : eye + (forward * 1.5f);

            rotation = Quaternion.LookRotation(-forward, Vector3.up);
            if (Physics.Raycast(spot + (Vector3.up * 0.5f), Vector3.down, out RaycastHit ground, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                floor = ground.point;
                return true;
            }

            floor = new Vector3(spot.x, admin.Position.y - 0.9f, spot.z);
            return false;
        }
    }
}
