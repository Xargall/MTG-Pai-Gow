using System.Collections.Generic;
using System.Linq;
using MtgPaiGow.Core.Scryfall;

namespace MtgPaiGow.Core
{
    /// <summary>Which Scryfall printings count as a set's special cards, see design/special-cards.md.</summary>
    public static class SpecialSets
    {
        private static readonly string[] SecretLair = { "sld", "slu", "slp" };

        /// <summary>Won battles that earn one promo pack, and the cards in it.</summary>
        public const int WinsPerPack = 3, CardsPerPack = 3;

        /// <summary>One Wonder Pick offer in this many holds special cards, and how many cards an offer has.</summary>
        public const int PromoOfferOneIn = 5, CardsPerOffer = 5;

        /// <summary>
        /// The category of a special card of <paramref name="setCode"/>, told by the code it was printed under
        /// (Scryfall's promo codes start with p). Usage: <c>SpecialSets.Kind("fdn", "sld") // SecretLair</c>
        /// </summary>
        public static SpecialKind Kind(string setCode, string cardSetCode) =>
            cardSetCode == setCode ? SpecialKind.Extra // first: some main sets start with p too
            : SecretLair.Contains(cardSetCode) ? SpecialKind.SecretLair
            : cardSetCode.StartsWith("p") ? SpecialKind.Promo
            : SpecialKind.Bonus;

        /// <summary>A promo pack: different random cards of the pool. Usage: <c>var cards = SpecialSets.PromoPack(pool, random);</c></summary>
        public static List<Card> PromoPack(IReadOnlyList<Card> pool, System.Random random, int count = CardsPerPack) =>
            pool.OrderBy(_ => random.Next()).Take(count).ToList();

        /// <summary>
        /// Rolls whether a Wonder Pick offer is a promo one; null if not, or if the pool cannot fill it.
        /// Usage: <c>var offer = SpecialSets.PromoOffer("fdn", pool, random) ?? generator.OpenWonderPick();</c>
        /// </summary>
        public static Pack PromoOffer(string setCode, IReadOnlyList<Card> pool, System.Random random) =>
            pool.Count >= CardsPerOffer && random.Next(PromoOfferOneIn) == 0
                ? new Pack(setCode, PromoPack(pool, random, CardsPerOffer), isPromo: true)
                : null;

        /// <summary>
        /// Scryfall search for the special cards of a set, or null when there are none. Usage:
        /// <c>var q = SpecialSets.Query("fdn", sets); // "(e:pfdn or (e:sld or ...) date&gt;=2024-11-15 date&lt;2025-02-14) game:paper -t:token"</c>
        /// </summary>
        public static string Query(string code, IReadOnlyList<ScryfallSetDto> sets)
        {
            var set = sets.FirstOrDefault(s => s.code == code);
            if (set == null) return null;

            // the set's own promos and bonus sheets
            var parts = sets.Where(s => s.parent_set_code == code && !s.digital && (s.set_type == "promo" || s.set_type == "masterpiece"))
                            .Select(s => "e:" + s.code).ToList();

            // only a main set has a time window: Secret Lair and promos without a parent, up to the next main set
            if (IsMain(set))
            {
                string from = set.released_at;
                string to = sets.Where(s => IsMain(s) && string.CompareOrdinal(s.released_at, from) > 0)
                                .Select(s => s.released_at).OrderBy(d => d, System.StringComparer.Ordinal).FirstOrDefault();
                var loose = sets.Where(s => s.set_type == "promo" && !s.digital && string.IsNullOrEmpty(s.parent_set_code)
                                            && string.CompareOrdinal(s.released_at, from) >= 0
                                            && (to == null || string.CompareOrdinal(s.released_at, to) < 0))
                                .Select(s => s.code);
                var window = "(" + string.Join(" or ", SecretLair.Union(loose).Select(c => "e:" + c)) + ") date>=" + from;
                parts.Add("(" + window + (to == null ? "" : " date<" + to) + ")");
            }
            return parts.Count == 0 ? null : "(" + string.Join(" or ", parts) + ") game:paper -t:token";
        }

        private static bool IsMain(ScryfallSetDto s) =>
            (s.set_type == "expansion" || s.set_type == "core") && !s.digital && string.IsNullOrEmpty(s.parent_set_code);
    }
}
