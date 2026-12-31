using System.Linq;

namespace MtgPaiGow.Core.Scryfall
{
    public static class ScryfallMapper
    {
        // False for a card we cannot represent: Scryfall also has rarities "special" and "bonus",
        // which our Rarity enum does not model. The caller skips those.
        // As a special card (promo, Secret Lair, bonus sheet) those two rarities count as mythic.
        public static bool TryToCard(ScryfallCardDto dto, out Card card, bool special = false)
        {
            card = null;
            if (!TryParseRarity(dto.rarity, out var rarity))
            {
                if (!special || dto.rarity != "special" && dto.rarity != "bonus") return false;
                rarity = Rarity.Mythic;
            }

            // Cards with two faces on separate images have no top-level image/power;
            // those values then live on the front face (same fallback as the TCG Vault sync).
            // shortcut: the back face's image is not stored; add a field when a set needs it (fra has none).
            var front = dto.card_faces != null && dto.card_faces.Length > 0 ? dto.card_faces[0] : null;

            card = new Card(
                dto.id,
                dto.name,
                dto.set,
                dto.set_name,
                rarity,
                Pick(dto.type_line, front?.type_line) ?? "",
                Pick(dto.image_uris?.normal, front?.image_uris?.normal),
                ParseStat(Pick(dto.power, front?.power)),
                ParseStat(Pick(dto.toughness, front?.toughness)),
                string.Join("", dto.colors != null && dto.colors.Length > 0 ? dto.colors : front?.colors ?? new string[0]),
                string.Join(",", dto.keywords ?? new string[0]),
                front != null ? string.Join("\n//\n", dto.card_faces.Select(f => f.oracle_text ?? "")) : dto.oracle_text ?? "",
                (int)dto.cmc,
                special || !dto.booster,
                // a "Copy" token stands for the copied card and is not collected (design/tokens.md)
                string.Join(",", (dto.all_parts ?? new ScryfallPartDto[0])
                    .Where(p => p.component == "token" && p.name != "Copy").Select(p => p.id)));
            return true;
        }

        // An empty string means "not in the JSON" (see ScryfallDto), so test for empty, not just null.
        private static string Pick(string top, string fallback) => string.IsNullOrEmpty(top) ? fallback : top;

        // "*" and "1+*" are not numbers; they become null like cards without a stat.
        private static int? ParseStat(string value) => int.TryParse(value, out var n) ? n : (int?)null;

        private static bool TryParseRarity(string value, out Rarity rarity)
        {
            switch (value)
            {
                case "common": rarity = Rarity.Common; return true;
                case "uncommon": rarity = Rarity.Uncommon; return true;
                case "rare": rarity = Rarity.Rare; return true;
                case "mythic": rarity = Rarity.Mythic; return true;
                default: rarity = Rarity.Common; return false;
            }
        }
    }
}
