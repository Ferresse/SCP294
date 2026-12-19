namespace SCP294
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using Exiled.API.Features;
    using MEC;
    using LabPlayer = LabApi.Features.Wrappers.Player;
    using LabSpeaker = LabApi.Features.Wrappers.SpeakerToy;

    /// <summary>
    /// Plays a sound that only one player can hear, through a LabAPI speaker attached to that player.
    /// Clips are raw 16-bit mono 48 kHz PCM files embedded in the DLL (see the assets folder).
    /// </summary>
    public static class PrivateAudio
    {
        private static readonly Dictionary<string, float[]> Cache = new();
        private static readonly Dictionary<int, LabSpeaker> ActiveByPlayer = new();

        /// <summary>Loads an embedded clip, or returns null if it isn't in the DLL.</summary>
        public static float[] GetClip(string name)
        {
            if (Cache.TryGetValue(name, out float[] cached))
                return cached;

            float[] samples = null;
            using (Stream stream = typeof(PrivateAudio).Assembly.GetManifestResourceStream("SCP294." + name + ".pcm"))
            {
                if (stream != null)
                {
                    using var memory = new MemoryStream();
                    stream.CopyTo(memory);
                    byte[] bytes = memory.ToArray();

                    samples = new float[bytes.Length / 2];
                    for (int i = 0; i < samples.Length; i++)
                        samples[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
                }
                else
                {
                    Log.Warn($"[SCP294] Audio clip '{name}' is not embedded in the plugin.");
                }
            }

            Cache[name] = samples;
            return samples;
        }

        /// <summary>Plays the clip to this player only, looping for the given time. Returns false if the clip is missing.</summary>
        public static bool PlayToPlayer(Player target, string clipName, float duration, float volume)
        {
            float[] clip = GetClip(clipName);
            if (clip == null || clip.Length == 0)
                return false;

            byte? controllerId = FreeControllerId();
            if (controllerId == null)
            {
                Log.Warn("[SCP294] No free speaker controller id, skipping private audio.");
                return false;
            }

            StopFor(target);

            ReferenceHub hub = target.ReferenceHub;
            LabSpeaker speaker = LabSpeaker.Create(target.Transform);
            speaker.ControllerId = controllerId.Value;
            speaker.IsSpatial = false;
            speaker.Volume = volume;
            speaker.ValidPlayers = (LabPlayer listener) => listener != null && listener.ReferenceHub == hub;
            speaker.Play(clip, queue: false, loop: true);

            int playerId = target.Id;
            ActiveByPlayer[playerId] = speaker;
            Timing.CallDelayed(duration, () =>
            {
                if (ActiveByPlayer.TryGetValue(playerId, out LabSpeaker current) && current == speaker)
                    ActiveByPlayer.Remove(playerId);
                Remove(speaker);
            });
            return true;
        }

        /// <summary>Stops any private audio playing for this player (e.g. on death or role change).</summary>
        public static void StopFor(Player player)
        {
            if (player != null && ActiveByPlayer.TryGetValue(player.Id, out LabSpeaker speaker))
            {
                ActiveByPlayer.Remove(player.Id);
                Remove(speaker);
            }
        }

        /// <summary>Forgets all speakers (new round: the old ones were destroyed with the map).</summary>
        public static void Reset() => ActiveByPlayer.Clear();

        private static void Remove(LabSpeaker speaker)
        {
            try
            {
                if (speaker.IsDestroyed)
                    return;

                speaker.Stop();
                speaker.ValidPlayers = null;
                speaker.Destroy();
            }
            catch (Exception e)
            {
                Log.Debug($"[SCP294] Speaker cleanup failed: {e.Message}");
            }
        }

        /// <summary>Picks a controller id no other speaker is using (high range, to stay clear of other plugins).</summary>
        private static byte? FreeControllerId()
        {
            HashSet<byte> used = new(LabSpeaker.List.Where(s => !s.IsDestroyed).Select(s => s.ControllerId));
            for (int id = 254; id >= 150; id--)
            {
                if (!used.Contains((byte)id))
                    return (byte)id;
            }

            return null;
        }
    }
}
