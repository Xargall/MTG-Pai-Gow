using System.Collections.Generic;

namespace MtgPaiGow.Core
{
    /// <summary>
    /// Points per set, earned from duplicates and spent on missing cards of that set, see design/special-cards.md.
    /// The balance is derived from the collection, so duplicates owned before the shop existed count too.
    /// </summary>
    public static class PointShop
    {
        // by Rarity: common, uncommon, rare, mythic
        private static readonly int[] Values = { 1, 2, 5, 10 };
        private static readonly int[] BoosterPrices = { 5, 10, 50, 100 };
        private static readonly int[] SpecialPrices = { 20, 20, 50, 100 };

        /// <summary>Price of a missing card. Usage: <c>int points = PointShop.Price(card.Rarity, special: false);</c></summary>
        public static int Price(Rarity rarity, bool special) => (special ? SpecialPrices : BoosterPrices)[(int)rarity];

        /// <summary>Points to spend for a set; pass all its cards, special ones included.
        /// Usage: <c>int points = PointShop.Balance(collection, "fra", cards);</c></summary>
        public static int Balance(Collection collection, string setCode, IEnumerable<Card> setCards)
        {
            int earned = 0;
            foreach (var card in setCards)
                if (collection.CountOf(card.Id) > 1) earned += (collection.CountOf(card.Id) - 1) * Values[(int)card.Rarity];
            return earned - collection.SpentOn(setCode);
        }

        /// <summary>Buys a card the player lacks; false if it is owned already or the points do not reach.
        /// Usage: <c>if (PointShop.TryBuy(collection, "fra", cards, card, false)) store.Save(collection);</c></summary>
        public static bool TryBuy(Collection collection, string setCode, IEnumerable<Card> setCards, Card card, bool special)
        {
            int price = Price(card.Rarity, special);
            if (collection.CountOf(card.Id) > 0 || Balance(collection, setCode, setCards) < price) return false;
            collection.Spend(setCode, price);
            collection.Add(new[] { card });
            return true;
        }
    }
}
