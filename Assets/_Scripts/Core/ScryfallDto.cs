using System;

namespace MtgPaiGow.Core.Scryfall
{
    // Shapes of Scryfall's JSON, only the fields we use. Names match the JSON exactly
    // (snake_case) because Unity's JsonUtility maps by name and needs public fields.
    // Missing JSON values arrive as "" / 0 / false, and nested objects are never null.

    [Serializable]
    public class ScryfallImageUris
    {
        public string small;
        public string normal;
    }

    [Serializable]
    public class ScryfallFace
    {
        public string name;
        public string type_line;
        public string power;
        public string toughness;
        public string oracle_text;
        public string[] colors;
        public ScryfallImageUris image_uris;
    }

    // A card that belongs to another one, e.g. a token it creates.
    [Serializable]
    public class ScryfallPartDto
    {
        public string id;
        public string component; // "token", "meld_part", ...
        public string name;
    }

    [Serializable]
    public class ScryfallCardDto
    {
        public string id;
        public string name;
        public string set;
        public string set_name;
        public string rarity;
        public string type_line;
        public string power;
        public string toughness;
        public string oracle_text;
        public bool booster; // false for promos and other cards that no pack holds
        public float cmc; // mana value; a fraction only on a few joke cards
        public string[] colors;
        public string[] keywords;
        public ScryfallImageUris image_uris;
        public ScryfallFace[] card_faces;
        public ScryfallPartDto[] all_parts;
    }

    // One entry of /sets.
    [Serializable]
    public class ScryfallSetDto
    {
        public string code;
        public string set_type;
        public string released_at; // yyyy-MM-dd
        public string parent_set_code;
        public bool digital;
    }

    [Serializable]
    public class ScryfallSetListDto
    {
        public ScryfallSetDto[] data;
    }

    // One page of /cards/search; next_page is the URL of the following page while has_more is true.
    [Serializable]
    public class ScryfallPageDto
    {
        public ScryfallCardDto[] data;
        public bool has_more;
        public string next_page;
    }
}
