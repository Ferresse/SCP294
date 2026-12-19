namespace SCP294
{
    using System.Collections.Generic;
    using Exiled.API.Features;

    /// <summary>Remembers which item serials are SCP-294 cups and what is inside them.</summary>
    public static class Cups
    {
        private static readonly Dictionary<ushort, (DrinkConfig Drink, Player BloodOf)> BySerial = new();

        public static void Register(ushort serial, DrinkConfig drink, Player bloodOf) => BySerial[serial] = (drink, bloodOf);

        public static bool TryGet(ushort serial, out DrinkConfig drink, out Player bloodOf)
        {
            if (BySerial.TryGetValue(serial, out var cup))
            {
                drink = cup.Drink;
                bloodOf = cup.BloodOf;
                return true;
            }

            drink = null;
            bloodOf = null;
            return false;
        }

        public static void Remove(ushort serial) => BySerial.Remove(serial);

        public static void Clear() => BySerial.Clear();
    }
}
