using System;
using UnityEngine;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// Owns the two timers (Wonder Pick energy and the pack stock) and keeps them in PlayerPrefs, so they survive a restart.
    /// In the editor and development builds nothing is ever limited; only a release build counts.
    /// Usage: <c>if (pacing.TrySpendPack(DateTime.UtcNow)) OpenPack();</c>
    /// </summary>
    public class PacingStore
    {
        private const string EnergyKey = "energy", EnergySinceKey = "energySince";
        private const string PacksKey = "packs", PacksSinceKey = "packsSince";

        /// <summary>Set to true (e.g. through the editor) to play with the real limits, also in the editor. Not saved.</summary>
        public static bool ForceLimited;

        /// <summary>True in the editor and in development builds, unless <see cref="ForceLimited"/> is set.</summary>
        public static bool Unlimited => !ForceLimited && (Application.isEditor || Debug.isDebugBuild);

        /// <summary>Wonder Pick energy (read it for display; spend through <see cref="TrySpendEnergy"/>).</summary>
        public Energy Energy { get; }

        /// <summary>The stock of packs (read it for display; spend through <see cref="TrySpendPack"/>).</summary>
        public PackStock Packs { get; }

        /// <summary>Loads both timers; a fresh install starts with full energy and a full stock.</summary>
        public PacingStore()
        {
            var now = DateTime.UtcNow;
            Energy = PlayerPrefs.HasKey(EnergyKey)
                ? new Energy(PlayerPrefs.GetInt(EnergyKey), ReadSince(EnergySinceKey, now))
                : new Energy(Energy.Max, now);
            Packs = PlayerPrefs.HasKey(PacksKey)
                ? new PackStock(PlayerPrefs.GetInt(PacksKey), ReadSince(PacksSinceKey, now))
                : new PackStock(PackStock.Max, now);
        }

        /// <summary>True when a pack may be opened now (always in unlimited builds).</summary>
        public bool CanOpenPack(DateTime now) => Unlimited || Packs.Current(now) > 0;

        /// <summary>True when Wonder Pick may be played now (always in unlimited builds).</summary>
        public bool HasEnergy(DateTime now) => Unlimited || Energy.Current(now) > 0;

        /// <summary>Takes one pack from the stock and saves; false if the stock is empty. Free in unlimited builds.</summary>
        public bool TrySpendPack(DateTime now)
        {
            if (Unlimited) return true;
            if (!Packs.TrySpend(now)) return false;
            Save(PacksKey, PacksSinceKey, Packs);
            return true;
        }

        /// <summary>Takes one energy point and saves; false if there is none. Free in unlimited builds.</summary>
        public bool TrySpendEnergy(DateTime now)
        {
            if (Unlimited) return true;
            if (!Energy.TrySpend(now)) return false;
            Save(EnergyKey, EnergySinceKey, Energy);
            return true;
        }

        private static DateTime ReadSince(string key, DateTime fallback) =>
            long.TryParse(PlayerPrefs.GetString(key), out var ticks) ? new DateTime(ticks, DateTimeKind.Utc) : fallback;

        private static void Save(string key, string sinceKey, RechargeStock stock)
        {
            PlayerPrefs.SetInt(key, stock.StoredRaw);
            PlayerPrefs.SetString(sinceKey, stock.Since.Ticks.ToString());
            PlayerPrefs.Save();
        }
    }
}
